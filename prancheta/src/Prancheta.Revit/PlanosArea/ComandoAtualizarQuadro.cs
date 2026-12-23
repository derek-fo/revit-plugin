using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.UI;
using Prancheta.Regras;

namespace Prancheta.Revit
{
    [Transaction(TransactionMode.Manual)]
    public class ComandoAtualizarQuadro : IExternalCommand
    {
        private const string Titulo = "Atualizar quadro — Prancheta";
        private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            var uiDoc = commandData.Application.ActiveUIDocument;
            var doc = uiDoc?.Document;
            if (doc == null) return Result.Failed;

            var esquema = new FilteredElementCollector(doc)
                .OfClass(typeof(AreaScheme))
                .Cast<AreaScheme>()
                .FirstOrDefault(s => string.Equals(s.Name, ComandoPlanosArea.NomeEsquema, StringComparison.OrdinalIgnoreCase));

            if (esquema == null)
            {
                TaskDialog.Show(Titulo,
                    $"O esquema de área \"{ComandoPlanosArea.NomeEsquema}\" ainda não existe neste projeto.\n\n" +
                    "Rode primeiro o botão \"Planos de área\" para criar os planos por pavimento.");
                return Result.Cancelled;
            }

            var prefs = ObterOuPerguntarPermeaveis(doc, commandData.Application.MainWindowHandle);
            if (prefs == null) return Result.Cancelled;

            var estudo = EstudoGravado.Ler(doc);
            var niveis = new FilteredElementCollector(doc)
                .OfClass(typeof(Level))
                .Cast<Level>()
                .ToDictionary(l => l.Id, l => l);

            var cotaTerreo = DeterminarCotaTerreo(estudo, niveis.Values);
            var cotaCalcada = DeterminarCotaCalcada(estudo, niveis.Values, cotaTerreo);
            var cotaPlatibanda = DeterminarCotaPlatibanda(niveis.Values);

            var avisosLeitura = new List<string>();
            var pavimentos = ColetarPavimentos(doc, esquema, niveis, avisosLeitura);
            if (pavimentos.Count == 0)
            {
                TaskDialog.Show(Titulo,
                    $"Nenhum plano de área encontrado no esquema \"{ComandoPlanosArea.NomeEsquema}\".\n\n" +
                    "Rode primeiro o botão \"Planos de área\".");
                return Result.Cancelled;
            }

            var tiposPisoPerm = new HashSet<string>(prefs.TiposPiso ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
            var tiposRegiaoPerm = new HashSet<string>(prefs.TiposRegiao ?? new List<string>(), StringComparer.OrdinalIgnoreCase);

            var lajesAcimaTerreo = new List<List<List<Ponto>>>();
            var telhados = new List<List<List<Ponto>>>();
            var parcelasPerm = new Dictionary<string, List<List<Ponto>>>(StringComparer.OrdinalIgnoreCase);

            ColetarPisosELajes(doc, niveis, cotaTerreo, tiposPisoPerm, lajesAcimaTerreo, parcelasPerm);
            ColetarTelhados(doc, telhados);
            ColetarRegioesPermeaveis(doc, tiposRegiaoPerm, parcelasPerm);

            var loteMundo = estudo?.LoteMundo;
            double? topoParedes = null;
            if (!cotaPlatibanda.HasValue)
            {
                topoParedes = ObterTopoMaximoParedes(doc, loteMundo);
            }

            var entrada = new EntradaMedicao
            {
                Pavimentos = pavimentos,
                LajesAcimaTerreo = lajesAcimaTerreo,
                Telhados = telhados,
                ParcelasPermeaveis = parcelasPerm
                    .Select(kv => new ParcelaPermeavel { Nome = kv.Key, Poligonos = kv.Value })
                    .ToList(),
                LoteMundo = loteMundo ?? new List<Ponto>(),
                AreaTerrenoRI = estudo?.Entrada?.AreaTerrenoRI,
                CotaTerreo = cotaTerreo,
                CotaCalcada = cotaCalcada,
                CotaPlatibanda = cotaPlatibanda,
                TopoMaximoParedes = topoParedes,
                RecuoFrente = estudo?.Limites?.RecuoFrente,
                AlturaLimite = estudo?.Limites?.Altura?.Maxima,
                TaxaOcupacaoMaxima = estudo?.Limites?.TaxaOcupacaoMaxima,
                IndiceMaximo = estudo?.Limites?.IndiceMaximo,
                PermeabilidadeMinima = estudo?.Limites?.PermeabilidadeMinima
            };

            var resultado = MedicaoProjeto.Calcular(entrada);
            foreach (var a in avisosLeitura)
                resultado.Avisos.Insert(0, a);

            resultado.Avisos.Add("Pergolados e coberturas modelados como família genérica não entram automaticamente na projeção.");

            MostrarRelatorio(resultado, entrada, estudo);
            return Result.Succeeded;
        }

        private static PreferenciasPermeaveis ObterOuPerguntarPermeaveis(Document doc, IntPtr revitHandle)
        {
            var prefs = PermeavelGravado.Ler(doc);
            if (prefs != null && prefs.Configurado) return prefs;

            var itens = new List<TipoPermeavelItem>();
            var pisos = new FilteredElementCollector(doc)
                .OfClass(typeof(FloorType))
                .Cast<FloorType>()
                .Select(t => t.Name)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase);

            foreach (var nome in pisos)
            {
                itens.Add(new TipoPermeavelItem
                {
                    Nome = nome,
                    EhRegiao = false,
                    Marcado = JanelaTiposPermeaveis.DevePreMarcar(nome)
                });
            }

            var regioes = new FilteredElementCollector(doc)
                .OfClass(typeof(FilledRegionType))
                .Cast<FilledRegionType>()
                .Select(t => t.Name)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase);

            foreach (var nome in regioes)
            {
                itens.Add(new TipoPermeavelItem
                {
                    Nome = nome,
                    EhRegiao = true,
                    Marcado = JanelaTiposPermeaveis.DevePreMarcar(nome)
                });
            }

            var janela = new JanelaTiposPermeaveis(itens);
            if (revitHandle != IntPtr.Zero)
                new WindowInteropHelper(janela) { Owner = revitHandle };

            if (janela.ShowDialog() != true) return null;

            var nova = new PreferenciasPermeaveis
            {
                Configurado = true,
                TiposPiso = itens.Where(i => !i.EhRegiao && i.Marcado).Select(i => i.Nome).ToList(),
                TiposRegiao = itens.Where(i => i.EhRegiao && i.Marcado).Select(i => i.Nome).ToList()
            };

            using (var t = new Transaction(doc, "Salvar tipos permeáveis"))
            {
                t.Start();
                PermeavelGravado.Gravar(doc, nova);
                t.Commit();
            }

            return nova;
        }

        private static List<PavimentoMedido> ColetarPavimentos(
            Document doc,
            AreaScheme esquema,
            Dictionary<ElementId, Level> niveis,
            List<string> avisos)
        {
            var vistas = new FilteredElementCollector(doc)
                .OfClass(typeof(ViewPlan))
                .Cast<ViewPlan>()
                .Where(v => !v.IsTemplate && v.ViewType == ViewType.AreaPlan && v.AreaScheme?.Id == esquema.Id && v.GenLevel != null)
                .ToList();

            var todasAreas = new FilteredElementCollector(doc)
                .OfCategory(BuiltInCategory.OST_Areas)
                .WhereElementIsNotElementType()
                .Cast<Area>()
                .Where(a => a.AreaScheme?.Id == esquema.Id)
                .ToList();

            var bOpt = new SpatialElementBoundaryOptions
            {
                SpatialElementBoundaryLocation = SpatialElementBoundaryLocation.Finish
            };

            var porNivel = new Dictionary<ElementId, PavimentoMedido>();
            foreach (var vista in vistas)
            {
                var nivel = vista.GenLevel;
                if (porNivel.ContainsKey(nivel.Id)) continue;

                var areasDoNivel = todasAreas.Where(a => a.LevelId == nivel.Id).ToList();
                var fechadas = new List<(Area Area, List<List<Ponto>> Loops, Ponto Ponto)>();
                var semLimiteIds = new List<string>();

                foreach (var area in areasDoNivel)
                {
                    if (area.Area <= 1e-6)
                    {
                        semLimiteIds.Add(area.Id.ToString());
                        continue;
                    }

                    var loops = ExtrairContornosArea(area, bOpt);
                    var lp = (area.Location as LocationPoint)?.Point;
                    var ponto = lp != null ? new Ponto(PesParaMetros(lp.X), PesParaMetros(lp.Y)) : null;
                    fechadas.Add((area, loops, ponto));
                }

                if (semLimiteIds.Count > 0)
                {
                    avisos.Add($"{nivel.Name}: área(s) sem limite fechado ignorada(s) (ID {string.Join(", ", semLimiteIds)}).");
                }

                // Detectar áreas redundantes no mesmo espaço fechado
                var redundantesIdx = new HashSet<int>();
                for (var i = 0; i < fechadas.Count; i++)
                {
                    var outerI = fechadas[i].Loops.FirstOrDefault();
                    if (outerI == null || outerI.Count < 3) continue;

                    for (var j = i + 1; j < fechadas.Count; j++)
                    {
                        var pj = fechadas[j].Ponto;
                        var pi = fechadas[i].Ponto;
                        var outerJ = fechadas[j].Loops.FirstOrDefault();

                        var mesmoEspaco = (pj != null && PontoNoPoligono(pj, outerI))
                            || (pi != null && outerJ != null && outerJ.Count >= 3 && PontoNoPoligono(pi, outerJ));

                        if (mesmoEspaco)
                        {
                            redundantesIdx.Add(i);
                            redundantesIdx.Add(j);
                        }
                    }
                }

                if (redundantesIdx.Count > 0)
                {
                    var idsRed = redundantesIdx.OrderBy(idx => idx).Select(idx => fechadas[idx].Area.Id.ToString());
                    avisos.Add($"{nivel.Name}: áreas redundantes no mesmo espaço fechado não entraram na soma (ID {string.Join(", ", idsRed)}).");
                }

                var areaSoma = 0.0;
                var contornosNivel = new List<List<Ponto>>();
                for (var i = 0; i < fechadas.Count; i++)
                {
                    if (redundantesIdx.Contains(i)) continue;
                    areaSoma += UnitUtils.ConvertFromInternalUnits(fechadas[i].Area.Area, UnitTypeId.SquareMeters);
                    contornosNivel.AddRange(fechadas[i].Loops);
                }

                porNivel[nivel.Id] = new PavimentoMedido
                {
                    Nome = nivel.Name,
                    Elevacao = PesParaMetros(nivel.ProjectElevation),
                    Area = areaSoma,
                    Contornos = contornosNivel
                };
            }

            return porNivel.Values.ToList();
        }

        private static List<List<Ponto>> ExtrairContornosArea(Area area, SpatialElementBoundaryOptions opt)
        {
            var loops = new List<List<Ponto>>();
            var segLists = area.GetBoundarySegments(opt);
            if (segLists == null) return loops;

            foreach (var segList in segLists)
            {
                var pts = new List<Ponto>();
                foreach (var seg in segList)
                {
                    var curve = seg.GetCurve();
                    if (curve == null) continue;
                    var tess = curve.Tessellate();
                    for (var i = 0; i < tess.Count - 1; i++)
                    {
                        pts.Add(new Ponto(PesParaMetros(tess[i].X), PesParaMetros(tess[i].Y)));
                    }
                }
                if (pts.Count >= 3) loops.Add(pts);
            }
            return loops;
        }

        private static void ColetarPisosELajes(
            Document doc,
            Dictionary<ElementId, Level> niveis,
            double? cotaTerreo,
            HashSet<string> tiposPermeaveis,
            List<List<List<Ponto>>> lajesAcimaTerreo,
            Dictionary<string, List<List<Ponto>>> parcelasPerm)
        {
            var opt = new Options { ComputeReferences = false, DetailLevel = ViewDetailLevel.Coarse };
            var pisos = new FilteredElementCollector(doc)
                .OfClass(typeof(Floor))
                .WhereElementIsNotElementType()
                .Cast<Floor>();

            foreach (var piso in pisos)
            {
                var tipo = doc.GetElement(piso.GetTypeId()) as FloorType;
                var nomeTipo = tipo?.Name ?? "";
                var ehPerm = tiposPermeaveis.Contains(nomeTipo);

                if (ehPerm)
                {
                    var poligonos = ExtrairPegada2D(piso, opt);
                    if (poligonos.Count > 0)
                    {
                        if (!parcelasPerm.TryGetValue(nomeTipo, out var lista))
                        {
                            lista = new List<List<Ponto>>();
                            parcelasPerm[nomeTipo] = lista;
                        }
                        lista.AddRange(poligonos);
                    }
                    continue;
                }

                // Lajes acima do térreo entram na projeção
                if (niveis.TryGetValue(piso.LevelId, out var nivel))
                {
                    var elev = PesParaMetros(nivel.ProjectElevation);
                    var acimaTerreo = cotaTerreo.HasValue
                        ? elev > cotaTerreo.Value + 0.01
                        : !MedicaoProjeto.NormalizarTexto(nivel.Name).Contains("subsolo")
                          && !MedicaoProjeto.NormalizarTexto(nivel.Name).Contains("terreo");

                    if (acimaTerreo)
                    {
                        var poligonos = ExtrairPegada2D(piso, opt);
                        if (poligonos.Count > 0) lajesAcimaTerreo.Add(poligonos);
                    }
                }
            }
        }

        private static void ColetarTelhados(Document doc, List<List<List<Ponto>>> telhados)
        {
            var opt = new Options { ComputeReferences = false, DetailLevel = ViewDetailLevel.Coarse };
            var roofs = new FilteredElementCollector(doc)
                .OfClass(typeof(RoofBase))
                .WhereElementIsNotElementType()
                .Cast<RoofBase>();

            foreach (var roof in roofs)
            {
                var poligonos = ExtrairPegada2D(roof, opt);
                if (poligonos.Count > 0) telhados.Add(poligonos);
            }
        }

        private static void ColetarRegioesPermeaveis(
            Document doc,
            HashSet<string> tiposRegiaoPerm,
            Dictionary<string, List<List<Ponto>>> parcelasPerm)
        {
            if (tiposRegiaoPerm.Count == 0) return;

            var regioes = new FilteredElementCollector(doc)
                .OfClass(typeof(FilledRegion))
                .WhereElementIsNotElementType()
                .Cast<FilledRegion>();

            foreach (var regiao in regioes)
            {
                var tipo = doc.GetElement(regiao.GetTypeId()) as FilledRegionType;
                var nomeTipo = tipo?.Name ?? "";
                if (!tiposRegiaoPerm.Contains(nomeTipo)) continue;

                var loops = regiao.GetBoundaries();
                if (loops == null) continue;

                foreach (var loop in loops)
                {
                    var pts = ConverterCurveLoop(loop, Transform.Identity);
                    if (pts.Count < 3) continue;

                    if (!parcelasPerm.TryGetValue(nomeTipo, out var lista))
                    {
                        lista = new List<List<Ponto>>();
                        parcelasPerm[nomeTipo] = lista;
                    }
                    lista.Add(pts);
                }
            }
        }

        private static List<List<Ponto>> ExtrairPegada2D(Element elem, Options opt)
        {
            var resultado = new List<List<Ponto>>();
            var geom = elem.get_Geometry(opt);
            if (geom == null) return resultado;

            ExtrairFacesSuperiores(geom, Transform.Identity, resultado);
            return resultado;
        }

        private static void ExtrairFacesSuperiores(GeometryElement geom, Transform tr, List<List<Ponto>> destino)
        {
            foreach (var obj in geom)
            {
                if (obj is Solid solid && solid.Volume > 1e-9)
                {
                    foreach (Face face in solid.Faces)
                    {
                        if (face is PlanarFace pf && pf.FaceNormal.Z > 0.1)
                        {
                            foreach (var loop in pf.GetEdgesAsCurveLoops())
                            {
                                var pts = ConverterCurveLoop(loop, tr);
                                if (pts.Count >= 3) destino.Add(pts);
                            }
                        }
                    }
                }
                else if (obj is GeometryInstance inst)
                {
                    var sub = inst.GetInstanceGeometry();
                    if (sub != null)
                        ExtrairFacesSuperiores(sub, tr.Multiply(inst.Transform), destino);
                }
            }
        }

        private static List<Ponto> ConverterCurveLoop(CurveLoop loop, Transform tr)
        {
            var pts = new List<Ponto>();
            foreach (var curve in loop)
            {
                var tess = curve.Tessellate();
                for (var i = 0; i < tess.Count - 1; i++)
                {
                    var p = tr.OfPoint(tess[i]);
                    pts.Add(new Ponto(PesParaMetros(p.X), PesParaMetros(p.Y)));
                }
            }
            return pts;
        }

        private static double? DeterminarCotaTerreo(RegistroEstudo estudo, IEnumerable<Level> niveis)
        {
            var nivelTerreo = niveis
                .OrderBy(l => l.ProjectElevation)
                .FirstOrDefault(l => MedicaoProjeto.NormalizarTexto(l.Name).Contains("terreo"));
            if (nivelTerreo != null) return PesParaMetros(nivelTerreo.ProjectElevation);
            return estudo?.Entrada?.CotaTerreo;
        }

        private static double? DeterminarCotaCalcada(RegistroEstudo estudo, IEnumerable<Level> niveis, double? cotaTerreo)
        {
            var nivelCalcada = niveis
                .OrderBy(l => l.ProjectElevation)
                .FirstOrDefault(l => MedicaoProjeto.NormalizarTexto(l.Name).Contains("calcada"));
            if (nivelCalcada != null) return PesParaMetros(nivelCalcada.ProjectElevation);
            if (cotaTerreo.HasValue && estudo?.Entrada != null)
                return cotaTerreo.Value - estudo.Entrada.CotaTerreo;
            return null;
        }

        private static double? DeterminarCotaPlatibanda(IEnumerable<Level> niveis)
        {
            var nivel = niveis
                .OrderByDescending(l => l.ProjectElevation)
                .FirstOrDefault(l => MedicaoProjeto.NormalizarTexto(l.Name).Contains("platibanda"));
            return nivel != null ? PesParaMetros(nivel.ProjectElevation) : (double?)null;
        }

        private static double? ObterTopoMaximoParedes(Document doc, List<Ponto> loteMundo)
        {
            double? maxZ = null;
            var temLote = loteMundo != null && loteMundo.Count >= 3;
            var paredes = new FilteredElementCollector(doc)
                .OfClass(typeof(Wall))
                .WhereElementIsNotElementType()
                .Cast<Wall>();

            foreach (var parede in paredes)
            {
                var bb = parede.get_BoundingBox(null);
                if (bb == null) continue;

                if (temLote)
                {
                    var cx = PesParaMetros((bb.Min.X + bb.Max.X) / 2.0);
                    var cy = PesParaMetros((bb.Min.Y + bb.Max.Y) / 2.0);
                    if (!PontoNoPoligono(new Ponto(cx, cy), loteMundo)) continue;
                }

                var topo = PesParaMetros(bb.Max.Z);
                if (!maxZ.HasValue || topo > maxZ.Value) maxZ = topo;
            }
            return maxZ;
        }

        private static void MostrarRelatorio(ResultadoMedicao r, EntradaMedicao entrada, RegistroEstudo estudo)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Áreas por pavimento:");
            foreach (var p in r.PavimentosAgrupados)
                sb.AppendLine($"  • {p.Nome}: {FmtArea(p.Area)}");

            sb.AppendLine();
            sb.AppendLine($"Área construída total: {FmtArea(r.AreaConstruidaTotal)}");
            sb.AppendLine($"Área do terreno: {(r.AreaTerrenoReferencia.HasValue ? FmtArea(r.AreaTerrenoReferencia.Value) + (r.UsouAreaLoteMedida ? " (lote marcado)" : " (R.I.)") : "não medido")}");

            var textoTo = r.AreaProjecao.HasValue
                ? $"{FmtArea(r.AreaProjecao.Value)} ({(r.TaxaOcupacao.HasValue ? FmtNum(r.TaxaOcupacao.Value) + " %" : "não medido")})"
                : "não medido";
            if (entrada.TaxaOcupacaoMaxima.HasValue && r.TaxaOcupacao.HasValue)
                textoTo += $" — máx. {FmtNum(entrada.TaxaOcupacaoMaxima.Value)} %";
            sb.AppendLine($"Projeção / Taxa de ocupação: {textoTo}");

            var textoIndice = r.IndiceAproveitamento.HasValue ? FmtNum(r.IndiceAproveitamento.Value) : "não medido";
            if (entrada.IndiceMaximo.HasValue && r.IndiceAproveitamento.HasValue)
                textoIndice += $" — máx. {FmtNum(entrada.IndiceMaximo.Value)}";
            sb.AppendLine($"Índice de aproveitamento: {textoIndice}");

            var textoPerm = r.TextoPermeavel;
            if (entrada.PermeabilidadeMinima.HasValue && r.PermeabilidadePercentual.HasValue)
                textoPerm += $" — mín. {FmtNum(entrada.PermeabilidadeMinima.Value)} %";
            sb.AppendLine($"Área permeável: {textoPerm}");

            string textoAltura;
            if (r.AlturaProjeto.HasValue)
            {
                var baseRef = r.AlturaBaseNaCalcada ? "calçada" : "térreo";
                var topoRef = r.AlturaMedidaNasParedes ? "topo das paredes" : "platibanda";
                textoAltura = $"{FmtNum(r.AlturaProjeto.Value)} m ({baseRef} até {topoRef})";
                if (r.AlturaLimite.HasValue)
                {
                    textoAltura += r.AlturaPassouLimite
                        ? $" — PASSOU {FmtNum(r.AlturaExcesso ?? 0)} m do limite ({FmtNum(r.AlturaLimite.Value)} m)"
                        : $" ≤ {FmtNum(r.AlturaLimite.Value)} m";
                }
            }
            else
            {
                textoAltura = "não medido";
            }
            sb.AppendLine($"Altura do projeto: {textoAltura}");

            var td = new TaskDialog(Titulo)
            {
                MainInstruction = $"Área construída total: {FmtArea(r.AreaConstruidaTotal)}",
                MainContent = sb.ToString().TrimEnd()
            };

            if (r.Avisos.Count > 0)
            {
                td.ExpandedContent = "Observações:\n• " + string.Join("\n• ", r.Avisos.Distinct());
            }

            td.Show();
        }

        private static bool PontoNoPoligono(Ponto pt, IList<Ponto> poly)
        {
            var dentro = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                if (((poly[i].Y > pt.Y) != (poly[j].Y > pt.Y)) &&
                    (pt.X < (poly[j].X - poly[i].X) * (pt.Y - poly[i].Y) / (poly[j].Y - poly[i].Y) + poly[i].X))
                {
                    dentro = !dentro;
                }
            }
            return dentro;
        }

        private static double PesParaMetros(double pes) => UnitUtils.ConvertFromInternalUnits(pes, UnitTypeId.Meters);
        private static string FmtArea(double v) => v.ToString("N2", PtBr) + " m²";
        private static string FmtNum(double v) => v.ToString("0.00", PtBr);
    }
}
