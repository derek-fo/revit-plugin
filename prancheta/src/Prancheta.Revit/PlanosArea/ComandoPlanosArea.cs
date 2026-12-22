using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Prancheta.Regras;

namespace Prancheta.Revit
{
    /// <summary>Cria planos de área no esquema "Prancheta - Área construída" pela face externa das paredes.</summary>
    [Transaction(TransactionMode.Manual)]
    public class ComandoPlanosArea : IExternalCommand
    {
        public const string NomeEsquema = "Prancheta - Área construída";
        private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

        private static readonly string[] DesmarcadosPorPadrao =
        {
            "calcada", "passeio", "terreno", "platibanda", "cobertura", "reservatorio", "barrilete"
        };

        public Result Execute(ExternalCommandData dados, ref string mensagem, ElementSet elementos)
        {
            try
            {
                var uidoc = dados.Application.ActiveUIDocument ?? throw new InvalidOperationException("Abra um projeto no Revit primeiro.");
                var doc = uidoc.Document;
                if (doc.IsFamilyDocument) throw new InvalidOperationException("Abra um projeto. O arquivo atual é uma família.");
                if (doc.IsReadOnly) throw new InvalidOperationException("Este projeto está aberto só para leitura.");

                using var grupo = new TransactionGroup(doc, "Planos de área Prancheta");
                grupo.Start();

                var esquema = ObterOuCriarEsquema(doc);
                if (esquema == null)
                {
                    grupo.RollBack();
                    return Result.Cancelled;
                }

                var planosExistentes = new FilteredElementCollector(doc)
                    .OfClass(typeof(ViewPlan))
                    .Cast<ViewPlan>()
                    .Where(v => !v.IsTemplate && v.ViewType == ViewType.AreaPlan && v.AreaScheme != null && v.AreaScheme.Id == esquema.Id && v.GenLevel != null)
                    .GroupBy(v => v.GenLevel.Id)
                    .ToDictionary(g => g.Key, g => g.First());

                var niveis = new FilteredElementCollector(doc)
                    .OfClass(typeof(Level))
                    .Cast<Level>()
                    .OrderBy(n => n.ProjectElevation)
                    .ToList();

                if (niveis.Count == 0)
                    throw new InvalidOperationException("O projeto não tem nenhum nível.");

                var itens = niveis.Select(n =>
                {
                    var jaCriado = planosExistentes.ContainsKey(n.Id);
                    var ignorar = DesmarcadosPorPadrao.Any(p => ContemSemAcento(n.Name, p));
                    return new NivelItemPlano
                    {
                        UniqueId = n.UniqueId,
                        Nome = n.Name,
                        CotaMetros = Metros(n.ProjectElevation),
                        JaCriado = jaCriado,
                        Criar = !jaCriado && !ignorar,
                        Refazer = false
                    };
                }).ToList();

                var janela = new JanelaPlanosArea(itens);
                new WindowInteropHelper(janela).Owner = dados.Application.MainWindowHandle;
                if (janela.ShowDialog() != true)
                {
                    grupo.RollBack();
                    return Result.Cancelled;
                }

                var estudo = EstudoGravado.Ler(doc);
                var loteMundo = estudo?.LoteMundo != null && estudo.LoteMundo.Count >= 3 ? estudo.LoteMundo : null;
                var areaLote = loteMundo != null ? Poligonos.Area(loteMundo) : 0;

                var avisos = new List<string>();
                if (loteMundo == null)
                    avisos.Add("Projeto sem lote gravado: foram consideradas todas as paredes de cada nível.");

                var temVinculos = new FilteredElementCollector(doc).OfClass(typeof(RevitLinkInstance)).Any();
                if (temVinculos)
                    avisos.Add("Há vínculos RVT no projeto; paredes dentro de vínculos não são lidas nesta versão.");

                var todasParedes = new FilteredElementCollector(doc)
                    .OfClass(typeof(Wall))
                    .Cast<Wall>()
                    .ToList();

                var linhasRelatorio = new List<string>();

                using (var t = new Transaction(doc, "Criar planos e contornos de área"))
                {
                    t.Start();

                    foreach (var item in itens.Where(i => i.Criar || i.Refazer))
                    {
                        var nivel = (Level)doc.GetElement(item.UniqueId);
                        ViewPlan vista;
                        var planoNovo = false;

                        if (item.Criar)
                        {
                            vista = ViewPlan.CreateAreaPlan(doc, esquema.Id, nivel.Id);
                            vista.Name = NomeVistaDisponivel(doc, "Área - " + nivel.Name);
                            MarcaPlanos.Gravar(vista);
                            planoNovo = true;
                        }
                        else
                        {
                            vista = planosExistentes[nivel.Id];
                            MarcaPlanos.ApagarContorno(doc, vista);
                        }

                        var eixos = ColetarParedesDoNivel(doc, todasParedes, nivel, loteMundo);
                        var resultado = ContornoParedes.Calcular(eixos);

                        foreach (var av in resultado.Avisos)
                            avisos.Add($"{nivel.Name}: {av}");

                        if (resultado.Contornos.Count == 0)
                        {
                            if (planoNovo)
                                avisos.Add($"{nivel.Name}: nenhum espaço fechado por paredes; se houver área a contar, como um subsolo só com pilares, desenhe o contorno à mão.");
                            linhasRelatorio.Add($"{nivel.Name}: 0,00 m² (plano vazio)");
                            continue;
                        }

                        var plano = Plane.CreateByNormalAndOrigin(XYZ.BasisZ, new XYZ(0, 0, nivel.ProjectElevation));
                        var sketch = SketchPlane.Create(doc, plano);

                        double areaCalculada = 0;
                        foreach (var contorno in resultado.Contornos)
                        {
                            areaCalculada += contorno.Area;
                            if (loteMundo != null && areaLote > 0 && contorno.Area > 0.90 * areaLote)
                                avisos.Add($"{nivel.Name}: contorno ocupa mais de 90 % do lote — confira se o muro entrou na conta.");

                            for (var k = 0; k < contorno.Pontos.Count; k++)
                            {
                                var a = contorno.Pontos[k];
                                var b = contorno.Pontos[(k + 1) % contorno.Pontos.Count];
                                var seg = Line.CreateBound(
                                    new XYZ(Pes(a.X), Pes(a.Y), nivel.ProjectElevation),
                                    new XYZ(Pes(b.X), Pes(b.Y), nivel.ProjectElevation));
                                var linha = doc.Create.NewAreaBoundaryLine(sketch, seg, vista);
                                MarcaPlanos.Gravar(linha);
                            }
                        }

                        doc.Regenerate();

                        foreach (var contorno in resultado.Contornos)
                        {
                            var areaElem = doc.Create.NewArea(vista, new UV(Pes(contorno.PontoInterno.X), Pes(contorno.PontoInterno.Y)));
                            if (areaElem != null) MarcaPlanos.Gravar(areaElem);
                        }

                        doc.Regenerate();

                        var areaRevit = LerAreaVistaMetros(doc, vista);
                        if (Math.Abs(areaRevit - areaCalculada) > 0.01)
                            avisos.Add($"{nivel.Name}: área lida no Revit ({areaRevit:0.00} m²) difere da calculada ({areaCalculada:0.00} m²).");

                        linhasRelatorio.Add(string.Format(Br, "{0}: {1:N2} m² ({2})", nivel.Name, areaRevit, vista.Name));
                    }

                    t.Commit();
                }

                grupo.Assimilate();

                var resumo = string.Join("\n", linhasRelatorio);
                if (avisos.Count > 0)
                    resumo += "\n\nAvisos:\n- " + string.Join("\n- ", avisos.Distinct());

                TaskDialog.Show("Planos de área", resumo);
                return Result.Succeeded;
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                return Result.Cancelled;
            }
            catch (Exception e)
            {
                TaskDialog.Show("Planos de área", e.Message);
                return Result.Failed;
            }
        }

        private static AreaScheme ObterOuCriarEsquema(Document doc)
        {
            var esquemas = new FilteredElementCollector(doc).OfClass(typeof(AreaScheme)).Cast<AreaScheme>().ToList();
            var existente = esquemas.FirstOrDefault(s => string.Equals(s.Name, NomeEsquema, StringComparison.OrdinalIgnoreCase));
            if (existente != null) return existente;

            var modelo = esquemas.FirstOrDefault();
            if (modelo == null)
            {
                MostrarInstrucaoEsquemaManual("O projeto não tem nenhum esquema de área para copiar.");
                return null;
            }

            using (var t = new Transaction(doc, "Criar esquema de área Prancheta"))
            {
                t.Start();
                try
                {
                    var copiados = ElementTransformUtils.CopyElement(doc, modelo.Id, XYZ.Zero);
                    if (copiados != null && copiados.Count > 0 && doc.GetElement(copiados.First()) is AreaScheme copia)
                    {
                        copia.Name = NomeEsquema;
                        t.Commit();
                        return copia;
                    }
                }
                catch
                {
                    // Se o Revit recusar copiar/renomear AreaScheme, desfaz e orienta criação manual.
                }
                if (t.HasStarted() && !t.HasEnded()) t.RollBack();
            }

            MostrarInstrucaoEsquemaManual("O Revit não permitiu copiar um esquema de área pela API.");
            return null;
        }

        private static void MostrarInstrucaoEsquemaManual(string motivo)
        {
            TaskDialog.Show(
                "Planos de área",
                $"{motivo}\n\nCrie o esquema manualmente uma única vez:\n" +
                $"Arquitetura → Sala e área → Cálculos de área e volume → Esquemas de área\n\n" +
                $"Crie um novo esquema chamado exatamente:\n{NomeEsquema}\n\n" +
                "Depois rode \"Planos de área\" novamente.");
        }

        private static List<ParedeEixo> ColetarParedesDoNivel(Document doc, List<Wall> paredes, Level nivel, List<Ponto> loteMundo)
        {
            var corteZ = nivel.ProjectElevation + Pes(1.50);
            var resultado = new List<ParedeEixo>();

            foreach (var w in paredes)
            {
                if (w.IsStackedWall) continue;
                if (w.DemolishedPhaseId != ElementId.InvalidElementId) continue;

                var nomeTipo = w.WallType?.Name ?? w.Name ?? "";
                if (ContemSemAcento(nomeTipo, "muro") || ContemSemAcento(nomeTipo, "divisa")) continue;

                var bb = w.get_BoundingBox(null);
                if (bb == null || bb.Min.Z > corteZ + 1e-4 || bb.Max.Z < corteZ - 1e-4) continue;

                if (!(w.Location is LocationCurve loc) || loc.Curve == null) continue;

                var espessura = Metros(w.Width);
                if (espessura <= 1e-4)
                {
                    if (w.WallType?.Kind == WallKind.Curtain || w.CurtainGrid != null) espessura = 0.10;
                    else continue;
                }

                var curva = loc.Curve;
                if (loteMundo != null)
                {
                    var meioXyz = curva.Evaluate(0.5, true);
                    var meio = new Ponto(Metros(meioXyz.X), Metros(meioXyz.Y));
                    if (!DentroComTolerancia(meio, loteMundo, 0.50)) continue;
                }

                if (curva is Line linha)
                {
                    var p0 = linha.GetEndPoint(0);
                    var p1 = linha.GetEndPoint(1);
                    resultado.Add(new ParedeEixo(new Ponto(Metros(p0.X), Metros(p0.Y)), new Ponto(Metros(p1.X), Metros(p1.Y)), espessura));
                }
                else
                {
                    var pts = curva.Tessellate();
                    for (var i = 0; i < pts.Count - 1; i++)
                        resultado.Add(new ParedeEixo(new Ponto(Metros(pts[i].X), Metros(pts[i].Y)), new Ponto(Metros(pts[i + 1].X), Metros(pts[i + 1].Y)), espessura));
                }
            }

            return resultado;
        }

        private static double LerAreaVistaMetros(Document doc, ViewPlan vista)
        {
            double pes2 = 0;
            foreach (Area a in new FilteredElementCollector(doc, vista.Id).OfCategory(BuiltInCategory.OST_Areas).WhereElementIsNotElementType())
            {
                if (a.Area > 0) pes2 += a.Area;
            }
            return UnitUtils.ConvertFromInternalUnits(pes2, UnitTypeId.SquareMeters);
        }

        private static string NomeVistaDisponivel(Document doc, string baseNome)
        {
            var existentes = new HashSet<string>(
                new FilteredElementCollector(doc).OfClass(typeof(View)).Cast<View>().Select(v => v.Name),
                StringComparer.OrdinalIgnoreCase);
            if (!existentes.Contains(baseNome)) return baseNome;
            for (var i = 2; i < 100; i++)
            {
                var cand = $"{baseNome} ({i})";
                if (!existentes.Contains(cand)) return cand;
            }
            return baseNome + " " + Guid.NewGuid().ToString("N").Substring(0, 4);
        }

        private static bool DentroComTolerancia(Ponto q, List<Ponto> pol, double tol)
        {
            var d = false;
            for (int i = 0, j = pol.Count - 1; i < pol.Count; j = i++)
                if ((pol[i].Y > q.Y) != (pol[j].Y > q.Y) && q.X < (pol[j].X - pol[i].X) * (q.Y - pol[i].Y) / (pol[j].Y - pol[i].Y) + pol[i].X) d = !d;
            if (d) return true;
            for (var i = 0; i < pol.Count; i++)
            {
                var a = pol[i];
                var b = pol[(i + 1) % pol.Count];
                double dx = b.X - a.X, dy = b.Y - a.Y;
                var len2 = dx * dx + dy * dy;
                var t = len2 < 1e-12 ? 0 : Math.Max(0, Math.Min(1, ((q.X - a.X) * dx + (q.Y - a.Y) * dy) / len2));
                if (Poligonos.Distancia(q, new Ponto(a.X + t * dx, a.Y + t * dy)) <= tol) return true;
            }
            return false;
        }

        private static bool ContemSemAcento(string texto, string termo) =>
            !string.IsNullOrEmpty(texto) && Br.CompareInfo.IndexOf(texto, termo, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;

        private static double Pes(double metros) => UnitUtils.ConvertToInternalUnits(metros, UnitTypeId.Meters);
        private static double Metros(double pes) => UnitUtils.ConvertFromInternalUnits(pes, UnitTypeId.Meters);
    }
}
