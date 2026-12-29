using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Prancheta.Regras;

namespace Prancheta.Revit
{
    internal class ItemSepararPavimento
    {
        public string Id { get; set; } = "";
        public string NomeLimpo { get; set; } = "";
        public double Area { get; set; }
        public double Elevacao { get; set; }
        public bool Separado { get; set; }
    }

    /// <summary>Janela modal para escolher quais pavimentos devem sair em linha própria no quadro.</summary>
    internal class JanelaSepararPavimentos : Window
    {
        private static readonly Brush Fundo = Cor(0x22, 0x29, 0x33);
        private static readonly Brush Painel = Cor(0x2B, 0x34, 0x40);
        private static readonly Brush Borda = Cor(0x3F, 0x4B, 0x5C);
        private static readonly Brush Texto = Cor(0xE6, 0xEC, 0xF2);
        private static readonly Brush TextoSuave = Cor(0x9A, 0xA7, 0xB8);
        private static readonly Brush Azul = Cor(0x06, 0x96, 0xD7);

        public List<ItemSepararPavimento> Itens { get; }

        public JanelaSepararPavimentos(List<ItemSepararPavimento> itens)
        {
            Itens = itens;
            Title = $"Separar pavimentos — {Identidade.Nome}";
            Width = 540;
            Height = 480;
            MinWidth = 440;
            MinHeight = 320;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Fundo;
            Foreground = Texto;
            Icon = Icone.AtualizarQuadro(32, escuro: true);

            var ptBr = CultureInfo.GetCultureInfo("pt-BR");
            var root = new Grid { Margin = new Thickness(18) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var topo = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            topo.Children.Add(new TextBlock
            {
                Text = "Separar pavimentos com mesma área",
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Foreground = Texto
            });
            topo.Children.Add(new TextBlock
            {
                Text = "Marque \"Linha própria no quadro\" nos pavimentos que não devem ser agrupados como pavimento tipo.",
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 4, 0, 0),
                Foreground = TextoSuave,
                FontSize = 12
            });
            Grid.SetRow(topo, 0);
            root.Children.Add(topo);

            var lista = new StackPanel { Margin = new Thickness(8) };
            foreach (var item in Itens)
            {
                var linha = new Grid { Margin = new Thickness(4, 5, 4, 5) };
                linha.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                linha.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                linha.Children.Add(new TextBlock
                {
                    Text = $"{item.NomeLimpo} — {item.Area.ToString("N2", ptBr)} m²",
                    Foreground = Texto,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 10, 0)
                });

                var cb = new CheckBox
                {
                    Content = "Linha própria no quadro",
                    IsChecked = item.Separado,
                    Foreground = Texto,
                    VerticalContentAlignment = VerticalAlignment.Center
                };
                cb.Checked += (s, e) => item.Separado = true;
                cb.Unchecked += (s, e) => item.Separado = false;
                Grid.SetColumn(cb, 1);
                linha.Children.Add(cb);

                lista.Children.Add(linha);
            }

            var scroll = new ScrollViewer
            {
                Content = lista,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = Painel,
                BorderBrush = Borda,
                BorderThickness = new Thickness(1)
            };
            var bordaLista = new Border
            {
                Child = scroll,
                Background = Painel,
                BorderBrush = Borda,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4)
            };
            Grid.SetRow(bordaLista, 1);
            root.Children.Add(bordaLista);

            var rodape = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 14, 0, 0)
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
            Grid.SetRow(rodape, 2);
            root.Children.Add(rodape);

            Content = root;
        }

        private static Brush Cor(byte r, byte g, byte b) => new SolidColorBrush(Color.FromRgb(r, g, b));
    }
}
