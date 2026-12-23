using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Prancheta.Regras;

namespace Prancheta.Revit
{
    internal class TipoPermeavelItem
    {
        public string Nome { get; set; }
        public bool EhRegiao { get; set; }
        public bool Marcado { get; set; }
    }

    /// <summary>Janela modal para escolher os tipos de piso e região preenchida permeáveis.</summary>
    internal class JanelaTiposPermeaveis : Window
    {
        private static readonly Brush Fundo = Cor(0x22, 0x29, 0x33);
        private static readonly Brush Painel = Cor(0x2B, 0x34, 0x40);
        private static readonly Brush Borda = Cor(0x3F, 0x4B, 0x5C);
        private static readonly Brush Texto = Cor(0xE6, 0xEC, 0xF2);
        private static readonly Brush TextoSuave = Cor(0x9A, 0xA7, 0xB8);
        private static readonly Brush Azul = Cor(0x06, 0x96, 0xD7);

        public List<TipoPermeavelItem> Itens { get; }

        public JanelaTiposPermeaveis(List<TipoPermeavelItem> itens)
        {
            Itens = itens;
            Title = "Tipos permeáveis — Prancheta";
            Width = 520;
            Height = 520;
            MinWidth = 420;
            MinHeight = 360;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Fundo;
            Foreground = Texto;
            Icon = Icone.AtualizarQuadro(32, escuro: true);

            var root = new Grid { Margin = new Thickness(18) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var topo = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            topo.Children.Add(new TextBlock
            {
                Text = "Selecione os tipos de área permeável",
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Foreground = Texto
            });
            topo.Children.Add(new TextBlock
            {
                Text = "Marque os tipos de piso e de região preenchida que representam áreas permeáveis neste projeto (ex.: grama, piso drenante). Essa escolha fica salva no arquivo.",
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
                var rotulo = item.EhRegiao ? $"[Região] {item.Nome}" : $"[Piso] {item.Nome}";
                var cb = new CheckBox
                {
                    Content = rotulo,
                    IsChecked = item.Marcado,
                    Foreground = Texto,
                    Margin = new Thickness(4, 5, 4, 5),
                    VerticalContentAlignment = VerticalAlignment.Center
                };
                cb.Checked += (s, e) => item.Marcado = true;
                cb.Unchecked += (s, e) => item.Marcado = false;
                lista.Children.Add(cb);
            }

            if (Itens.Count == 0)
            {
                lista.Children.Add(new TextBlock
                {
                    Text = "Nenhum tipo de piso ou região preenchida encontrado no projeto.",
                    Foreground = TextoSuave,
                    Margin = new Thickness(6),
                    TextWrapping = TextWrapping.Wrap
                });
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

        public static bool DevePreMarcar(string nome)
        {
            var norm = MedicaoProjeto.NormalizarTexto(nome);
            return norm.Contains("grama") || norm.Contains("drenante") || norm.Contains("permeav");
        }

        private static Brush Cor(byte r, byte g, byte b) => new SolidColorBrush(Color.FromRgb(r, g, b));
    }
}
