using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Prancheta.Revit
{
    /// <summary>Janela modal com as listas do template. Não usa a API do Revit: recebe só nomes.</summary>
    public class OpcoesCotas : Window
    {
        private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

        private class Estilo
        {
            public string Nome;
            public string Rotulo;
            public override string ToString() => Rotulo;
        }

        public Preferencias Escolha { get; private set; }

        public OpcoesCotas(IList<string> tiposCota, IList<string> tiposTexto, IList<(string Nome, int Linhas)> estilos,
            Preferencias ultima, string cotaPadrao, string textoPadrao)
        {
            Title = "Cotas";
            Width = 420; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            var cota = Lista(tiposCota.Cast<object>().ToList(), Indice(tiposCota, ultima.TipoCota, cotaPadrao));
            var texto = Lista(tiposTexto.Cast<object>().ToList(), Indice(tiposTexto, ultima.TipoTexto, textoPadrao));

            var opcoes = estilos.Select(e => new Estilo { Nome = e.Nome, Rotulo = $"{e.Nome} ({e.Linhas} {(e.Linhas == 1 ? "linha" : "linhas")})" }).ToList();
            opcoes.Add(new Estilo { Rotulo = "Selecionar as linhas na tela" });
            var anterior = ultima.SelecionarNaTela ? opcoes.Count - 1 : opcoes.FindIndex(o => o.Nome != null && o.Nome == ultima.EstiloLinha);
            // Sem escolha anterior, não adivinha qual estilo é a divisa: começa pela seleção na tela.
            var linhas = Lista(opcoes.Cast<object>().ToList(), anterior >= 0 ? anterior : opcoes.Count - 1);

            var afastamento = new TextBox { Text = (ultima.Afastamento > 0 ? ultima.Afastamento : 1).ToString("0.00", Br), Padding = new Thickness(3) };

            var cotar = new Button { Content = "Cotar", IsDefault = true, MinWidth = 90, Padding = new Thickness(8, 4, 8, 4) };
            var cancelar = new Button { Content = "Cancelar", IsCancel = true, MinWidth = 90, Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(8, 0, 0, 0) };
            cotar.Click += (s, e) =>
            {
                if (cota.SelectedItem == null || texto.SelectedItem == null)
                {
                    MessageBox.Show(this, "Este projeto não tem tipo de cota linear ou tipo de texto para escolher.", Title);
                    return;
                }
                if (!double.TryParse(afastamento.Text.Trim().Replace('.', ','), NumberStyles.AllowDecimalPoint, Br, out var metros) || metros <= 0 || metros > 100)
                {
                    MessageBox.Show(this, "Informe o afastamento das cotas em metros, por exemplo 1,00.", Title);
                    return;
                }
                var estilo = (Estilo)linhas.SelectedItem;
                Escolha = new Preferencias
                {
                    TipoCota = (string)cota.SelectedItem,
                    TipoTexto = (string)texto.SelectedItem,
                    // Ao selecionar na tela, mantém o último estilo guardado.
                    EstiloLinha = estilo.Nome ?? ultima.EstiloLinha,
                    SelecionarNaTela = estilo.Nome == null,
                    Afastamento = metros
                };
                DialogResult = true;
            };

            var botoes = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
            botoes.Children.Add(cotar);
            botoes.Children.Add(cancelar);

            var painel = new StackPanel { Margin = new Thickness(16) };
            Campo(painel, "Tipo de cota", cota);
            Campo(painel, "Tipo de texto", texto);
            Campo(painel, "Linhas do terreno", linhas);
            Campo(painel, "Afastamento das cotas (m)", afastamento);
            painel.Children.Add(botoes);
            Content = painel;
        }

        private static ComboBox Lista(List<object> itens, int selecionado) =>
            new ComboBox { ItemsSource = itens, SelectedIndex = selecionado };

        private static void Campo(Panel painel, string rotulo, UIElement controle)
        {
            painel.Children.Add(new TextBlock { Text = rotulo, Margin = new Thickness(0, 8, 0, 3) });
            painel.Children.Add(controle);
        }

        /// <summary>O último usado, se existir neste projeto. Senão o padrão do projeto, e por fim o primeiro.</summary>
        private static int Indice(IList<string> nomes, string ultimo, string padrao)
        {
            var i = nomes.IndexOf(ultimo);
            if (i < 0) i = nomes.IndexOf(padrao);
            return i < 0 && nomes.Count > 0 ? 0 : i;
        }
    }
}
