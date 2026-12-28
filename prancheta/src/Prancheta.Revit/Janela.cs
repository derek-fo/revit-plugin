using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using Autodesk.Revit.DB;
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
        private readonly Queue<(int Id, Func<UIApplication, object> Fn)> _filaConsultas = new Queue<(int, Func<UIApplication, object>)>();
        private readonly object _travaFila = new object();
        private readonly Mensagens _mensagens;
        private bool _fechada;

        public Janela(TarefaRevit tarefa, ExternalEvent evento, TarefaRevit consulta, ExternalEvent eventoConsulta)
        {
            _tarefa = tarefa;
            _evento = evento;
            _consulta = consulta;
            _eventoConsulta = eventoConsulta;
            var pastaCidades = Path.Combine(Aplicativo.Pasta, "cidades");
            _mensagens = new Mensagens(Cidade.LerPasta(pastaCidades), Mapa.LerPasta(pastaCidades));
            var v = Assembly.GetExecutingAssembly().GetName().Version;
            Title = v != null ? $"Viabilidade — {Identidade.Nome} {v.Major}.{v.Minor}.{v.Build}" : $"Viabilidade — {Identidade.Nome}";
            Icon = Icone.Viabilidade(32, UIThemeManager.CurrentTheme == UITheme.Dark);
            Width = 1180; Height = 820; MinWidth = 700; MinHeight = 500;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x22, 0x29, 0x33));
            _web.DefaultBackgroundColor = System.Drawing.Color.FromArgb(0x22, 0x29, 0x33);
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
                else if (pedido.Tipo == "alturasNiveis")
                {
                    var args = Mensagens.Dados<PedidoAlturasNiveis>(pedido);
                    Consultar(pedido.Id, app => Terreno.AlturasNiveis(app, args.BaseId, args.CotaTerreo));
                }
                else if (pedido.Tipo == "continuar") Consultar(pedido.Id, Terreno.Continuar);
                else if (pedido.Tipo == "desenhar") Desenhar(pedido);
                else if (pedido.Tipo == "abrir_maps")
                {
                    Process.Start(new ProcessStartInfo("https://www.google.com/maps/@-31.7654,-52.3376,13z") { UseShellExecute = true });
                    Enviar(Mensagens.Sucesso(pedido.Id, new { ok = true }));
                }
                else Enviar(_mensagens.Responder(pedido, noRevit: true));
            }
            catch (Exception e) { Enviar(Mensagens.Falha(id, e.Message)); }
        }

        private void Desenhar(Pedido pedido)
        {
            var dados = Mensagens.Dados<PedidoDesenho>(pedido);
            NoRevit(pedido.Id, app =>
            {
                var doc = app.ActiveUIDocument?.Document;
                if (doc != null && dados.Entrada.UsarAlturasNiveis != false)
                {
                    var niveisRevit = new FilteredElementCollector(doc).OfClass(typeof(Level)).Cast<Level>().ToList();
                    var baseNivel = (string.IsNullOrEmpty(dados.Nivel) ? null : doc.GetElement(dados.Nivel)) as Level;
                    if (baseNivel != null)
                    {
                        var cotaBase = UnitUtils.ConvertFromInternalUnits(baseNivel.ProjectElevation, UnitTypeId.Meters) + dados.Entrada.CotaTerreo;
                        dados.Entrada.AlturasPavimentos = MedicaoProjeto.AlturasEntreNiveis(
                            niveisRevit.Select(n => (n.Name, UnitUtils.ConvertFromInternalUnits(n.ProjectElevation, UnitTypeId.Meters))),
                            cotaBase);
                    }
                    if (dados.Entrada.UsarFolgasAlturaToda && !dados.Entrada.Platibanda.HasValue)
                    {
                        dados.Entrada.Platibanda = MedicaoProjeto.AlturaPlatibandaDosNiveis(
                            niveisRevit.Select(n => (n.Name, UnitUtils.ConvertFromInternalUnits(n.ProjectElevation, UnitTypeId.Meters)))) ?? 0.75;
                    }
                }
                else if (dados.Entrada.UsarAlturasNiveis == false)
                {
                    dados.Entrada.AlturasPavimentos = new List<double>();
                }

                var cenario = _mensagens.Calcular(dados.Entrada).Cenarios.FirstOrDefault(c => c.Id == dados.CenarioId)
                    ?? throw new InvalidOperationException("Este cenário não existe mais. Escolha outro.");
                return Terreno.Desenhar(app, dados.Entrada, cenario, dados.Nivel);
            });
        }

        private void Consultar(int id, Func<UIApplication, object> consulta)
        {
            lock (_travaFila)
            {
                if (_consulta.Preparar(consulta, (resultado, erro) =>
                {
                    Enviar(erro == null ? Mensagens.Sucesso(id, resultado) : Mensagens.Falha(id, erro));
                    ProximoDaFila();
                }))
                {
                    if (_eventoConsulta.Raise() == ExternalEventRequest.Accepted) return;
                    _consulta.Cancelar();
                    throw new InvalidOperationException("O Revit está ocupado.");
                }
                _filaConsultas.Enqueue((id, consulta));
            }
        }

        private void ProximoDaFila()
        {
            lock (_travaFila)
            {
                if (_filaConsultas.Count == 0) return;
                var prox = _filaConsultas.Dequeue();
                if (_consulta.Preparar(prox.Fn, (resultado, erro) =>
                {
                    Enviar(erro == null ? Mensagens.Sucesso(prox.Id, resultado) : Mensagens.Falha(prox.Id, erro));
                    ProximoDaFila();
                }))
                {
                    if (_eventoConsulta.Raise() != ExternalEventRequest.Accepted)
                    {
                        _consulta.Cancelar();
                        Enviar(Mensagens.Falha(prox.Id, "O Revit está ocupado."));
                        ProximoDaFila();
                    }
                }
            }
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

        private class PedidoAlturasNiveis { public string BaseId { get; set; } public double CotaTerreo { get; set; } }

        private void Enviar(string json)
        {
            if (!_fechada) _web.CoreWebView2.PostWebMessageAsString(json);
        }
    }
}
