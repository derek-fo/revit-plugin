using System;
using System.Collections.Generic;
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

        public static (List<FolhaLida> Folhas, List<ParametroInventario> ParamsProjeto, QuadroLido Quadro, bool ModificadoDuranteLeitura) Ler(
            Document doc,
            ConfigProjetoLegal config)
        {
            var modificadoAntes = doc.IsModified;

            var todasFolhas = new FilteredElementCollector(doc)
                .OfClass(typeof(ViewSheet))
                .Cast<ViewSheet>()
                .Where(f => !f.IsTemplate && InventarioFolhas.EhFolhaProjetoLegal(f.SheetNumber))
                .ToList();

            var paramsProjeto = doc.ProjectInformation != null
                ? LerParametrosSimples(doc, doc.ProjectInformation)
                : new List<ParametroInventario>();

            var prefsPerm = PermeavelGravado.Ler(doc);
            var tiposPisoPerm = new HashSet<string>(prefsPerm?.TiposPiso ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
            var tiposRegiaoPerm = new HashSet<string>(prefsPerm?.TiposRegiao ?? new List<string>(), StringComparer.OrdinalIgnoreCase);

            var cacheTextosSelo = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            var vistasColocadasEmPL = new HashSet<ElementId>();
            var folhasLidas = new List<FolhaLida>();

            foreach (var sheet in todasFolhas)
            {
                folhasLidas.Add(LerFolha(doc, sheet, config, tiposPisoPerm, tiposRegiaoPerm, cacheTextosSelo, vistasColocadasEmPL));
            }

            var quadro = LerQuadroAreas(doc, todasFolhas, vistasColocadasEmPL);
            var modificadoDepois = doc.IsModified;

            return (folhasLidas, paramsProjeto, quadro, !modificadoAntes && modificadoDepois);
        }

        private static FolhaLida LerFolha(
            Document doc,
            ViewSheet sheet,
            ConfigProjetoLegal config,
            HashSet<string> tiposPisoPerm,
            HashSet<string> tiposRegiaoPerm,
            Dictionary<string, List<string>> cacheTextosSelo,
            HashSet<ElementId> vistasColocadasEmPL)
        {
            var folha = new FolhaLida
            {
                Id = sheet.Id.ToString(),
                Numero = sheet.SheetNumber ?? "",
                Nome = sheet.Name ?? "",
                Placeholder = sheet.IsPlaceholder,
                EscalaFolha = LerParametroTexto(sheet, BuiltInParameter.SHEET_SCALE),
                DataEmissao = LerParametroTexto(sheet, BuiltInParameter.SHEET_ISSUE_DATE),
                RevisaoAtual = LerParametroTexto(sheet, BuiltInParameter.SHEET_CURRENT_REVISION),
                ParametrosFolha = LerParametrosSimples(doc, sheet)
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
            catch { }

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
                    var selo = new SeloLido
                    {
                        ElementoId = el.Id.ToString(),
                        Parametros = LerParametrosSimples(doc, el)
                    };
                    if (el is FamilyInstance fi && fi.Symbol != null)
                    {
                        selo.Parametros.AddRange(LerParametrosSimples(doc, fi.Symbol));
                        selo.TextosFixos = LerTextosFixosSelo(doc, fi.Symbol.Family, cacheTextosSelo);
                    }
                    lista.Add(selo);
                }
                return lista;
            });

            // Elementos diretamente na folha
            folha.TextosNaFolha = LerGrupo(() => LerTextos(doc, sheet.Id));
            folha.CotasNaFolha = LerGrupo(() => LerCotas(doc, sheet.Id, TipoVistaLegal.Outro));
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
            var tipoVista = AnaliseProjetoLegal.ClassificarVista(titulo, view.Name, view.ViewType.ToString());
            var ehPlanta = tipoVista == TipoVistaLegal.Planta || tipoVista == TipoVistaLegal.Situacao || tipoVista == TipoVistaLegal.Localizacao || tipoVista == TipoVistaLegal.Cobertura;
            var nivelId = view.GenLevel?.Id;

            var vista = new VistaLida
            {
                VistaId = view.Id.ToString(),
                Nome = view.Name ?? "",
                TituloNaFolha = titulo,
                Tipo = tipoVista,
                Escala = view.Scale,
                MostrarTituloNaFolha = ViewportMostraTitulo(doc, vp, qtdVpsNaFolha)
            };

            vista.Textos = LerGrupo(() => LerTextos(doc, view.Id));
            vista.Cotas = LerGrupo(() => LerCotas(doc, view.Id, tipoVista));

            if (ehPlanta)
            {
                vista.Ambientes = LerGrupo(() => LerAmbientes(doc, view.Id, nivelId, config));
                vista.AreaPermeavelRegioesM2 = LerAreaPermeavelPisosERegioes(doc, view, nivelId, tiposPisoPerm, tiposRegiaoPerm);

                var tagsPorElemento = LerMapaTagsEsquadrias(doc, view.Id);
                vista.Portas = LerGrupo(() => LerEsquadrias(doc, view.Id, nivelId, BuiltInCategory.OST_Doors, ehPorta: true, tagsPorElemento));
                vista.Janelas = LerGrupo(() => LerJanelasEParedeCortina(doc, view.Id, nivelId, tagsPorElemento));
                vista.Escadas = LerGrupo(() => LerEscadas(doc, view.Id, nivelId));
                vista.MarcasVista = LerGrupo(() => LerMarcasVista(doc, view.Id));
            }
            else if (tipoVista == TipoVistaLegal.Corte || tipoVista == TipoVistaLegal.Fachada)
            {
                vista.Escadas = LerGrupo(() => LerEscadas(doc, view.Id, null));
                vista.MarcasVista = LerGrupo(() => LerMarcasVista(doc, view.Id));
            }

            if (tipoVista == TipoVistaLegal.Situacao || tipoVista == TipoVistaLegal.Localizacao || tipoVista == TipoVistaLegal.Planta)
            {
                vista.Vinculos = LerGrupo(() => LerVinculos(doc, view.Id));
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
                var v = p.AsInteger(); // 0 = Não, 1 = Sim, 2 = Quando vários viewports
                if (v == 0) return false;
                if (v == 2) return qtdVpsNaFolha > 1;
                return true;
            }
            catch { return true; }
        }

        private static List<TextoLido> LerTextos(Document doc, ElementId vistaId) =>
            new FilteredElementCollector(doc, vistaId)
                .OfClass(typeof(TextNote))
                .Cast<TextNote>()
                .Select(t => new TextoLido
                {
                    ElementoId = t.Id.ToString(),
                    Texto = t.Text ?? "",
                    PosicaoMm = PontoMm(t.Coord)
                })
                .ToList();

        private static List<CotaLida> LerCotas(Document doc, ElementId vistaId, TipoVistaLegal tipoVista)
        {
            var dims = new FilteredElementCollector(doc, vistaId)
                .OfClass(typeof(Dimension))
                .Cast<Dimension>()
                .ToList();

            var lista = new List<CotaLida>();
            foreach (var dim in dims)
            {
                if (dim is SpotDimension) continue;
                var ehVerticalCorte = tipoVista == TipoVistaLegal.Corte && EhCotaVertical(dim);

                if (dim.NumberOfSegments > 0 && dim.Segments != null)
                {
                    var segs = new List<double>();
                    var sub = 0;
                    var vaz = 0;
                    foreach (DimensionSegment seg in dim.Segments)
                    {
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
                        Exemplo = string.Join(" | ", segs.Take(4).Select(s => s.ToString("0.00", Br))),
                        PosicaoMm = PontoMm(dim.Origin)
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
                        Exemplo = val.HasValue ? string.Format(Br, "{0:0.00} m", val.Value) : "",
                        PosicaoMm = PontoMm(dim.Origin)
                    });
                }
            }
            return lista;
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

        private static double? LerAreaPermeavelPisosERegioes(
            Document doc,
            View vista,
            ElementId nivelId,
            HashSet<string> tiposPisoPerm,
            HashSet<string> tiposRegiaoPerm)
        {
            if (tiposPisoPerm.Count == 0 && tiposRegiaoPerm.Count == 0) return null;
            var somaPes2 = 0.0;
            var encontrou = false;

            try
            {
                if (tiposPisoPerm.Count > 0)
                {
                    var pisos = new FilteredElementCollector(doc, vista.Id)
                        .OfClass(typeof(Floor))
                        .Cast<Floor>()
                        .Where(f => nivelId == null || f.LevelId == nivelId);
                    foreach (var p in pisos)
                    {
                        var nomeTipo = doc.GetElement(p.GetTypeId())?.Name ?? "";
                        if (!tiposPisoPerm.Contains(nomeTipo)) continue;
                        var paramArea = p.get_Parameter(BuiltInParameter.HOST_AREA_COMPUTED);
                        if (paramArea != null && paramArea.HasValue)
                        {
                            somaPes2 += paramArea.AsDouble();
                            encontrou = true;
                        }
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
                        if (paramArea != null && paramArea.HasValue)
                        {
                            somaPes2 += paramArea.AsDouble();
                            encontrou = true;
                        }
                    }
                }
            }
            catch { }

            return encontrou ? MetrosQuadrados(somaPes2) : (double?)null;
        }

        private static Dictionary<ElementId, string> LerMapaTagsEsquadrias(Document doc, ElementId vistaId)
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
            }
            catch { }
            return mapa;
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

            // Parede cortina identificada: entra se tiver identificador na vista; sem identificador não gera achado.
            var paineis = new FilteredElementCollector(doc, vistaId)
                .OfCategory(BuiltInCategory.OST_CurtainWallPanels)
                .WhereElementIsNotElementType()
                .ToElements();
            foreach (var p in paineis)
            {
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
                var desnivel = Metros(esc.TopElevation - esc.BaseElevation);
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
                lista.Add(new VinculoLido { ElementoId = img.Id.ToString(), Tipo = ehPdf ? "PDF" : "Imagem", Nome = nome, NaoEncontrado = naoEncontrado });
            }
            foreach (var imp in new FilteredElementCollector(doc, vistaId).OfClass(typeof(ImportInstance)).Cast<ImportInstance>())
            {
                var linkType = doc.GetElement(imp.GetTypeId()) as CADLinkType;
                var nome = linkType?.Name ?? imp.Name ?? "(sem nome)";
                var naoEncontrado = false;
                if (imp.IsLinked && linkType != null)
                {
                    try
                    {
                        if (linkType.IsExternalFileReference())
                            naoEncontrado = linkType.GetExternalFileReference()?.GetLinkedFileStatus() != LinkedFileStatus.Loaded;
                    }
                    catch { }
                }
                lista.Add(new VinculoLido { ElementoId = imp.Id.ToString(), Tipo = imp.IsLinked ? "Vínculo DWG" : "Importação DWG", Nome = nome, NaoEncontrado = naoEncontrado });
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
                var temAntigo = vistasDesenho.Any(v => v.Name.Contains("quadro", StringComparison.OrdinalIgnoreCase))
                    || folhasPl.Any(f => new FilteredElementCollector(doc, f.Id).OfClass(typeof(TextNote)).Cast<TextNote>().Any(t => (t.Text ?? "").Contains("QUADRO DE", StringComparison.OrdinalIgnoreCase)));
                return new QuadroLido { FoiLido = true, Presente = temAntigo, EhDoPlugin = false, QuadroAntigoTextosSoltos = temAntigo };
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

        private static List<string> LerTextosFixosSelo(Document doc, Family familia, Dictionary<string, List<string>> cache)
        {
            if (familia == null) return new List<string>();
            var chave = familia.Id.ToString();
            if (cache.TryGetValue(chave, out var ex)) return ex;
            if (familia.IsInPlace || !familia.IsEditable || doc.IsReadOnly || doc.IsModifiable) return new List<string>();

            Document famDoc = null;
            try
            {
                famDoc = doc.EditFamily(familia);
                if (famDoc == null) return new List<string>();
                var textos = new FilteredElementCollector(famDoc)
                    .OfClass(typeof(TextNote))
                    .Cast<TextNote>()
                    .Select(n => (n.Text ?? "").Trim())
                    .Where(t => t.Length > 0)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                cache[chave] = textos;
                return textos;
            }
            catch { return new List<string>(); }
            finally
            {
                if (famDoc != null && famDoc.IsValidObject)
                {
                    try { famDoc.Close(false); } catch { }
                }
            }
        }

        private static List<ParametroInventario> LerParametrosSimples(Document doc, Element el)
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
            }
            catch { }
            return lista;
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

        private static PontoMm PontoMm(XYZ p) => p == null ? null : new PontoMm
        {
            X = Math.Round(UnitUtils.ConvertFromInternalUnits(p.X, UnitTypeId.Millimeters), 1),
            Y = Math.Round(UnitUtils.ConvertFromInternalUnits(p.Y, UnitTypeId.Millimeters), 1)
        };

        private static double Metros(double pes) => UnitUtils.ConvertFromInternalUnits(pes, UnitTypeId.Meters);
        private static double MetrosQuadrados(double pes2) => UnitUtils.ConvertFromInternalUnits(pes2, UnitTypeId.SquareMeters);
    }
}
