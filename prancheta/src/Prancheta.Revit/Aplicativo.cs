using System;
using System.IO;
using System.Reflection;
using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
#if NET8_0_OR_GREATER
using Autodesk.Revit.UI.Events;
#endif

namespace Prancheta.Revit
{
    /// <summary>Cria a aba no Revit. Cada módulo futuro (cotas, elétrica, hidráulica) entra aqui como mais um botão.</summary>
    public class Aplicativo : IExternalApplication
    {
        public const string Aba = Prancheta.Regras.Identidade.Nome;
        public static string Pasta => Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        public static bool Encerrando { get; private set; }
        public static event Action AoEncerrarRevit;
        private PushButton _viabilidade;
        private PushButton _planosArea;
        private PushButton _atualizarQuadro;
        private PushButton _projetoLegal;
        private PushButton _inventario;

        public Result OnStartup(UIControlledApplication app)
        {
            app.CreateRibbonTab(Aba);
            var painel = app.CreateRibbonPanel(Aba, "Estudos");
            var caminho = Assembly.GetExecutingAssembly().Location;
            var dados = new PushButtonData("Prancheta.Viabilidade", "Viabilidade", caminho, typeof(ComandoViabilidade).FullName)
            {
                ToolTip = "Compara o que pode ser construído no lote e desenha a envoltória."
            };
            _viabilidade = painel.AddItem(dados) as PushButton;

            var dadosArea = new PushButtonData("Prancheta.PlanosArea", "Planos de área", caminho, typeof(ComandoPlanosArea).FullName)
            {
                ToolTip = "Cria planos de área pela face externa das paredes para o quadro de áreas."
            };
            _planosArea = painel.AddItem(dadosArea) as PushButton;

            var dadosQuadro = new PushButtonData("Prancheta.AtualizarQuadro", "Atualizar quadro", caminho, typeof(ComandoAtualizarQuadro).FullName)
            {
                ToolTip = "Mede os planos de área, projeção, permeabilidade e altura do projeto e mostra o relatório."
            };
            _atualizarQuadro = painel.AddItem(dadosQuadro) as PushButton;

            var dadosProjetoLegal = new PushButtonData("Prancheta.ProjetoLegal", "Projeto legal", caminho, typeof(ComandoProjetoLegal).FullName)
            {
                ToolTip = "Confere as folhas PL- antes do envio à prefeitura."
            };
            _projetoLegal = painel.AddItem(dadosProjetoLegal) as PushButton;

            var dadosInventario = new PushButtonData("Prancheta.InventarioPL", "Inventário\nPL-", caminho, typeof(ComandoInventarioFolhas).FullName)
            {
                ToolTip = "Passo 0 (temporário): gera um relatório somente leitura das folhas PL- fora do repositório."
            };
            _inventario = painel.AddItem(dadosInventario) as PushButton;

            AplicarIcone();
#if NET8_0_OR_GREATER
            app.ThemeChanged += AoMudarTema;
#endif
            return Result.Succeeded;
        }

        public Result OnShutdown(UIControlledApplication app)
        {
            Encerrando = true;
            try { AoEncerrarRevit?.Invoke(); } catch { }
#if NET8_0_OR_GREATER
            app.ThemeChanged -= AoMudarTema;
#endif
            return Result.Succeeded;
        }

#if NET8_0_OR_GREATER
        private void AoMudarTema(object sender, ThemeChangedEventArgs e) => AplicarIcone();
#endif

        private void AplicarIcone()
        {
            var escuro = UIThemeManager.CurrentTheme == UITheme.Dark;
            if (_viabilidade != null)
            {
                _viabilidade.LargeImage = Icone.Viabilidade(32, escuro);
                _viabilidade.Image = Icone.Viabilidade(16, escuro);
            }
            if (_planosArea != null)
            {
                _planosArea.LargeImage = Icone.PlanosArea(32, escuro);
                _planosArea.Image = Icone.PlanosArea(16, escuro);
            }
            if (_atualizarQuadro != null)
            {
                _atualizarQuadro.LargeImage = Icone.AtualizarQuadro(32, escuro);
                _atualizarQuadro.Image = Icone.AtualizarQuadro(16, escuro);
            }
            if (_projetoLegal != null)
            {
                _projetoLegal.LargeImage = Icone.Viabilidade(32, escuro);
                _projetoLegal.Image = Icone.Viabilidade(16, escuro);
            }
            if (_inventario != null)
            {
                _inventario.LargeImage = Icone.Inventario(32, escuro);
                _inventario.Image = Icone.Inventario(16, escuro);
            }
        }
    }

    [Transaction(TransactionMode.Manual)]
    public class ComandoViabilidade : IExternalCommand
    {
        private static Janela _janela;

        public Result Execute(ExternalCommandData dados, ref string mensagem, ElementSet elementos)
        {
            if (_janela != null) { AuxiliarJanelaRevit.Reativar(_janela); return Result.Succeeded; }
            try
            {
                // O evento externo precisa ser criado aqui, dentro de um comando do Revit.
                var tarefa = new TarefaRevit();
                var consulta = new TarefaRevit();
                var janela = new Janela(tarefa, ExternalEvent.Create(tarefa), consulta, ExternalEvent.Create(consulta));
                AuxiliarJanelaRevit.ConfigurarJanelaNaoModal(janela, dados.Application.MainWindowHandle);
                janela.Closed += (s, e) => _janela = null;
                _janela = janela;
                janela.Show();
                return Result.Succeeded;
            }
            catch (Exception e)
            {
                _janela = null;
                mensagem = e.Message;
                return Result.Failed;
            }
        }
    }
}
