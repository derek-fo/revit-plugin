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
        private const string Titulo = "Atualizar quadro — " + Identidade.Nome;
        private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

        private class VistaSomada
        {
            public string NomeVista { get; set; } = "";
            public string NomeNivel { get; set; } = "";
            public double Area { get; set; }
        }

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            var uiDoc = commandData.Application.ActiveUIDocument;
            var doc = uiDoc?.Document;
            if (doc == null) return Result.Failed;

            var (esquema, avisoEsquema) = ComandoPlanosArea.BuscarEsquemaExistente(doc);

            if (esquema == null)
            {
                TaskDialog.Show(Titulo,
                    $"O esquema de área \"{ComandoPlanosArea.NomeEsquema}\" ainda não existe neste projeto.\n\n" +
                    "Rode primeiro o botão \"Planos de área\" para criar os planos por pavimento.");
                return Result.Cancelled;
            }

            var temPlanos = new FilteredElementCollector(doc)
                .OfClass(typeof(ViewPlan))
                .Cast<ViewPlan>()
                .Any(v => !v.IsTemplate && v.ViewType == ViewType.AreaPlan && v.AreaScheme?.Id == esquema.Id && v.GenLevel != null);

            if (!temPlanos)
            {
                TaskDialog.Show(Titulo,
                    $"Nenhum plano de área encontrado no esquema \"{esquema.Name}\".\n\n" +
                    "Rode primeiro o botão \"Planos de área\".");
                return Result.Cancelled;
            }

            var prefs = ObterOuPerguntarPermeaveis(doc, commandData.Application.MainWindowHandle, forcarPergunta: false);
            if (prefs == null) return Result.Cancelled;

            while (true)
            {
                var (resultado, entrada, estudo, vistasSomadas) = CalcularTudo(doc, esquema, prefs);
                if (vistasSomadas == null) return Result.Cancelled;
                if (!string.IsNullOrWhiteSpace(avisoEsquema) && !resultado.Avisos.Contains(avisoEsquema))
                    resultado.Avisos.Insert(0, avisoEsquema);

                var acao = MostrarRelatorio(doc, resultado, entrada, estudo, vistasSomadas);
                if (acao == TaskDialogResult.CommandLink1)
                {
                    var prefsQuadro = ObterOuPerguntarEstiloQuadro(doc, commandData.Application.MainWindowHandle, forcarPergunta: false);
                    if (prefsQuadro == null) continue;

                    try
                    {
                        var programa = ProjetoLegalGravado.ObterProgramaParaQuadro(doc);
                        var (vista, avisosDesenho) = DesenhadorQuadro.Desenhar(doc, resultado, estudo, prefsQuadro, programa);
                        var msg = $"Quadro atualizado na vista \"{vista.Name}\" (escala 1:{vista.Scale}).";
                        if (avisosDesenho.Count > 0)
                            msg += "\n\nObservações:\n• " + string.Join("\n• ", avisosDesenho);
                        TaskDialog.Show(Titulo, msg);
                        return Result.Succeeded;
                    }
                    catch (Exception ex)
                    {
                        TaskDialog.Show(Titulo,
                            "Não foi possível desenhar o quadro de áreas.\n\n" +
                            "O quadro anterior foi mantido sem alterações.\n\n" +
                            $"Detalhe: {ex.Message}");
                        continue;
                    }
                }
                if (acao == TaskDialogResult.CommandLink2)
                {
                    var novasPrefs = ObterOuPerguntarPermeaveis(doc, commandData.Application.MainWindowHandle, forcarPergunta: true);
                    if (novasPrefs != null) prefs = novasPrefs;
                    continue;
                }
                if (acao == TaskDialogResult.CommandLink3)
                {
                    ObterOuPerguntarEstiloQuadro(doc, commandData.Application.MainWindowHandle, forcarPergunta: true);
                    continue;
                }
                if (acao == TaskDialogResult.CommandLink4)
                {
                    PerguntarSepararPavimentos(doc, commandData.Application.MainWindowHandle, entrada.Pavimentos);
                    continue;
                }

                return Result.Succeeded;
            }
        }

        private static (ResultadoMedicao Resultado, EntradaMedicao Entrada, RegistroEstudo Estudo, List<VistaSomada> Vistas) CalcularTudo(
            Document doc,
            AreaScheme esquema,
            PreferenciasPermeaveis prefs)
        {
            var estudo = EstudoGravado.Ler(doc);
            var niveis = new FilteredElementCollector(doc)
                .OfClass(typeof(Level))
                .Cast<Level>()
                .ToList();

            var avisosLeitura = new List<string>();
            var cotaCalcada = DeterminarCotaCalcada(niveis);
            var cotaTerreo = DeterminarCotaTerreo(estudo, niveis, cotaCalcada, avisosLeitura);
            if (cotaTerreo.HasValue && !cotaCalcada.HasValue && estudo?.Entrada != null)
                cotaCalcada = cotaTerreo.Value - estudo.Entrada.CotaTerreo;

            var cotaPlatibanda = DeterminarCotaPlatibanda(niveis);

            var vistasSomadas = new List<VistaSomada>();
            var pavimentos = ColetarPavimentos(doc, esquema, vistasSomadas, avisosLeitura);
            if (pavimentos.Count == 0)
            {
                TaskDialog.Show(Titulo,
                    $"Nenhum plano de área encontrado no esquema \"{esquema.Name}\".\n\n" +
                    "Rode primeiro o botão \"Planos de área\".");
                return (null, null, null, null);
            }

            var tiposPisoPerm = new HashSet<string>(prefs.TiposPiso ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
            var tiposRegiaoPerm = new HashSet<string>(prefs.TiposRegiao ?? new List<string>(), StringComparer.OrdinalIgnoreCase);

            var lajesAcimaTerreo = new List<List<List<Ponto>>>();
            var telhados = new List<List<List<Ponto>>>();
            var parcelasPerm = new Dictionary<string, List<List<List<Ponto>>>>(StringComparer.OrdinalIgnoreCase);

            ColetarPisosELajes(doc, cotaTerreo, tiposPisoPerm, lajesAcimaTerreo, parcelasPerm);
            ColetarTelhados(doc, telhados);
            ColetarRegioesPermeaveis(doc, tiposRegiaoPerm, parcelasPerm);

            var loteMundo = estudo?.LoteMundo;
            double? topoParedes = null;
            if (!cotaPlatibanda.HasValue)
                topoParedes = ObterTopoMaximoParedes(doc, loteMundo);

            var prefsQuadro = QuadroGravado.Ler(doc);
            var entrada = new EntradaMedicao
            {
                Pavimentos = pavimentos,
                PavimentosSeparados = prefsQuadro.PavimentosSeparados ?? new List<string>(),
                LajesAcimaTerreo = lajesAcimaTerreo,
                Telhados = telhados,
                ParcelasPermeaveis = parcelasPerm
                    .Select(kv => new ParcelaPermeavel { Nome = kv.Key, Elementos = kv.Value })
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
            return (resultado, entrada, estudo, vistasSomadas);
        }

        private static PreferenciasQuadro ObterOuPerguntarEstiloQuadro(Document doc, IntPtr revitHandle, bool forcarPergunta)
        {
            var prefs = QuadroGravado.Ler(doc);
            var tiposTexto = new FilteredElementCollector(doc)
                .OfClass(typeof(TextNoteType))
                .Cast<TextNoteType>()
                .Where(t => !t.Name.EndsWith(DesenhadorQuadro.SufixoVermelho, StringComparison.OrdinalIgnoreCase)
                    && !t.Name.EndsWith(DesenhadorQuadro.SufixoVermelhoAntigo, StringComparison.OrdinalIgnoreCase)
                    && !t.Name.EndsWith(DesenhadorQuadro.SufixoNegrito, StringComparison.OrdinalIgnoreCase)
                    && !t.Name.EndsWith(DesenhadorQuadro.SufixoNegritoAntigo, StringComparison.OrdinalIgnoreCase))
                .GroupBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
                .Select(t =>
                {
                    var p = t.get_Parameter(BuiltInParameter.TEXT_SIZE);
                    var altMm = p != null && p.StorageType == StorageType.Double
                        ? UnitUtils.ConvertFromInternalUnits(p.AsDouble(), UnitTypeId.Millimeters)
                        : 3.5;
                    return new OpcaoTipoTexto { Nome = t.Name, AlturaMm = altMm };
                })
                .ToList();

            var estilosLinha = DesenhadorQuadro.ObterEstilosLinha(doc)
                .Select(g => g.Name)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (tiposTexto.Count == 0 || estilosLinha.Count == 0)
                throw new InvalidOperationException("O projeto não possui tipos de texto ou estilos de linha disponíveis.");

            var textoValido = tiposTexto.Any(t => string.Equals(t.Nome, prefs.NomeTipoTexto, StringComparison.OrdinalIgnoreCase));
            var negritoValido = string.Equals(prefs.NomeTipoTextoNegrito, JanelaEstiloQuadro.NegritoIgualAoNormal, StringComparison.OrdinalIgnoreCase)
                || tiposTexto.Any(t => string.Equals(t.Nome, prefs.NomeTipoTextoNegrito, StringComparison.OrdinalIgnoreCase));
            var tituloValido = tiposTexto.Any(t => string.Equals(t.Nome, prefs.NomeTipoTextoTitulo, StringComparison.OrdinalIgnoreCase));
            var linhaValida = estilosLinha.Contains(prefs.NomeEstiloLinha, StringComparer.OrdinalIgnoreCase);
            if (!forcarPergunta && textoValido && negritoValido && tituloValido && linhaValida)
                return prefs;

            var janela = new JanelaEstiloQuadro(tiposTexto, estilosLinha, prefs);
            AuxiliarJanelaRevit.ConfigurarJanelaModal(janela, revitHandle);

            if (janela.ShowDialog() != true) return null;

            prefs.NomeTipoTexto = janela.TipoTextoSelecionado;
            prefs.NomeTipoTextoNegrito = janela.TipoTextoNegritoSelecionado;
            prefs.NomeTipoTextoTitulo = janela.TipoTextoTituloSelecionado;
            prefs.NomeEstiloLinha = janela.EstiloLinhaSelecionado;
            prefs.LarguraTotalMm = janela.LarguraTotalMm;
            prefs.Opcoes = janela.OpcoesSelecionadas;

            using (var t = new Transaction(doc, "Salvar estilo do quadro"))
            {
                t.Start();
                QuadroGravado.Gravar(doc, prefs);
                t.Commit();
            }

            return prefs;
        }

        private static void PerguntarSepararPavimentos(Document doc, IntPtr revitHandle, List<PavimentoMedido> pavimentos)
        {
            var prefs = QuadroGravado.Ler(doc);
            var separadosAtuais = new HashSet<string>(prefs.PavimentosSeparados ?? new List<string>(), StringComparer.Ordinal);
            var itens = pavimentos
                .OrderBy(p => p.Elevacao)
                .ThenBy(p => p.Nome, StringComparer.OrdinalIgnoreCase)
                .Select(p => new ItemSepararPavimento
                {
                    Id = p.Id,
                    NomeLimpo = MedicaoProjeto.LimparNomePavimento(p.Nome),
                    Area = p.Area,
                    Elevacao = p.Elevacao,
                    Separado = separadosAtuais.Contains(p.Id)
                })
                .ToList();

            var janela = new JanelaSepararPavimentos(itens);
            AuxiliarJanelaRevit.ConfigurarJanelaModal(janela, revitHandle);

            if (janela.ShowDialog() != true) return;

            prefs.PavimentosSeparados = itens
                .Where(i => i.Separado && !string.IsNullOrEmpty(i.Id))
                .Select(i => i.Id)
                .ToList();

            using (var t = new Transaction(doc, "Salvar pavimentos separados"))
            {
                t.Start();
                QuadroGravado.Gravar(doc, prefs);
                t.Commit();
            }
        }

        private static PreferenciasPermeaveis ObterOuPerguntarPermeaveis(Document doc, IntPtr revitHandle, bool forcarPergunta)
        {
            var prefs = PermeavelGravado.Ler(doc);
            if (!forcarPergunta && prefs != null && prefs.Configurado) return prefs;

            var atuaisPiso = new HashSet<string>(prefs?.TiposPiso ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
            var atuaisRegiao = new HashSet<string>(prefs?.TiposRegiao ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
            var usarAtuais = prefs != null && prefs.Configurado;

            var pisosUsados = new FilteredElementCollector(doc)
                .OfClass(typeof(Floor))
                .WhereElementIsNotElementType()
                .Cast<Floor>()
                .Where(f => !FoiDemolido(f))
                .Select(f => (doc.GetElement(f.GetTypeId()) as FloorType)?.Name)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var regioesUsadas = new FilteredElementCollector(doc)
                .OfClass(typeof(FilledRegion))
                .WhereElementIsNotElementType()
                .Cast<FilledRegion>()
                .Where(r => !FoiDemolido(r) && doc.GetElement(r.OwnerViewId) is ViewPlan vp && !vp.IsTemplate)
                .Select(r => (doc.GetElement(r.GetTypeId()) as FilledRegionType)?.Name)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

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
                    UsadoNoProjeto = pisosUsados.Contains(nome),
                    Marcado = usarAtuais ? atuaisPiso.Contains(nome) : JanelaTiposPermeaveis.DevePreMarcar(nome)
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
                    UsadoNoProjeto = regioesUsadas.Contains(nome),
                    Marcado = usarAtuais ? atuaisRegiao.Contains(nome) : JanelaTiposPermeaveis.DevePreMarcar(nome)
                });
            }

            var janela = new JanelaTiposPermeaveis(itens);
            AuxiliarJanelaRevit.ConfigurarJanelaModal(janela, revitHandle);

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
            List<VistaSomada> vistasSomadas,
            List<string> avisos)
        {
            var vistas = new FilteredElementCollector(doc)
                .OfClass(typeof(ViewPlan))
                .Cast<ViewPlan>()
                .Where(v => !v.IsTemplate && v.ViewType == ViewType.AreaPlan && v.AreaScheme?.Id == esquema.Id && v.GenLevel != null)
                .OrderBy(v => v.GenLevel.ProjectElevation)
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
                var entradasArea = new List<AreaMedidaInput>();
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

                    entradasArea.Add(new AreaMedidaInput
                    {
                        Id = area.Id.ToString(),
                        Area = UnitUtils.ConvertFromInternalUnits(area.Area, UnitTypeId.SquareMeters),
                        Ponto = ponto,
                        Contornos = loops
                    });
                }

                if (semLimiteIds.Count > 0)
                    avisos.Add($"{nivel.Name}: área(s) sem limite fechado ignorada(s) (ID {string.Join(", ", semLimiteIds)}).");

                var red = MedicaoProjeto.DetectarAreasRedundantes(entradasArea);
                foreach (var grupo in red.GruposRedundantes)
                {
                    avisos.Add($"{nivel.Name}: áreas redundantes no mesmo espaço fechado (ID {string.Join(", ", grupo)}); espaço contado uma vez.");
                }

                var areaSoma = red.AreasValidas.Sum(a => a.Area);
                var contornosNivel = red.AreasValidas.SelectMany(a => a.Contornos).ToList();

                vistasSomadas.Add(new VistaSomada
                {
                    NomeVista = vista.Name,
                    NomeNivel = nivel.Name,
                    Area = areaSoma
                });

                if (ComandoPlanosArea.EhNivelDesmarcadoPorPadrao(nivel.Name))
                {
                    avisos.Add($"{nivel.Name} ({vista.Name}): nível normalmente desmarcado por padrão; confira se não está duplicando a área.");
                }

                porNivel[nivel.Id] = new PavimentoMedido
                {
                    Id = nivel.UniqueId,
                    Nome = nivel.Name,
                    Elevacao = PesParaMetros(nivel.ProjectElevation),
                    Area = areaSoma,
                    Contornos = contornosNivel
                };
            }

            foreach (var (es, ac) in MedicaoProjeto.NiveisDuplicadosEsAc(vistasSomadas.Select(v => v.NomeNivel)))
            {
                avisos.Add($"Os níveis \"{es}\" e \"{ac}\" têm plano de área para o mesmo pavimento; a área pode estar dobrada.");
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
                        pts.Add(new Ponto(PesParaMetros(tess[i].X), PesParaMetros(tess[i].Y)));
                }
                if (pts.Count >= 3) loops.Add(pts);
            }
            return loops;
        }

        private static void ColetarPisosELajes(
            Document doc,
            double? cotaTerreo,
            HashSet<string> tiposPermeaveis,
            List<List<List<Ponto>>> lajesAcimaTerreo,
            Dictionary<string, List<List<List<Ponto>>>> parcelasPerm)
        {
            var opt = new Options { ComputeReferences = false, DetailLevel = ViewDetailLevel.Coarse };
            var pisos = new FilteredElementCollector(doc)
                .OfClass(typeof(Floor))
                .WhereElementIsNotElementType()
                .Cast<Floor>();

            foreach (var piso in pisos)
            {
                if (FoiDemolido(piso)) continue;

                var tipo = doc.GetElement(piso.GetTypeId()) as FloorType;
                var nomeTipo = tipo?.Name ?? "";
                if (tiposPermeaveis.Contains(nomeTipo))
                {
                    var elementos = ExtrairElementos2D(piso, opt);
                    if (elementos.Count > 0)
                    {
                        if (!parcelasPerm.TryGetValue(nomeTipo, out var lista))
                        {
                            lista = new List<List<List<Ponto>>>();
                            parcelasPerm[nomeTipo] = lista;
                        }
                        lista.AddRange(elementos);
                    }
                    continue;
                }

                // Lajes na projeção: decide pela altura real da geometria (face inferior >= 2,00 m acima do térreo)
                if (cotaTerreo.HasValue)
                {
                    var bb = piso.get_BoundingBox(null);
                    if (bb != null && PesParaMetros(bb.Min.Z) >= cotaTerreo.Value + 2.0 - 1e-4)
                    {
                        var elementos = ExtrairElementos2D(piso, opt);
                        lajesAcimaTerreo.AddRange(elementos);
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
                if (FoiDemolido(roof)) continue;
                var elementos = ExtrairElementos2D(roof, opt);
                telhados.AddRange(elementos);
            }
        }

        private static void ColetarRegioesPermeaveis(
            Document doc,
            HashSet<string> tiposRegiaoPerm,
            Dictionary<string, List<List<List<Ponto>>>> parcelasPerm)
        {
            if (tiposRegiaoPerm.Count == 0) return;

            var regioes = new FilteredElementCollector(doc)
                .OfClass(typeof(FilledRegion))
                .WhereElementIsNotElementType()
                .Cast<FilledRegion>();

            foreach (var regiao in regioes)
            {
                if (FoiDemolido(regiao)) continue;
                if (!(doc.GetElement(regiao.OwnerViewId) is ViewPlan vp) || vp.IsTemplate) continue;

                var tipo = doc.GetElement(regiao.GetTypeId()) as FilledRegionType;
                var nomeTipo = tipo?.Name ?? "";
                if (!tiposRegiaoPerm.Contains(nomeTipo)) continue;

                var loops = regiao.GetBoundaries();
                if (loops == null || loops.Count == 0) continue;

                var elementoLoops = new List<List<Ponto>>();
                foreach (var loop in loops)
                {
                    var pts = ConverterCurveLoop(loop);
                    if (pts.Count >= 3) elementoLoops.Add(pts);
                }

                if (elementoLoops.Count > 0)
                {
                    if (!parcelasPerm.TryGetValue(nomeTipo, out var lista))
                    {
                        lista = new List<List<List<Ponto>>>();
                        parcelasPerm[nomeTipo] = lista;
                    }
                    lista.Add(elementoLoops);
                }
            }
        }

        internal static List<List<List<Ponto>>> ExtrairElementos2D(Element elem, Options opt)
        {
            var resultado = new List<List<List<Ponto>>>();
            var geom = elem.get_Geometry(opt);
            if (geom == null) return resultado;

            ExtrairFacesSuperiores(geom, resultado);
            return resultado;
        }

        private static void ExtrairFacesSuperiores(GeometryElement geom, List<List<List<Ponto>>> destino)
        {
            foreach (var obj in geom)
            {
                if (obj is Solid solid && solid.Volume > 1e-9)
                {
                    foreach (Face face in solid.Faces)
                    {
                        if (face is PlanarFace pf && pf.FaceNormal.Z > 0.1)
                        {
                            var loopsFace = new List<List<Ponto>>();
                            foreach (var loop in pf.GetEdgesAsCurveLoops())
                            {
                                var pts = ConverterCurveLoop(loop);
                                if (pts.Count >= 3) loopsFace.Add(pts);
                            }
                            if (loopsFace.Count > 0) destino.Add(loopsFace);
                        }
                    }
                }
                else if (obj is GeometryInstance inst)
                {
                    // GetInstanceGeometry() já devolve a geometria em coordenadas do modelo.
                    var sub = inst.GetInstanceGeometry();
                    if (sub != null) ExtrairFacesSuperiores(sub, destino);
                }
            }
        }

        private static List<Ponto> ConverterCurveLoop(CurveLoop loop)
        {
            var pts = new List<Ponto>();
            foreach (var curve in loop)
            {
                var tess = curve.Tessellate();
                for (var i = 0; i < tess.Count - 1; i++)
                    pts.Add(new Ponto(PesParaMetros(tess[i].X), PesParaMetros(tess[i].Y)));
            }
            return pts;
        }

        private static double? DeterminarCotaCalcada(IEnumerable<Level> niveis)
        {
            var nivelCalcada = niveis
                .OrderBy(l => l.ProjectElevation)
                .FirstOrDefault(l => MedicaoProjeto.NormalizarTexto(l.Name).Contains("calcada"));
            return nivelCalcada != null ? PesParaMetros(nivelCalcada.ProjectElevation) : (double?)null;
        }

        private static double? DeterminarCotaTerreo(
            RegistroEstudo estudo,
            IEnumerable<Level> niveis,
            double? cotaCalcada,
            List<string> avisos)
        {
            var cota = MedicaoProjeto.AcharCotaTerreo(niveis.Select(l => (l.Name, PesParaMetros(l.ProjectElevation))));
            if (cota.HasValue) return cota.Value;

            if (cotaCalcada.HasValue && estudo?.Entrada != null)
                return cotaCalcada.Value + estudo.Entrada.CotaTerreo;

            avisos.Add("Nível \"térreo\" não encontrado e não há nível \"calçada\" para somar a cota do térreo; altura não medida.");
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
                if (FoiDemolido(parede)) continue;

                var bb = parede.get_BoundingBox(null);
                if (bb == null) continue;

                if (temLote)
                {
                    var cx = PesParaMetros((bb.Min.X + bb.Max.X) / 2.0);
                    var cy = PesParaMetros((bb.Min.Y + bb.Max.Y) / 2.0);
                    if (!MedicaoProjeto.PontoNoPoligono(new Ponto(cx, cy), loteMundo)) continue;
                }

                var topo = PesParaMetros(bb.Max.Z);
                if (!maxZ.HasValue || topo > maxZ.Value) maxZ = topo;
            }
            return maxZ;
        }

        private static TaskDialogResult MostrarRelatorio(
            Document doc,
            ResultadoMedicao r,
            EntradaMedicao entrada,
            RegistroEstudo estudo,
            List<VistaSomada> vistasSomadas)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Vistas somadas:");
            foreach (var v in vistasSomadas)
                sb.AppendLine($"  • {v.NomeVista} ({v.NomeNivel}): {FmtArea(v.Area)}");

            sb.AppendLine();
            sb.AppendLine("Áreas agrupadas:");
            foreach (var p in r.PavimentosAgrupados)
                sb.AppendLine($"  • {p.Nome}: {FmtArea(p.Area)}");

            sb.AppendLine();
            sb.AppendLine($"Área construída total: {FmtArea(r.AreaConstruidaTotal)}");
            sb.AppendLine($"Área do terreno: {(r.AreaTerrenoReferencia.HasValue ? FmtArea(r.AreaTerrenoReferencia.Value) + (r.UsouAreaLoteMedida ? " (lote marcado)" : " (R.I.)") : "não medido")}");

            var textoTo = r.AreaProjecao.HasValue
                ? $"{FmtArea(r.AreaProjecao.Value)} ({(r.TaxaOcupacao.HasValue ? FmtNum(r.TaxaOcupacao.Value) + " %" : "não medido")})"
                : "não medido";
            if (entrada.TaxaOcupacaoMaxima.HasValue && r.TaxaOcupacao.HasValue)
            {
                var maxPct = MedicaoProjeto.ParaPercentual(entrada.TaxaOcupacaoMaxima.Value);
                textoTo += $" — máx. {FmtNum(maxPct)} %";
                if (r.TaxaOcupacaoPassou) textoTo += " (ULTRAPASSOU)";
            }
            sb.AppendLine($"Projeção / Taxa de ocupação: {textoTo}");

            var textoIndice = r.IndiceAproveitamento.HasValue ? FmtNum(r.IndiceAproveitamento.Value) : "não medido";
            if (entrada.IndiceMaximo.HasValue && r.IndiceAproveitamento.HasValue)
                textoIndice += $" — máx. {FmtNum(entrada.IndiceMaximo.Value)}";
            sb.AppendLine($"Índice de aproveitamento: {textoIndice}");

            var textoPerm = r.TextoPermeavel;
            if (entrada.PermeabilidadeMinima.HasValue && r.PermeabilidadePercentual.HasValue)
            {
                var minPct = MedicaoProjeto.ParaPercentual(entrada.PermeabilidadeMinima.Value);
                textoPerm += $" — mín. {FmtNum(minPct)} %";
                if (r.PermeabilidadeAbaixoMinimo) textoPerm += " (ABAIXO DO MÍNIMO)";
            }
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

            var alertasPrincipais = new List<string>();
            foreach (var v in vistasSomadas)
            {
                if (ComandoPlanosArea.EhNivelDesmarcadoPorPadrao(v.NomeNivel))
                    alertasPrincipais.Add($"{v.NomeNivel} ({v.NomeVista}): nível normalmente desmarcado por padrão; confira se não está duplicando a área.");
            }
            if (r.PermeavelMaiorQueTerreno && r.AreaTerrenoReferencia.HasValue)
                alertasPrincipais.Add($"Área permeável ({FmtArea(r.AreaPermeavel ?? 0)}) é maior que a área do terreno ({FmtArea(r.AreaTerrenoReferencia.Value)}).");
            if (estudo?.LoteMundo == null || estudo.LoteMundo.Count < 3)
                alertasPrincipais.Add("Sem lote gravado: a área permeável não foi recortada pelo terreno.");

            if (alertasPrincipais.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("Atenção:");
                foreach (var al in alertasPrincipais)
                    sb.AppendLine($"  • {al}");
            }

            var prefsQuadro = QuadroGravado.Ler(doc);
            if (prefsQuadro.ValoresManuais.Count > 0)
            {
                var programa = ProjetoLegalGravado.ObterProgramaParaQuadro(doc);
                var tabelaMan = QuadroAreas.Montar(
                    r,
                    estudo?.Entrada,
                    estudo?.Limites,
                    estudo?.LoteMundo,
                    prefsQuadro.NomesPersonalizados,
                    prefsQuadro.ValoresManuais,
                    prefsQuadro.Opcoes,
                    programa);
                var itensManuais = tabelaMan.Grupos
                    .SelectMany(g => g.Linhas.Select(l => (Grupo: g, Linha: l)))
                    .Where(x => x.Linha.NaoMedido && prefsQuadro.ValoresManuais.ContainsKey(x.Linha.Chave))
                    .ToList();
                if (itensManuais.Count > 0)
                {
                    sb.AppendLine();
                    sb.AppendLine("Preenchidos à mão no quadro:");
                    foreach (var m in itensManuais)
                    {
                        var rotulo = string.IsNullOrWhiteSpace(m.Linha.Linha) ? m.Grupo.Nome : $"{m.Grupo.Nome} — {m.Linha.Linha}";
                        sb.AppendLine($"  • {rotulo}: {m.Linha.Valor}");
                    }
                }
            }

            var td = new TaskDialog(Titulo)
            {
                MainInstruction = $"Área construída total: {FmtArea(r.AreaConstruidaTotal)}",
                MainContent = sb.ToString().TrimEnd(),
                CommonButtons = TaskDialogCommonButtons.Close,
                DefaultButton = TaskDialogResult.Close
            };
            td.AddCommandLink(
                TaskDialogCommandLinkId.CommandLink1,
                "Desenhar quadro",
                "Cria ou atualiza a vista de desenho \"Quadro de áreas\".");
            td.AddCommandLink(
                TaskDialogCommandLinkId.CommandLink2,
                "Alterar tipos permeáveis",
                "Escolher outros tipos de piso ou região preenchida permeáveis e recalcular.");
            td.AddCommandLink(
                TaskDialogCommandLinkId.CommandLink3,
                "Alterar estilo do quadro",
                "Escolher outro tipo de texto ou estilo de linha para o desenho.");
            td.AddCommandLink(
                TaskDialogCommandLinkId.CommandLink4,
                "Separar pavimentos",
                "Escolher pavimentos que ficam em linha própria no quadro, sem agrupar.");

            if (r.Avisos.Count > 0)
            {
                td.ExpandedContent = "Observações:\n• " + string.Join("\n• ", r.Avisos.Distinct());
            }

            return td.Show();
        }

        private static bool FoiDemolido(Element e) =>
            e.DemolishedPhaseId != null && e.DemolishedPhaseId != ElementId.InvalidElementId;

        private static double PesParaMetros(double pes) => UnitUtils.ConvertFromInternalUnits(pes, UnitTypeId.Meters);
        private static string FmtArea(double v) => v.ToString("N2", PtBr) + " m²";
        private static string FmtNum(double v) => v.ToString("0.00", PtBr);
    }
}
