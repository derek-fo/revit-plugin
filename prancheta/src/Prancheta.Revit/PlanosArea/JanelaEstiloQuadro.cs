using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Prancheta.Revit
{
    /// <summary>Janela modal para escolher o tipo de texto e o estilo de linha do quadro de áreas.</summary>
    internal class JanelaEstiloQuadro : Window
    {
        private static readonly Brush Fundo = Cor(0x22, 0x29, 0x33);
        private static readonly Brush Painel = Cor(0x2B, 0x34, 0x40);
        private static readonly Brush Borda = Cor(0x3F, 0x4B, 0x5C);
        private static readonly Brush Texto = Cor(0xE6, 0xEC, 0xF2);
        private static readonly Brush TextoSuave = Cor(0x9A, 0xA7, 0xB8);
        private static readonly Brush Azul = Cor(0x06, 0x96, 0xD7);

        private readonly ComboBox _comboTexto;
        private readonly ComboBox _comboLinha;

        public string TipoTextoSelecionado => _comboTexto.SelectedItem as string ?? "";
        public string EstiloLinhaSelecionado => _comboLinha.SelectedItem as string ?? "";

        public JanelaEstiloQuadro(
            IList<string> tiposTexto,
            IList<string> estilosLinha,
            string textoAtual,
            string linhaAtual)
        {
            Title = "Estilo do quadro — Prancheta";
            Width = 460;
            Height = 290;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Fundo;
            Foreground = Texto;
            Icon = Icone.AtualizarQuadro(32, escuro: true);

            var root = new StackPanel { Margin = new Thickness(18) };
            root.Children.Add(new TextBlock
            {
                Text = "Escolha os estilos do template para o quadro",
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Foreground = Texto
            });
            root.Children.Add(new TextBlock
            {
                Text = "Essas escolhas ficam salvas neste projeto e podem ser alteradas depois.",
                Margin = new Thickness(0, 4, 0, 14),
                Foreground = TextoSuave,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap
            });

            root.Children.Add(new TextBlock { Text = "Tipo de texto:", Foreground = Texto, Margin = new Thickness(0, 0, 0, 4) });
            _comboTexto = new ComboBox
            {
                ItemsSource = tiposTexto,
                SelectedItem = SelecionarPadrao(tiposTexto, textoAtual, "2,0", "2.0", "2,5", "2.5"),
                Margin = new Thickness(0, 0, 0, 12),
                Height = 28
            };
            root.Children.Add(_comboTexto);

            root.Children.Add(new TextBlock { Text = "Estilo de linha:", Foreground = Texto, Margin = new Thickness(0, 0, 0, 4) });
            _comboLinha = new ComboBox
            {
                ItemsSource = estilosLinha,
                SelectedItem = SelecionarPadrao(estilosLinha, linhaAtual, "finas", "thin", "media", "medium"),
                Margin = new Thickness(0, 0, 0, 18),
                Height = 28
            };
            root.Children.Add(_comboLinha);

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
            ok.Click += (s, e) => { DialogResult = true; Close(); };
            rodape.Children.Add(cancelar);
            rodape.Children.Add(ok);
            root.Children.Add(rodape);

            Content = root;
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
