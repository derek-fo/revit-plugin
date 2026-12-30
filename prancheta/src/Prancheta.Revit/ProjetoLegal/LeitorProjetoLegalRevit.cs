using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Prancheta.Regras;

namespace Prancheta.Revit
{
    /// <summary>Leitor somente leitura do Passo 2: converte as folhas PL- do Revit para o modelo neutro do motor.</summary>
    internal static class LeitorProjetoLegalRevit
    {
        private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

        public static (List<FolhaLida> Folhas, List<ParametroInventario> ParamsProjeto, bool ParamsProjetoNaoLidos, QuadroLido Quadro, bool ModificadoDuranteLeitura, string DataEmissaoProjeto, string StatusProjeto, double? AlturaEstudoGravadoM, double? AlturaMaximaEstudoGravadoM, string AlturaContaEstudoGravado, double? BalancoMaximoEstudoGravadoM, long TempoLeituraMs) Ler(
            Document doc,
            ConfigProjetoLegal config)
        {
            var crono = Stopwatch.StartNew();
            var modificadoAntes = doc.IsModified;

            var todasFolhas = new FilteredElementCollector(doc)
                .OfClass(typeof(ViewSheet))
                .Cast<ViewSheet>()
                .Where(f => !f.IsTemplate && InventarioFolhas.EhFolhaProjetoLegal(f.SheetNumber))
                .ToList();

            var (paramsProjeto, paramsProjFalhou) = doc.ProjectInformation != null
                ? LerParametrosSimples(doc.ProjectInformation)
                : (new List<ParametroInventario>(), false);
            var dataEmissaoProjeto = doc.ProjectInformation != null
                ? LerParametroTexto(doc.ProjectInformation, BuiltInParameter.PROJECT_ISSUE_DATE)
                : "";
            var statusProjeto = doc.ProjectInformation != null
                ? LerParametroTexto(doc.ProjectInformation, BuiltInParameter.PROJECT_STATUS)
                : "";
            double? alturaEstudoGravadoM = null;
            double? alturaMaximaEstudoGravadoM = null;
            string alturaContaEstudoGravado = "";
            double? balancoMaximoEstudoGravadoM = null;
            try
            {
                var lim = EstudoGravado.Ler(doc)?.Limites;
                if (lim?.Altura != null)
                {
                    if (lim.Altura.Regime > 0) alturaEstudoGravadoM = lim.Altura.Regime;
                    if (lim.Altura.Maxima > 0) alturaMaximaEstudoGravadoM = lim.Altura.Maxima;
                    alturaContaEstudoGravado = lim.Altura.Conta ?? "";
                }
                if (lim?.Balanco != null && lim.Balanco.Valor > 0)
                    balancoMaximoEstudoGravadoM = lim.Balanco.Valor;
            }
            catch { }

            var prefsPerm = PermeavelGravado.Ler(doc);
            var tiposPisoPerm = new HashSet<string>(prefsPerm?.TiposPiso ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
            var tiposRegiaoPerm = new HashSet<string>(prefsPerm?.TiposRegiao ?? new List<string>(), StringComparer.OrdinalIgnoreCase);

            var cacheTextosSelo = new Dictionary<string, (List<string> Textos, bool Falhou)>(StringComparer.Ordinal);
            var vistasColocadasEmPL = new HashSet<ElementId>();
            var folhasLidas = new List<FolhaLida>();

            foreach (var sheet in todasFolhas)
            {
                folhasLidas.Add(LerFolha(doc, sheet, config, tiposPisoPerm, tiposRegiaoPerm, cacheTextosSelo, vistasColocadasEmPL));
            }

            var quadro = LerQuadroAreas(doc, todasFolhas, vistasColocadasEmPL);
            var modificadoDepois = doc.IsModified;
            crono.Stop();

            return (folhasLidas, paramsProjeto, paramsProjFalhou, quadro, !modificadoAntes && modificadoDepois, dataEmissaoProjeto, statusProjeto, alturaEstudoGravadoM, alturaMaximaEstudoGravadoM, alturaContaEstudoGravado, balancoMaximoEstudoGravadoM, crono.ElapsedMilliseconds);
        }

        private static FolhaLida LerFolha(
            Document doc,
            ViewSheet sheet,
            ConfigProjetoLegal config,
            HashSet<string> tiposPisoPerm,
            HashSet<string> tiposRegiaoPerm,
            Dictionary<string, (List<string> Textos, bool Falhou)> cacheTextosSelo,
            HashSet<ElementId> vistasColocadasEmPL)
        {
            var (paramsFolha, paramsFolhaFalhou) = LerParametrosSimples(sheet);
            var folha = new FolhaLida
            {
                Id = sheet.Id.ToString(),
                Numero = sheet.SheetNumber ?? "",
                Nome = sheet.Name ?? "",
                Placeholder = sheet.IsPlaceholder,
                EscalaFolha = LerParametroTexto(sheet, BuiltInParameter.SHEET_SCALE),
                DataEmissao = LerParametroTexto(sheet, BuiltInParameter.SHEET_ISSUE_DATE),
                RevisaoAtual = LerParametroTexto(sheet, BuiltInParameter.SHEET_CURRENT_REVISION),
                ParametrosFolha = paramsFolha,
                ParametrosNaoLidos = paramsFolhaFalhou
            };

            if (sheet.IsPlaceholder) return folha;

            // Revisões
            try
            {
                foreach (var revId in sheet.GetAllRevisionIds())
                {
                    if (doc.GetElement(revId) is Revision rev)
                    {
                        folha.Revisoes.Add(new RevisaoLida
                        {
                            Sequencia = rev.SequenceNumber,
                            Numero = rev.RevisionNumber ?? "",
                            Data = rev.RevisionDate ?? "",
                            Descricao = rev.Description ?? ""
                        });
                    }
                }
            }
            catch
            {
                folha.RevisoesNaoLidas = true;
            }

            // Selos
            folha.Selos = LerGrupo(() =>
            {
                var lista = new List<SeloLido>();
                var selos = new FilteredElementCollector(doc, sheet.Id)
                    .OfCategory(BuiltInCategory.OST_TitleBlocks)
                    .WhereElementIsNotElementType()
                    .ToElements();
                foreach (var el in selos)
                {
                    var (pInst, falhouInst) = LerParametrosSimples(el);
                    var selo = new SeloLido
                    {
                        ElementoId = el.Id.ToString(),
                        Parametros = pInst,
                        ParametrosNaoLidos = falhouInst
                    };
                    if (el is FamilyInstance fi && fi.Symbol != null)
                    {
                        var (pTipo, falhouTipo) = LerParametrosSimples(fi.Symbol);
                        selo.Parametros.AddRange(pTipo);
                        selo.ParametrosNaoLidos |= falhouTipo;

                        var (textosFixos, falhouFixos) = LerTextosFixosSelo(doc, fi.Symbol.Family, cacheTextosSelo);
                        selo.TextosFixos = textosFixos;
                        selo.TextosFixosNaoLidos = falhouFixos;
                    }
                    lista.Add(selo);
                }
                return lista;
            });

            // Elementos diretamente na folha
            folha.TextosNaFolha = LerGrupo(() => LerTextos(doc, sheet.Id, verificarGaragem: false));
            folha.CotasNaFolha = LerCotas(doc, sheet.Id, TipoVistaLegal.Outro);
            folha.VinculosNaFolha = LerGrupo(() => LerVinculos(doc, sheet.Id));

            // Viewports
            folha.Vistas = LerGrupo(() =>
            {
                var vpIds = sheet.GetAllViewports();
                var vps = vpIds.Select(id => doc.GetElement(id) as Viewport).Where(v => v != null).ToList();
                var qtdVpsNaFolha = vps.Count;
                var lista = new List<VistaLida>();
                foreach (var vp in vps)
                {
                    var view = doc.GetElement(vp.ViewId) as View;
                    if (view == null || view.IsTemplate) continue;
                    vistasColocadasEmPL.Add(view.Id);
                    lista.Add(LerVista(doc, view, vp, qtdVpsNaFolha, config, tiposPisoPerm, tiposRegiaoPerm));
                }
                return lista;
            });

            return folha;
        }

        private static VistaLida LerVista(
            Document doc,
            View view,
            Viewport vp,
            int qtdVpsNaFolha,
            ConfigProjetoLegal config,
            HashSet<string> tiposPisoPerm,
            HashSet<string> tiposRegiaoPerm)
        {
            var titulo = LerParametroTexto(view, BuiltInParameter.VIEW_DESCRIPTION);
            var tipoVista = (view.ViewType == ViewType.Detail || view.ViewType == ViewType.DraftingView)
                ? TipoVistaLegal.Detalhe
                : AnaliseProjetoLegal.ClassificarVista(titulo, view.Name, view.ViewType.ToString());
            var ehPlanta = tipoVista == TipoVistaLegal.Planta || tipoVista == TipoVistaLegal.Situacao || tipoVista == TipoVistaLegal.Localizacao || tipoVista == TipoVistaLegal.Cobertura;
            var nivelId = view.GenLevel?.Id;

            var vista = new VistaLida
            {
                VistaId = view.Id.ToString(),
                Nome = view.Name ?? "",
                TituloNaFolha = titulo,
                NivelNome = view.GenLevel?.Name ?? "",
                Tipo = tipoVista,
                Escala = view.Scale,
                MostrarTituloNaFolha = ViewportMostraTitulo(doc, vp, qtdVpsNaFolha)
            };

            vista.Textos = LerGrupo(() => LerTextos(doc, view.Id, ehPlanta));
            vista.Anotacoes = LerGrupo(() => LerAnotacoes(doc, view.Id, ehPlanta));
            vista.Cotas = LerCotas(doc, view.Id, tipoVista);

            if (ehPlanta)
            {
                vista.Ambientes = LerGrupo(() => LerAmbientes(doc, view.Id, nivelId, config));
                vista.PermeavelPisosERegioes = LerGrupo(() => LerPisosERegioesPermeaveis(doc, view, tiposPisoPerm, tiposRegiaoPerm));

                var (tagsPorElemento, erroTags) = LerMapaTagsEsquadrias(doc, view.Id);
                if (!string.IsNullOrEmpty(erroTags))
                {
                    vista.Portas = GrupoLido<EsquadriaLida>.NaoLido(erroTags);
                    vista.Janelas = GrupoLido<EsquadriaLida>.NaoLido(erroTags);
                }
                else
                {
                    vista.Portas = LerGrupo(() => LerEsquadrias(doc, view.Id, nivelId, BuiltInCategory.OST_Doors, ehPorta: true, tagsPorElemento));
                    vista.Janelas = LerGrupo(() => LerJanelasEParedeCortina(doc, view.Id, nivelId, tagsPorElemento));
                }

                vista.Escadas = LerGrupo(() => LerEscadas(doc, view.Id, nivelId));
                vista.Niveis = LerGrupo(() => LerNiveis(doc, view.Id, verificarGaragem: true));
                vista.MarcasVista = LerGrupo(() => LerMarcasVista(doc, view.Id));
            }
            else if (tipoVista == TipoVistaLegal.Corte || tipoVista == TipoVistaLegal.Fachada)
            {
                vista.Escadas = LerGrupo(() => LerEscadas(doc, view.Id, null));
                if (tipoVista == TipoVistaLegal.Corte)
                    vista.Niveis = LerGrupo(() => LerNiveis(doc, view.Id, verificarGaragem: false));
                vista.MarcasVista = LerGrupo(() => LerMarcasVista(doc, view.Id));
            }

            if (tipoVista == TipoVistaLegal.Situacao || tipoVista == TipoVistaLegal.Localizacao || tipoVista == TipoVistaLegal.Planta)
            {
                vista.Vinculos = LerGrupo(() => LerVinculos(doc, view.Id));
                vista.VagasFamilia = LerGrupo(() => LerVagasFamilia(doc, view, nivelId));
            }

            if (tipoVista == TipoVistaLegal.Planta)
            {
                vista.ParedesExternas = LerGrupo(() => LerParedesExternas(doc, view, nivelId));
            }

            return vista;
        }

        private static bool ViewportMostraTitulo(Document doc, Viewport vp, int qtdVpsNaFolha)
        {
            try
            {
                var tipoId = vp.GetTypeId();
                if (tipoId == null || tipoId == ElementId.InvalidElementId) return true;
                var tipo = doc.GetElement(tipoId);
                var p = tipo?.get_Parameter(BuiltInParameter.VIEWPORT_ATTR_SHOW_LABEL);
                if (p == null || !p.HasValue) return true;
                var v = p.AsInteger();
                if (v == 0) return false;
                if (v == 2) return qtdVpsNaFolha > 1;
                return true;
            }
            catch { return true; }
        }

        private static List<(string Id, Room Quarto, double MidZ)> ColetarGaragens(Document doc, ElementId vistaId)
        {
            var garagens = new List<(string Id, Room Quarto, double MidZ)>();
            foreach (var room in new FilteredElementCollector(doc, vistaId).OfCategory(BuiltInCategory.OST_Rooms).WhereElementIsNotElementType().OfType<Room>())
            {
                if (room.Area <= 0) continue;
                var nomeNorm = AnaliseProjetoLegal.NormalizarTexto(room.Name ?? "");
                if (!nomeNorm.Contains("garagem") && !nomeNorm.Contains("estacionamento")) continue;
                var bb = room.get_BoundingBox(null);
                var midZ = bb != null ? (bb.Min.Z + bb.Max.Z) * 0.5 : ((room.Location as LocationPoint)?.Point.Z ?? 0);
                garagens.Add((room.Id.ToString(), room, midZ));
            }
            return garagens;
        }

        private static bool PontoEmGaragem(XYZ p, List<(string Id, Room Quarto, double MidZ)> garagens)
        {
            if (p == null || garagens == null || garagens.Count == 0) return false;
            foreach (var (_, quarto, midZ) in garagens)
            {
                try
                {
                    if (quarto.IsPointInRoom(new XYZ(p.X, p.Y, midZ)))
                        return true;
                }
                catch { }
            }
            return false;
        }

        private static List<TextoLido> LerTextos(Document doc, ElementId vistaId, bool verificarGaragem)
        {
            var garagens = verificarGaragem ? ColetarGaragens(doc, vistaId) : null;
            return new FilteredElementCollector(doc, vistaId)
                .OfClass(typeof(TextNote))
                .Cast<TextNote>()
                .Select(t =>
                {
                    XYZ pos = null;
                    try { pos = t.Coord; } catch { }
                    return new TextoLido
                    {
                        ElementoId = t.Id.ToString(),
                        Texto = t.Text ?? "",
                        DentroDeGaragem = PontoEmGaragem(pos, garagens),
                        PosicaoMm = PontoMm(pos)
                    };
                })
                .ToList();
        }

        private static List<TextoLido> LerAnotacoes(Document doc, ElementId vistaId, bool verificarGaragem)
        {
            var garagens = verificarGaragem ? ColetarGaragens(doc, vistaId) : null;
            var lista = new List<TextoLido>();

            foreach (var tag in new FilteredElementCollector(doc, vistaId).OfClass(typeof(IndependentTag)).Cast<IndependentTag>())
            {
                if (!tag.HasTagText()) continue;
                var txt = (tag.TagText ?? "").Trim();
                if (txt.Length == 0) continue;
                XYZ pos = null;
                try { pos = tag.TagHeadPosition; } catch { }
                lista.Add(new TextoLido
                {
                    ElementoId = tag.Id.ToString(),
                    Texto = txt,
                    DentroDeGaragem = PontoEmGaragem(pos, garagens),
                    PosicaoMm = PontoMm(pos)
                });
            }

            foreach (var sym in new FilteredElementCollector(doc, vistaId).OfClass(typeof(FamilyInstance)).OfType<AnnotationSymbol>())
            {
                var partes = new List<string>();
                var fam = sym.Symbol?.Family?.Name ?? "";
                var tipo = sym.Symbol?.Name ?? "";
                if (!string.IsNullOrWhiteSpace(fam)) partes.Add(fam);
                if (!string.IsNullOrWhiteSpace(tipo) && !string.Equals(tipo, fam, StringComparison.OrdinalIgnoreCase)) partes.Add(tipo);
                var (pSim, _) = LerParametrosSimples(sym);
                foreach (var p in pSim)
                {
                    if (!string.IsNullOrWhiteSpace(p.Valor)) partes.Add(p.Valor);
                }
                var txt = string.Join(" ", partes.Distinct(StringComparer.OrdinalIgnoreCase));
                if (string.IsNullOrWhiteSpace(txt)) continue;
                XYZ pos = null;
                try { pos = (sym.Location as LocationPoint)?.Point; } catch { }
                lista.Add(new TextoLido
                {
                    ElementoId = sym.Id.ToString(),
                    Texto = txt,
                    DentroDeGaragem = PontoEmGaragem(pos, garagens),
                    PosicaoMm = PontoMm(pos)
                });
            }

            return lista;
        }

        private static (bool Ignorar, string NomeTipo, string UnidadeTipo, bool? TipoEmMetros) LerUnidadeTipoCota(Document doc, Dimension dim)
        {
            try
            {
                var dimType = dim?.DimensionType;
                if (dimType == null) return (false, "", "", null);
                var st = dimType.StyleType;
                if (st == DimensionStyleType.Angular || st == DimensionStyleType.SpotSlope)
                    return (true, dimType.Name ?? "", "", null);

                var fo = dimType.GetUnitsFormatOptions();
                var unitId = fo.UseDefault
                    ? doc.GetUnits().GetFormatOptions(SpecTypeId.Length).GetUnitTypeId()
                    : fo.GetUnitTypeId();
                var ehMetro = unitId == UnitTypeId.Meters || unitId == UnitTypeId.MetersCentimeters;
                var nomeUnidade = LabelUtils.GetLabelForUnit(unitId) ?? "";
                return (false, dimType.Name ?? "", nomeUnidade, ehMetro);
            }
            catch
            {
                return (false, dim?.DimensionType?.Name ?? "", "", null);
            }
        }

        private static List<NivelAnotadoLido> LerNiveis(Document doc, ElementId vistaId, bool verificarGaragem)
        {
            var spots = new FilteredElementCollector(doc, vistaId)
                .OfClass(typeof(SpotDimension))
                .Cast<SpotDimension>()
                .Where(s => s.Category?.BuiltInCategory == BuiltInCategory.OST_SpotElevations)
                .ToList();

            var todosAmbientes = new List<(string Id, Room Quarto, double MidZ, bool EhGaragem)>();
            if (verificarGaragem && spots.Count > 0)
            {
                foreach (var room in new FilteredElementCollector(doc, vistaId).OfCategory(BuiltInCategory.OST_Rooms).WhereElementIsNotElementType().OfType<Room>())
                {
                    if (room.Area <= 0) continue;
                    var nomeNorm = AnaliseProjetoLegal.NormalizarTexto(room.Name ?? "");
                    var ehGar = nomeNorm.Contains("garagem") || nomeNorm.Contains("estacionamento");
                    var bb = room.get_BoundingBox(null);
                    var midZ = bb != null ? (bb.Min.Z + bb.Max.Z) * 0.5 : ((room.Location as LocationPoint)?.Point.Z ?? 0);
                    todosAmbientes.Add((room.Id.ToString(), room, midZ, ehGar));
                }
            }

            var lista = new List<NivelAnotadoLido>();
            foreach (var s in spots)
            {
                XYZ origem = null;
                try { origem = s.Origin; } catch { }

                // Em SpotDimension, Dimension.Value/ValueString retornam null; usar Origin.Z em unidades internas -> metros.
                double? valM = origem != null ? Math.Round(Metros(origem.Z), 3) : (double?)null;

                var dentroDeAmbiente = false;
                var ambientesContem = new List<string>();
                if (origem != null && todosAmbientes.Count > 0)
                {
                    foreach (var (id, quarto, midZ, ehGar) in todosAmbientes)
                    {
                        try
                        {
                            if (quarto.IsPointInRoom(new XYZ(origem.X, origem.Y, midZ)))
                            {
                                dentroDeAmbiente = true;
                                if (ehGar) ambientesContem.Add(id);
                            }
                        }
                        catch { }
                    }
                }

                var (_, nomeTipo, unidadeTipo, tipoEmMetros) = LerUnidadeTipoCota(doc, s);

                lista.Add(new NivelAnotadoLido
                {
                    ElementoId = s.Id.ToString(),
                    ValorM = valM,
                    Texto = "",
                    EhSpotElevation = true,
                    DentroDeAmbiente = dentroDeAmbiente,
                    NomeTipo = nomeTipo,
                    UnidadeTipo = unidadeTipo,
                    TipoEmMetros = tipoEmMetros,
                    AmbientesQueContem = ambientesContem,
                    PosicaoMm = PontoMm(origem)
                });
            }

            return lista;
        }

        private static PontoMm TentarPontoMm(Func<XYZ> obterPonto)
        {
            try
            {
                var p = obterPonto();
                return p == null ? null : PontoMm(p);
            }
            catch
            {
                return null;
            }
        }

        private static GrupoLido<CotaLida> LerCotas(Document doc, ElementId vistaId, TipoVistaLegal tipoVista)
        {
            List<Dimension> dims;
            try
            {
                dims = new FilteredElementCollector(doc, vistaId)
                    .OfClass(typeof(Dimension))
                    .Cast<Dimension>()
                    .ToList();
            }
            catch (Exception ex)
            {
                return GrupoLido<CotaLida>.NaoLido(ex.Message);
            }

            var lista = new List<CotaLida>();
            var falhas = 0;
            var motivos = new HashSet<string>(StringComparer.Ordinal);

            foreach (var dim in dims)
            {
                try
                {
                    if (dim is SpotDimension) continue;
                    var (ignorar, nomeTipo, unidadeTipo, tipoEmMetros) = LerUnidadeTipoCota(doc, dim);
                    if (ignorar) continue;
                    var ehVerticalCorte = tipoVista == TipoVistaLegal.Corte && EhCotaVertical(dim);

                    if (dim.NumberOfSegments > 0 && dim.Segments != null)
                    {
                        var segs = new List<double>();
                        var sub = 0;
                        var vaz = 0;
                        DimensionSegment primeiroSeg = null;
                        foreach (DimensionSegment seg in dim.Segments)
                        {
                            primeiroSeg ??= seg;
                            if (seg.Value.HasValue) segs.Add(Metros(seg.Value.Value));
                            if (seg.ValueOverride != null && seg.ValueOverride.Length > 0)
                            {
                                if (string.IsNullOrWhiteSpace(seg.ValueOverride)) vaz++;
                                else sub++;
                            }
                        }
                        lista.Add(new CotaLida
                        {
                            ElementoId = dim.Id.ToString(),
                            ValoresSegmentosM = segs,
                            ValorTotalM = AnaliseProjetoLegal.CalcularTotalCadeia(segs),
                            ValorM = AnaliseProjetoLegal.CalcularTotalCadeia(segs),
                            TotalSegmentos = dim.NumberOfSegments,
                            ComTextoSubstituido = sub,
                            ComTextoVazio = vaz,
                            EhCotaAltura = ehVerticalCorte,
                            NomeTipo = nomeTipo,
                            UnidadeTipo = unidadeTipo,
                            TipoEmMetros = tipoEmMetros,
                            Exemplo = string.Join(" | ", segs.Take(4).Select(s => s.ToString("0.00", Br))),
                            PosicaoMm = primeiroSeg != null ? TentarPontoMm(() => primeiroSeg.Origin) : null
                        });
                    }
                    else
                    {
                        var val = dim.Value.HasValue ? Metros(dim.Value.Value) : (double?)null;
                        var sub = 0;
                        var vaz = 0;
                        if (dim.ValueOverride != null && dim.ValueOverride.Length > 0)
                        {
                            if (string.IsNullOrWhiteSpace(dim.ValueOverride)) vaz = 1;
                            else sub = 1;
                        }
                        lista.Add(new CotaLida
                        {
                            ElementoId = dim.Id.ToString(),
                            ValorM = val,
                            ValorTotalM = val,
                            TotalSegmentos = 1,
                            ComTextoSubstituido = sub,
                            ComTextoVazio = vaz,
                            EhCotaAltura = ehVerticalCorte,
                            NomeTipo = nomeTipo,
                            UnidadeTipo = unidadeTipo,
                            TipoEmMetros = tipoEmMetros,
                            Exemplo = val.HasValue ? string.Format(Br, "{0:0.00} m", val.Value) : "",
                            PosicaoMm = TentarPontoMm(() => dim.Origin)
                        });
                    }
                }
                catch (Exception ex)
                {
                    falhas++;
                    if (!string.IsNullOrWhiteSpace(ex.Message))
                        motivos.Add(ex.Message);
                }
            }

            return new GrupoLido<CotaLida>
            {
                Estado = EstadoLeitura.Lido,
                Itens = lista,
                QuantidadeComFalha = falhas,
                MotivoFalhasParciais = string.Join("; ", motivos)
            };
        }

        private static bool EhCotaVertical(Dimension dim)
        {
            try
            {
                if (dim.Curve is Line linha)
                    return Math.Abs(linha.Direction.Z) > 0.9;
            }
            catch { }
            return false;
        }

        private static List<AmbienteLido> LerAmbientes(Document doc, ElementId vistaId, ElementId nivelId, ConfigProjetoLegal config)
        {
            var rooms = new FilteredElementCollector(doc, vistaId)
                .OfCategory(BuiltInCategory.OST_Rooms)
                .WhereElementIsNotElementType()
                .OfType<Room>()
                .Where(r => nivelId == null || r.Level?.Id == nivelId)
                .ToList();

            var lista = new List<AmbienteLido>();
            foreach (var r in rooms)
            {
                var nome = LerParametroTexto(r, BuiltInParameter.ROOM_NAME);
                if (string.IsNullOrWhiteSpace(nome)) nome = r.Name ?? "";
                var (ehPerm, naoComp) = AnaliseProjetoLegal.ClassificarAmbientePermeavel(nome, config);
                lista.Add(new AmbienteLido
                {
                    ElementoId = r.Id.ToString(),
                    Nome = nome,
                    AreaM2 = MetrosQuadrados(r.Area),
                    EhPermeavel = ehPerm,
                    NaoComputavel = naoComp,
                    PosicaoMm = (r.Location as LocationPoint)?.Point is XYZ pt ? PontoMm(pt) : null
                });
            }
            return lista;
        }

        private static List<AreaPermeavelElementoLido> LerPisosERegioesPermeaveis(
            Document doc,
            View vista,
            HashSet<string> tiposPisoPerm,
            HashSet<string> tiposRegiaoPerm)
        {
            var lista = new List<AreaPermeavelElementoLido>();
            if (tiposPisoPerm.Count == 0 && tiposRegiaoPerm.Count == 0) return lista;

            if (tiposPisoPerm.Count > 0)
            {
                // Pisos visíveis na planta, qualquer que seja o nível (deduplicação por ElementoId no motor).
                var pisos = new FilteredElementCollector(doc, vista.Id)
                    .OfClass(typeof(Floor))
                    .Cast<Floor>();
                foreach (var p in pisos)
                {
                    var nomeTipo = doc.GetElement(p.GetTypeId())?.Name ?? "";
                    if (!tiposPisoPerm.Contains(nomeTipo)) continue;
                    var paramArea = p.get_Parameter(BuiltInParameter.HOST_AREA_COMPUTED);
                    if (paramArea == null || !paramArea.HasValue)
                        throw new InvalidOperationException($"Não foi possível ler a área do piso {p.Id}.");
                    lista.Add(new AreaPermeavelElementoLido
                    {
                        ElementoId = p.Id.ToString(),
                        AreaM2 = MetrosQuadrados(paramArea.AsDouble()),
                        MesmoNivelVista = vista.GenLevel?.Id != null && p.LevelId == vista.GenLevel.Id,
                        PosicaoMm = PontoElementoMm(p, vista)
                    });
                }
            }

            if (tiposRegiaoPerm.Count > 0)
            {
                var regioes = new FilteredElementCollector(doc, vista.Id)
                    .OfClass(typeof(FilledRegion))
                    .Cast<FilledRegion>();
                foreach (var reg in regioes)
                {
                    var nomeTipo = doc.GetElement(reg.GetTypeId())?.Name ?? "";
                    if (!tiposRegiaoPerm.Contains(nomeTipo)) continue;
                    var paramArea = reg.get_Parameter(BuiltInParameter.HOST_AREA_COMPUTED);
                    if (paramArea == null || !paramArea.HasValue)
                        throw new InvalidOperationException($"Não foi possível ler a área da região {reg.Id}.");
                    lista.Add(new AreaPermeavelElementoLido
                    {
                        ElementoId = reg.Id.ToString(),
                        AreaM2 = MetrosQuadrados(paramArea.AsDouble()),
                        PosicaoMm = PontoElementoMm(reg, vista)
                    });
                }
            }

            return lista;
        }

        private static (Dictionary<ElementId, string> Mapa, string Erro) LerMapaTagsEsquadrias(Document doc, ElementId vistaId)
        {
            var mapa = new Dictionary<ElementId, string>();
            try
            {
                var tags = new FilteredElementCollector(doc, vistaId)
                    .OfClass(typeof(IndependentTag))
                    .Cast<IndependentTag>()
                    .ToList();
                foreach (var tag in tags)
                {
                    var txt = "";
                    try { if (tag.HasTagText()) txt = tag.TagText ?? ""; } catch { }
                    if (string.IsNullOrWhiteSpace(txt)) continue;
                    foreach (var id in tag.GetTaggedLocalElementIds())
                    {
                        if (id != ElementId.InvalidElementId && !mapa.ContainsKey(id))
                            mapa[id] = txt;
                    }
                }
                return (mapa, null);
            }
            catch (Exception ex)
            {
                return (mapa, $"Falha ao ler identificadores: {ex.Message}");
            }
        }

        private static List<EsquadriaLida> LerEsquadrias(
            Document doc,
            ElementId vistaId,
            ElementId nivelId,
            BuiltInCategory cat,
            bool ehPorta,
            Dictionary<ElementId, string> tagsPorElemento)
        {
            var elems = new FilteredElementCollector(doc, vistaId)
                .OfCategory(cat)
                .WhereElementIsNotElementType()
                .ToElements()
                .Where(e => !(e is FamilyInstance fi && fi.SuperComponent != null))
                .Where(e => nivelId == null || e.LevelId == ElementId.InvalidElementId || e.LevelId == nivelId)
                .ToList();

            var lista = new List<EsquadriaLida>();
            foreach (var el in elems)
            {
                tagsPorElemento.TryGetValue(el.Id, out var txtTag);
                var parsed = AnaliseProjetoLegal.InterpretarTextoIdentificadorEsquadria(txtTag);
                lista.Add(new EsquadriaLida
                {
                    ElementoId = el.Id.ToString(),
                    EhPorta = ehPorta,
                    TextoIdentificador = txtTag ?? "",
                    TemDimensoes = parsed.TemDimensoes,
                    LarguraM = parsed.LarguraM,
                    AlturaM = parsed.AlturaM,
                    PeitorilM = parsed.PeitorilM,
                    Codigo = parsed.Codigo,
                    PosicaoMm = (el.Location as LocationPoint)?.Point is XYZ pt ? PontoMm(pt) : null
                });
            }
            return lista;
        }

        private static List<EsquadriaLida> LerJanelasEParedeCortina(
            Document doc,
            ElementId vistaId,
            ElementId nivelId,
            Dictionary<ElementId, string> tagsPorElemento)
        {
            var lista = LerEsquadrias(doc, vistaId, nivelId, BuiltInCategory.OST_Windows, ehPorta: false, tagsPorElemento);

            // Parede cortina identificada (WallKind.Curtain) + painéis identificados, evitando duplicar o mesmo identificador entre parede e painel.
            var idsPaineisDeParedesIdentificadas = new HashSet<ElementId>();
            var paredesCortina = new FilteredElementCollector(doc, vistaId)
                .OfClass(typeof(Wall))
                .Cast<Wall>()
                .Where(w => w.WallType?.Kind == WallKind.Curtain)
                .Where(w => nivelId == null || w.LevelId == ElementId.InvalidElementId || w.LevelId == nivelId)
                .ToList();

            foreach (var w in paredesCortina)
            {
                if (!tagsPorElemento.TryGetValue(w.Id, out var txtTag)) continue;
                var parsed = AnaliseProjetoLegal.InterpretarTextoIdentificadorEsquadria(txtTag);
                lista.Add(new EsquadriaLida
                {
                    ElementoId = w.Id.ToString(),
                    EhPorta = false,
                    TextoIdentificador = txtTag,
                    TemDimensoes = parsed.TemDimensoes,
                    LarguraM = parsed.LarguraM,
                    AlturaM = parsed.AlturaM,
                    PeitorilM = parsed.PeitorilM,
                    Codigo = parsed.Codigo
                });

                if (w.CurtainGrid != null)
                {
                    foreach (var pid in w.CurtainGrid.GetPanelIds())
                    {
                        if (tagsPorElemento.TryGetValue(pid, out var txtPainel)
                            && string.Equals(txtPainel.Trim(), txtTag.Trim(), StringComparison.OrdinalIgnoreCase))
                        {
                            idsPaineisDeParedesIdentificadas.Add(pid);
                        }
                    }
                }
            }

            var paineis = new FilteredElementCollector(doc, vistaId)
                .OfCategory(BuiltInCategory.OST_CurtainWallPanels)
                .WhereElementIsNotElementType()
                .ToElements();
            foreach (var p in paineis)
            {
                if (idsPaineisDeParedesIdentificadas.Contains(p.Id)) continue;
                if (!tagsPorElemento.TryGetValue(p.Id, out var txtTag)) continue;
                var parsed = AnaliseProjetoLegal.InterpretarTextoIdentificadorEsquadria(txtTag);
                lista.Add(new EsquadriaLida
                {
                    ElementoId = p.Id.ToString(),
                    EhPorta = false,
                    TextoIdentificador = txtTag,
                    TemDimensoes = parsed.TemDimensoes,
                    LarguraM = parsed.LarguraM,
                    AlturaM = parsed.AlturaM,
                    PeitorilM = parsed.PeitorilM,
                    Codigo = parsed.Codigo
                });
            }

            return lista;
        }

        private static List<EscadaLida> LerEscadas(Document doc, ElementId vistaId, ElementId nivelId)
        {
            var elems = new FilteredElementCollector(doc, vistaId)
                .OfCategory(BuiltInCategory.OST_Stairs)
                .WhereElementIsNotElementType()
                .OfType<Stairs>()
                .Where(s => nivelId == null || s.get_Parameter(BuiltInParameter.STAIRS_BASE_LEVEL_PARAM)?.AsElementId() == nivelId)
                .ToList();

            var lista = new List<EscadaLida>();
            foreach (var esc in elems)
            {
                var baseNivelId = esc.get_Parameter(BuiltInParameter.STAIRS_BASE_LEVEL_PARAM)?.AsElementId();
                var topoNivelId = esc.get_Parameter(BuiltInParameter.STAIRS_TOP_LEVEL_PARAM)?.AsElementId();
                var baseNivel = baseNivelId != null && baseNivelId != ElementId.InvalidElementId ? doc.GetElement(baseNivelId) as Level : null;
                var topoNivel = topoNivelId != null && topoNivelId != ElementId.InvalidElementId ? doc.GetElement(topoNivelId) as Level : null;

                var desnivel = 0.0;
                if (baseNivel != null && topoNivel != null)
                {
                    var baseOff = esc.get_Parameter(BuiltInParameter.STAIRS_BASE_OFFSET)?.AsDouble() ?? 0.0;
                    var topoOff = esc.get_Parameter(BuiltInParameter.STAIRS_TOP_OFFSET)?.AsDouble() ?? 0.0;
                    desnivel = Metros((topoNivel.ProjectElevation + topoOff) - (baseNivel.ProjectElevation + baseOff));
                }

                var degraus = esc.ActualRisersNumber > 0 ? esc.ActualRisersNumber : esc.DesiredRisersNumber;
                var hEspelho = esc.ActualRiserHeight > 0 ? Metros(esc.ActualRiserHeight) : 0;
                var piso = esc.ActualTreadDepth > 0 ? Metros(esc.ActualTreadDepth) : 0;

                lista.Add(new EscadaLida
                {
                    ElementoId = esc.Id.ToString(),
                    NumeroDegraus = degraus,
                    AlturaDegrauM = hEspelho,
                    PisoM = piso,
                    DesnivelM = desnivel
                });
            }
            return lista;
        }

        private static List<VinculoLido> LerVinculos(Document doc, ElementId vistaId)
        {
            var lista = new List<VinculoLido>();
            foreach (var img in new FilteredElementCollector(doc, vistaId).OfClass(typeof(ImageInstance)).Cast<ImageInstance>())
            {
                var imgType = doc.GetElement(img.GetTypeId()) as ImageType;
                var caminho = imgType?.Path ?? "";
                var nome = imgType?.Name ?? img.Name ?? "(sem nome)";
                var ehPdf = caminho.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) || nome.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) || (imgType != null && imgType.PageNumber > 0);
                var naoEncontrado = imgType != null && imgType.Source == ImageTypeSource.Link && !string.IsNullOrWhiteSpace(caminho) && !File.Exists(caminho);
                lista.Add(new VinculoLido
                {
                    ElementoId = img.Id.ToString(),
                    Tipo = ehPdf ? "PDF" : "Imagem",
                    Nome = nome,
                    Caminho = caminho,
                    NaoEncontrado = naoEncontrado,
                    Estado = naoEncontrado ? EstadoVinculo.NaoEncontrado : EstadoVinculo.Carregado
                });
            }
            foreach (var imp in new FilteredElementCollector(doc, vistaId).OfClass(typeof(ImportInstance)).Cast<ImportInstance>())
            {
                var linkType = doc.GetElement(imp.GetTypeId()) as CADLinkType;
                var nome = linkType?.Name ?? imp.Name ?? "(sem nome)";
                var estado = EstadoVinculo.Carregado;
                var detalhe = "";
                var caminho = "";
                if (imp.IsLinked && linkType != null)
                {
                    try
                    {
                        if (linkType.IsExternalFileReference())
                        {
                            var extRef = linkType.GetExternalFileReference();
                            var mp = extRef?.GetAbsolutePath();
                            if (mp != null)
                                caminho = ModelPathUtils.ConvertModelPathToUserVisiblePath(mp) ?? "";

                            var st = extRef?.GetLinkedFileStatus();
                            if (st == LinkedFileStatus.Loaded) estado = EstadoVinculo.Carregado;
                            else if (st == LinkedFileStatus.NotFound) estado = EstadoVinculo.NaoEncontrado;
                            else if (st == LinkedFileStatus.Unloaded || st == LinkedFileStatus.LocallyUnloaded)
                            {
                                estado = EstadoVinculo.Descarregado;
                                detalhe = "descarregado";
                            }
                            else if (st == LinkedFileStatus.InClosedWorkset)
                            {
                                estado = EstadoVinculo.Descarregado;
                                detalhe = "em workset fechado";
                            }
                            else
                            {
                                estado = EstadoVinculo.OutroEstado;
                                detalhe = st?.ToString() ?? "desconhecido";
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        estado = EstadoVinculo.NaoLido;
                        detalhe = ex.Message;
                    }
                }
                lista.Add(new VinculoLido
                {
                    ElementoId = imp.Id.ToString(),
                    Tipo = imp.IsLinked ? "Vínculo DWG" : "Importação DWG",
                    Nome = nome,
                    Caminho = caminho,
                    NaoEncontrado = estado == EstadoVinculo.NaoEncontrado || estado == EstadoVinculo.Descarregado,
                    Estado = estado,
                    DetalheEstado = detalhe
                });
            }
            return lista;
        }

        private static List<ParedeExternaLida> LerParedesExternas(Document doc, View vista, ElementId nivelId)
        {
            var paredes = new FilteredElementCollector(doc, vista.Id)
                .OfClass(typeof(Wall))
                .Cast<Wall>()
                .Where(w => nivelId == null || w.LevelId == ElementId.InvalidElementId || w.LevelId == nivelId)
                .ToList();

            var lista = new List<ParedeExternaLida>();
            foreach (var w in paredes)
            {
                var wt = w.WallType;
                if (wt == null || wt.Kind == WallKind.Curtain) continue;
                if (wt.Function != WallFunction.Exterior) continue;

                var largPes = w.Width > 0 ? w.Width : wt.Width;
                if (largPes <= 0) continue;

                lista.Add(new ParedeExternaLida
                {
                    ElementoId = w.Id.ToString(),
                    NomeTipo = wt.Name ?? "",
                    EspessuraM = Math.Round(Metros(largPes), 4),
                    EhParedeCortina = false,
                    MesmoNivelVista = nivelId == null || w.LevelId == nivelId,
                    PosicaoMm = PontoElementoMm(w, vista)
                });
            }
            return lista;
        }

        private static List<VagaFamiliaLida> LerVagasFamilia(Document doc, View vista, ElementId nivelId)
        {
            var elems = new FilteredElementCollector(doc, vista.Id)
                .OfCategory(BuiltInCategory.OST_Parking)
                .WhereElementIsNotElementType()
                .ToElements()
                .Where(e => !(e is FamilyInstance fi && fi.SuperComponent != null))
                .Where(e => nivelId == null || e.LevelId == ElementId.InvalidElementId || e.LevelId == nivelId)
                .ToList();

            var lista = new List<VagaFamiliaLida>();
            foreach (var el in elems)
            {
                var nome = el is FamilyInstance fi && fi.Symbol != null
                    ? $"{fi.Symbol.FamilyName} - {fi.Symbol.Name}".Trim(' ', '-')
                    : (el.Name ?? "");
                lista.Add(new VagaFamiliaLida
                {
                    ElementoId = el.Id.ToString(),
                    Nome = nome,
                    MesmoNivelVista = nivelId == null || el.LevelId == nivelId,
                    PosicaoMm = PontoElementoMm(el, vista)
                });
            }
            return lista;
        }

        private static List<MarcaVistaLida> LerMarcasVista(Document doc, ElementId vistaId)
        {
            var viewers = new FilteredElementCollector(doc, vistaId)
                .OfCategory(BuiltInCategory.OST_Viewers)
                .WhereElementIsNotElementType()
                .ToElements();

            return viewers.Select(v => new MarcaVistaLida
            {
                ElementoId = v.Id.ToString(),
                Nome = v.Name ?? "",
                FolhaDestino = LerParametroTexto(v, BuiltInParameter.VIEWER_SHEET_NUMBER),
                DetalheDestino = LerParametroTexto(v, BuiltInParameter.VIEWER_DETAIL_NUMBER)
            }).ToList();
        }

        private static QuadroLido LerQuadroAreas(Document doc, List<ViewSheet> folhasPl, HashSet<ElementId> vistasColocadasEmPL)
        {
            var vistasDesenho = new FilteredElementCollector(doc)
                .OfClass(typeof(ViewDrafting))
                .Cast<ViewDrafting>()
                .Where(v => !v.IsTemplate)
                .ToList();

            var vistaPlugin = vistasDesenho.FirstOrDefault(QuadroGravado.EhVistaDoPlugin);
            if (vistaPlugin == null)
            {
                var textos = new List<string>();
                var textosIdentificados = new List<string>();
                foreach (var f in folhasPl)
                {
                    var textosFolha = new FilteredElementCollector(doc, f.Id)
                        .OfClass(typeof(TextNote))
                        .Cast<TextNote>()
                        .Select(t => (t.Text ?? "").Trim())
                        .Where(t => t.Length > 0)
                        .ToList();
                    textos.AddRange(textosFolha);
                    if (AnaliseProjetoLegal.EhQuadroAntigoPorTextos(textosFolha))
                        textosIdentificados.AddRange(textosFolha);
                }
                foreach (var vid in vistasColocadasEmPL)
                {
                    var textosVista = new FilteredElementCollector(doc, vid)
                        .OfClass(typeof(TextNote))
                        .Cast<TextNote>()
                        .Select(t => (t.Text ?? "").Trim())
                        .Where(t => t.Length > 0)
                        .ToList();
                    textos.AddRange(textosVista);
                    if (AnaliseProjetoLegal.EhQuadroAntigoPorTextos(textosVista))
                        textosIdentificados.AddRange(textosVista);
                }
                var temAntigo = AnaliseProjetoLegal.EhQuadroAntigoPorTextos(textos);
                return new QuadroLido
                {
                    FoiLido = true,
                    Presente = temAntigo,
                    EhDoPlugin = false,
                    QuadroAntigoTextosSoltos = temAntigo,
                    TextosQuadroAntigo = temAntigo ? textosIdentificados : new List<string>()
                };
            }

            if (!vistasColocadasEmPL.Contains(vistaPlugin.Id))
            {
                return new QuadroLido { FoiLido = true, Presente = true, EhDoPlugin = true, QuadroForaDasFolhas = true };
            }

            var linhas = new List<LinhaQuadroLida>();
            var notas = new FilteredElementCollector(doc, vistaPlugin.Id)
                .OfClass(typeof(TextNote))
                .Cast<TextNote>()
                .ToList();

            foreach (var tn in notas)
            {
                var meta = QuadroGravado.LerMetaTexto(tn);
                if (meta == null || string.IsNullOrWhiteSpace(meta.Chave)) continue;
                if (meta.Coluna == 2 || !linhas.Any(l => string.Equals(l.Chave, meta.Chave, StringComparison.OrdinalIgnoreCase)))
                {
                    linhas.RemoveAll(l => string.Equals(l.Chave, meta.Chave, StringComparison.OrdinalIgnoreCase));
                    linhas.Add(new LinhaQuadroLida
                    {
                        Chave = meta.Chave,
                        Nome = meta.NomeLinha ?? "",
                        Valor = (tn.Text ?? "").Trim()
                    });
                }
            }

            return new QuadroLido { FoiLido = true, Presente = true, EhDoPlugin = true, Linhas = linhas };
        }

        private static (List<string> Textos, bool Falhou) LerTextosFixosSelo(
            Document doc,
            Family familia,
            Dictionary<string, (List<string> Textos, bool Falhou)> cache)
        {
            if (familia == null) return (new List<string>(), true);
            var chave = familia.Id.ToString();
            if (cache.TryGetValue(chave, out var ex)) return ex;
            if (familia.IsInPlace || !familia.IsEditable || doc.IsReadOnly || doc.IsModifiable)
            {
                var res = (new List<string>(), true);
                cache[chave] = res;
                return res;
            }

            Document famDoc = null;
            try
            {
                famDoc = doc.EditFamily(familia);
                if (famDoc == null)
                {
                    var res = (new List<string>(), true);
                    cache[chave] = res;
                    return res;
                }
                var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var textos = new List<string>();
                void AddTexto(string s)
                {
                    var t = (s ?? "").Trim();
                    if (t.Length > 0 && vistos.Add(t)) textos.Add(t);
                }

                foreach (var n in new FilteredElementCollector(famDoc).OfClass(typeof(TextNote)).Cast<TextNote>())
                    AddTexto(n.Text);

                // Famílias aninhadas dentro do selo (ex.: carimbos, símbolos de anotação)
                var aninhadas = new FilteredElementCollector(famDoc)
                    .OfClass(typeof(FamilyInstance))
                    .Cast<FamilyInstance>()
                    .ToList();
                var famAninhadasVistas = new HashSet<ElementId>();
                foreach (var fi in aninhadas)
                {
                    var (pAnin, _) = LerParametrosSimples(fi);
                    foreach (var p in pAnin) AddTexto(p.Valor);

                    var famSub = fi.Symbol?.Family;
                    if (famSub == null || famSub.IsInPlace || !famSub.IsEditable || !famAninhadasVistas.Add(famSub.Id)) continue;
                    Document subDoc = null;
                    try
                    {
                        subDoc = famDoc.EditFamily(famSub);
                        if (subDoc != null)
                        {
                            foreach (var n in new FilteredElementCollector(subDoc).OfClass(typeof(TextNote)).Cast<TextNote>())
                                AddTexto(n.Text);
                        }
                    }
                    catch { }
                    finally
                    {
                        if (subDoc != null && subDoc.IsValidObject)
                        {
                            try { subDoc.Close(false); } catch { }
                        }
                    }
                }

                var resOk = (textos, false);
                cache[chave] = resOk;
                return resOk;
            }
            catch
            {
                var res = (new List<string>(), true);
                cache[chave] = res;
                return res;
            }
            finally
            {
                if (famDoc != null && famDoc.IsValidObject)
                {
                    try { famDoc.Close(false); } catch { }
                }
            }
        }

        private static (List<ParametroInventario> Lista, bool Falhou) LerParametrosSimples(Element el)
        {
            var lista = new List<ParametroInventario>();
            try
            {
                foreach (Parameter p in el.GetOrderedParameters())
                {
                    if (p?.Definition == null || !p.HasValue) continue;
                    var val = p.StorageType == StorageType.String ? (p.AsString() ?? "") : (p.AsValueString() ?? "");
                    if (string.IsNullOrWhiteSpace(val)) continue;
                    lista.Add(new ParametroInventario { Nome = p.Definition.Name ?? "", Valor = val, Vazio = false });
                }
                return (lista, false);
            }
            catch
            {
                return (lista, true);
            }
        }

        private static string LerParametroTexto(Element el, BuiltInParameter bip)
        {
            try
            {
                var p = el.get_Parameter(bip);
                if (p == null || !p.HasValue) return "";
                return p.StorageType == StorageType.String ? (p.AsString() ?? "") : (p.AsValueString() ?? "");
            }
            catch { return ""; }
        }

        private static GrupoLido<T> LerGrupo<T>(Func<List<T>> acao)
        {
            try
            {
                return new GrupoLido<T> { Estado = EstadoLeitura.Lido, Itens = acao() ?? new List<T>() };
            }
            catch (Exception ex)
            {
                return GrupoLido<T>.NaoLido(ex.Message);
            }
        }

        private static PontoMm PontoElementoMm(Element el, View vista)
        {
            if (el == null) return null;
            try
            {
                var bb = el.get_BoundingBox(vista) ?? el.get_BoundingBox(null);
                if (bb == null) return null;
                return PontoMm(new XYZ(
                    (bb.Min.X + bb.Max.X) / 2.0,
                    (bb.Min.Y + bb.Max.Y) / 2.0,
                    (bb.Min.Z + bb.Max.Z) / 2.0));
            }
            catch
            {
                return null;
            }
        }

        private static PontoMm PontoMm(XYZ p) => p == null ? null : new PontoMm
        {
            X = Math.Round(UnitUtils.ConvertFromInternalUnits(p.X, UnitTypeId.Millimeters), 1),
            Y = Math.Round(UnitUtils.ConvertFromInternalUnits(p.Y, UnitTypeId.Millimeters), 1)
        };

        private static double Metros(double pes) => UnitUtils.ConvertFromInternalUnits(pes, UnitTypeId.Meters);
        private static double MetrosQuadrados(double pes2) => UnitUtils.ConvertFromInternalUnits(pes2, UnitTypeId.SquareMeters);
    }
}
