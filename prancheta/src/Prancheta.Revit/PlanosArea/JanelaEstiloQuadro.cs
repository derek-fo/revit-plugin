using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Prancheta.Regras;

namespace Prancheta.Revit
{
    /// <summary>Janela modal para escolher os estilos de texto/linha, largura do selo e linhas opcionais do quadro.</summary>
    internal class JanelaEstiloQuadro : Window
    {
        private static readonly Brush Fundo = Cor(0x22, 0x29, 0x33);
        private static readonly Brush Painel = Cor(0x2B, 0x34, 0x40);
        private static readonly Brush Borda = Cor(0x3F, 0x4B, 0x5C);
        private static readonly Brush Texto = Cor(0xE6, 0xEC, 0xF2);
        private static readonly Brush TextoSuave = Cor(0x9A, 0xA7, 0xB8);
        private static readonly Brush Azul = Cor(0x06, 0x96, 0xD7);

        private readonly ComboBox _comboTexto;
        private readonly ComboBox _comboTextoNegrito;
        private readonly ComboBox _comboTextoTitulo;
        private readonly ComboBox _comboLinha;
        private readonly TextBox _caixaLargura;
        private readonly CheckBox _chkTo;
        private readonly CheckBox _chkIa;
        private readonly CheckBox _chkAlt;
        private readonly CheckBox _chkTestada;
        private readonly CheckBox _chkZona;
        private readonly CheckBox _chkBalanco;

        public string TipoTextoSelecionado => _comboTexto.SelectedItem as string ?? "";
        public string TipoTextoNegritoSelecionado => _comboTextoNegrito.SelectedItem as string ?? "";
        public string TipoTextoTituloSelecionado => _comboTextoTitulo.SelectedItem as string ?? "";
        public string EstiloLinhaSelecionado => _comboLinha.SelectedItem as string ?? "";
        public double LarguraTotalMm { get; private set; } = 170.0;

        public OpcoesQuadro OpcoesSelecionadas => new OpcoesQuadro
        {
            IncluirTaxaOcupacao = _chkTo.IsChecked == true,
            IncluirIndiceAproveitamento = _chkIa.IsChecked == true,
            IncluirAltura = _chkAlt.IsChecked == true,
            IncluirTestada = _chkTestada.IsChecked == true,
            IncluirZonaRegime = _chkZona.IsChecked == true,
            IncluirBalancoMaximo = _chkBalanco.IsChecked == true
        };

        public JanelaEstiloQuadro(
            IList<string> tiposTexto,
            IList<string> estilosLinha,
            PreferenciasQuadro atual)
        {
            Title = "Estilo do quadro — Prancheta";
            Width = 480;
            SizeToContent = SizeToContent.Height;
            MinHeight = 420;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Fundo;
            Foreground = Texto;
            Icon = Icone.AtualizarQuadro(32, escuro: true);

            var opcoes = atual?.Opcoes ?? new OpcoesQuadro();
            var larguraAtual = atual != null && atual.LarguraTotalMm >= 60.0 ? atual.LarguraTotalMm : 170.0;

            var root = new StackPanel { Margin = new Thickness(18) };
            root.Children.Add(new TextBlock
            {
                Text = "Configurações do quadro de áreas",
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Foreground = Texto
            });
            root.Children.Add(new TextBlock
            {
                Text = "Essas escolhas ficam salvas neste projeto e podem ser alteradas depois.",
                Margin = new Thickness(0, 4, 0, 12),
                Foreground = TextoSuave,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap
            });

            _comboTexto = Combo(root, "Tipo de texto normal (3,5 mm):", tiposTexto, atual?.NomeTipoTexto, "3,5", "3.5", "2,5", "2.5", "2,0", "2.0");
            _comboTextoNegrito = Combo(root, "Tipo de texto negrito (3,5 mm negrito):", tiposTexto, atual?.NomeTipoTextoNegrito, "negrito", "bold", "3,5", "3.5");
            _comboTextoTitulo = Combo(root, "Tipo de texto do título (3 mm negrito):", tiposTexto, atual?.NomeTipoTextoTitulo, "3,0", "3.0", "3mm", "titulo", "negrito", "bold");
            _comboLinha = Combo(root, "Estilo de linha (fina 0,1 mm):", estilosLinha, atual?.NomeEstiloLinha, "0,1", "0.1", "finas", "thin", "media");

            root.Children.Add(new TextBlock { Text = "Largura total no papel (mm, padrão 170):", Foreground = Texto, Margin = new Thickness(0, 0, 0, 4) });
            _caixaLargura = new TextBox
            {
                Text = larguraAtual.ToString("0.##", CultureInfo.GetCultureInfo("pt-BR")),
                Height = 28,
                Padding = new Thickness(6, 4, 6, 4),
                Background = Painel,
                Foreground = Texto,
                CaretBrush = Texto,
                BorderBrush = Borda,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 0, 12)
            };
            root.Children.Add(_caixaLargura);

            root.Children.Add(new TextBlock { Text = "Linhas opcionais:", Foreground = Texto, Margin = new Thickness(0, 0, 0, 6) });
            var gridOpc = new Grid { Margin = new Thickness(0, 0, 0, 16) };
            gridOpc.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            gridOpc.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var colEsq = new StackPanel();
            var colDir = new StackPanel();
            _chkTo = Check(colEsq, "Taxa de ocupação", opcoes.IncluirTaxaOcupacao);
            _chkIa = Check(colEsq, "Índice de aproveitamento", opcoes.IncluirIndiceAproveitamento);
            _chkAlt = Check(colEsq, "Altura", opcoes.IncluirAltura);
            _chkTestada = Check(colDir, "Testada", opcoes.IncluirTestada);
            _chkZona = Check(colDir, "Zona e regime", opcoes.IncluirZonaRegime);
            _chkBalanco = Check(colDir, "Balanço máximo", opcoes.IncluirBalancoMaximo);

            Grid.SetColumn(colEsq, 0);
            Grid.SetColumn(colDir, 1);
            gridOpc.Children.Add(colEsq);
            gridOpc.Children.Add(colDir);
            root.Children.Add(gridOpc);

            var rodape = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            var cancelar = new Button
            {
                Content = "Cancelar",
                Width = 96,
                Height = 32,
                Margin = new Thickness(0, 0, 8, 0),
                IsCancel = true,
                Background = Painel,
                Foreground = Texto,
                BorderBrush = Borda
            };
            var ok = new Button
            {
                Content = "Confirmar",
                Width = 110,
                Height = 32,
                IsDefault = true,
                Background = Azul,
                Foreground = Brushes.White,
                BorderBrush = Azul,
                FontWeight = FontWeights.SemiBold
            };
            ok.Click += (s, e) =>
            {
                var textoLarg = (_caixaLargura.Text ?? "").Trim().Replace(",", ".");
                if (!double.TryParse(textoLarg, NumberStyles.Any, CultureInfo.InvariantCulture, out var larg) || larg < 60.0 || larg > 1000.0)
                {
                    MessageBox.Show("Informe uma largura válida entre 60 mm e 1000 mm.", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                LarguraTotalMm = larg;
                DialogResult = true;
                Close();
            };
            rodape.Children.Add(cancelar);
            rodape.Children.Add(ok);
            root.Children.Add(rodape);

            Content = root;
        }

        private static ComboBox Combo(StackPanel pai, string rotulo, IList<string> opcoes, string atual, params string[] pistas)
        {
            pai.Children.Add(new TextBlock { Text = rotulo, Foreground = Texto, Margin = new Thickness(0, 0, 0, 4) });
            var cb = new ComboBox
            {
                ItemsSource = opcoes,
                SelectedItem = SelecionarPadrao(opcoes, atual, pistas),
                Margin = new Thickness(0, 0, 0, 10),
                Height = 28
            };
            pai.Children.Add(cb);
            return cb;
        }

        private static CheckBox Check(StackPanel pai, string rotulo, bool marcado)
        {
            var cb = new CheckBox
            {
                Content = rotulo,
                IsChecked = marcado,
                Foreground = Texto,
                Margin = new Thickness(0, 3, 8, 3),
                VerticalContentAlignment = VerticalAlignment.Center
            };
            pai.Children.Add(cb);
            return cb;
        }

        private static string SelecionarPadrao(IList<string> opcoes, string atual, params string[] pistas)
        {
            if (opcoes == null || opcoes.Count == 0) return null;
            if (!string.IsNullOrWhiteSpace(atual))
            {
                var exato = opcoes.FirstOrDefault(o => string.Equals(o, atual, StringComparison.OrdinalIgnoreCase));
                if (exato != null) return exato;
            }
            foreach (var p in pistas)
            {
                var achado = opcoes.FirstOrDefault(o => o.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0);
                if (achado != null) return achado;
            }
            return opcoes[0];
        }

        private static Brush Cor(byte r, byte g, byte b) => new SolidColorBrush(Color.FromRgb(r, g, b));
    }
}
