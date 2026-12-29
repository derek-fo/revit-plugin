using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Prancheta.Regras;

namespace Prancheta.Revit
{
    internal class TipoPermeavelItem
    {
        public string Nome { get; set; }
        public bool EhRegiao { get; set; }
        public bool UsadoNoProjeto { get; set; }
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

        private readonly TextBox _busca;
        private readonly CheckBox _mostrarTodos;
        private readonly TextBlock _contador;
        private readonly StackPanel _lista;

        public List<TipoPermeavelItem> Itens { get; }

        public JanelaTiposPermeaveis(List<TipoPermeavelItem> itens)
        {
            Itens = itens;
            Title = $"Tipos permeáveis — {Identidade.Nome}";
            Width = 540;
            Height = 560;
            MinWidth = 440;
            MinHeight = 380;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Fundo;
            Foreground = Texto;
            Icon = Icone.AtualizarQuadro(32, escuro: true);

            var root = new Grid { Margin = new Thickness(18) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var topo = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            topo.Children.Add(new TextBlock
            {
                Text = "Selecione os tipos de área permeável",
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Foreground = Texto
            });
            topo.Children.Add(new TextBlock
            {
                Text = "Marque os tipos de piso e de região preenchida que representam áreas permeáveis neste projeto.",
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 4, 0, 0),
                Foreground = TextoSuave,
                FontSize = 12
            });
            Grid.SetRow(topo, 0);
            root.Children.Add(topo);

            // Barra de busca e opção "Mostrar todos os tipos"
            var filtros = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            var buscaPanel = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            buscaPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            buscaPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            buscaPanel.Children.Add(new TextBlock
            {
                Text = "Buscar:",
                Foreground = TextoSuave,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            });

            _busca = new TextBox
            {
                Height = 28,
                Padding = new Thickness(6, 4, 6, 4),
                Background = Painel,
                Foreground = Texto,
                CaretBrush = Texto,
                BorderBrush = Borda,
                BorderThickness = new Thickness(1)
            };
            _busca.TextChanged += (s, e) => AtualizarLista();
            Grid.SetColumn(_busca, 1);
            buscaPanel.Children.Add(_busca);
            filtros.Children.Add(buscaPanel);

            var opcoesLinha = new Grid();
            opcoesLinha.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            opcoesLinha.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _mostrarTodos = new CheckBox
            {
                Content = "Mostrar todos os tipos",
                IsChecked = false,
                Foreground = Texto,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            _mostrarTodos.Checked += (s, e) => AtualizarLista();
            _mostrarTodos.Unchecked += (s, e) => AtualizarLista();
            opcoesLinha.Children.Add(_mostrarTodos);

            _contador = new TextBlock
            {
                Foreground = TextoSuave,
                VerticalAlignment = VerticalAlignment.Center,
                FontSize = 12
            };
            Grid.SetColumn(_contador, 1);
            opcoesLinha.Children.Add(_contador);
            filtros.Children.Add(opcoesLinha);

            Grid.SetRow(filtros, 1);
            root.Children.Add(filtros);

            _lista = new StackPanel { Margin = new Thickness(8) };
            var scroll = new ScrollViewer
            {
                Content = _lista,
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
            Grid.SetRow(bordaLista, 2);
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
            Grid.SetRow(rodape, 3);
            root.Children.Add(rodape);

            Content = root;
            Loaded += (s, e) =>
            {
                _busca.Focus();
                Keyboard.Focus(_busca);
            };
            AtualizarLista();
        }

        private void AtualizarLista()
        {
            _lista.Children.Clear();
            var termo = MedicaoProjeto.NormalizarTexto(_busca.Text?.Trim() ?? "");
            var mostrarTodos = _mostrarTodos.IsChecked == true;

            var filtrados = Itens
                .Where(i => (mostrarTodos || i.UsadoNoProjeto || i.Marcado)
                    && (string.IsNullOrEmpty(termo) || MedicaoProjeto.NormalizarTexto(i.Nome).Contains(termo)))
                .OrderByDescending(i => i.Marcado)
                .ThenBy(i => i.EhRegiao)
                .ThenBy(i => i.Nome, System.StringComparer.OrdinalIgnoreCase)
                .ToList();

            foreach (var item in filtrados)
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
                cb.Checked += (s, e) => { item.Marcado = true; AtualizarContador(); };
                cb.Unchecked += (s, e) => { item.Marcado = false; AtualizarContador(); };
                _lista.Children.Add(cb);
            }

            if (filtrados.Count == 0)
            {
                _lista.Children.Add(new TextBlock
                {
                    Text = Itens.Count == 0
                        ? "Nenhum tipo de piso ou região preenchida encontrado no projeto."
                        : "Nenhum tipo encontrado com o filtro atual.",
                    Foreground = TextoSuave,
                    Margin = new Thickness(6),
                    TextWrapping = TextWrapping.Wrap
                });
            }

            AtualizarContador();
        }

        private void AtualizarContador()
        {
            var qtd = Itens.Count(i => i.Marcado);
            _contador.Text = qtd == 1 ? "1 selecionado" : $"{qtd} selecionados";
        }

        public static bool DevePreMarcar(string nome)
        {
            var norm = MedicaoProjeto.NormalizarTexto(nome);
            return norm.Contains("grama") || norm.Contains("drenante") || norm.Contains("permeav");
        }

        private static Brush Cor(byte r, byte g, byte b) => new SolidColorBrush(Color.FromRgb(r, g, b));
    }
}
