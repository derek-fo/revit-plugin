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
    internal class NivelItemPlano
    {
        public string UniqueId { get; set; }
        public string Nome { get; set; }
        public double CotaMetros { get; set; }
        public bool JaCriado { get; set; }
        public bool Vazio { get; set; }
        public bool LimitesOcultos { get; set; }
        public bool Criar { get; set; }
        public bool Refazer { get; set; }
    }

    /// <summary>Janela modal simples em WPF para escolher os níveis dos planos de área.</summary>
    internal class JanelaPlanosArea : Window
    {
        private static readonly Brush Fundo = Cor(0x22, 0x29, 0x33);
        private static readonly Brush Painel = Cor(0x2B, 0x34, 0x40);
        private static readonly Brush Borda = Cor(0x3F, 0x4B, 0x5C);
        private static readonly Brush Texto = Cor(0xE6, 0xEC, 0xF2);
        private static readonly Brush TextoSuave = Cor(0x9A, 0xA7, 0xB8);
        private static readonly Brush Alerta = Cor(0xF0, 0xA8, 0x3C);
        private static readonly Brush Azul = Cor(0x06, 0x96, 0xD7);

        private readonly TextBlock _avisoProximos;
        private readonly TextBlock _avisoRefazer;

        public List<NivelItemPlano> Itens { get; }

        public JanelaPlanosArea(List<NivelItemPlano> itens, string nomeEsquema)
        {
            Itens = itens;
            Title = $"Planos de área — {Identidade.Nome}";
            Width = 560;
            Height = 560;
            MinWidth = 460;
            MinHeight = 380;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = Fundo;
            Foreground = Texto;
            Icon = Icone.PlanosArea(32, escuro: true);

            var root = new Grid { Margin = new Thickness(18) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var topo = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            topo.Children.Add(new TextBlock
            {
                Text = $"Esquema: {nomeEsquema}",
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Foreground = Texto
            });
            topo.Children.Add(new TextBlock
            {
                Text = "Escolha os pavimentos para criar planos de área pela face externa das paredes. Planos já criados não são alterados, a menos que você marque \"Refazer contorno\".",
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 4, 0, 0),
                Foreground = TextoSuave,
                FontSize = 12
            });
            Grid.SetRow(topo, 0);
            root.Children.Add(topo);

            var lista = new StackPanel { Margin = new Thickness(8) };
            var br = CultureInfo.GetCultureInfo("pt-BR");

            foreach (var item in Itens)
            {
                var linha = new Grid { Margin = new Thickness(0, 4, 0, 4) };
                linha.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                linha.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var cota = item.CotaMetros.ToString("0.00", br);
                var sufixo = item.LimitesOcultos
                    ? " — limites ocultos (ligue VV → Linhas → Limite de área)"
                    : item.Vazio ? " — vazio" : item.JaCriado ? " — já criado" : "";
                var chk = new CheckBox
                {
                    Content = $"{item.Nome} ({cota} m){sufixo}",
                    IsChecked = item.Criar,
                    IsEnabled = !item.JaCriado,
                    Foreground = item.JaCriado ? TextoSuave : Texto,
                    VerticalAlignment = VerticalAlignment.Center
                };
                chk.Checked += (s, e) => { item.Criar = true; AtualizarAvisos(); };
                chk.Unchecked += (s, e) => { item.Criar = false; AtualizarAvisos(); };
                Grid.SetColumn(chk, 0);
                linha.Children.Add(chk);

                if (item.JaCriado)
                {
                    var refazer = new CheckBox
                    {
                        Content = "Refazer contorno",
                        IsChecked = item.Refazer,
                        IsEnabled = !item.LimitesOcultos,
                        Foreground = item.LimitesOcultos ? TextoSuave : Texto,
                        Margin = new Thickness(12, 0, 0, 0),
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    refazer.Checked += (s, e) => { item.Refazer = true; AtualizarAvisos(); };
                    refazer.Unchecked += (s, e) => { item.Refazer = false; AtualizarAvisos(); };
                    Grid.SetColumn(refazer, 1);
                    linha.Children.Add(refazer);
                }

                lista.Children.Add(linha);
            }

            var scroll = new Border
            {
                Background = Painel,
                BorderBrush = Borda,
                BorderThickness = new Thickness(1),
                Child = new ScrollViewer
                {
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    Content = lista
                }
            };
            Grid.SetRow(scroll, 1);
            root.Children.Add(scroll);

            var avisosPainel = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
            _avisoProximos = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                Foreground = Alerta,
                FontSize = 12,
                Visibility = Visibility.Collapsed
            };
            _avisoRefazer = new TextBlock
            {
                Text = "As linhas criadas pelo plugin serão apagadas, inclusive as que você editou, como uma garagem incluída à mão.",
                TextWrapping = TextWrapping.Wrap,
                Foreground = Alerta,
                FontSize = 12,
                Margin = new Thickness(0, 4, 0, 0),
                Visibility = Visibility.Collapsed
            };
            avisosPainel.Children.Add(_avisoProximos);
            avisosPainel.Children.Add(_avisoRefazer);
            Grid.SetRow(avisosPainel, 2);
            root.Children.Add(avisosPainel);

            var rodape = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 14, 0, 0)
            };

            var cancelar = new Button
            {
                Content = "Cancelar",
                Padding = new Thickness(14, 7, 14, 7),
                Margin = new Thickness(0, 0, 8, 0),
                Background = Painel,
                Foreground = Texto,
                BorderBrush = Borda,
                IsCancel = true
            };
            rodape.Children.Add(cancelar);

            var confirmar = new Button
            {
                Content = "Criar planos",
                Padding = new Thickness(16, 7, 16, 7),
                Background = Azul,
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                FontWeight = FontWeights.SemiBold,
                IsDefault = true
            };
            confirmar.Click += (s, e) =>
            {
                if (!Itens.Any(i => i.Criar || i.Refazer))
                {
                    MessageBox.Show(this, "Marque pelo menos um nível para criar ou refazer.", Title, MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                if (Itens.Any(i => i.Refazer && !i.Vazio))
                {
                    var resp = MessageBox.Show(
                        this,
                        "As linhas criadas pelo plugin serão apagadas, inclusive as que você editou, como uma garagem incluída à mão.\n\nDeseja continuar?",
                        Title,
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Warning);
                    if (resp != MessageBoxResult.Yes) return;
                }
                DialogResult = true;
            };
            rodape.Children.Add(confirmar);

            Grid.SetRow(rodape, 3);
            root.Children.Add(rodape);
            Content = root;

            AtualizarAvisos();
        }

        private void AtualizarAvisos()
        {
            var marcados = Itens.Where(i => i.Criar || i.Refazer).OrderBy(i => i.CotaMetros).ToList();
            var paresProximos = new List<string>();
            for (var i = 0; i < marcados.Count - 1; i++)
            {
                if (Math.Abs(marcados[i + 1].CotaMetros - marcados[i].CotaMetros) < 2.0)
                    paresProximos.Add($"{marcados[i].Nome} e {marcados[i + 1].Nome}");
            }

            if (paresProximos.Count > 0)
            {
                _avisoProximos.Text = $"Níveis a menos de 2,00 m ({string.Join("; ", paresProximos)}): podem medir as mesmas paredes.";
                _avisoProximos.Visibility = Visibility.Visible;
            }
            else
            {
                _avisoProximos.Visibility = Visibility.Collapsed;
            }

            _avisoRefazer.Visibility = Itens.Any(i => i.Refazer && !i.Vazio) ? Visibility.Visible : Visibility.Collapsed;
        }

        private static SolidColorBrush Cor(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }
    }
}
