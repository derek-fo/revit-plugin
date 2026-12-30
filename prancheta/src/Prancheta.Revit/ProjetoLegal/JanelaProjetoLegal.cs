using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using Prancheta.Regras;
using ComboBox = System.Windows.Controls.ComboBox;
using Grid = System.Windows.Controls.Grid;
using TextBox = System.Windows.Controls.TextBox;
using Visibility = System.Windows.Visibility;

namespace Prancheta.Revit
{
    /// <summary>Janela do Passo 3 do Projeto Legal: dados opcionais, análise das 20 regras do 1A e navegação para folhas/elementos.</summary>
    internal class JanelaProjetoLegal : Window
    {
        private static readonly Brush Fundo = Cor(0x22, 0x29, 0x33);
        private static readonly Brush Painel = Cor(0x2B, 0x34, 0x40);
        private static readonly Brush Borda = Cor(0x3F, 0x4B, 0x5C);
        private static readonly Brush Texto = Cor(0xE6, 0xEC, 0xF2);
        private static readonly Brush TextoSuave = Cor(0x9A, 0xA7, 0xB8);
        private static readonly Brush Azul = Cor(0x06, 0x96, 0xD7);
        private static readonly Brush Vermelho = Cor(0xE5, 0x53, 0x4B);
        private static readonly Brush Laranja = Cor(0xF0, 0xA8, 0x3C);
        private static readonly Brush Verde = Cor(0x3F, 0xB9, 0x50);

        private sealed class NavegacaoPendente
        {
            public ElementId VistaId { get; init; }
            public string VistaNome { get; init; }
            public ElementId ElementoId { get; init; }
            public List<ElementId> ElementoIds { get; init; }
            public string ElementoIdTexto { get; init; }
            public string Folha { get; init; }
            public bool EhFolha { get; init; }
            public DateTime InicioUtc { get; init; }
            public int Tentativas { get; set; }
        }

        private readonly Document _docOrigem;
        private readonly string _tituloOrigem;
        private readonly TarefaRevit _tarefa;
        private readonly ExternalEvent _evento;
        private UIApplication _uiappIdling;
        private NavegacaoPendente _navegacaoPendente;
        private volatile bool _fechada;

        private readonly ComboBox _comboTipo;
        private readonly TextBox _txtProprietarios;
        private readonly TextBox _txtDocumentos;
        private readonly TextBox _txtEndereco;
        private readonly TextBox _txtNumero;
        private readonly TextBox _txtMedidas;
        private readonly TextBox _txtLarguraPasseio;
        private readonly TextBox _txtDistanciaEsquina;
        private readonly Grid _painelMultifamiliar;
        private readonly TextBox _txtUnidadesPrivativas;
        private readonly TextBox _txtUnidadesPcd;
        private readonly TextBox _txtVagas;
        private readonly TextBox _txtVagasPcd;
        private readonly TextBlock _avisoUnidadesPrivativas;
        private readonly TextBlock _avisoUnidadesPcd;
        private readonly TextBlock _avisoVagas;
        private readonly TextBlock _avisoVagasPcd;
        private readonly ComboBox _comboDataSelo;
        private readonly TextBlock _txtNaoSalvos;
        private DadosFormularioProjetoLegal _dadosBase;
        private bool _salvandoParaFechar;
        private bool _forcarFechar;

        private readonly Border _faixaAviso;
        private readonly TextBlock _textoAviso;
        private readonly TextBlock _resumoTotais;
        private readonly TextBlock _statusBarra;
        private readonly ComboBox _filtroFolha;
        private readonly ComboBox _filtroSituacao;
        private readonly StackPanel _listaPendentes;
        private readonly Expander _expanderConferidosManual;
        private readonly StackPanel _listaConferidosManual;
        private readonly Expander _expanderResolvidos;
        private readonly StackPanel _listaResolvidos;

        private ResultadoProjetoLegal _resultado = new ResultadoProjetoLegal();
        private List<RegistroConferenciaManual> _conferenciasManuais = new List<RegistroConferenciaManual>();
        private bool _conferenciasIlegiveis;
        private string _erroConferenciasIlegiveis = "";

        public JanelaProjetoLegal(Document docOrigem, string tituloOrigem, TarefaRevit tarefa, ExternalEvent evento, DadosProjetoLegalSalvos iniciais)
        {
            _docOrigem = docOrigem;
            _tituloOrigem = string.IsNullOrWhiteSpace(tituloOrigem) ? "original" : tituloOrigem;
            _tarefa = tarefa;
            _evento = evento;

            Title = "Projeto legal — " + Identidade.Nome;
            Width = 940;
            Height = 760;
            MinWidth = 720;
            MinHeight = 560;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = Fundo;
            Foreground = Texto;
            Icon = Icone.Viabilidade(32, escuro: true);

            var root = new Grid { Margin = new Thickness(16) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Faixa de aviso
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Dados
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Totais e filtros
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Lista
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Rodapé

            _textoAviso = new TextBlock
            {
                Foreground = Cor(0xFF, 0xE2, 0xA8),
                FontWeight = FontWeights.SemiBold,
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap
            };
            _faixaAviso = new Border
            {
                Background = Cor(0x4A, 0x32, 0x10),
                BorderBrush = Laranja,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 0, 10),
                Visibility = Visibility.Collapsed,
                Child = _textoAviso
            };
            Grid.SetRow(_faixaAviso, 0);
            root.Children.Add(_faixaAviso);

            // 1. Formulário de dados opcionais
            var cardDados = new Border
            {
                Background = Painel,
                BorderBrush = Borda,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(12),
                Margin = new Thickness(0, 0, 0, 10)
            };

            var gridDados = new Grid();
            for (var i = 0; i < 6; i++) gridDados.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            gridDados.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            gridDados.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            gridDados.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            gridDados.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            gridDados.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            _comboTipo = CriarCombo(
                new[] { "Escolha o tipo", "Casa", "Multifamiliar", "Comercial" },
                iniciais?.TipoProjeto.HasValue == true ? (int)iniciais.TipoProjeto.Value + 1 : 0);
            _txtProprietarios = CriarCaixa(iniciais?.Proprietarios);
            _txtDocumentos = CriarCaixa(iniciais?.DocumentosProprietarios);
            _txtEndereco = CriarCaixa(iniciais?.Endereco);
            _txtNumero = CriarCaixa(iniciais?.NumeroEndereco);
            _txtMedidas = CriarCaixa(iniciais?.MedidasTerreno);
            _txtLarguraPasseio = CriarCaixa(iniciais?.LarguraPasseio);
            _txtDistanciaEsquina = CriarCaixa(iniciais?.DistanciaEsquina);
            _txtUnidadesPrivativas = CriarCaixa(iniciais?.UnidadesPrivativas);
            _txtUnidadesPcd = CriarCaixa(iniciais?.UnidadesPcd);
            _txtVagas = CriarCaixa(iniciais?.Vagas);
            _txtVagasPcd = CriarCaixa(iniciais?.VagasPcd);
            _avisoUnidadesPrivativas = CriarAvisoCampo();
            _avisoUnidadesPcd = CriarAvisoCampo();
            _avisoVagas = CriarAvisoCampo();
            _avisoVagasPcd = CriarAvisoCampo();
            _comboDataSelo = CriarCombo(new[] { "Do projeto", "Da folha", "Não sei" }, (int)(iniciais?.DataImpressaNoSelo ?? OrigemDataSelo.DoProjeto));

            AdicionarCampo(gridDados, 0, 0, 1, "Tipo de projeto", _comboTipo);
            AdicionarCampo(gridDados, 0, 1, 3, "Proprietários (separar por ;)", _txtProprietarios);
            AdicionarCampo(gridDados, 0, 4, 2, "CPF / CNPJ (separar por ;)", _txtDocumentos);
            AdicionarCampo(gridDados, 1, 0, 3, "Endereço", _txtEndereco);
            AdicionarCampo(gridDados, 1, 3, 1, "Número", _txtNumero);
            AdicionarCampo(gridDados, 1, 4, 2, "Medidas do terreno (m, ex.: 15,00; 30,00)", _txtMedidas);
            AdicionarCampo(gridDados, 2, 0, 2, "Data impressa no selo", _comboDataSelo);
            AdicionarCampo(gridDados, 2, 2, 2, "Largura do passeio (m)", _txtLarguraPasseio);
            AdicionarCampo(gridDados, 2, 4, 2, "Distância até a esquina (m)", _txtDistanciaEsquina);

            _painelMultifamiliar = new Grid { Margin = new Thickness(0, 4, 0, 0) };
            _painelMultifamiliar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _painelMultifamiliar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _painelMultifamiliar.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _painelMultifamiliar.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            AdicionarCampoComAviso(_painelMultifamiliar, 0, 0, "Unidades privativas", _txtUnidadesPrivativas, _avisoUnidadesPrivativas);
            AdicionarCampoComAviso(_painelMultifamiliar, 0, 1, "Unidades PcD", _txtUnidadesPcd, _avisoUnidadesPcd);
            AdicionarCampoComAviso(_painelMultifamiliar, 1, 0, "Vagas", _txtVagas, _avisoVagas);
            AdicionarCampoComAviso(_painelMultifamiliar, 1, 1, "Vagas PcD", _txtVagasPcd, _avisoVagasPcd);
            Grid.SetRow(_painelMultifamiliar, 3);
            Grid.SetColumn(_painelMultifamiliar, 0);
            Grid.SetColumnSpan(_painelMultifamiliar, 6);
            gridDados.Children.Add(_painelMultifamiliar);

            var barraBotoes = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 8, 0, 0) };
            _txtNaoSalvos = new TextBlock
            {
                Text = "Dados não salvos",
                Foreground = Laranja,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0),
                Visibility = Visibility.Collapsed
            };
            barraBotoes.Children.Add(_txtNaoSalvos);
            var btnSalvar = CriarBotao("Salvar dados", secundario: true);
            btnSalvar.Margin = new Thickness(0, 0, 8, 0);
            btnSalvar.Click += (s, e) => SalvarDados();
            var btnAnalisar = CriarBotao("Analisar de novo", secundario: false);
            btnAnalisar.Click += (s, e) => ExecutarAnalise();
            barraBotoes.Children.Add(btnSalvar);
            barraBotoes.Children.Add(btnAnalisar);
            Grid.SetRow(barraBotoes, 4);
            Grid.SetColumn(barraBotoes, 0);
            Grid.SetColumnSpan(barraBotoes, 6);
            gridDados.Children.Add(barraBotoes);

            _dadosBase = LerFormulario();
            AtualizarVisibilidadeMultifamiliar();
            ValidarCamposMultifamiliar(focarPrimeiroErro: false);
            _comboTipo.SelectionChanged += (s, e) => { AtualizarVisibilidadeMultifamiliar(); ValidarCamposMultifamiliar(focarPrimeiroErro: false); AtualizarIndicadorNaoSalvos(); };
            _comboDataSelo.SelectionChanged += (s, e) => AtualizarIndicadorNaoSalvos();
            _txtProprietarios.TextChanged += (s, e) => AtualizarIndicadorNaoSalvos();
            _txtDocumentos.TextChanged += (s, e) => AtualizarIndicadorNaoSalvos();
            _txtEndereco.TextChanged += (s, e) => AtualizarIndicadorNaoSalvos();
            _txtNumero.TextChanged += (s, e) => AtualizarIndicadorNaoSalvos();
            _txtMedidas.TextChanged += (s, e) => AtualizarIndicadorNaoSalvos();
            _txtLarguraPasseio.TextChanged += (s, e) => AtualizarIndicadorNaoSalvos();
            _txtDistanciaEsquina.TextChanged += (s, e) => AtualizarIndicadorNaoSalvos();
            _txtUnidadesPrivativas.TextChanged += (s, e) => { ValidarCamposMultifamiliar(focarPrimeiroErro: false); AtualizarIndicadorNaoSalvos(); };
            _txtUnidadesPcd.TextChanged += (s, e) => { ValidarCamposMultifamiliar(focarPrimeiroErro: false); AtualizarIndicadorNaoSalvos(); };
            _txtVagas.TextChanged += (s, e) => { ValidarCamposMultifamiliar(focarPrimeiroErro: false); AtualizarIndicadorNaoSalvos(); };
            _txtVagasPcd.TextChanged += (s, e) => { ValidarCamposMultifamiliar(focarPrimeiroErro: false); AtualizarIndicadorNaoSalvos(); };

            cardDados.Child = gridDados;
            Grid.SetRow(cardDados, 1);
            root.Children.Add(cardDados);

            // 2. Resumo e filtros
            var barraResumo = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            barraResumo.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            barraResumo.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            barraResumo.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _resumoTotais = new TextBlock
            {
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 12, 0)
            };
            Grid.SetColumn(_resumoTotais, 0);
            barraResumo.Children.Add(_resumoTotais);

            _filtroFolha = CriarCombo(new[] { "Todas as folhas" }, 0);
            _filtroFolha.Width = 170;
            _filtroFolha.Margin = new Thickness(8, 0, 8, 0);
            _filtroFolha.SelectionChanged += (s, e) => AtualizarLista();
            Grid.SetColumn(_filtroFolha, 1);
            barraResumo.Children.Add(_filtroFolha);

            _filtroSituacao = CriarCombo(new[] { "Pendentes (Corrigir e Conferir)", "Todas", "Corrigir", "Conferir à mão", "Conferidos por você", "OK", "Não se aplica" }, 0);
            _filtroSituacao.Width = 220;
            _filtroSituacao.SelectionChanged += (s, e) => AtualizarLista();
            Grid.SetColumn(_filtroSituacao, 2);
            barraResumo.Children.Add(_filtroSituacao);

            Grid.SetRow(barraResumo, 2);
            root.Children.Add(barraResumo);

            // 3. Lista de achados
            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = Painel,
                BorderBrush = Borda,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10)
            };
            var containerListas = new StackPanel();
            _listaPendentes = new StackPanel();
            containerListas.Children.Add(_listaPendentes);

            _listaConferidosManual = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
            _expanderConferidosManual = new Expander
            {
                Header = "Conferidos por você (0)",
                Foreground = TextoSuave,
                IsExpanded = false,
                Margin = new Thickness(0, 10, 0, 0),
                Content = _listaConferidosManual
            };
            containerListas.Children.Add(_expanderConferidosManual);

            _listaResolvidos = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
            _expanderResolvidos = new Expander
            {
                Header = "OK e Não se aplica (0)",
                Foreground = TextoSuave,
                IsExpanded = false,
                Margin = new Thickness(0, 10, 0, 0),
                Content = _listaResolvidos
            };
            containerListas.Children.Add(_expanderResolvidos);
            scroll.Content = containerListas;

            Grid.SetRow(scroll, 3);
            root.Children.Add(scroll);

            // 4. Rodapé
            var rodape = new Grid { Margin = new Thickness(0, 8, 0, 0) };
            rodape.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            rodape.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _statusBarra = new TextBlock { Foreground = TextoSuave, FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(_statusBarra, 0);
            rodape.Children.Add(_statusBarra);

            var avisoFixo = new TextBlock
            {
                Text = "Esta conferência não substitui a análise da prefeitura.",
                Foreground = TextoSuave,
                FontSize = 12,
                FontStyle = FontStyles.Italic,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(avisoFixo, 1);
            rodape.Children.Add(avisoFixo);

            Grid.SetRow(rodape, 4);
            root.Children.Add(rodape);

            Content = root;
            Loaded += (s, e) =>
            {
                if (LerFormulario().TipoProjeto == null)
                {
                    MostrarAvisoTopo("Escolha o tipo de projeto (Casa, Multifamiliar ou Comercial) antes de analisar.");
                    _statusBarra.Text = "Aguardando escolha do tipo de projeto.";
                    _comboTipo.Focus();
                    return;
                }
                ExecutarAnalise();
            };
            Closing += (s, e) =>
            {
                if (_forcarFechar || Aplicativo.Encerrando) return;
                if (_salvandoParaFechar)
                {
                    e.Cancel = true;
                    return;
                }
                if (!LerFormulario().TemAlteracaoEmRelacaoA(_dadosBase)) return;

                var resp = PerguntarSalvarAntesDeFechar();
                if (resp == null)
                {
                    e.Cancel = true;
                    return;
                }
                if (resp == true)
                {
                    e.Cancel = true;
                    _salvandoParaFechar = true;
                    SalvarDados(fecharAoConcluir: true);
                }
            };
            Closed += (s, e) =>
            {
                _fechada = true;
                _navegacaoPendente = null;
                _evento.Dispose();
            };
        }

        public void PermitirFecharAoEncerrar() => _forcarFechar = true;

        private void AtualizarIndicadorNaoSalvos()
        {
            if (_txtNaoSalvos == null || _dadosBase == null) return;
            _txtNaoSalvos.Visibility = LerFormulario().TemAlteracaoEmRelacaoA(_dadosBase)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        private bool? PerguntarSalvarAntesDeFechar()
        {
            bool? escolha = null;
            var dlg = new Window
            {
                Owner = this,
                Title = Title,
                Width = 420,
                SizeToContent = SizeToContent.Height,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Background = Fundo,
                Foreground = Texto
            };
            var sp = new StackPanel { Margin = new Thickness(18) };
            sp.Children.Add(new TextBlock
            {
                Text = "Há dados alterados que ainda não foram salvos no projeto. Deseja salvar antes de fechar?",
                Foreground = Texto,
                TextWrapping = TextWrapping.Wrap,
                FontSize = 13,
                Margin = new Thickness(0, 0, 0, 16)
            });
            var botoes = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var btnCancelar = CriarBotao("Cancelar", secundario: true);
            btnCancelar.Margin = new Thickness(0, 0, 8, 0);
            btnCancelar.Click += (s, e) => { escolha = null; dlg.Close(); };
            var btnNaoSalvar = CriarBotao("Não salvar", secundario: true);
            btnNaoSalvar.Margin = new Thickness(0, 0, 8, 0);
            btnNaoSalvar.Click += (s, e) => { escolha = false; dlg.Close(); };
            var btnSalvar = CriarBotao("Salvar", secundario: false);
            btnSalvar.Click += (s, e) => { escolha = true; dlg.Close(); };
            botoes.Children.Add(btnSalvar);
            botoes.Children.Add(btnNaoSalvar);
            botoes.Children.Add(btnCancelar);
            sp.Children.Add(botoes);
            dlg.Content = sp;
            dlg.ShowDialog();
            return escolha;
        }

        private void AtualizarVisibilidadeMultifamiliar()
        {
            if (_painelMultifamiliar == null) return;
            var tipo = _comboTipo.SelectedIndex > 0 ? (TipoProjetoLegal)(_comboTipo.SelectedIndex - 1) : (TipoProjetoLegal?)null;
            _painelMultifamiliar.Visibility = tipo == TipoProjetoLegal.Multifamiliar
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        private bool ValidarCamposMultifamiliar(bool focarPrimeiroErro)
        {
            var tipo = _comboTipo.SelectedIndex > 0 ? (TipoProjetoLegal)(_comboTipo.SelectedIndex - 1) : (TipoProjetoLegal?)null;
            if (tipo != TipoProjetoLegal.Multifamiliar)
            {
                AplicarErroCampo(_txtUnidadesPrivativas, _avisoUnidadesPrivativas, "");
                AplicarErroCampo(_txtUnidadesPcd, _avisoUnidadesPcd, "");
                AplicarErroCampo(_txtVagas, _avisoVagas, "");
                AplicarErroCampo(_txtVagasPcd, _avisoVagasPcd, "");
                return true;
            }

            var val = ResultadoValidacaoProgramaMultifamiliar.Validar(
                _txtUnidadesPrivativas.Text,
                _txtUnidadesPcd.Text,
                _txtVagas.Text,
                _txtVagasPcd.Text);

            AplicarErroCampo(_txtUnidadesPrivativas, _avisoUnidadesPrivativas, val.ErroUnidadesPrivativas);
            AplicarErroCampo(_txtUnidadesPcd, _avisoUnidadesPcd, val.ErroUnidadesPcd);
            AplicarErroCampo(_txtVagas, _avisoVagas, val.ErroVagas);
            AplicarErroCampo(_txtVagasPcd, _avisoVagasPcd, val.ErroVagasPcd);

            if (!val.Valido && focarPrimeiroErro)
            {
                if (!string.IsNullOrEmpty(val.ErroUnidadesPrivativas)) _txtUnidadesPrivativas.Focus();
                else if (!string.IsNullOrEmpty(val.ErroUnidadesPcd)) _txtUnidadesPcd.Focus();
                else if (!string.IsNullOrEmpty(val.ErroVagas)) _txtVagas.Focus();
                else if (!string.IsNullOrEmpty(val.ErroVagasPcd)) _txtVagasPcd.Focus();
            }

            return val.Valido;
        }

        private static void AplicarErroCampo(TextBox caixa, TextBlock aviso, string erro)
        {
            var temErro = !string.IsNullOrWhiteSpace(erro);
            aviso.Text = erro ?? "";
            aviso.Visibility = temErro ? Visibility.Visible : Visibility.Collapsed;
            caixa.BorderBrush = temErro ? Vermelho : Borda;
        }

        private DadosProjetoLegalSalvos LerFormulario() => new DadosProjetoLegalSalvos
        {
            TipoProjeto = _comboTipo.SelectedIndex > 0 ? (TipoProjetoLegal)(_comboTipo.SelectedIndex - 1) : (TipoProjetoLegal?)null,
            Proprietarios = _txtProprietarios.Text ?? "",
            DocumentosProprietarios = _txtDocumentos.Text ?? "",
            Endereco = _txtEndereco.Text ?? "",
            NumeroEndereco = _txtNumero.Text ?? "",
            MedidasTerreno = _txtMedidas.Text ?? "",
            LarguraPasseio = _txtLarguraPasseio.Text ?? "",
            DistanciaEsquina = _txtDistanciaEsquina.Text ?? "",
            UnidadesPrivativas = _txtUnidadesPrivativas.Text ?? "",
            UnidadesPcd = _txtUnidadesPcd.Text ?? "",
            Vagas = _txtVagas.Text ?? "",
            VagasPcd = _txtVagasPcd.Text ?? "",
            DataImpressaNoSelo = (OrigemDataSelo)Math.Max(0, _comboDataSelo.SelectedIndex)
        };

        private Document GarantirDocumentoOrigem(UIApplication app)
        {
            if (_docOrigem == null || !_docOrigem.IsValidObject)
                throw new InvalidOperationException($"O projeto \"{_tituloOrigem}\" foi fechado. Feche esta janela e abra de novo no projeto desejado.");

            var ativo = app?.ActiveUIDocument?.Document;
            if (ativo == null || !ativo.Equals(_docOrigem))
                throw new InvalidOperationException($"Esta janela é do projeto \"{_tituloOrigem}\". Volte para ele ou feche e abra de novo.");

            return _docOrigem;
        }

        private void MostrarAvisoTopo(string mensagem)
        {
            _textoAviso.Text = mensagem ?? "";
            _faixaAviso.Visibility = string.IsNullOrWhiteSpace(mensagem) ? Visibility.Collapsed : Visibility.Visible;
        }

        private void LimparAvisoTopo() => MostrarAvisoTopo("");

        private bool EnviarParaRevit(Func<UIApplication, object> acao, Action<object, string> aoTerminar)
        {
            if (!_tarefa.Preparar(acao, aoTerminar))
            {
                MostrarAvisoTopo("O Revit está ocupado. Tente de novo.");
                return false;
            }
            if (_evento.Raise() != ExternalEventRequest.Accepted)
            {
                _tarefa.Cancelar();
                MostrarAvisoTopo("O Revit está ocupado. Tente de novo.");
                return false;
            }
            return true;
        }

        private void SalvarDados(bool fecharAoConcluir = false)
        {
            if (!ValidarCamposMultifamiliar(focarPrimeiroErro: true))
            {
                _salvandoParaFechar = false;
                MostrarAvisoTopo("Corrija os campos de unidades e vagas destacados antes de salvar.");
                _statusBarra.Text = "Dados não salvos: há campos inválidos.";
                return;
            }
            var form = LerFormulario();
            var anterior = _dadosBase;
            var deveAvisarAtualizarQuadro = form.TemAlteracaoProgramaEmRelacaoA(anterior)
                || (form.TipoProjeto == TipoProjetoLegal.Multifamiliar
                    && (!string.IsNullOrWhiteSpace(form.UnidadesPrivativas)
                        || !string.IsNullOrWhiteSpace(form.UnidadesPcd)
                        || !string.IsNullOrWhiteSpace(form.Vagas)
                        || !string.IsNullOrWhiteSpace(form.VagasPcd)));
            _statusBarra.Text = "Salvando dados no projeto…";
            var enviado = EnviarParaRevit(app =>
            {
                var doc = GarantirDocumentoOrigem(app);
                using var t = new Transaction(doc, "Salvar dados do Projeto Legal");
                t.Start();
                ProjetoLegalGravado.Gravar(doc, form);
                t.Commit();
                return true;
            }, (_, erro) =>
            {
                Dispatcher.Invoke(() =>
                {
                    if (!string.IsNullOrWhiteSpace(erro))
                    {
                        _salvandoParaFechar = false;
                        MostrarAvisoTopo(erro);
                        return;
                    }
                    _dadosBase = form;
                    AtualizarIndicadorNaoSalvos();
                    if (fecharAoConcluir)
                    {
                        LimparAvisoTopo();
                        _forcarFechar = true;
                        _salvandoParaFechar = false;
                        Close();
                        return;
                    }
                    if (deveAvisarAtualizarQuadro)
                    {
                        MostrarAvisoTopo("Dados salvos. Rode \"Atualizar quadro\" para atualizar as linhas de unidades e vagas no quadro de áreas.");
                        _statusBarra.Text = "Dados salvos no projeto. Lembre-se de rodar \"Atualizar quadro\".";
                    }
                    else
                    {
                        LimparAvisoTopo();
                        _statusBarra.Text = "Dados salvos no projeto.";
                    }
                });
            });
            if (!enviado)
                _salvandoParaFechar = false;
        }

        private void ExecutarAnalise()
        {
            var form = LerFormulario();
            if (form.TipoProjeto == null)
            {
                MostrarAvisoTopo("Escolha o tipo de projeto (Casa, Multifamiliar ou Comercial) antes de analisar.");
                _statusBarra.Text = "Aguardando escolha do tipo de projeto.";
                _comboTipo.Focus();
                return;
            }
            if (!ValidarCamposMultifamiliar(focarPrimeiroErro: true))
            {
                MostrarAvisoTopo("Corrija os campos de unidades e vagas destacados antes de analisar.");
                _statusBarra.Text = "Análise não iniciada: há campos inválidos.";
                return;
            }
            _statusBarra.Text = "Analisando folhas PL-…";
            EnviarParaRevit(app =>
            {
                var doc = GarantirDocumentoOrigem(app);
                var pastaCidades = Path.Combine(Aplicativo.Pasta, "cidades");
                var cidades = Cidade.LerPasta(pastaCidades);
                var pelotas = cidades.FirstOrDefault(c => c.Id == "pelotas") ?? cidades.FirstOrDefault();
                var config = ConfigProjetoLegal.LerPasta(pastaCidades, "pelotas");

                var (folhas, paramsProj, paramsProjNaoLidos, quadro, modificado, dataEmissaoProj, statusProj, alturaEstudo, alturaMaxEstudo, alturaContaEstudo, balancoMaxEstudo, tempoMs) = LeitorProjetoLegalRevit.Ler(doc, config);
                var leituraConf = ProjetoLegalGravado.LerConferenciasComStatus(doc);
                var dadosMotor = ProjetoLegalGravado.ConverterParaMotor(form, DateTime.Today);
                dadosMotor.ParametrosProjeto = paramsProj;
                dadosMotor.ParametrosProjetoNaoLidos = paramsProjNaoLidos;
                dadosMotor.Quadro = quadro;
                dadosMotor.DataEmissaoProjeto = dataEmissaoProj;
                dadosMotor.StatusProjeto = statusProj;
                dadosMotor.AlturaEstudoGravadoM = alturaEstudo;
                dadosMotor.AlturaMaximaEstudoGravadoM = alturaMaxEstudo;
                dadosMotor.AlturaContaEstudoGravado = alturaContaEstudo;
                dadosMotor.BalancoMaximoEstudoGravadoM = balancoMaxEstudo;

                var resultado = AnaliseProjetoLegal.Executar(folhas, dadosMotor, pelotas, config);
                if (!leituraConf.FalhouLeitura)
                    AnaliseProjetoLegal.AplicarConferenciasManuais(resultado, leituraConf.Registros);
                return (Folhas: folhas, Resultado: resultado, LeituraConf: leituraConf, Modificado: modificado, TempoMs: tempoMs);
            }, (resObj, erro) =>
            {
                Dispatcher.Invoke(() =>
                {
                    if (!string.IsNullOrWhiteSpace(erro))
                    {
                        MostrarAvisoTopo(erro);
                        return;
                    }
                    LimparAvisoTopo();
                    var (folhas, resultado, leituraConf, modificado, tempoMs) = ((List<FolhaLida>, ResultadoProjetoLegal, LeituraConferenciasResultado, bool, long))resObj;
                    _resultado = resultado;
                    _conferenciasIlegiveis = leituraConf?.FalhouLeitura == true;
                    _erroConferenciasIlegiveis = leituraConf?.ErroLeitura ?? "";
                    _conferenciasManuais = _conferenciasIlegiveis
                        ? new List<RegistroConferenciaManual>()
                        : (leituraConf?.Registros ?? new List<RegistroConferenciaManual>());
                    PreencherFiltroFolhas(folhas);
                    AtualizarLista();
                    if (_conferenciasIlegiveis)
                        MostrarAvisoTopo(string.IsNullOrWhiteSpace(_erroConferenciasIlegiveis)
                            ? "Não foi possível ler as conferências manuais salvas no projeto. Novas marcações foram bloqueadas para não sobrescrever os registros."
                            : _erroConferenciasIlegiveis);
                    else if (modificado)
                        MostrarAvisoTopo("Atenção: o documento foi marcado como modificado durante a leitura.");
                    else if (form.TipoProjeto == TipoProjetoLegal.Casa && AnaliseProjetoLegal.ContarPavimentosPlantas(folhas) >= 4)
                        MostrarAvisoTopo("Este projeto parece um edifício. Confira o tipo de projeto.");
                    _statusBarra.Text = $"Análise concluída em {folhas.Count} folha(s) PL- (leitura em {tempoMs / 1000.0:0.00} s, sem alterar o modelo).";
                });
            });
        }

        private void CancelarNavegacaoNoRevit(UIApplication uiappSender = null)
        {
            _navegacaoPendente = null;
            var alvo = uiappSender ?? _uiappIdling;
            if (alvo != null)
            {
                try
                {
                    alvo.Idling -= AoIdlingNavegacao;
                    _uiappIdling = null;
                }
                catch
                {
                    // Fora do contexto da API: mantém _uiappIdling para desinscrever dentro do próprio handler.
                }
            }
        }

        private static void DarZoomNaCaixa(UIDocument uidoc, View vistaZoom, IList<Element> elemsZoom)
        {
            double minX = double.MaxValue, minY = double.MaxValue, minZ = double.MaxValue;
            double maxX = double.MinValue, maxY = double.MinValue, maxZ = double.MinValue;
            var achou = false;
            foreach (var elemZoom in elemsZoom)
            {
                var bb = elemZoom?.get_BoundingBox(vistaZoom);
                if (bb == null) continue;
                achou = true;
                if (bb.Min.X < minX) minX = bb.Min.X;
                if (bb.Min.Y < minY) minY = bb.Min.Y;
                if (bb.Min.Z < minZ) minZ = bb.Min.Z;
                if (bb.Max.X > maxX) maxX = bb.Max.X;
                if (bb.Max.Y > maxY) maxY = bb.Max.Y;
                if (bb.Max.Z > maxZ) maxZ = bb.Max.Z;
            }
            if (!achou) return;
            var dx = Math.Max(1.0, (maxX - minX) * 0.6);
            var dy = Math.Max(1.0, (maxY - minY) * 0.6);
            var margem = Math.Max(dx, dy);
            var c1 = new XYZ(minX - margem, minY - margem, minZ);
            var c2 = new XYZ(maxX + margem, maxY + margem, maxZ);
            var uiview = uidoc.GetOpenUIViews().FirstOrDefault(u => u.ViewId == vistaZoom.Id);
            uiview?.ZoomAndCenterRectangle(c1, c2);
        }

        private static string ConcluirNavegacaoNaVistaAtiva(
            UIDocument uidoc,
            Document doc,
            View vistaAlvo,
            IList<ElementId> eids,
            string elemIdTexto,
            string folhaNum,
            bool ehFolha)
        {
            var candidatos = (eids ?? Array.Empty<ElementId>())
                .Where(id => id != null && id != ElementId.InvalidElementId)
                .Distinct()
                .ToList();

            if (candidatos.Count > 0)
            {
                var elemsValidos = candidatos
                    .Select(id => doc.GetElement(id))
                    .Where(el => el != null && el.IsValidObject)
                    .ToList();

                if (elemsValidos.Count == 0)
                {
                    return ehFolha
                        ? $"Folha {folhaNum} aberta, mas o elemento {elemIdTexto} não existe mais no projeto."
                        : $"Vista \"{vistaAlvo.Name}\" aberta, mas o elemento {elemIdTexto} não existe mais no projeto.";
                }

                var idsValidos = elemsValidos.Select(el => el.Id).ToList();
                uidoc.Selection.SetElementIds(idsValidos);
                DarZoomNaCaixa(uidoc, vistaAlvo, elemsValidos);

                if (idsValidos.Count > 1)
                {
                    return ehFolha
                        ? $"Folha {folhaNum} aberta e {idsValidos.Count} elementos selecionados."
                        : $"Vista \"{vistaAlvo.Name}\" aberta e {idsValidos.Count} elementos selecionados.";
                }

                return ehFolha
                    ? $"Folha {folhaNum} aberta e elemento {elemIdTexto} selecionado."
                    : $"Vista \"{vistaAlvo.Name}\" aberta e elemento {elemIdTexto} selecionado.";
            }

            return ehFolha ? $"Folha {folhaNum} aberta." : $"Vista \"{vistaAlvo.Name}\" aberta.";
        }

        private void AoIdlingNavegacao(object sender, IdlingEventArgs e)
        {
            var uiapp = sender as UIApplication ?? _uiappIdling;
            var pend = _navegacaoPendente;
            if (_fechada || pend == null)
            {
                CancelarNavegacaoNoRevit(uiapp);
                return;
            }

            pend.Tentativas++;

            Document doc;
            try
            {
                doc = GarantirDocumentoOrigem(uiapp);
            }
            catch (Exception ex)
            {
                CancelarNavegacaoNoRevit(uiapp);
                Dispatcher.BeginInvoke(new Action(() => MostrarAvisoTopo(ex.Message)));
                return;
            }

            var uidoc = uiapp?.ActiveUIDocument;
            var ativa = uidoc?.ActiveView;
            if (ativa != null && ativa.Id == pend.VistaId)
            {
                CancelarNavegacaoNoRevit(uiapp);
                try
                {
                    var ids = pend.ElementoIds != null && pend.ElementoIds.Count > 0
                        ? pend.ElementoIds
                        : (pend.ElementoId != null && pend.ElementoId != ElementId.InvalidElementId ? new List<ElementId> { pend.ElementoId } : new List<ElementId>());
                    var msg = ConcluirNavegacaoNaVistaAtiva(uidoc, doc, ativa, ids, pend.ElementoIdTexto, pend.Folha, pend.EhFolha);
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        LimparAvisoTopo();
                        _statusBarra.Text = msg;
                    }));
                }
                catch (Exception ex)
                {
                    Dispatcher.BeginInvoke(new Action(() => MostrarAvisoTopo(ex.Message)));
                }
                return;
            }

            if (pend.Tentativas >= 30 || (DateTime.UtcNow - pend.InicioUtc).TotalSeconds >= 5.0)
            {
                var nomeAlvo = pend.EhFolha ? $"a folha {pend.Folha}" : $"a vista \"{pend.VistaNome}\"";
                CancelarNavegacaoNoRevit(uiapp);
                Dispatcher.BeginInvoke(new Action(() =>
                    MostrarAvisoTopo($"Não foi possível concluir a troca para {nomeAlvo} no tempo esperado.")));
            }
        }

        private void NavegarParaAchado(AchadoProjetoLegal achado, LocalAchado localEspecifico = null)
        {
            var local = localEspecifico ?? achado.Locais?.FirstOrDefault();
            var folhaNum = local?.Folha ?? achado.Folhas?.FirstOrDefault() ?? "";
            var vistaIdTexto = local?.VistaId ?? "";
            var idsTexto = local?.ElementoIds != null && local.ElementoIds.Count > 0
                ? local.ElementoIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).ToList()
                : new List<string>();
            var elemIdTexto = !string.IsNullOrWhiteSpace(local?.ElementoId)
                ? local.ElementoId
                : (idsTexto.FirstOrDefault() ?? (localEspecifico == null ? achado.ElementoId : ""));
            if (idsTexto.Count == 0 && !string.IsNullOrWhiteSpace(elemIdTexto))
                idsTexto.Add(elemIdTexto);

            if (string.IsNullOrWhiteSpace(folhaNum) && string.IsNullOrWhiteSpace(vistaIdTexto) && idsTexto.Count == 0)
            {
                _statusBarra.Text = $"{achado.RegraId}: este item não tem folha nem elemento associado.";
                return;
            }

            EnviarParaRevit(app =>
            {
                CancelarNavegacaoNoRevit();
                var doc = GarantirDocumentoOrigem(app);
                var uidoc = app.ActiveUIDocument;

                string PedirFolhaFallback(string prefixo)
                {
                    if (string.IsNullOrWhiteSpace(folhaNum)) return prefixo;
                    var f = new FilteredElementCollector(doc)
                        .OfClass(typeof(ViewSheet))
                        .Cast<ViewSheet>()
                        .FirstOrDefault(s => !s.IsTemplate && string.Equals(s.SheetNumber, folhaNum, StringComparison.OrdinalIgnoreCase));
                    if (f == null) return prefixo;
                    if (uidoc.ActiveView != null && uidoc.ActiveView.Id == f.Id)
                        return $"{prefixo} folha {folhaNum} aberta.";
                    uidoc.RequestViewChange(f);
                    return $"{prefixo} abrindo folha {folhaNum}…";
                }

                var eids = new List<ElementId>();
                foreach (var idStr in idsTexto)
                {
                    if (long.TryParse(idStr, out var n)) eids.Add(new ElementId(n));
                }
                var temElem = eids.Count > 0;
                var eid = temElem ? eids[0] : ElementId.InvalidElementId;

                // Elemento ou vista colocada em folha
                if (!string.IsNullOrWhiteSpace(vistaIdTexto) && long.TryParse(vistaIdTexto, out var vidNum))
                {
                    var vistaAlvo = doc.GetElement(new ElementId(vidNum)) as View;
                    if (vistaAlvo == null || !vistaAlvo.IsValidObject || vistaAlvo.IsTemplate)
                        return PedirFolhaFallback("A vista original não existe mais;");

                    var eidsAlvo = eids;
                    if (temElem)
                    {
                        var existentes = eids.Where(id =>
                        {
                            var el = doc.GetElement(id);
                            return el != null && el.IsValidObject;
                        }).ToList();
                        if (existentes.Count == 0)
                            return PedirFolhaFallback($"O elemento {elemIdTexto} não existe mais no projeto;");

                        var visiveisNaVista = new FilteredElementCollector(doc, vistaAlvo.Id)
                            .WhereElementIsNotElementType()
                            .ToElementIds();
                        eidsAlvo = existentes.Where(id => visiveisNaVista.Contains(id)).ToList();
                        if (eidsAlvo.Count == 0)
                            return PedirFolhaFallback($"O elemento {elemIdTexto} não está visível em \"{vistaAlvo.Name}\";");
                    }

                    if (uidoc.ActiveView != null && uidoc.ActiveView.Id == vistaAlvo.Id)
                        return ConcluirNavegacaoNaVistaAtiva(uidoc, doc, vistaAlvo, eidsAlvo, elemIdTexto, folhaNum, ehFolha: false);

                    _navegacaoPendente = new NavegacaoPendente
                    {
                        VistaId = vistaAlvo.Id,
                        VistaNome = vistaAlvo.Name,
                        ElementoId = eidsAlvo.FirstOrDefault() ?? ElementId.InvalidElementId,
                        ElementoIds = eidsAlvo,
                        ElementoIdTexto = elemIdTexto,
                        Folha = folhaNum,
                        EhFolha = false,
                        InicioUtc = DateTime.UtcNow
                    };
                    _uiappIdling = app;
                    app.Idling += AoIdlingNavegacao;
                    uidoc.RequestViewChange(vistaAlvo);
                    return $"Abrindo vista \"{vistaAlvo.Name}\"…";
                }

                // Elemento direto na folha (texto, cota, selo) ou navegação só para folha
                var folha = !string.IsNullOrWhiteSpace(folhaNum)
                    ? new FilteredElementCollector(doc)
                        .OfClass(typeof(ViewSheet))
                        .Cast<ViewSheet>()
                        .FirstOrDefault(s => !s.IsTemplate && string.Equals(s.SheetNumber, folhaNum, StringComparison.OrdinalIgnoreCase))
                    : null;
                if (folha == null)
                    return $"Folha \"{folhaNum}\" não encontrada (pode ter sido renomeada ou apagada).";

                if (uidoc.ActiveView != null && uidoc.ActiveView.Id == folha.Id)
                    return ConcluirNavegacaoNaVistaAtiva(uidoc, doc, folha, eids, elemIdTexto, folhaNum, ehFolha: true);

                _navegacaoPendente = new NavegacaoPendente
                {
                    VistaId = folha.Id,
                    VistaNome = folhaNum,
                    ElementoId = eid,
                    ElementoIds = eids,
                    ElementoIdTexto = elemIdTexto,
                    Folha = folhaNum,
                    EhFolha = true,
                    InicioUtc = DateTime.UtcNow
                };
                _uiappIdling = app;
                app.Idling += AoIdlingNavegacao;
                uidoc.RequestViewChange(folha);
                return $"Abrindo folha {folhaNum}…";
            }, (msgObj, erro) =>
            {
                Dispatcher.Invoke(() =>
                {
                    if (!string.IsNullOrWhiteSpace(erro))
                    {
                        MostrarAvisoTopo(erro);
                        return;
                    }
                    LimparAvisoTopo();
                    _statusBarra.Text = msgObj as string ?? "";
                });
            });
        }

        private void PreencherFiltroFolhas(List<FolhaLida> folhas)
        {
            var atual = _filtroFolha.SelectedItem as string;
            _filtroFolha.Items.Clear();
            _filtroFolha.Items.Add("Todas as folhas");
            foreach (var f in folhas.Select(x => x.Numero).Distinct(StringComparer.OrdinalIgnoreCase))
                _filtroFolha.Items.Add(f);
            _filtroFolha.SelectedItem = atual != null && _filtroFolha.Items.Contains(atual) ? atual : "Todas as folhas";
        }

        private void AtualizarLista()
        {
            var infoTipo = !string.IsNullOrWhiteSpace(_resultado.TipoAnalisadoNome)
                ? $"{_resultado.TipoAnalisadoNome}   |   "
                : "";
            _resumoTotais.Text = $"{infoTipo}Corrigir: {_resultado.TotalCorrigir}   |   Conferir à mão: {_resultado.TotalConferir}   |   Conferidos por você: {_resultado.TotalConferidosManual}   |   OK: {_resultado.TotalOk}   |   Não se aplica: {_resultado.TotalNaoSeAplica}";

            var folhaFiltro = _filtroFolha.SelectedItem as string;
            var filtrarFolha = !string.IsNullOrWhiteSpace(folhaFiltro) && folhaFiltro != "Todas as folhas";
            var sitIdx = _filtroSituacao.SelectedIndex;

            var filtrados = _resultado.Achados.Where(a =>
            {
                if (filtrarFolha && !(a.Folhas != null && a.Folhas.Contains(folhaFiltro, StringComparer.OrdinalIgnoreCase)))
                    return false;
                return sitIdx switch
                {
                    2 => !a.EstaConferidoManualmente && a.Situacao == SituacaoAchado.Corrigir,
                    3 => !a.EstaConferidoManualmente && a.Situacao == SituacaoAchado.ConferirAMao,
                    4 => a.EstaConferidoManualmente,
                    5 => !a.EstaConferidoManualmente && a.Situacao == SituacaoAchado.Ok,
                    6 => !a.EstaConferidoManualmente && a.Situacao == SituacaoAchado.NaoSeAplica,
                    _ => true
                };
            }).ToList();

            _listaPendentes.Children.Clear();
            _listaConferidosManual.Children.Clear();
            _listaResolvidos.Children.Clear();

            var pendentes = filtrados.Where(a => !a.EstaConferidoManualmente && (a.Situacao == SituacaoAchado.Corrigir || a.Situacao == SituacaoAchado.ConferirAMao)).ToList();
            var conferidosManual = filtrados.Where(a => a.EstaConferidoManualmente).ToList();
            var resolvidos = filtrados.Where(a => !a.EstaConferidoManualmente && (a.Situacao == SituacaoAchado.Ok || a.Situacao == SituacaoAchado.NaoSeAplica)).ToList();

            if (sitIdx == 4)
            {
                foreach (var a in conferidosManual) _listaPendentes.Children.Add(CriarCardAchado(a));
                if (conferidosManual.Count == 0)
                    _listaPendentes.Children.Add(new TextBlock { Text = "Nenhum item conferido por você para o filtro selecionado.", Foreground = TextoSuave, Margin = new Thickness(4) });
                _expanderConferidosManual.Visibility = Visibility.Collapsed;
                _expanderResolvidos.Visibility = Visibility.Collapsed;
            }
            else if (sitIdx == 5 || sitIdx == 6)
            {
                foreach (var a in resolvidos) _listaPendentes.Children.Add(CriarCardAchado(a));
                _expanderConferidosManual.Visibility = Visibility.Collapsed;
                _expanderResolvidos.Visibility = Visibility.Collapsed;
            }
            else
            {
                foreach (var a in pendentes) _listaPendentes.Children.Add(CriarCardAchado(a));
                if (sitIdx == 0 && pendentes.Count == 0)
                    _listaPendentes.Children.Add(new TextBlock { Text = "Nenhum item pendente para o filtro selecionado.", Foreground = TextoSuave, Margin = new Thickness(4) });

                foreach (var a in conferidosManual) _listaConferidosManual.Children.Add(CriarCardAchado(a));
                _expanderConferidosManual.Header = $"Conferidos por você ({conferidosManual.Count})";
                _expanderConferidosManual.Visibility = conferidosManual.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

                foreach (var a in resolvidos) _listaResolvidos.Children.Add(CriarCardAchado(a));
                _expanderResolvidos.Header = $"OK e Não se aplica ({resolvidos.Count})";
                _expanderResolvidos.Visibility = resolvidos.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void AbrirDialogoConferencia(AchadoProjetoLegal achado, TipoConferenciaManual tipo, string textoInicial = "", string avisoErro = "")
        {
            if (_conferenciasIlegiveis)
            {
                MostrarAvisoTopo(string.IsNullOrWhiteSpace(_erroConferenciasIlegiveis)
                    ? "Os registros de conferência manual salvos estão ilegíveis. Não é possível gravar por cima."
                    : _erroConferenciasIlegiveis);
                return;
            }
            var obrigatorio = tipo == TipoConferenciaManual.NaoSeAplica;
            var tituloAcao = obrigatorio ? "Não se aplica" : "Já conferi";
            var confirmou = false;
            var textoDigitado = textoInicial ?? "";

            var dlg = new Window
            {
                Owner = this,
                Title = $"{tituloAcao} — {achado.RegraId}",
                Width = 460,
                SizeToContent = SizeToContent.Height,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Background = Fundo,
                Foreground = Texto
            };

            var sp = new StackPanel { Margin = new Thickness(16) };
            sp.Children.Add(new TextBlock
            {
                Text = obrigatorio
                    ? "Informe o motivo pelo qual este item não se aplica (obrigatório):"
                    : "Observação opcional sobre a conferência realizada:",
                Foreground = Texto,
                TextWrapping = TextWrapping.Wrap,
                FontSize = 12.5,
                Margin = new Thickness(0, 0, 0, 8)
            });

            var txtMotivo = CriarCaixa(textoInicial);
            txtMotivo.AcceptsReturn = true;
            txtMotivo.TextWrapping = TextWrapping.Wrap;
            txtMotivo.Height = 76;
            txtMotivo.VerticalContentAlignment = VerticalAlignment.Top;
            sp.Children.Add(txtMotivo);

            var lblErro = new TextBlock
            {
                Text = avisoErro ?? "",
                Foreground = Laranja,
                TextWrapping = TextWrapping.Wrap,
                FontSize = 11.5,
                Margin = new Thickness(0, 6, 0, 0),
                Visibility = string.IsNullOrWhiteSpace(avisoErro) ? Visibility.Collapsed : Visibility.Visible
            };
            sp.Children.Add(lblErro);

            var botoes = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            var btnCancelar = CriarBotao("Cancelar", secundario: true);
            btnCancelar.Margin = new Thickness(0, 0, 8, 0);
            btnCancelar.Click += (s, e) => dlg.Close();

            var btnConfirmar = CriarBotao(tituloAcao, secundario: false);
            btnConfirmar.Click += (s, e) =>
            {
                textoDigitado = (txtMotivo.Text ?? "").Trim();
                if (obrigatorio && string.IsNullOrWhiteSpace(textoDigitado))
                {
                    lblErro.Text = "Informe o motivo antes de confirmar.";
                    lblErro.Visibility = Visibility.Visible;
                    txtMotivo.Focus();
                    return;
                }
                confirmou = true;
                dlg.Close();
            };

            botoes.Children.Add(btnCancelar);
            botoes.Children.Add(btnConfirmar);
            sp.Children.Add(botoes);
            dlg.Content = sp;
            dlg.Loaded += (s, e) => { txtMotivo.Focus(); txtMotivo.CaretIndex = txtMotivo.Text.Length; };
            dlg.ShowDialog();

            if (!confirmou) return;

            List<RegistroConferenciaManual> novaLista;
            try
            {
                novaLista = AnaliseProjetoLegal.MarcarConferenciaManual(_conferenciasManuais, achado, tipo, textoDigitado, DateTime.Now.ToString("dd/MM/yyyy HH:mm"));
            }
            catch (Exception ex)
            {
                AbrirDialogoConferencia(achado, tipo, textoDigitado, ex.Message);
                return;
            }

            _statusBarra.Text = $"Gravando conferência de {achado.RegraId}…";
            var enviado = EnviarParaRevit(app =>
            {
                var doc = GarantirDocumentoOrigem(app);
                ProjetoLegalGravado.VerificarPermissaoGravacao(doc);
                using var t = new Transaction(doc, $"Projeto Legal — {tituloAcao}");
                t.Start();
                ProjetoLegalGravado.GravarConferencias(doc, novaLista);
                t.Commit();
                return novaLista;
            }, (resObj, erro) =>
            {
                Dispatcher.Invoke(() =>
                {
                    if (!string.IsNullOrWhiteSpace(erro))
                    {
                        // Reabre o diálogo com o texto digitado intacto para o usuário não perder o que escreveu.
                        MostrarAvisoTopo(erro);
                        AbrirDialogoConferencia(achado, tipo, textoDigitado, erro);
                        return;
                    }
                    _conferenciasManuais = (List<RegistroConferenciaManual>)resObj;
                    AnaliseProjetoLegal.AplicarConferenciasManuais(_resultado, _conferenciasManuais);
                    LimparAvisoTopo();
                    AtualizarLista();
                    _statusBarra.Text = $"{achado.RegraId}: marcado como \"{tituloAcao}\" no projeto.";
                });
            });

            if (!enviado)
                AbrirDialogoConferencia(achado, tipo, textoDigitado, "O Revit está ocupado. Tente de novo.");
        }

        private void DesfazerConferencia(AchadoProjetoLegal achado)
        {
            if (_conferenciasIlegiveis)
            {
                MostrarAvisoTopo(string.IsNullOrWhiteSpace(_erroConferenciasIlegiveis)
                    ? "Os registros de conferência manual salvos estão ilegíveis. Não é possível gravar por cima."
                    : _erroConferenciasIlegiveis);
                return;
            }
            if (achado?.ConferenciaManual == null) return;
            var novaLista = AnaliseProjetoLegal.DesfazerConferenciaManual(_conferenciasManuais, achado.ConferenciaManual.Assinatura);
            EnviarParaRevit(app =>
            {
                var doc = GarantirDocumentoOrigem(app);
                ProjetoLegalGravado.VerificarPermissaoGravacao(doc);
                using var t = new Transaction(doc, "Projeto Legal — Desfazer conferência");
                t.Start();
                ProjetoLegalGravado.GravarConferencias(doc, novaLista);
                t.Commit();
                return novaLista;
            }, (resObj, erro) =>
            {
                Dispatcher.Invoke(() =>
                {
                    if (!string.IsNullOrWhiteSpace(erro))
                    {
                        MostrarAvisoTopo(erro);
                        return;
                    }
                    _conferenciasManuais = (List<RegistroConferenciaManual>)resObj;
                    AnaliseProjetoLegal.AplicarConferenciasManuais(_resultado, _conferenciasManuais);
                    LimparAvisoTopo();
                    AtualizarLista();
                    _statusBarra.Text = $"{achado.RegraId}: conferência manual desfeita.";
                });
            });
        }

        private Border CriarCardAchado(AchadoProjetoLegal a)
        {
            var corSituacao = a.EstaConferidoManualmente
                ? Azul
                : a.Situacao switch
                {
                    SituacaoAchado.Corrigir => Vermelho,
                    SituacaoAchado.ConferirAMao => Laranja,
                    SituacaoAchado.Ok => Verde,
                    _ => TextoSuave
                };
            var rotuloSit = a.EstaConferidoManualmente
                ? (a.ConferenciaManual.Tipo == TipoConferenciaManual.NaoSeAplica ? "NÃO SE APLICA (MANUAL)" : "JÁ CONFERI")
                : a.Situacao switch
                {
                    SituacaoAchado.Corrigir => "CORRIGIR",
                    SituacaoAchado.ConferirAMao => "CONFERIR À MÃO",
                    SituacaoAchado.Ok => "OK",
                    _ => "NÃO SE APLICA"
                };

            var card = new Border
            {
                Background = Fundo,
                BorderBrush = Borda,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 0, 0, 6),
                Cursor = Cursors.Hand
            };
            card.MouseLeftButtonUp += (s, e) => NavegarParaAchado(a);

            var sp = new StackPanel();
            var topo = new DockPanel();
            var badge = new TextBlock
            {
                Text = rotuloSit,
                Foreground = corSituacao,
                FontWeight = FontWeights.Bold,
                FontSize = 11,
                Margin = new Thickness(0, 0, 8, 0)
            };
            DockPanel.SetDock(badge, Dock.Left);
            topo.Children.Add(badge);

            var titulo = new TextBlock
            {
                Text = $"{a.RegraId} — {a.Titulo}",
                Foreground = Texto,
                FontWeight = FontWeights.SemiBold,
                FontSize = 12.5
            };
            topo.Children.Add(titulo);
            sp.Children.Add(topo);

            if (a.MudouDesdeConferencia)
            {
                sp.Children.Add(new TextBlock
                {
                    Text = "Aviso: mudou desde a última conferência.",
                    Foreground = Laranja,
                    FontWeight = FontWeights.SemiBold,
                    FontSize = 11.5,
                    Margin = new Thickness(0, 3, 0, 0)
                });
            }

            if (a.EstaConferidoManualmente)
            {
                var infoConf = $"Conferido em {a.ConferenciaManual.Data}";
                if (!string.IsNullOrWhiteSpace(a.ConferenciaManual.Motivo))
                    infoConf += $" — Motivo: {a.ConferenciaManual.Motivo}";
                sp.Children.Add(new TextBlock
                {
                    Text = infoConf,
                    Foreground = Cor(0x9C, 0xD2, 0xF5),
                    TextWrapping = TextWrapping.Wrap,
                    FontSize = 11.5,
                    Margin = new Thickness(0, 3, 0, 0)
                });
            }

            sp.Children.Add(new TextBlock
            {
                Text = a.Mensagem,
                Foreground = Texto,
                TextWrapping = TextWrapping.Wrap,
                FontSize = 12,
                Margin = new Thickness(0, 3, 0, 0)
            });

            if (!AnaliseProjetoLegal.DeveOcultarLinhaEncontrado(a.Mensagem, a.Encontrado))
            {
                sp.Children.Add(new TextBlock
                {
                    Text = $"Encontrado: {a.Encontrado}",
                    Foreground = TextoSuave,
                    TextWrapping = TextWrapping.Wrap,
                    FontSize = 11,
                    Margin = new Thickness(0, 2, 0, 0)
                });
            }

            if (a.Situacao == SituacaoAchado.Ok)
            {
                var gruposOk = AnaliseProjetoLegal.AgruparLocaisPorVista(a.Locais);
                if (gruposOk.Count == 0 && a.Folhas != null && a.Folhas.Count > 0)
                    gruposOk = a.Folhas.Select(f => new GrupoLocalVista { Folha = f, Quantidade = 1 }).ToList();

                if (gruposOk.Count > 0)
                {
                    var painelLocais = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
                    void PreencherGrupos(bool mostrarTodos)
                    {
                        painelLocais.Children.Clear();
                        painelLocais.Children.Add(new TextBlock { Text = "Locais: ", Foreground = TextoSuave, FontSize = 11 });
                        var limite = mostrarTodos ? gruposOk.Count : Math.Min(8, gruposOk.Count);
                        for (var i = 0; i < limite; i++)
                        {
                            var g = gruposOk[i];
                            var linkLoc = new TextBlock
                            {
                                Text = AnaliseProjetoLegal.FormatarRotuloLink(g.Rotulo),
                                Foreground = Azul,
                                FontSize = 11,
                                TextDecorations = TextDecorations.Underline,
                                Cursor = Cursors.Hand
                            };
                            linkLoc.MouseLeftButtonUp += (s, e) =>
                            {
                                e.Handled = true;
                                NavegarParaAchado(a, new LocalAchado { Folha = g.Folha, Vista = g.Vista, VistaId = g.VistaId });
                            };
                            painelLocais.Children.Add(linkLoc);

                            if (i < limite - 1)
                                painelLocais.Children.Add(new TextBlock { Text = "  |  ", Foreground = TextoSuave, FontSize = 11 });
                        }

                        if (!mostrarTodos && gruposOk.Count > 8)
                        {
                            painelLocais.Children.Add(new TextBlock { Text = "  ", FontSize = 11 });
                            var linkTodos = new TextBlock
                            {
                                Text = $"mostrar todos ({gruposOk.Count})",
                                Foreground = Laranja,
                                FontSize = 11,
                                TextDecorations = TextDecorations.Underline,
                                Cursor = Cursors.Hand
                            };
                            linkTodos.MouseLeftButtonUp += (s, e) => { e.Handled = true; PreencherGrupos(true); };
                            painelLocais.Children.Add(linkTodos);
                        }
                    }
                    PreencherGrupos(false);
                    sp.Children.Add(painelLocais);
                }
            }
            else
            {
                var locaisUnicos = (a.Locais ?? new List<LocalAchado>())
                    .GroupBy(l => $"{l.Folha}|{l.Vista}|{l.ElementoId}|{l.Descricao}", StringComparer.OrdinalIgnoreCase)
                    .Select(g => g.First())
                    .ToList();

                if (locaisUnicos.Count == 0 && a.Folhas != null && a.Folhas.Count > 0)
                    locaisUnicos = a.Folhas.Select(f => new LocalAchado { Folha = f }).ToList();

                if (locaisUnicos.Count > 0)
                {
                    var painelLocais = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
                    void PreencherLocais(bool mostrarTodos)
                    {
                        painelLocais.Children.Clear();
                        painelLocais.Children.Add(new TextBlock { Text = "Locais: ", Foreground = TextoSuave, FontSize = 11 });
                        var limite = mostrarTodos ? locaisUnicos.Count : Math.Min(8, locaisUnicos.Count);
                        for (var i = 0; i < limite; i++)
                        {
                            var loc = locaisUnicos[i];
                            var partes = new List<string>();
                            var folhaLimpa = AnaliseProjetoLegal.FormatarRotuloLink(loc.Folha);
                            var vistaLimpa = AnaliseProjetoLegal.FormatarRotuloLink(loc.Vista);
                            var descLimpa = AnaliseProjetoLegal.FormatarRotuloLink(loc.Descricao);
                            if (!string.IsNullOrWhiteSpace(folhaLimpa)) partes.Add(folhaLimpa);
                            if (!string.IsNullOrWhiteSpace(vistaLimpa)) partes.Add(vistaLimpa);
                            if (!string.IsNullOrWhiteSpace(descLimpa)) partes.Add(descLimpa);
                            var rotulo = partes.Count > 0 ? string.Join(" · ", partes) : AnaliseProjetoLegal.FormatarRotuloLink(loc.ElementoId);

                            var linkLoc = new TextBlock
                            {
                                Text = rotulo,
                                Foreground = Azul,
                                FontSize = 11,
                                TextDecorations = TextDecorations.Underline,
                                Cursor = Cursors.Hand
                            };
                            linkLoc.MouseLeftButtonUp += (s, e) => { e.Handled = true; NavegarParaAchado(a, loc); };
                            painelLocais.Children.Add(linkLoc);

                            if (!string.IsNullOrWhiteSpace(loc.ElementoId) && !string.IsNullOrWhiteSpace(loc.Folha))
                            {
                                painelLocais.Children.Add(new TextBlock { Text = " (", Foreground = TextoSuave, FontSize = 10 });
                                var linkFolha = new TextBlock
                                {
                                    Text = "folha",
                                    Foreground = TextoSuave,
                                    FontSize = 10,
                                    TextDecorations = TextDecorations.Underline,
                                    Cursor = Cursors.Hand
                                };
                                linkFolha.MouseLeftButtonUp += (s, e) =>
                                {
                                    e.Handled = true;
                                    NavegarParaAchado(a, new LocalAchado { Folha = loc.Folha });
                                };
                                painelLocais.Children.Add(linkFolha);
                                painelLocais.Children.Add(new TextBlock { Text = ")", Foreground = TextoSuave, FontSize = 10 });
                            }

                            if (i < limite - 1)
                                painelLocais.Children.Add(new TextBlock { Text = "  |  ", Foreground = TextoSuave, FontSize = 11 });
                        }

                        if (!mostrarTodos && locaisUnicos.Count > 8)
                        {
                            painelLocais.Children.Add(new TextBlock { Text = "  ", FontSize = 11 });
                            var linkTodos = new TextBlock
                            {
                                Text = $"mostrar todos ({locaisUnicos.Count})",
                                Foreground = Laranja,
                                FontSize = 11,
                                TextDecorations = TextDecorations.Underline,
                                Cursor = Cursors.Hand
                            };
                            linkTodos.MouseLeftButtonUp += (s, e) => { e.Handled = true; PreencherLocais(true); };
                            painelLocais.Children.Add(linkTodos);
                        }
                    }
                    PreencherLocais(false);
                    sp.Children.Add(painelLocais);
                }
            }

            if (a.EstaConferidoManualmente)
            {
                var barraConf = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
                var btnDesfazer = CriarBotaoCard("Desfazer");
                btnDesfazer.Click += (s, e) => { e.Handled = true; DesfazerConferencia(a); };
                barraConf.Children.Add(btnDesfazer);
                sp.Children.Add(barraConf);
            }
            else if (a.Situacao == SituacaoAchado.ConferirAMao || a.Situacao == SituacaoAchado.Corrigir)
            {
                var barraAcoes = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
                if (a.Situacao == SituacaoAchado.ConferirAMao)
                {
                    var btnConf = CriarBotaoCard("Já conferi");
                    btnConf.Margin = new Thickness(0, 0, 8, 0);
                    btnConf.Click += (s, e) => { e.Handled = true; AbrirDialogoConferencia(a, TipoConferenciaManual.JaConferido); };
                    barraAcoes.Children.Add(btnConf);
                }
                var btnNsa = CriarBotaoCard("Não se aplica");
                btnNsa.Click += (s, e) => { e.Handled = true; AbrirDialogoConferencia(a, TipoConferenciaManual.NaoSeAplica); };
                barraAcoes.Children.Add(btnNsa);
                sp.Children.Add(barraAcoes);
            }

            card.Child = sp;
            return card;
        }

        private static Button CriarBotaoCard(string texto) => new Button
        {
            Content = texto,
            Padding = new Thickness(10, 3, 10, 3),
            Background = Painel,
            Foreground = Texto,
            BorderBrush = Borda,
            BorderThickness = new Thickness(1),
            FontSize = 11,
            Cursor = Cursors.Hand
        };

        private static void AdicionarCampo(Grid g, int row, int col, int colSpan, string rotulo, UIElement controle)
        {
            var sp = new StackPanel { Margin = new Thickness(4, 2, 4, 2) };
            sp.Children.Add(new TextBlock { Text = rotulo, Foreground = TextoSuave, FontSize = 11, Margin = new Thickness(0, 0, 0, 2) });
            sp.Children.Add(controle);
            Grid.SetRow(sp, row);
            Grid.SetColumn(sp, col);
            Grid.SetColumnSpan(sp, colSpan);
            g.Children.Add(sp);
        }

        private static void AdicionarCampoComAviso(Grid g, int row, int col, string rotulo, TextBox caixa, TextBlock aviso)
        {
            caixa.Width = 96;
            caixa.HorizontalAlignment = HorizontalAlignment.Left;
            var linha = new Grid();
            linha.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            linha.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(caixa, 0);
            linha.Children.Add(caixa);
            Grid.SetColumn(aviso, 1);
            linha.Children.Add(aviso);

            var sp = new StackPanel { Margin = new Thickness(4, 2, 4, 2) };
            sp.Children.Add(new TextBlock { Text = rotulo, Foreground = TextoSuave, FontSize = 11, Margin = new Thickness(0, 0, 0, 2) });
            sp.Children.Add(linha);
            Grid.SetRow(sp, row);
            Grid.SetColumn(sp, col);
            g.Children.Add(sp);
        }

        private static TextBlock CriarAvisoCampo() => new TextBlock
        {
            Foreground = Vermelho,
            FontSize = 11,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0),
            Visibility = Visibility.Collapsed
        };

        private static TextBox CriarCaixa(string texto) => new TextBox
        {
            Text = texto ?? "",
            Background = Fundo,
            Foreground = Texto,
            BorderBrush = Borda,
            Padding = new Thickness(6, 4, 6, 4),
            FontSize = 12
        };

        private static ComboBox CriarCombo(IEnumerable<string> itens, int selIndex)
        {
            var cb = new ComboBox { FontSize = 12, Padding = new Thickness(6, 4, 6, 4) };
            foreach (var it in itens) cb.Items.Add(it);
            cb.SelectedIndex = selIndex >= 0 && selIndex < cb.Items.Count ? selIndex : 0;
            return cb;
        }

        private static Button CriarBotao(string texto, bool secundario) => new Button
        {
            Content = texto,
            Padding = new Thickness(14, 6, 14, 6),
            Background = secundario ? Fundo : Azul,
            Foreground = secundario ? Texto : Brushes.White,
            BorderBrush = Borda,
            BorderThickness = new Thickness(secundario ? 1 : 0),
            FontWeight = FontWeights.SemiBold,
            Cursor = Cursors.Hand
        };

        private static SolidColorBrush Cor(byte r, byte g, byte b)
        {
            var br = new SolidColorBrush(System.Windows.Media.Color.FromRgb(r, g, b));
            br.Freeze();
            return br;
        }
    }
}
