using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Prancheta.Regras;

namespace Prancheta.Revit
{
    /// <summary>Cria planos de área no esquema de área construída pela face externa das paredes.</summary>
    [Transaction(TransactionMode.Manual)]
    public class ComandoPlanosArea : IExternalCommand
    {
        public const string NomeEsquema = MedicaoProjeto.NomeEsquemaNovo;
        private const string Titulo = "Planos de área — " + Identidade.Nome;
        private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

        internal static bool EhNivelDesmarcadoPorPadrao(string nomeNivel) =>
            MedicaoProjeto.EhNivelDesmarcadoPorPadrao(nomeNivel);

        private class ParedeColetada
        {
            public long Id;
            public Ponto Meio;
            public List<ParedeEixo> Trechos = new List<ParedeEixo>();
        }

        private class ColetaNivel
        {
            public int PassamNoCorte;
            public int DescartadasDemolidas;
            public int DescartadasMuroDivisa;
            public int DescartadasForaLote;
            public int DescartadasSemEspessura;
            public List<ParedeColetada> Paredes = new List<ParedeColetada>();
            public List<ParedeColetada> Muretas = new List<ParedeColetada>();
        }

        public Result Execute(ExternalCommandData dados, ref string mensagem, ElementSet elementos)
        {
            try
            {
                var uidoc = dados.Application.ActiveUIDocument ?? throw new InvalidOperationException("Abra um projeto no Revit primeiro.");
                var doc = uidoc.Document;
                if (doc.IsFamilyDocument) throw new InvalidOperationException("Abra um projeto. O arquivo atual é uma família.");
                if (doc.IsReadOnly) throw new InvalidOperationException("Este projeto está aberto só para leitura.");

                using var grupo = new TransactionGroup(doc, $"Planos de área {Identidade.Nome}");
                grupo.Start();

                var (esquema, avisoEsquema) = ObterOuCriarEsquema(doc);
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

                var areasNoDoc = new FilteredElementCollector(doc)
                    .OfCategory(BuiltInCategory.OST_Areas)
                    .WhereElementIsNotElementType()
                    .Cast<Area>()
                    .Where(a => a.AreaScheme?.Id == esquema.Id && a.LevelId != ElementId.InvalidElementId)
                    .GroupBy(a => a.LevelId)
                    .ToDictionary(g => g.Key, g => g.ToList());

                var paresEsAc = MedicaoProjeto.NiveisDuplicadosEsAc(niveis.Select(n => n.Name));
                var chavesComParAC = new HashSet<string>(
                    paresEsAc.Select(p => MedicaoProjeto.AnalisarNivel(p.NomeAC).ChavePar),
                    StringComparer.Ordinal);

                var itens = niveis.Select(n =>
                {
                    var jaCriado = planosExistentes.TryGetValue(n.Id, out var vistaEx);
                    var ocultosStatus = jaCriado ? LimitesOcultosNaVista(vistaEx) : false;
                    var limitesOcultos = ocultosStatus == true;
                    var vazio = false;
                    if (jaCriado && ocultosStatus == false)
                    {
                        var temLinhas = VistaTemLinhasDeArea(doc, vistaEx);
                        var temAreas = areasNoDoc.TryGetValue(n.Id, out var listaAreas) && listaAreas.Count > 0;
                        vazio = temLinhas == false && !temAreas;
                    }
                    var (ehES, _, chavePar) = MedicaoProjeto.AnalisarNivel(n.Name);
                    var ignorar = EhNivelDesmarcadoPorPadrao(n.Name) || (ehES && chavesComParAC.Contains(chavePar));
                    return new NivelItemPlano
                    {
                        UniqueId = n.UniqueId,
                        Nome = n.Name,
                        CotaMetros = Metros(n.ProjectElevation),
                        JaCriado = jaCriado,
                        Vazio = vazio,
                        LimitesOcultos = limitesOcultos,
                        Criar = !jaCriado && !ignorar,
                        Refazer = vazio
                    };
                }).ToList();

                var janela = new JanelaPlanosArea(itens, esquema.Name);
                AuxiliarJanelaRevit.ConfigurarJanelaModal(janela, dados.Application.MainWindowHandle);
                if (janela.ShowDialog() != true)
                {
                    grupo.RollBack();
                    return Result.Cancelled;
                }

                var todasParedes = new FilteredElementCollector(doc)
                    .OfClass(typeof(Wall))
                    .Cast<Wall>()
                    .Where(w => !w.IsStackedWall)
                    .ToList();

                if (todasParedes.Count == 0)
                {
                    var td = new TaskDialog(Titulo)
                    {
                        MainInstruction = "Este projeto não tem paredes modeladas.",
                        MainContent = "A envoltória da viabilidade não entra na conta dos planos de área.",
                        CommonButtons = TaskDialogCommonButtons.Cancel,
                        DefaultButton = TaskDialogResult.Cancel
                    };
                    td.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Criar planos vazios mesmo assim");
                    if (td.Show() != TaskDialogResult.CommandLink1)
                    {
                        grupo.RollBack();
                        return Result.Cancelled;
                    }
                }

                var estudo = EstudoGravado.Ler(doc);
                var loteMundo = estudo?.LoteMundo != null && estudo.LoteMundo.Count >= 3 ? estudo.LoteMundo : null;
                var areaLote = loteMundo != null ? Poligonos.Area(loteMundo) : 0;

                var avisos = new List<string>();
                if (!string.IsNullOrWhiteSpace(avisoEsquema))
                    avisos.Add(avisoEsquema);
                if (loteMundo == null)
                    avisos.Add("Projeto sem lote gravado: foram consideradas todas as paredes de cada nível.");

                var temVinculos = new FilteredElementCollector(doc).OfClass(typeof(RevitLinkInstance)).Any();
                if (temVinculos)
                    avisos.Add("Há vínculos RVT no projeto; paredes dentro de vínculos não são lidas nesta versão.");

                var todasLajes = new FilteredElementCollector(doc)
                    .OfClass(typeof(Floor))
                    .WhereElementIsNotElementType()
                    .Cast<Floor>()
                    .Where(f => f.DemolishedPhaseId == ElementId.InvalidElementId)
                    .ToList();
                var cotaTerreoMetros = MedicaoProjeto.AcharCotaTerreo(niveis.Select(n => (n.Name, Metros(n.ProjectElevation))));
                double? cotaTerreoPes = cotaTerreoMetros.HasValue ? Pes(cotaTerreoMetros.Value) : (double?)null;

                var linhasRelatorio = new List<string>();
                double totalRodada = 0;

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

                        var acimaTerreo = cotaTerreoPes.HasValue
                            ? nivel.ProjectElevation > cotaTerreoPes.Value + Pes(0.01)
                            : !NormalizarTexto(nivel.Name).Contains("subsolo") && !NormalizarTexto(nivel.Name).Contains("terreo");

                        var coleta = ColetarParedesDoNivel(todasParedes, nivel, loteMundo, acimaTerreo);
                        var eixos = coleta.Paredes.SelectMany(p => p.Trechos).ToList();
                        var eixosMuretas = coleta.Muretas.SelectMany(p => p.Trechos).ToList();
                        var resSacadas = ContornoParedes.CalcularComSacadas(eixos, eixosMuretas);
                        var resultado = resSacadas.Principal;
                        var sacadas = resSacadas.Sacadas;

                        var resumoParedes = FormatarDiagnosticoParedes(coleta);

                        if (resultado.Avisos.Count > 0 || (coleta.Paredes.Count > 0 && resultado.Contornos.Count == 0))
                        {
                            var idsFora = coleta.Paredes
                                .Where(p => !resultado.Contornos.Any(c => PontoDentro(p.Meio, c.Pontos)))
                                .Select(p => p.Id.ToString(CultureInfo.InvariantCulture))
                                .ToList();
                            var sufixoIds = idsFora.Count > 0 ? $" Paredes fora (IDs): {string.Join(", ", idsFora)}." : "";
                            avisos.Add($"{nivel.Name}: contorno aberto.{sufixoIds} Garagem ou varanda aberta não entra sozinha. Se ela conta, desenhe o limite e a área nesta vista.");
                        }

                        if (coleta.Muretas.Count > 0)
                        {
                            var idsMuretasAbertas = coleta.Muretas
                                .Where(m => !resultado.Contornos.Any(c => DentroComTolerancia(m.Meio, c.Pontos, 0.15))
                                    && !sacadas.Any(s => DentroComTolerancia(m.Meio, s.Pontos, 0.15)))
                                .Select(m => m.Id.ToString(CultureInfo.InvariantCulture))
                                .ToList();
                            if (idsMuretasAbertas.Count > 0)
                                avisos.Add($"{nivel.Name}: mureta não fechou sacada (IDs: {string.Join(", ", idsMuretasAbertas)}).");
                        }

                        foreach (var esp in resultado.EspacosInternos)
                        {
                            if (!TemLajeNoPonto(todasLajes, nivel, esp.PontoInterno))
                            {
                                avisos.Add(string.Format(Br,
                                    "{0}: espaço fechado sem laje no nível ({1:N2} m², pos. ({2:0.00}; {3:0.00}) m) — confira se é vazio a descontar; escada e elevador contam.",
                                    nivel.Name, esp.Area, esp.PontoInterno.X, esp.PontoInterno.Y));
                            }
                        }

                        if (resultado.Contornos.Count == 0)
                        {
                            if (planoNovo)
                                avisos.Add($"{nivel.Name}: nenhum espaço fechado por paredes ({resumoParedes}); se houver área a contar, como um subsolo só com pilares, desenhe o contorno à mão.");
                            MarcaPlanos.GravarLinhasVista(vista, Array.Empty<string>());
                            linhasRelatorio.Add($"{nivel.Name}: 0,00 m² (plano vazio — {resumoParedes})");
                            continue;
                        }

                        var plano = Plane.CreateByNormalAndOrigin(XYZ.BasisZ, new XYZ(0, 0, nivel.ProjectElevation));
                        var sketch = SketchPlane.Create(doc, plano);

                        double areaCalculada = 0;
                        var linhasCriadas = new List<string>();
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
                                linhasCriadas.Add(linha.UniqueId);
                            }
                        }

                        double areaSacadasCalc = 0;
                        foreach (var sacada in sacadas)
                        {
                            areaSacadasCalc += sacada.Area;
                            areaCalculada += sacada.Area;
                            for (var k = 0; k < sacada.Pontos.Count; k++)
                            {
                                var a = sacada.Pontos[k];
                                var b = sacada.Pontos[(k + 1) % sacada.Pontos.Count];
                                if (ContornoParedes.SegmentoSobreContornos(a, b, resultado.Contornos)) continue;
                                var seg = Line.CreateBound(
                                    new XYZ(Pes(a.X), Pes(a.Y), nivel.ProjectElevation),
                                    new XYZ(Pes(b.X), Pes(b.Y), nivel.ProjectElevation));
                                var linha = doc.Create.NewAreaBoundaryLine(sketch, seg, vista);
                                MarcaPlanos.Gravar(linha);
                                linhasCriadas.Add(linha.UniqueId);
                            }
                        }
                        MarcaPlanos.GravarLinhasVista(vista, linhasCriadas);

                        doc.Regenerate();

                        foreach (var contorno in resultado.Contornos)
                        {
                            var areaElem = doc.Create.NewArea(vista, new UV(Pes(contorno.PontoInterno.X), Pes(contorno.PontoInterno.Y)));
                            if (areaElem != null) MarcaPlanos.Gravar(areaElem);
                        }
                        foreach (var sacada in sacadas)
                        {
                            var areaSacada = doc.Create.NewArea(vista, new UV(Pes(sacada.PontoInterno.X), Pes(sacada.PontoInterno.Y)));
                            if (areaSacada != null)
                            {
                                areaSacada.Name = "Sacada";
                                MarcaPlanos.Gravar(areaSacada);
                            }
                        }

                        doc.Regenerate();

                        var (areaRevit, idsRedundantes, idsSemLimite) = InspecionarAreasNoDocumento(doc, esquema.Id, nivel.Id);
                        if (idsRedundantes.Count > 0)
                            avisos.Add($"{nivel.Name}: há mais de uma área no mesmo espaço fechado (IDs: {string.Join(", ", idsRedundantes)}). Não entram na soma.");
                        if (idsSemLimite.Count > 0)
                            avisos.Add($"{nivel.Name}: área sem limite fechado (IDs: {string.Join(", ", idsSemLimite)}). Não entra na soma.");

                        if (Math.Abs(areaRevit - areaCalculada) > 0.01)
                            avisos.Add($"{nivel.Name}: área lida no Revit ({areaRevit:0.00} m²) difere da calculada ({areaCalculada:0.00} m²).");

                        totalRodada += areaRevit;
                        var textoSacada = areaSacadasCalc > 0 ? string.Format(Br, "inclui {0:N2} m² de sacada; ", areaSacadasCalc) : "";
                        linhasRelatorio.Add(string.Format(Br, "{0}: {1:N2} m² ({2}{3}; {4})", nivel.Name, areaRevit, textoSacada, vista.Name, resumoParedes));
                    }

                    t.Commit();
                }

                grupo.Assimilate();

                var resumo = string.Join("\n", linhasRelatorio);
                resumo += string.Format(Br, "\n\nTotal desta rodada: {0:N2} m²", totalRodada);
                if (avisos.Count > 0)
                    resumo += "\n\nAvisos:\n- " + string.Join("\n- ", avisos.Distinct());

                TaskDialog.Show(Titulo, resumo);
                return Result.Succeeded;
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                return Result.Cancelled;
            }
            catch (Exception e)
            {
                TaskDialog.Show(Titulo, e.Message);
                return Result.Failed;
            }
        }

        private static bool? LimitesOcultosNaVista(ViewPlan vista)
        {
            try
            {
                var catLinhas = new ElementId(BuiltInCategory.OST_AreaSchemeLines);
                if (vista.CanCategoryBeHidden(catLinhas) && vista.GetCategoryHidden(catLinhas))
                    return true;
                var catLinhasPai = new ElementId(BuiltInCategory.OST_Lines);
                if (vista.CanCategoryBeHidden(catLinhasPai) && vista.GetCategoryHidden(catLinhasPai))
                    return true;
                return false;
            }
            catch
            {
                return null;
            }
        }

        private static bool? VistaTemLinhasDeArea(Document doc, ViewPlan vista)
        {
            var uids = MarcaPlanos.LerLinhasVista(vista);
            if (uids != null)
                return uids.Any(uid => doc.GetElement(uid) != null);

            try
            {
                return new FilteredElementCollector(doc, vista.Id)
                    .OfCategory(BuiltInCategory.OST_AreaSchemeLines)
                    .WhereElementIsNotElementType()
                    .Any();
            }
            catch
            {
                return null;
            }
        }

        private static string NormalizarTexto(string texto)
        {
            if (string.IsNullOrEmpty(texto)) return "";
            var decom = texto.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(decom.Length);
            foreach (var ch in decom)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                    sb.Append(char.ToLowerInvariant(ch));
            }
            return sb.ToString().Normalize(NormalizationForm.FormC);
        }

        private static string FormatarDiagnosticoParedes(ColetaNivel c)
        {
            var partes = new List<string>();
            if (c.DescartadasDemolidas > 0) partes.Add($"{c.DescartadasDemolidas} demolidas");
            if (c.DescartadasMuroDivisa > 0) partes.Add($"{c.DescartadasMuroDivisa} muro/divisa");
            if (c.DescartadasForaLote > 0) partes.Add($"{c.DescartadasForaLote} fora do lote");
            if (c.DescartadasSemEspessura > 0) partes.Add($"{c.DescartadasSemEspessura} sem espessura/curva");
            var desc = partes.Count > 0 ? $"descartadas: {string.Join(", ", partes)}" : "nenhuma descartada";
            return $"{c.PassamNoCorte} paredes a 1,50 m ({desc})";
        }

        private static (double soma, List<long> redundantes, List<long> semLimite) InspecionarAreasNoDocumento(Document doc, ElementId esquemaId, ElementId nivelId)
        {
            double pes2 = 0;
            var redundantes = new List<long>();
            var semLimite = new List<long>();
            var opts = new SpatialElementBoundaryOptions();

            foreach (Area a in new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_Areas).WhereElementIsNotElementType())
            {
                if (a.AreaScheme?.Id != esquemaId || a.LevelId != nivelId) continue;
                if (a.Area > 1e-6)
                {
                    pes2 += a.Area;
                    continue;
                }

                var segs = a.GetBoundarySegments(opts);
                if (segs != null && segs.Count > 0)
                    redundantes.Add(a.Id.Value);
                else
                    semLimite.Add(a.Id.Value);
            }

            return (UnitUtils.ConvertFromInternalUnits(pes2, UnitTypeId.SquareMeters), redundantes, semLimite);
        }

        internal static (AreaScheme Esquema, string Aviso) BuscarEsquemaExistente(Document doc)
        {
            var esquemas = new FilteredElementCollector(doc).OfClass(typeof(AreaScheme)).Cast<AreaScheme>().ToList();
            var idsComPlanos = new HashSet<ElementId>(
                new FilteredElementCollector(doc)
                    .OfClass(typeof(ViewPlan))
                    .Cast<ViewPlan>()
                    .Where(v => !v.IsTemplate && v.ViewType == ViewType.AreaPlan && v.AreaScheme != null && v.GenLevel != null)
                    .Select(v => v.AreaScheme.Id));

            var (nomeEscolhido, aviso) = MedicaoProjeto.EscolherEsquemaArea(
                esquemas.Select(s => (s.Name, idsComPlanos.Contains(s.Id))));
            var escolhido = string.IsNullOrEmpty(nomeEscolhido)
                ? null
                : esquemas.FirstOrDefault(s => string.Equals(s.Name, nomeEscolhido, StringComparison.OrdinalIgnoreCase));
            return (escolhido, aviso);
        }

        private static (AreaScheme Esquema, string Aviso) ObterOuCriarEsquema(Document doc)
        {
            var (existente, aviso) = BuscarEsquemaExistente(doc);
            if (existente != null) return (existente, aviso);

            var esquemas = new FilteredElementCollector(doc).OfClass(typeof(AreaScheme)).Cast<AreaScheme>().ToList();
            var modelo = esquemas.FirstOrDefault();
            if (modelo == null)
            {
                MostrarInstrucaoEsquemaManual("O projeto não tem nenhum esquema de área para copiar.");
                return (null, null);
            }

            using (var t = new Transaction(doc, $"Criar esquema de área {Identidade.Nome}"))
            {
                t.Start();
                try
                {
                    var copiados = ElementTransformUtils.CopyElement(doc, modelo.Id, XYZ.Zero);
                    if (copiados != null && copiados.Count > 0 && doc.GetElement(copiados.First()) is AreaScheme copia)
                    {
                        copia.Name = NomeEsquema;
                        t.Commit();
                        return (copia, null);
                    }
                }
                catch
                {
                    // Se o Revit recusar copiar/renomear AreaScheme, desfaz e orienta criação manual.
                }
                if (t.HasStarted() && !t.HasEnded()) t.RollBack();
            }

            MostrarInstrucaoEsquemaManual("O Revit não permitiu copiar um esquema de área pela API.");
            return (null, null);
        }

        private static void MostrarInstrucaoEsquemaManual(string motivo)
        {
            TaskDialog.Show(
                Titulo,
                $"{motivo}\n\nCrie o esquema manualmente uma única vez:\n" +
                $"Arquitetura → Sala e área → Cálculos de área e volume → Esquemas de área\n\n" +
                $"Crie um novo esquema chamado exatamente:\n{NomeEsquema}\n\n" +
                "Depois rode \"Planos de área\" novamente.");
        }

        private static ColetaNivel ColetarParedesDoNivel(List<Wall> paredes, Level nivel, List<Ponto> loteMundo, bool coletarMuretas)
        {
            var pisoZ = nivel.ProjectElevation;
            var corteZ = pisoZ + Pes(1.50);
            var tolMureta = Pes(0.15);
            var coleta = new ColetaNivel();

            foreach (var w in paredes)
            {
                var bb = w.get_BoundingBox(null);
                if (bb == null) continue;

                var passaNoCorte = bb.Min.Z <= corteZ + 1e-4 && bb.Max.Z >= corteZ - 1e-4;
                var alturaPropria = bb.Max.Z - bb.Min.Z;
                var ehMureta = !passaNoCorte && coletarMuretas
                    && alturaPropria < Pes(1.50) - 1e-4
                    && bb.Min.Z <= pisoZ + tolMureta
                    && bb.Max.Z >= pisoZ - tolMureta
                    && bb.Max.Z < corteZ - 1e-4;

                if (!passaNoCorte && !ehMureta) continue;

                if (passaNoCorte) coleta.PassamNoCorte++;

                if (w.DemolishedPhaseId != ElementId.InvalidElementId)
                {
                    if (passaNoCorte) coleta.DescartadasDemolidas++;
                    continue;
                }

                var nomeTipo = w.WallType?.Name ?? w.Name ?? "";
                var norm = NormalizarTexto(nomeTipo);
                if (norm.Contains("muro") || norm.Contains("divisa"))
                {
                    if (passaNoCorte) coleta.DescartadasMuroDivisa++;
                    continue;
                }

                if (!(w.Location is LocationCurve loc) || loc.Curve == null)
                {
                    if (passaNoCorte) coleta.DescartadasSemEspessura++;
                    continue;
                }

                var espessura = Metros(w.Width);
                if (espessura <= 1e-4)
                {
                    if (w.WallType?.Kind == WallKind.Curtain || w.CurtainGrid != null) espessura = 0.10;
                    else
                    {
                        if (passaNoCorte) coleta.DescartadasSemEspessura++;
                        continue;
                    }
                }

                var curva = loc.Curve;
                var meioXyz = curva.Evaluate(0.5, true);
                var meio = new Ponto(Metros(meioXyz.X), Metros(meioXyz.Y));
                if (loteMundo != null && !DentroComTolerancia(meio, loteMundo, 0.50))
                {
                    if (passaNoCorte) coleta.DescartadasForaLote++;
                    continue;
                }

                var item = new ParedeColetada { Id = w.Id.Value, Meio = meio };
                if (curva is Line linha)
                {
                    var p0 = linha.GetEndPoint(0);
                    var p1 = linha.GetEndPoint(1);
                    item.Trechos.Add(new ParedeEixo(new Ponto(Metros(p0.X), Metros(p0.Y)), new Ponto(Metros(p1.X), Metros(p1.Y)), espessura));
                }
                else
                {
                    var pts = curva.Tessellate();
                    for (var i = 0; i < pts.Count - 1; i++)
                        item.Trechos.Add(new ParedeEixo(new Ponto(Metros(pts[i].X), Metros(pts[i].Y)), new Ponto(Metros(pts[i + 1].X), Metros(pts[i + 1].Y)), espessura));
                }
                if (passaNoCorte) coleta.Paredes.Add(item);
                else coleta.Muretas.Add(item);
            }

            return coleta;
        }

        private static bool TemLajeNoPonto(List<Floor> lajes, Level nivel, Ponto pt)
        {
            var tolZ = Pes(0.30);
            var opt = new Options { ComputeReferences = false, DetailLevel = ViewDetailLevel.Coarse };
            var elementos = new List<List<List<Ponto>>>();
            foreach (var laje in lajes)
            {
                var bb = laje.get_BoundingBox(null);
                if (bb == null) continue;
                var noNivel = laje.LevelId == nivel.Id
                    || (bb.Min.Z <= nivel.ProjectElevation + tolZ && bb.Max.Z >= nivel.ProjectElevation - tolZ);
                if (!noNivel) continue;
                elementos.AddRange(ComandoAtualizarQuadro.ExtrairElementos2D(laje, opt));
            }
            return MedicaoProjeto.PontoEmElementos2D(pt, elementos);
        }

        private static bool PontoDentro(Ponto q, List<Ponto> p)
        {
            var d = false;
            for (int i = 0, j = p.Count - 1; i < p.Count; j = i++)
                if ((p[i].Y > q.Y) != (p[j].Y > q.Y) && q.X < (p[j].X - p[i].X) * (q.Y - p[i].Y) / (p[j].Y - p[i].Y) + p[i].X) d = !d;
            return d;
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
            if (PontoDentro(q, pol)) return true;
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

        private static double Pes(double metros) => UnitUtils.ConvertToInternalUnits(metros, UnitTypeId.Meters);
        private static double Metros(double pes) => UnitUtils.ConvertFromInternalUnits(pes, UnitTypeId.Meters);
    }
}
