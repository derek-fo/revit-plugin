using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Autodesk.Revit.UI;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Prancheta.Regras;

namespace Prancheta.Revit
{
    /// <summary>Janela que mostra a tela React e troca mensagens com ela.</summary>
    public class Janela : Window
    {
        private const string Endereco = "prancheta.local";
        private readonly WebView2 _web = new WebView2();
        private readonly TarefaRevit _tarefa;
        private readonly ExternalEvent _evento;
        // Consultas rápidas, que não minimizam a janela nem disputam com a marcação.
        private readonly TarefaRevit _consulta;
        private readonly ExternalEvent _eventoConsulta;
        private readonly Mensagens _mensagens;
        private bool _fechada;

        public Janela(TarefaRevit tarefa, ExternalEvent evento, TarefaRevit consulta, ExternalEvent eventoConsulta)
        {
            _tarefa = tarefa;
            _evento = evento;
            _consulta = consulta;
            _eventoConsulta = eventoConsulta;
            _mensagens = new Mensagens(Cidade.LerPasta(Path.Combine(Aplicativo.Pasta, "cidades")));
            Title = "Viabilidade";
            Width = 1180; Height = 820; MinWidth = 700; MinHeight = 500;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Content = _web;
            Loaded += async (s, e) =>
            {
                try { await Iniciar(); }
                catch (Exception erro)
                {
                    Content = new TextBlock
                    {
                        Margin = new Thickness(24), TextWrapping = TextWrapping.Wrap,
                        Text = "Não foi possível abrir a tela. Verifique se o Microsoft Edge WebView2 Runtime está instalado.\n\n" + erro.Message
                    };
                }
            };
            Closed += (s, e) => { _fechada = true; _web.Dispose(); _evento.Dispose(); _eventoConsulta.Dispose(); };
        }

        private async System.Threading.Tasks.Task Iniciar()
        {
            var nativo = Path.Combine(Aplicativo.Pasta, "runtimes", "win-x64", "native");
            if (File.Exists(Path.Combine(nativo, "WebView2Loader.dll")))
            {
                try { CoreWebView2Environment.SetLoaderDllFolderPath(nativo); }
                catch (InvalidOperationException) { /* o Revit já carregou o dele */ }
            }
            var perfil = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Prancheta", "WebView2");
            var ambiente = await CoreWebView2Environment.CreateAsync(null, perfil);
            await _web.EnsureCoreWebView2Async(ambiente);
            _web.CoreWebView2.SetVirtualHostNameToFolderMapping(Endereco, Path.Combine(Aplicativo.Pasta, "ui"), CoreWebView2HostResourceAccessKind.DenyCors);
            _web.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
            // A janela só mostra a tela do plugin.
            _web.CoreWebView2.NavigationStarting += (s, e) => { if (new Uri(e.Uri).Host != Endereco) e.Cancel = true; };
            _web.CoreWebView2.WebMessageReceived += (s, e) => Receber(e.TryGetWebMessageAsString());
            _web.CoreWebView2.Navigate($"https://{Endereco}/index.html");
        }

        private void Receber(string texto)
        {
            var id = 0;
            try
            {
                var pedido = Mensagens.Ler(texto);
                id = pedido.Id;
                if (pedido.Tipo == "marcar") NoRevit(pedido.Id, Terreno.Marcar);
                else if (pedido.Tipo == "niveis") Consultar(pedido.Id, Terreno.Niveis);
                else if (pedido.Tipo == "desenhar") Desenhar(pedido);
                else Enviar(_mensagens.Responder(pedido, noRevit: true));
            }
            catch (Exception e) { Enviar(Mensagens.Falha(id, e.Message)); }
        }

        private void Desenhar(Pedido pedido)
        {
            // Recalcula em vez de confiar em medidas vindas da tela.
            var dados = Mensagens.Dados<PedidoDesenho>(pedido);
            var cenario = _mensagens.Calcular(dados.Entrada).Cenarios.FirstOrDefault(c => c.Id == dados.CenarioId)
                ?? throw new InvalidOperationException("Este cenário não existe mais. Escolha outro.");
            NoRevit(pedido.Id, app => Terreno.Desenhar(app, dados.Entrada, cenario, dados.Nivel));
        }

        private void Consultar(int id, Func<UIApplication, object> consulta)
        {
            if (!_consulta.Preparar(consulta, (resultado, erro) => Enviar(erro == null ? Mensagens.Sucesso(id, resultado) : Mensagens.Falha(id, erro))))
                throw new InvalidOperationException("Consulta já em andamento.");
            if (_eventoConsulta.Raise() == ExternalEventRequest.Accepted) return;
            _consulta.Cancelar();
            throw new InvalidOperationException("O Revit está ocupado.");
        }

        /// <summary>Minimiza a janela, roda a tarefa no Revit e devolve o resultado para a tela.</summary>
        private void NoRevit(int id, Func<UIApplication, object> tarefa)
        {
            if (!_tarefa.Preparar(tarefa, (resultado, erro) =>
            {
                if (_fechada) return;
                WindowState = WindowState.Normal;
                Activate();
                Enviar(erro == null ? Mensagens.Sucesso(id, resultado) : Mensagens.Falha(id, erro));
            })) throw new InvalidOperationException("Termine primeiro a marcação que está aberta no Revit.");

            if (_evento.Raise() != ExternalEventRequest.Accepted)
            {
                _tarefa.Cancelar();
                throw new InvalidOperationException("O Revit está ocupado. Termine o comando atual e tente de novo.");
            }
            WindowState = WindowState.Minimized;
        }

        private void Enviar(string json)
        {
            if (!_fechada) _web.CoreWebView2.PostWebMessageAsString(json);
        }
    }
}
