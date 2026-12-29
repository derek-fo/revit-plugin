using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.UI;
using Microsoft.Win32;
using Prancheta.Regras;

namespace Prancheta.Revit
{
    /// <summary>
    /// Comando temporário do Passo 0: lê as folhas PL- do projeto aberto (sem alterar o modelo)
    /// e grava um relatório em local escolhido pelo usuário, fora do repositório.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    public class ComandoInventarioFolhas : IExternalCommand
    {
        private const string TituloDialogo = Identidade.Nome + " — Inventário das folhas PL-";

        public Result Execute(ExternalCommandData dados, ref string mensagem, ElementSet elementos)
        {
            var uiapp = dados?.Application;
            var doc = uiapp?.ActiveUIDocument?.Document;
            if (doc == null)
            {
                TaskDialog.Show(TituloDialogo, "Abra um projeto no Revit antes de gerar o inventário.");
                return Result.Succeeded;
            }
            if (doc.IsFamilyDocument)
            {
                TaskDialog.Show(TituloDialogo, "O arquivo aberto é uma família. Abra um projeto (.rvt) e tente novamente.");
                return Result.Succeeded;
            }

            try
            {
                var relatorio = LeitorInventarioFolhas.Ler(uiapp, doc);
                if (relatorio.TotalFolhasPL == 0)
                {
                    TaskDialog.Show(
                        TituloDialogo,
                        $"Nenhuma folha com número iniciado por \"PL-\" foi encontrada neste projeto (total de folhas no projeto: {relatorio.TotalFolhasNoProjeto}).");
                    return Result.Succeeded;
                }

                var janelaOpcoes = new JanelaSalvarInventario();
                AuxiliarJanelaRevit.ConfigurarJanelaModal(janelaOpcoes, uiapp.MainWindowHandle);
                if (janelaOpcoes.ShowDialog() != true)
                    return Result.Cancelled;

                var ocultarDadosPessoais = janelaOpcoes.OcultarDadosPessoais;
                var relatorioSalvar = ocultarDadosPessoais
                    ? InventarioFolhas.OcultarDadosPessoais(relatorio)
                    : relatorio;

                var dialogo = new SaveFileDialog
                {
                    Title = "Salvar inventário das folhas PL- (escolha uma pasta fora do repositório)",
                    Filter = "Relatório Markdown (*.md)|*.md|Relatório JSON (*.json)|*.json",
                    DefaultExt = ".md",
                    AddExtension = true,
                    InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    FileName = InventarioFolhas.NomeArquivoSugerido(ocultarDadosPessoais ? null : relatorio.TituloProjeto, ".md")
                };

                if (dialogo.ShowDialog() != true)
                    return Result.Cancelled;

                var caminho = dialogo.FileName;
                var ehJson = string.Equals(Path.GetExtension(caminho), ".json", StringComparison.OrdinalIgnoreCase);
                var conteudo = ehJson
                    ? InventarioFolhas.FormatarJson(relatorioSalvar)
                    : InventarioFolhas.FormatarMarkdown(relatorioSalvar);

                File.WriteAllText(caminho, conteudo, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

                var totalVistas = relatorioSalvar.Folhas.Sum(f => f.Vistas.Count);
                var totalTabelas = relatorioSalvar.Folhas.Sum(f => f.Tabelas.Count);
                var gruposNaoLidos = InventarioFolhas.ContarGruposNaoLidos(relatorioSalvar);
                var avisoModificado = relatorioSalvar.Avisos.FirstOrDefault(a => a.Contains("IsModified", StringComparison.OrdinalIgnoreCase));
                var extras = new StringBuilder();
                if (gruposNaoLidos > 0)
                    extras.AppendLine($"Grupos não lidos: {gruposNaoLidos} (veja detalhes no relatório)");
                else
                    extras.AppendLine("Grupos não lidos: 0");
                if (ocultarDadosPessoais)
                    extras.AppendLine("Dados pessoais ocultados com [OCULTO] (textos soltos ainda podem conter nomes).");
                if (!string.IsNullOrWhiteSpace(avisoModificado))
                    extras.AppendLine($"ATENÇÃO: {avisoModificado}");

                TaskDialog.Show(
                    TituloDialogo,
                    $"Inventário gravado com sucesso (sem transações no projeto).\n\n" +
                    $"Folhas PL-: {relatorioSalvar.TotalFolhasPL} (de {relatorioSalvar.TotalFolhasNoProjeto} no projeto)\n" +
                    $"Vistas colocadas: {totalVistas}\n" +
                    $"Tabelas colocadas: {totalTabelas}\n" +
                    $"{extras}\n" +
                    $"Arquivo salvo em:\n{caminho}");

                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                mensagem = ex.Message;
                TaskDialog.Show(TituloDialogo, "Não foi possível gerar o inventário:\n\n" + ex.Message);
                return Result.Failed;
            }
        }
    }

    internal class JanelaSalvarInventario : Window
    {
        private readonly CheckBox _chkOcultar;
        public bool OcultarDadosPessoais => _chkOcultar.IsChecked == true;

        public JanelaSalvarInventario()
        {
            Title = "Salvar inventário — " + Identidade.Nome;
            Width = 480;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            var fundo = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x22, 0x29, 0x33));
            var texto = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xE6, 0xEC, 0xF2));
            var suave = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x9A, 0xA7, 0xB8));
            var azul = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x06, 0x96, 0xD7));
            var borda = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x3F, 0x4B, 0x5C));
            Background = fundo;
            Foreground = texto;

            var root = new StackPanel { Margin = new Thickness(18) };
            root.Children.Add(new TextBlock
            {
                Text = "Opções ao salvar o inventário",
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Foreground = texto
            });

            _chkOcultar = new CheckBox
            {
                Content = "Ocultar dados pessoais",
                IsChecked = true,
                Foreground = texto,
                FontSize = 13,
                Margin = new Thickness(0, 14, 0, 6)
            };
            root.Children.Add(_chkOcultar);

            root.Children.Add(new TextBlock
            {
                Text = "Substitui por [OCULTO] dados de proprietário, cliente, CPF/CNPJ, endereço, autor, responsáveis, CREA/CAU, nome/número/título do projeto e caminhos de arquivo, inclusive quando repetidos em textos, tabelas e selo. Textos soltos ainda podem conter nomes.",
                TextWrapping = TextWrapping.Wrap,
                Foreground = suave,
                FontSize = 12,
                Margin = new Thickness(22, 0, 0, 16)
            });

            var botoes = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var btnCancelar = new Button
            {
                Content = "Cancelar",
                Width = 96,
                Height = 30,
                Margin = new Thickness(0, 0, 8, 0),
                Background = fundo,
                Foreground = texto,
                BorderBrush = borda,
                IsCancel = true
            };
            var btnContinuar = new Button
            {
                Content = "Escolher arquivo…",
                Width = 140,
                Height = 30,
                Background = azul,
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                FontWeight = FontWeights.SemiBold,
                IsDefault = true
            };
            btnContinuar.Click += (s, e) => { DialogResult = true; Close(); };
            botoes.Children.Add(btnCancelar);
            botoes.Children.Add(btnContinuar);
            root.Children.Add(botoes);

            Content = root;
        }
    }

    /// <summary>Leitor somente leitura da API do Revit para o inventário do Passo 0.</summary>
    internal static class LeitorInventarioFolhas
    {
        private const int MaxExemplos = 15;
        private const int MaxLinhasAmostraTabela = 15;
        private const int MaxColunasAmostraTabela = 12;
        private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

        public static RelatorioInventario Ler(UIApplication uiapp, Document doc)
        {
            var modificadoAntes = doc.IsModified;
            var todasFolhas = new FilteredElementCollector(doc)
                .OfClass(typeof(ViewSheet))
                .Cast<ViewSheet>()
                .Where(f => !f.IsTemplate)
                .ToList();

            var folhasPl = todasFolhas
                .Where(f => InventarioFolhas.EhFolhaProjetoLegal(f.SheetNumber))
                .ToList();

            var relatorio = new RelatorioInventario
            {
                TituloProjeto = doc.Title ?? "",
                VersaoRevit = $"{uiapp.Application.VersionName} ({uiapp.Application.VersionNumber} / {uiapp.Application.VersionBuild})",
                GeradoEm = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss", Br),
                TotalFolhasNoProjeto = todasFolhas.Count,
                TotalFolhasPL = folhasPl.Count,
                TemEstudoViabilidadeGravado = EstudoGravado.Ler(doc) != null
            };

            if (doc.ProjectInformation != null)
            {
                relatorio.ParametrosProjeto = LerParametros(doc, doc.ProjectInformation, incluirVaziosPersonalizados: true);
            }

            var cacheTextosSelo = new Dictionary<string, (List<string> Textos, string Aviso)>(StringComparer.Ordinal);
            foreach (var sheet in folhasPl)
            {
                relatorio.Folhas.Add(LerFolha(doc, sheet, cacheTextosSelo));
            }

            relatorio.Folhas = InventarioFolhas.OrdenarFolhas(relatorio.Folhas);
            var modificadoDepois = doc.IsModified;
            if (!modificadoAntes && modificadoDepois)
                relatorio.Avisos.Add("O documento foi marcado como modificado (doc.IsModified mudou de false para true) durante a leitura; feche sem salvar se não desejar manter alterações.");
            return relatorio;
        }

        private static FolhaInventario LerFolha(Document doc, ViewSheet sheet, Dictionary<string, (List<string> Textos, string Aviso)> cacheTextosSelo)
        {
            var folha = new FolhaInventario
            {
                Id = sheet.Id.ToString(),
                Numero = sheet.SheetNumber ?? "",
                Nome = sheet.Name ?? "",
                Placeholder = sheet.IsPlaceholder,
                EscalaFolha = LerParametroTexto(sheet, BuiltInParameter.SHEET_SCALE),
                DataEmissao = LerParametroTexto(sheet, BuiltInParameter.SHEET_ISSUE_DATE),
                RevisaoAtual = LerParametroTexto(sheet, BuiltInParameter.SHEET_CURRENT_REVISION),
                ParametrosFolha = LerParametros(doc, sheet, incluirVaziosPersonalizados: true)
            };

            if (sheet.IsPlaceholder)
            {
                folha.Avisos.Add("Folha de marcador de posição (placeholder): sem vistas nem elementos gráficos colocados.");
                return folha;
            }

            // Selos (TitleBlocks) na folha
            try
            {
                var selos = new FilteredElementCollector(doc, sheet.Id)
                    .OfCategory(BuiltInCategory.OST_TitleBlocks)
                    .WhereElementIsNotElementType()
                    .ToElements();

                foreach (var el in selos)
                {
                    var fi = el as FamilyInstance;
                    var selo = new SeloInventario
                    {
                        Id = el.Id.ToString(),
                        Familia = fi?.Symbol?.FamilyName ?? "",
                        Tipo = fi?.Symbol?.Name ?? el.Name ?? "",
                        LimitesMm = CaixaElementoMm(el, sheet),
                        ParametrosInstancia = LerParametros(doc, el, incluirVaziosPersonalizados: true)
                    };
                    if (fi?.Symbol != null)
                    {
                        selo.ParametrosTipo = LerParametros(doc, fi.Symbol, incluirVaziosPersonalizados: false);
                        var (textosFixos, avisoFixos) = LerTextosFixosFamiliaSelo(doc, fi.Symbol.Family, cacheTextosSelo);
                        selo.TextosFixosFamilia = textosFixos;
                        selo.AvisoTextosFixos = avisoFixos;
                        selo.AvisoRotulos = "a API do Revit não expõe os parâmetros vinculados aos rótulos (labels) internos da família do selo.";
                    }
                    else
                    {
                        selo.AvisoTextosFixos = "Selo não é uma instância de família (FamilyInstance); textos fixos internos indisponíveis.";
                    }
                    folha.Selos.Add(selo);
                }
            }
            catch (Exception ex)
            {
                folha.Avisos.Add($"Erro ao ler selos: {ex.Message}");
            }

            // Revisões na folha
            try
            {
                foreach (var revId in sheet.GetAllRevisionIds())
                {
                    if (doc.GetElement(revId) is Revision rev)
                    {
                        folha.Revisoes.Add(new RevisaoInventario
                        {
                            Sequencia = rev.SequenceNumber,
                            Numero = rev.RevisionNumber ?? "",
                            Data = rev.RevisionDate ?? "",
                            Descricao = rev.Description ?? "",
                            Emitida = rev.Issued
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                folha.Avisos.Add($"Erro ao ler revisões: {ex.Message}");
            }

            // Tabelas (Schedules) colocadas na folha
            try
            {
                var tabelas = new FilteredElementCollector(doc, sheet.Id)
                    .OfClass(typeof(ScheduleSheetInstance))
                    .Cast<ScheduleSheetInstance>()
                    .ToList();

                foreach (var inst in tabelas)
                {
                    folha.Tabelas.Add(LerTabela(doc, inst));
                }
            }
            catch (Exception ex)
            {
                folha.Avisos.Add($"Erro ao ler tabelas na folha: {ex.Message}");
            }

            // Elementos diretamente na folha (fora das viewports)
            try
            {
                folha.ElementosNaFolha = LerConteudoVista(doc, sheet, incluirEspaciaisENiveis: false);
            }
            catch (Exception ex)
            {
                folha.Avisos.Add($"Erro ao ler elementos diretamente na folha: {ex.Message}");
            }

            // Vistas colocadas na folha (Viewports)
            try
            {
                var viewportIds = sheet.GetAllViewports();
                foreach (var vpId in viewportIds)
                {
                    if (doc.GetElement(vpId) is Viewport vp)
                    {
                        folha.Vistas.Add(LerViewport(doc, vp));
                    }
                }
            }
            catch (Exception ex)
            {
                folha.Avisos.Add($"Erro ao ler vistas da folha: {ex.Message}");
            }

            return folha;
        }

        private static TabelaInventario LerTabela(Document doc, ScheduleSheetInstance inst)
        {
            var vs = doc.GetElement(inst.ScheduleId) as ViewSchedule;
            var tab = new TabelaInventario
            {
                Id = inst.Id.ToString(),
                Nome = vs?.Name ?? inst.Name ?? "(sem nome)",
                EhTabelaRevisaoSelo = inst.IsTitleblockRevisionSchedule,
                PosicaoMm = PontoParaMm(inst.Point)
            };

            if (vs == null) return tab;

            try
            {
                var tableData = vs.GetTableData();
                if (tableData == null) return tab;

                var cab = tableData.GetSectionData(SectionType.Header);
                if (cab != null)
                {
                    tab.LinhasCabecalho = cab.NumberOfRows;
                    tab.ColunasCabecalho = cab.NumberOfColumns;
                    if (!inst.IsTitleblockRevisionSchedule)
                        tab.AmostraCabecalho = LerAmostraSecao(vs, SectionType.Header, cab, maxLinhas: 5, maxColunas: MaxColunasAmostraTabela);
                }

                var corpo = tableData.GetSectionData(SectionType.Body);
                if (corpo != null)
                {
                    tab.LinhasCorpo = corpo.NumberOfRows;
                    tab.ColunasCorpo = corpo.NumberOfColumns;
                    if (!inst.IsTitleblockRevisionSchedule)
                        tab.AmostraCorpo = LerAmostraSecao(vs, SectionType.Body, corpo, maxLinhas: MaxLinhasAmostraTabela, maxColunas: MaxColunasAmostraTabela);
                }
            }
            catch (Exception ex)
            {
                tab.Aviso = $"Erro ao ler conteúdo da tabela: {ex.Message}";
            }

            return tab;
        }

        private static List<List<string>> LerAmostraSecao(ViewSchedule vs, SectionType secao, TableSectionData dados, int maxLinhas, int maxColunas)
        {
            var resultado = new List<List<string>>();
            if (dados.NumberOfRows <= 0 || dados.NumberOfColumns <= 0) return resultado;

            var fimLinha = Math.Min(dados.LastRowNumber, dados.FirstRowNumber + maxLinhas - 1);
            var fimCol = Math.Min(dados.LastColumnNumber, dados.FirstColumnNumber + maxColunas - 1);

            for (var r = dados.FirstRowNumber; r <= fimLinha; r++)
            {
                var linha = new List<string>();
                var algumTexto = false;
                for (var c = dados.FirstColumnNumber; c <= fimCol; c++)
                {
                    var celula = "";
                    try { celula = vs.GetCellText(secao, r, c) ?? ""; } catch { }
                    if (!string.IsNullOrWhiteSpace(celula)) algumTexto = true;
                    linha.Add(celula.Trim());
                }
                if (algumTexto) resultado.Add(linha);
            }
            return resultado;
        }

        private static VistaInventario LerViewport(Document doc, Viewport vp)
        {
            var view = doc.GetElement(vp.ViewId) as View;
            var vista = new VistaInventario
            {
                ViewportId = vp.Id.ToString(),
                VistaId = vp.ViewId.ToString(),
                TipoViewport = NomeTipoElemento(doc, vp),
                Rotacao = vp.Rotation.ToString(),
                CentroMm = PontoParaMm(vp.GetBoxCenter()),
                LimitesMm = ContornoParaMm(vp.GetBoxOutline())
            };

            if (view == null)
            {
                vista.Avisos.Add("Vista referenciada pelo viewport não foi encontrada no documento.");
                return vista;
            }

            vista.Tipo = view.ViewType.ToString();
            vista.Nome = view.Name ?? "";
            vista.TituloNaFolha = LerParametroTexto(view, BuiltInParameter.VIEW_DESCRIPTION);
            vista.Escala = view.Scale;
            vista.RecorteAtivo = view.CropBoxActive;

            if (view.GenLevel != null)
            {
                vista.Nivel = view.GenLevel.Name ?? "";
                vista.CotaNivelM = Math.Round(Metros(view.GenLevel.ProjectElevation), 3);
            }

            if (view.IsTemplate)
            {
                vista.Avisos.Add("Vista marcada como modelo de vista (template); conteúdo ignorado.");
                return vista;
            }

            try
            {
                vista.Conteudo = LerConteudoVista(doc, view, incluirEspaciaisENiveis: true);
            }
            catch (Exception ex)
            {
                vista.Avisos.Add($"Não foi possível listar elementos visíveis nesta vista: {ex.Message}");
            }

            return vista;
        }

        private static void LerGrupoIsolado(GrupoContagemInventario grupo, Action acao)
        {
            try
            {
                acao();
            }
            catch (Exception ex)
            {
                grupo.Total = null;
                grupo.PorTipo = null;
                grupo.Exemplos = null;
                grupo.NaoLido = $"não lido: {ex.Message}";
            }
        }

        private static void LerCotasIsolado(CotasInventario cotas, Action acao)
        {
            try
            {
                acao();
            }
            catch (Exception ex)
            {
                cotas.TotalLinearesOuAngulares = null;
                cotas.TotalSegmentos = null;
                cotas.ComTextoSubstituido = null;
                cotas.ComTextoVazio = null;
                cotas.TotalCotasPonto = null;
                cotas.Exemplos = null;
                cotas.ExemplosCotasPonto = null;
                cotas.NaoLido = $"não lido: {ex.Message}";
            }
        }

        private static ConteudoElementosInventario LerConteudoVista(Document doc, View view, bool incluirEspaciaisENiveis)
        {
            var c = new ConteudoElementosInventario();

            // 1. Textos (TextNote): todos os textos distintos, completos, sem limite de 15 nem corte de tamanho.
            LerGrupoIsolado(c.Textos, () =>
            {
                var textos = new FilteredElementCollector(doc, view.Id)
                    .OfClass(typeof(TextNote))
                    .Cast<TextNote>()
                    .ToList();
                PreencherGrupo(
                    c.Textos,
                    textos,
                    t => t.TextNoteType?.Name ?? NomeTipoElemento(doc, t),
                    t => $"[{t.TextNoteType?.Name ?? "Texto"}] {InventarioFolhas.ResumirTexto(t.Text, 0)}",
                    limiteExemplos: null,
                    limiteCaracteres: 0);
            });

            // 2. Identificadores (IndependentTag + SpatialElementTag)
            LerGrupoIsolado(c.Identificadores, () =>
            {
                var tagsIndep = new FilteredElementCollector(doc, view.Id)
                    .OfClass(typeof(IndependentTag))
                    .Cast<IndependentTag>()
                    .ToList();
                var tagsEspaciais = new FilteredElementCollector(doc, view.Id)
                    .OfClass(typeof(SpatialElementTag))
                    .Cast<SpatialElementTag>()
                    .ToList();

                var todosTags = new List<(string Tipo, string Exemplo)>();
                foreach (var tag in tagsIndep)
                {
                    var cat = tag.Category?.Name ?? "Identificador";
                    var tipo = NomeTipoElemento(doc, tag);
                    var chave = string.IsNullOrWhiteSpace(tipo) ? cat : $"{cat} ({tipo})";
                    var textoTag = LerTextoTagIndependente(tag);
                    todosTags.Add((chave, $"[{chave}] {textoTag}"));
                }
                foreach (var tag in tagsEspaciais)
                {
                    var cat = tag.Category?.Name ?? tag.GetType().Name;
                    var tipo = NomeTipoElemento(doc, tag);
                    var chave = string.IsNullOrWhiteSpace(tipo) ? cat : $"{cat} ({tipo})";
                    var textoTag = LerTextoTagEspacial(tag);
                    todosTags.Add((chave, $"[{chave}] {textoTag}"));
                }
                PreencherGrupoTuplas(c.Identificadores, todosTags);
            });

            // 3. Cotas (Dimension e SpotDimension)
            LerCotasIsolado(c.Cotas, () =>
            {
                var dimensoes = new FilteredElementCollector(doc, view.Id)
                    .OfClass(typeof(Dimension))
                    .Cast<Dimension>()
                    .ToList();
                LerCotas(doc, dimensoes, c.Cotas);
            });

            // 4. Portas, Janelas, Escadas, Ambientes, Áreas e Níveis (em vistas colocadas)
            if (incluirEspaciaisENiveis)
            {
                LerGrupoIsolado(c.Portas, () =>
                {
                    var portas = new FilteredElementCollector(doc, view.Id)
                        .OfCategory(BuiltInCategory.OST_Doors)
                        .WhereElementIsNotElementType()
                        .ToElements();
                    PreencherGrupo(
                        c.Portas,
                        portas,
                        p => NomeTipoElemento(doc, p),
                        p => DescreverEsquadria(doc, p, ehPorta: true));
                });

                LerGrupoIsolado(c.Janelas, () =>
                {
                    var janelas = new FilteredElementCollector(doc, view.Id)
                        .OfCategory(BuiltInCategory.OST_Windows)
                        .WhereElementIsNotElementType()
                        .ToElements();
                    PreencherGrupo(
                        c.Janelas,
                        janelas,
                        j => NomeTipoElemento(doc, j),
                        j => DescreverEsquadria(doc, j, ehPorta: false));
                });

                LerGrupoIsolado(c.Escadas, () =>
                {
                    var escadas = new FilteredElementCollector(doc, view.Id)
                        .OfCategory(BuiltInCategory.OST_Stairs)
                        .WhereElementIsNotElementType()
                        .ToElements();
                    PreencherGrupo(
                        c.Escadas,
                        escadas,
                        e => NomeTipoElemento(doc, e),
                        e => DescreverEscada(doc, e));
                });

                LerGrupoIsolado(c.Ambientes, () =>
                {
                    var ambientes = new FilteredElementCollector(doc, view.Id)
                        .OfCategory(BuiltInCategory.OST_Rooms)
                        .WhereElementIsNotElementType()
                        .OfType<Room>()
                        .ToList();
                    PreencherGrupo(
                        c.Ambientes,
                        ambientes,
                        r => r.Level?.Name ?? "(sem nível)",
                        r =>
                        {
                            var nome = LerParametroTexto(r, BuiltInParameter.ROOM_NAME);
                            if (string.IsNullOrWhiteSpace(nome)) nome = r.Name ?? "";
                            var area = MetrosQuadrados(r.Area);
                            var nivel = r.Level?.Name ?? "—";
                            return string.Format(Br, "{0} — {1} | A={2:0.00} m² | Nível: {3}", r.Number ?? "", nome, area, nivel);
                        });
                });

                LerGrupoIsolado(c.Areas, () =>
                {
                    var areas = new FilteredElementCollector(doc, view.Id)
                        .OfCategory(BuiltInCategory.OST_Areas)
                        .WhereElementIsNotElementType()
                        .OfType<Area>()
                        .ToList();
                    PreencherGrupo(
                        c.Areas,
                        areas,
                        a => a.AreaScheme?.Name ?? "(sem esquema)",
                        a =>
                        {
                            var nome = LerParametroTexto(a, BuiltInParameter.ROOM_NAME);
                            if (string.IsNullOrWhiteSpace(nome)) nome = a.Name ?? "";
                            var area = MetrosQuadrados(a.Area);
                            var esquema = a.AreaScheme?.Name ?? "—";
                            return string.Format(Br, "{0} — {1} | A={2:0.00} m² | Esquema: {3}", a.Number ?? "", nome, area, esquema);
                        });
                });

                LerGrupoIsolado(c.Niveis, () =>
                {
                    var niveis = new FilteredElementCollector(doc, view.Id)
                        .OfClass(typeof(Level))
                        .Cast<Level>()
                        .OrderBy(n => n.ProjectElevation)
                        .ToList();
                    PreencherGrupo(
                        c.Niveis,
                        niveis,
                        n => NomeTipoElemento(doc, n),
                        n => string.Format(Br, "{0} ({1:0.###} m)", n.Name ?? "", Metros(n.ProjectElevation)));
                });
            }

            // 5. Imagens e PDFs (ImageInstance)
            LerGrupoIsolado(c.ImagensEPdfs, () =>
            {
                var imagens = new FilteredElementCollector(doc, view.Id)
                    .OfClass(typeof(ImageInstance))
                    .Cast<ImageInstance>()
                    .ToList();
                var listaImagens = new List<(string Tipo, string Exemplo)>();
                foreach (var img in imagens)
                {
                    var imgType = doc.GetElement(img.GetTypeId()) as ImageType;
                    var caminho = imgType?.Path ?? "";
                    var nome = imgType?.Name ?? img.Name ?? "(sem nome)";
                    var ehPdf = caminho.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)
                                || nome.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)
                                || (imgType != null && imgType.PageNumber > 0);
                    var origem = imgType != null ? imgType.Source.ToString() : "Desconhecida";
                    var categoria = $"{(ehPdf ? "PDF" : "Imagem")} ({origem})";
                    var arquivo = string.IsNullOrWhiteSpace(caminho) ? "(sem caminho)" : Path.GetFileName(caminho);
                    var pagina = ehPdf && imgType != null && imgType.PageNumber > 0 ? $" | pág. {imgType.PageNumber}" : "";
                    listaImagens.Add((categoria, $"[{categoria}] {nome} | arquivo: {arquivo}{pagina}"));
                }
                PreencherGrupoTuplas(c.ImagensEPdfs, listaImagens);
            });

            // 6. Vínculos / Importações DWG (ImportInstance)
            LerGrupoIsolado(c.VinculosDwg, () =>
            {
                var dwgs = new FilteredElementCollector(doc, view.Id)
                    .OfClass(typeof(ImportInstance))
                    .Cast<ImportInstance>()
                    .ToList();
                var listaDwgs = new List<(string Tipo, string Exemplo)>();
                foreach (var imp in dwgs)
                {
                    var modo = imp.IsLinked ? "Vínculo DWG/CAD" : "Importação DWG/CAD";
                    var linkType = doc.GetElement(imp.GetTypeId()) as CADLinkType;
                    var nome = linkType?.Name ?? imp.Category?.Name ?? imp.Name ?? "(sem nome)";
                    var infoExterno = "";
                    if (linkType != null)
                    {
                        try
                        {
                            if (linkType.IsExternalFileReference())
                            {
                                var extRef = linkType.GetExternalFileReference();
                                if (extRef != null)
                                {
                                    var visivel = ModelPathUtils.ConvertModelPathToUserVisiblePath(extRef.GetPath());
                                    var arquivo = string.IsNullOrWhiteSpace(visivel) ? "" : Path.GetFileName(visivel);
                                    infoExterno = $" | arquivo: {arquivo} ({extRef.GetLinkedFileStatus()})";
                                }
                            }
                        }
                        catch { }
                    }
                    listaDwgs.Add((modo, $"[{modo}] {nome}{infoExterno}"));
                }
                PreencherGrupoTuplas(c.VinculosDwg, listaDwgs);
            });

            // 6b. Vínculos do Revit (RVT) visíveis
            LerGrupoIsolado(c.VinculosRvt, () =>
            {
                var rvts = new FilteredElementCollector(doc, view.Id)
                    .OfClass(typeof(RevitLinkInstance))
                    .Cast<RevitLinkInstance>()
                    .ToList();
                var listaRvts = new List<(string Tipo, string Exemplo)>();
                foreach (var rvt in rvts)
                {
                    var linkTypeId = rvt.GetTypeId();
                    var linkType = linkTypeId != null && linkTypeId != ElementId.InvalidElementId
                        ? doc.GetElement(linkTypeId) as RevitLinkType
                        : null;
                    var nome = linkType?.Name ?? rvt.Name ?? "(sem nome)";
                    var carregado = (linkTypeId != null && linkTypeId != ElementId.InvalidElementId && RevitLinkType.IsLoaded(doc, linkTypeId))
                                    || rvt.GetLinkDocument() != null;
                    var status = linkType != null ? linkType.GetLinkedFileStatus().ToString() : (carregado ? "Loaded" : "Unloaded");
                    var chaveTipo = carregado ? "Carregado" : $"Não carregado ({status})";
                    listaRvts.Add((chaveTipo, $"{nome} | carregado: {(carregado ? "Sim" : "Não")} ({status})"));
                }
                PreencherGrupoTuplas(c.VinculosRvt, listaRvts);
            });

            // 7. Símbolos de anotação (AnnotationSymbol é subclasse de FamilyInstance no modelo nativo)
            LerGrupoIsolado(c.SimbolosAnotacao, () =>
            {
                var simbolos = new FilteredElementCollector(doc, view.Id)
                    .OfClass(typeof(FamilyInstance))
                    .OfType<AnnotationSymbol>()
                    .ToList();
                PreencherGrupo(
                    c.SimbolosAnotacao,
                    simbolos,
                    s => NomeTipoElemento(doc, s),
                    s =>
                    {
                        var nomeTipo = NomeTipoElemento(doc, s);
                        var textosParam = LerParametros(doc, s, incluirVaziosPersonalizados: false)
                            .Where(p => !p.Vazio && p.TipoArmazenamento == nameof(StorageType.String))
                            .Take(3)
                            .Select(p => $"{p.Nome}={InventarioFolhas.ResumirTexto(p.Valor, 40)}")
                            .ToList();
                        return textosParam.Count > 0 ? $"{nomeTipo} ({string.Join("; ", textosParam)})" : nomeTipo;
                    });
            });

            // 8. Marcas de corte / elevação / chamada visíveis na vista
            if (incluirEspaciaisENiveis)
            {
                LerGrupoIsolado(c.MarcasVista, () =>
                {
                    var viewers = new FilteredElementCollector(doc, view.Id)
                        .OfCategory(BuiltInCategory.OST_Viewers)
                        .WhereElementIsNotElementType()
                        .ToElements();
                    PreencherGrupo(
                        c.MarcasVista,
                        viewers,
                        v => LerParametroTexto(v, BuiltInParameter.ELEM_FAMILY_AND_TYPE_PARAM) is string ft && !string.IsNullOrWhiteSpace(ft) ? ft : (v.Category?.Name ?? "Marca"),
                        v =>
                        {
                            var folhaDest = LerParametroTexto(v, BuiltInParameter.VIEWER_SHEET_NUMBER);
                            var detDest = LerParametroTexto(v, BuiltInParameter.VIEWER_DETAIL_NUMBER);
                            var destino = string.IsNullOrWhiteSpace(folhaDest) ? "sem folha" : $"folha {folhaDest}, det. {detDest}";
                            return $"{v.Name} ({destino})";
                        });
                });
            }

            return c;
        }

        private static void LerCotas(Document doc, List<Dimension> dimensoes, CotasInventario destino)
        {
            foreach (var dim in dimensoes)
            {
                if (dim is SpotDimension spot)
                {
                    destino.TotalCotasPonto++;
                    if (destino.ExemplosCotasPonto.Count < MaxExemplos)
                    {
                        destino.ExemplosCotasPonto.Add(DescreverSpotDimension(doc, spot));
                    }
                    continue;
                }

                destino.TotalLinearesOuAngulares++;
                var tipo = dim.DimensionType?.Name ?? NomeTipoElemento(doc, dim);
                var qtdSeg = dim.NumberOfSegments;

                if (qtdSeg > 0 && dim.Segments != null)
                {
                    var partes = new List<string>();
                    foreach (DimensionSegment seg in dim.Segments)
                    {
                        destino.TotalSegmentos++;
                        RegistrarOverride(seg.ValueOverride, destino);
                        partes.Add(DescreverValorCota(seg.ValueString, seg.Value, seg.ValueOverride, seg.Prefix, seg.Suffix, seg.Above, seg.Below));
                    }
                    if (destino.Exemplos.Count < MaxExemplos)
                    {
                        destino.Exemplos.Add($"[{tipo}] ({qtdSeg} seg.): {string.Join(" | ", partes.Take(6))}{(partes.Count > 6 ? " | …" : "")}");
                    }
                }
                else
                {
                    destino.TotalSegmentos++;
                    RegistrarOverride(dim.ValueOverride, destino);
                    if (destino.Exemplos.Count < MaxExemplos)
                    {
                        var desc = DescreverValorCota(dim.ValueString, dim.Value, dim.ValueOverride, dim.Prefix, dim.Suffix, dim.Above, dim.Below);
                        destino.Exemplos.Add($"[{tipo}] {desc}");
                    }
                }
            }
        }

        private static void RegistrarOverride(string valorOverride, CotasInventario destino)
        {
            if (valorOverride == null || valorOverride.Length == 0) return;
            if (string.IsNullOrWhiteSpace(valorOverride)) destino.ComTextoVazio++;
            else destino.ComTextoSubstituido++;
        }

        private static string DescreverValorCota(string valueString, double? valorInterno, string valueOverride, string prefix, string suffix, string above, string below)
        {
            var texto = !string.IsNullOrWhiteSpace(valueString)
                ? valueString
                : (valorInterno.HasValue ? string.Format(Br, "{0:0.###} m", Metros(valorInterno.Value)) : "(sem valor)");

            var extras = new List<string>();
            if (!string.IsNullOrEmpty(valueOverride))
            {
                extras.Add(string.IsNullOrWhiteSpace(valueOverride)
                    ? "override=(espaços)"
                    : $"override=\"{valueOverride}\"");
            }
            if (!string.IsNullOrWhiteSpace(prefix)) extras.Add($"pre=\"{prefix}\"");
            if (!string.IsNullOrWhiteSpace(suffix)) extras.Add($"suf=\"{suffix}\"");
            if (!string.IsNullOrWhiteSpace(above)) extras.Add($"acima=\"{above}\"");
            if (!string.IsNullOrWhiteSpace(below)) extras.Add($"abaixo=\"{below}\"");

            return extras.Count > 0 ? $"{texto} ({string.Join(", ", extras)})" : texto;
        }

        private static string DescreverSpotDimension(Document doc, SpotDimension spot)
        {
            var tipo = spot.SpotDimensionType?.Name ?? NomeTipoElemento(doc, spot);
            var partes = new List<string>();

            var vUnico = LerParametroTexto(spot, BuiltInParameter.SPOT_ELEV_SINGLE_OR_UPPER_VALUE);
            var vInf = LerParametroTexto(spot, BuiltInParameter.SPOT_ELEV_LOWER_VALUE);
            var vTopo = LerParametroTexto(spot, BuiltInParameter.SPOT_ELEV_TOP_VALUE);
            var vBase = LerParametroTexto(spot, BuiltInParameter.SPOT_ELEV_BOT_VALUE);
            var pre = LerParametroTexto(spot, BuiltInParameter.SPOT_ELEV_SINGLE_OR_UPPER_PREFIX);
            var suf = LerParametroTexto(spot, BuiltInParameter.SPOT_ELEV_SINGLE_OR_UPPER_SUFFIX);

            if (!string.IsNullOrWhiteSpace(vUnico)) partes.Add($"elev={vUnico}");
            if (!string.IsNullOrWhiteSpace(vInf)) partes.Add($"inf={vInf}");
            if (!string.IsNullOrWhiteSpace(vTopo)) partes.Add($"topo={vTopo}");
            if (!string.IsNullOrWhiteSpace(vBase)) partes.Add($"base={vBase}");
            if (!string.IsNullOrWhiteSpace(pre)) partes.Add($"pre=\"{pre}\"");
            if (!string.IsNullOrWhiteSpace(suf)) partes.Add($"suf=\"{suf}\"");

            try
            {
                if (spot.Origin != null)
                    partes.Add(string.Format(Br, "Z={0:0.###} m", Metros(spot.Origin.Z)));
            }
            catch { }

            return partes.Count > 0 ? $"[{tipo}] {string.Join(", ", partes)}" : $"[{tipo}]";
        }

        private static string LerTextoTagIndependente(IndependentTag tag)
        {
            try
            {
                if (!tag.HasTagText()) return "(sem texto de tag)";
                var txt = tag.TagText;
                return string.IsNullOrWhiteSpace(txt) ? "(vazio)" : InventarioFolhas.ResumirTexto(txt);
            }
            catch
            {
                return "(texto indisponível na API)";
            }
        }

        private static string LerTextoTagEspacial(SpatialElementTag tag)
        {
            if (tag.IsOrphaned) return "(órfão)";
            var partes = new List<string>();
            try
            {
                var txt = tag.TagText;
                if (!string.IsNullOrWhiteSpace(txt)) partes.Add(InventarioFolhas.ResumirTexto(txt));
            }
            catch { }

            if (tag is RoomTag rt && rt.Room != null)
            {
                var nome = LerParametroTexto(rt.Room, BuiltInParameter.ROOM_NAME);
                if (string.IsNullOrWhiteSpace(nome)) nome = rt.Room.Name ?? "";
                partes.Add(string.Format(Br, "Room: {0} {1} ({2:0.00} m²)", rt.Room.Number ?? "", nome, MetrosQuadrados(rt.Room.Area)));
            }
            else if (tag is AreaTag at && at.Area != null)
            {
                var nome = LerParametroTexto(at.Area, BuiltInParameter.ROOM_NAME);
                if (string.IsNullOrWhiteSpace(nome)) nome = at.Area.Name ?? "";
                partes.Add(string.Format(Br, "Area: {0} {1} ({2:0.00} m²)", at.Area.Number ?? "", nome, MetrosQuadrados(at.Area.Area)));
            }

            return partes.Count > 0 ? string.Join(" | ", partes) : "(vazio)";
        }

        private static List<ParametroInventario> LerParametros(Document doc, Element el, bool incluirVaziosPersonalizados)
        {
            var resultado = new List<ParametroInventario>();
            var vistos = new HashSet<string>(StringComparer.Ordinal);

            var ordenados = new List<Parameter>();
            try { ordenados.AddRange(el.GetOrderedParameters()); } catch { }
            try
            {
                foreach (Parameter p in el.Parameters)
                {
                    if (p != null && p.IsShared) ordenados.Add(p);
                }
            }
            catch { }

            foreach (var p in ordenados)
            {
                if (p?.Definition == null) continue;
                var nome = p.Definition.Name ?? "";
                var chave = $"{nome}|{p.Id}";
                if (!vistos.Add(chave)) continue;

                var origem = DescreverOrigemParametro(p, out var ehPersonalizado);
                var valor = ExtrairValorParametro(doc, p, out var vazio);

                if (vazio && !(incluirVaziosPersonalizados && ehPersonalizado)) continue;

                resultado.Add(new ParametroInventario
                {
                    Nome = nome,
                    Origem = origem,
                    TipoArmazenamento = p.StorageType.ToString(),
                    Valor = valor,
                    Vazio = vazio
                });
            }

            return resultado;
        }

        private static string DescreverOrigemParametro(Parameter p, out bool ehPersonalizado)
        {
            if (p.IsShared)
            {
                ehPersonalizado = true;
                return $"Compartilhado ({p.GUID})";
            }
            if (p.Definition is InternalDefinition def && def.BuiltInParameter != BuiltInParameter.INVALID)
            {
                ehPersonalizado = false;
                return $"BuiltIn ({def.BuiltInParameter})";
            }
            ehPersonalizado = true;
            return "Projeto/Família";
        }

        private static string ExtrairValorParametro(Document doc, Parameter p, out bool vazio)
        {
            vazio = true;
            if (!p.HasValue) return "";

            switch (p.StorageType)
            {
                case StorageType.String:
                    var s = p.AsString();
                    vazio = string.IsNullOrWhiteSpace(s);
                    return s ?? "";
                case StorageType.ElementId:
                    var eid = p.AsElementId();
                    if (eid == null || eid == ElementId.InvalidElementId) return "";
                    var vs = p.AsValueString();
                    if (!string.IsNullOrWhiteSpace(vs)) { vazio = false; return vs; }
                    var alvo = doc.GetElement(eid);
                    var nomeAlvo = alvo?.Name ?? eid.ToString();
                    vazio = string.IsNullOrWhiteSpace(nomeAlvo);
                    return nomeAlvo;
                case StorageType.Double:
                    var vd = p.AsValueString();
                    if (!string.IsNullOrWhiteSpace(vd)) { vazio = false; return vd; }
                    vazio = false;
                    return p.AsDouble().ToString("0.####", Br);
                case StorageType.Integer:
                    var vi = p.AsValueString();
                    if (!string.IsNullOrWhiteSpace(vi)) { vazio = false; return vi; }
                    vazio = false;
                    return p.AsInteger().ToString(Br);
                default:
                    return "";
            }
        }

        private static string LerParametroTexto(Element el, BuiltInParameter bip)
        {
            try
            {
                var p = el.get_Parameter(bip);
                if (p == null || !p.HasValue) return "";
                return p.StorageType == StorageType.String
                    ? (p.AsString() ?? "")
                    : (p.AsValueString() ?? "");
            }
            catch
            {
                return "";
            }
        }

        private static string NomeTipoElemento(Document doc, Element el)
        {
            if (el == null) return "";
            var tipoId = el.GetTypeId();
            if (tipoId != null && tipoId != ElementId.InvalidElementId)
            {
                var tipo = doc.GetElement(tipoId);
                if (tipo is FamilySymbol fs)
                    return string.IsNullOrWhiteSpace(fs.FamilyName) ? fs.Name : $"{fs.FamilyName}: {fs.Name}";
                if (tipo is ElementType et)
                    return string.IsNullOrWhiteSpace(et.FamilyName) ? et.Name : $"{et.FamilyName}: {et.Name}";
                if (tipo != null)
                    return tipo.Name ?? "";
            }
            return el.Name ?? "";
        }

        private static (List<string> Textos, string Aviso) LerTextosFixosFamiliaSelo(
            Document doc,
            Family familia,
            Dictionary<string, (List<string> Textos, string Aviso)> cache)
        {
            if (familia == null)
                return (new List<string>(), "Família do selo indisponível.");

            var chave = familia.Id.ToString();
            if (cache.TryGetValue(chave, out var existente))
                return (new List<string>(existente.Textos), existente.Aviso);

            if (familia.IsInPlace || !familia.IsEditable)
            {
                var res = (new List<string>(), "A família do selo não é editável ou é modelada no local; textos fixos internos não puderam ser lidos.");
                cache[chave] = res;
                return (new List<string>(), res.Item2);
            }

            if (doc.IsReadOnly)
            {
                var res = (new List<string>(), "Projeto aberto somente para leitura (doc.IsReadOnly); a API do Revit não permite chamar Document.EditFamily nesse estado.");
                cache[chave] = res;
                return (new List<string>(), res.Item2);
            }

            if (doc.IsModifiable)
            {
                var res = (new List<string>(), "Documento com transação aberta (doc.IsModifiable); Document.EditFamily não pode ser chamado.");
                cache[chave] = res;
                return (new List<string>(), res.Item2);
            }

            Document famDoc = null;
            try
            {
                // Cria uma cópia independente em memória da família (sem transação e sem alterar o projeto) e fecha sem salvar.
                famDoc = doc.EditFamily(familia);
                if (famDoc == null)
                {
                    var res = (new List<string>(), "Document.EditFamily retornou nulo para esta família de selo.");
                    cache[chave] = res;
                    return (new List<string>(), res.Item2);
                }

                var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var textos = new List<string>();
                var notas = new FilteredElementCollector(famDoc)
                    .OfClass(typeof(TextNote))
                    .Cast<TextNote>()
                    .ToList();

                foreach (var nota in notas)
                {
                    var txt = InventarioFolhas.ResumirTexto(nota.Text, 0);
                    if (string.IsNullOrWhiteSpace(txt)) continue;
                    if (vistos.Add(txt)) textos.Add(txt);
                }

                cache[chave] = (textos, "");
                return (new List<string>(textos), "");
            }
            catch (Exception ex)
            {
                var aviso = $"Não foi possível ler os textos fixos da família do selo sem alterar o modelo (Document.EditFamily): {ex.Message}";
                cache[chave] = (new List<string>(), aviso);
                return (new List<string>(), aviso);
            }
            finally
            {
                if (famDoc != null && famDoc.IsValidObject)
                {
                    try { famDoc.Close(false); } catch { }
                }
            }
        }

        private static string DescreverEsquadria(Document doc, Element el, bool ehPorta)
        {
            var tipo = NomeTipoElemento(doc, el);
            var simbolo = (el as FamilyInstance)?.Symbol ?? doc.GetElement(el.GetTypeId());

            var largura = LerMedidaMetros(
                el,
                simbolo,
                ehPorta
                    ? new[] { BuiltInParameter.DOOR_WIDTH, BuiltInParameter.FAMILY_WIDTH_PARAM, BuiltInParameter.GENERIC_WIDTH }
                    : new[] { BuiltInParameter.WINDOW_WIDTH, BuiltInParameter.FAMILY_WIDTH_PARAM, BuiltInParameter.GENERIC_WIDTH },
                new[] { "Largura", "Width" });

            var altura = LerMedidaMetros(
                el,
                simbolo,
                ehPorta
                    ? new[] { BuiltInParameter.DOOR_HEIGHT, BuiltInParameter.FAMILY_HEIGHT_PARAM, BuiltInParameter.GENERIC_HEIGHT }
                    : new[] { BuiltInParameter.WINDOW_HEIGHT, BuiltInParameter.FAMILY_HEIGHT_PARAM, BuiltInParameter.GENERIC_HEIGHT },
                new[] { "Altura", "Height" });

            var peitoril = LerMedidaMetros(
                el,
                simbolo,
                new[] { BuiltInParameter.INSTANCE_SILL_HEIGHT_PARAM },
                new[] { "Altura do peitoril", "Peitoril", "Sill Height" });

            return $"[{tipo}] L={largura} | H={altura} | peitoril={peitoril}";
        }

        private static string DescreverEscada(Document doc, Element el)
        {
            var tipo = NomeTipoElemento(doc, el);
            if (el is Stairs escada)
            {
                var espelhos = escada.ActualRisersNumber > 0
                    ? escada.ActualRisersNumber.ToString(Br)
                    : (escada.DesiredRisersNumber > 0 ? $"{escada.DesiredRisersNumber} (desejado)" : "0");
                var hEspelho = escada.ActualRiserHeight > 0
                    ? string.Format(Br, "{0:0.00#} m", Metros(escada.ActualRiserHeight))
                    : "—";
                var piso = escada.ActualTreadDepth > 0
                    ? string.Format(Br, "{0:0.00#} m", Metros(escada.ActualTreadDepth))
                    : "—";

                var larguras = new List<string>();
                try
                {
                    foreach (var runId in escada.GetStairsRuns())
                    {
                        if (doc.GetElement(runId) is StairsRun run)
                        {
                            var w = run.ActualRunWidth;
                            if (w > 0)
                            {
                                var fmt = string.Format(Br, "{0:0.00} m", Metros(w));
                                if (!larguras.Contains(fmt)) larguras.Add(fmt);
                            }
                            else
                            {
                                var pW = LerMedidaMetros(run, null, new[] { BuiltInParameter.STAIRS_RUN_ACTUAL_RUN_WIDTH }, Array.Empty<string>());
                                var fmt = pW != "—" ? pW : "esboçada";
                                if (!larguras.Contains(fmt)) larguras.Add(fmt);
                            }
                        }
                    }
                }
                catch { }

                var largura = larguras.Count > 0 ? string.Join(" / ", larguras) : "—";
                return $"[{tipo}] espelhos={espelhos} | h={hEspelho} | piso={piso} | largura={largura}";
            }

            // Fallback caso seja escada legada ou modelada no local na categoria OST_Stairs.
            var espParam = LerParametroTexto(el, BuiltInParameter.STAIRS_ACTUAL_NUM_RISERS);
            var hParam = LerMedidaMetros(el, null, new[] { BuiltInParameter.STAIRS_ACTUAL_RISER_HEIGHT }, Array.Empty<string>());
            var pisoParam = LerMedidaMetros(el, null, new[] { BuiltInParameter.STAIRS_ACTUAL_TREAD_DEPTH }, Array.Empty<string>());
            var largParam = LerMedidaMetros(el, null, new[] { BuiltInParameter.STAIRS_RUN_ACTUAL_RUN_WIDTH }, Array.Empty<string>());
            return $"[{tipo}] espelhos={(string.IsNullOrWhiteSpace(espParam) ? "—" : espParam)} | h={hParam} | piso={pisoParam} | largura={largParam}";
        }

        private static string LerMedidaMetros(Element instancia, Element tipo, BuiltInParameter[] bips, string[] nomesFallback)
        {
            foreach (var bip in bips)
            {
                var valor = FormatarParametroMedida(instancia?.get_Parameter(bip))
                            ?? FormatarParametroMedida(tipo?.get_Parameter(bip));
                if (valor != null) return valor;
            }

            foreach (var nome in nomesFallback)
            {
                var valor = FormatarParametroMedida(BuscarParametroPorNome(instancia, nome))
                            ?? FormatarParametroMedida(BuscarParametroPorNome(tipo, nome));
                if (valor != null) return valor;
            }

            return "—";
        }

        private static Parameter BuscarParametroPorNome(Element el, string nome)
        {
            if (el == null || string.IsNullOrWhiteSpace(nome)) return null;
            try
            {
                foreach (Parameter p in el.Parameters)
                {
                    if (p?.Definition != null && string.Equals(p.Definition.Name, nome, StringComparison.OrdinalIgnoreCase))
                        return p;
                }
            }
            catch { }
            return null;
        }

        private static string FormatarParametroMedida(Parameter p)
        {
            if (p == null || !p.HasValue) return null;
            if (p.StorageType == StorageType.Double)
                return string.Format(Br, "{0:0.00} m", Metros(p.AsDouble()));
            var txt = p.StorageType == StorageType.String ? p.AsString() : p.AsValueString();
            return string.IsNullOrWhiteSpace(txt) ? null : txt.Trim();
        }

        private static void PreencherGrupo<T>(
            GrupoContagemInventario grupo,
            IList<T> itens,
            Func<T, string> obterTipo,
            Func<T, string> obterExemplo,
            int? limiteExemplos = MaxExemplos,
            int limiteCaracteres = 180)
        {
            var tuplas = itens.Select(i => (obterTipo(i), obterExemplo(i))).ToList();
            PreencherGrupoTuplas(grupo, tuplas, limiteExemplos, limiteCaracteres);
        }

        private static void PreencherGrupoTuplas(
            GrupoContagemInventario grupo,
            List<(string Tipo, string Exemplo)> itens,
            int? limiteExemplos = MaxExemplos,
            int limiteCaracteres = 180)
        {
            grupo.Total = itens.Count;
            if (itens.Count == 0) return;

            grupo.PorTipo = itens
                .GroupBy(i => string.IsNullOrWhiteSpace(i.Tipo) ? "(sem tipo)" : i.Tipo)
                .OrderByDescending(g => g.Count())
                .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
                .Select(g => new ContagemTipoInventario { Nome = g.Key, Quantidade = g.Count() })
                .ToList();

            var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in itens)
            {
                if (limiteExemplos.HasValue && grupo.Exemplos.Count >= limiteExemplos.Value) break;
                var ex = InventarioFolhas.ResumirTexto(item.Exemplo, limiteCaracteres);
                if (string.IsNullOrWhiteSpace(ex)) continue;
                if (vistos.Add(ex)) grupo.Exemplos.Add(ex);
            }
        }

        private static CaixaMm CaixaElementoMm(Element el, View vista)
        {
            try
            {
                var bb = el.get_BoundingBox(vista);
                if (bb == null) return null;
                return new CaixaMm
                {
                    MinX = Math.Round(Milimetros(bb.Min.X), 1),
                    MinY = Math.Round(Milimetros(bb.Min.Y), 1),
                    MaxX = Math.Round(Milimetros(bb.Max.X), 1),
                    MaxY = Math.Round(Milimetros(bb.Max.Y), 1)
                };
            }
            catch
            {
                return null;
            }
        }

        private static CaixaMm ContornoParaMm(Outline outline)
        {
            if (outline == null) return null;
            return new CaixaMm
            {
                MinX = Math.Round(Milimetros(outline.MinimumPoint.X), 1),
                MinY = Math.Round(Milimetros(outline.MinimumPoint.Y), 1),
                MaxX = Math.Round(Milimetros(outline.MaximumPoint.X), 1),
                MaxY = Math.Round(Milimetros(outline.MaximumPoint.Y), 1)
            };
        }

        private static PontoMm PontoParaMm(XYZ p)
        {
            if (p == null) return null;
            return new PontoMm
            {
                X = Math.Round(Milimetros(p.X), 1),
                Y = Math.Round(Milimetros(p.Y), 1)
            };
        }

        private static double Metros(double pes) => UnitUtils.ConvertFromInternalUnits(pes, UnitTypeId.Meters);
        private static double Milimetros(double pes) => UnitUtils.ConvertFromInternalUnits(pes, UnitTypeId.Millimeters);
        private static double MetrosQuadrados(double pesQuadrados) => UnitUtils.ConvertFromInternalUnits(pesQuadrados, UnitTypeId.SquareMeters);
    }
}
