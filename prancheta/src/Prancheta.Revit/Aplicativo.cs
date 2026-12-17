using System;
using System.IO;
using System.Reflection;
using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace Prancheta.Revit
{
    /// <summary>Cria a aba no Revit. Cada módulo futuro (cotas, elétrica, hidráulica) entra aqui como mais um botão.</summary>
    public class Aplicativo : IExternalApplication
    {
        public const string Aba = "Prancheta";
        public static string Pasta => Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);

        public Result OnStartup(UIControlledApplication app)
        {
            app.CreateRibbonTab(Aba);
            var painel = app.CreateRibbonPanel(Aba, "Estudos");
            painel.AddItem(new PushButtonData("Prancheta.Viabilidade", "Viabilidade", Assembly.GetExecutingAssembly().Location, typeof(ComandoViabilidade).FullName)
            {
                ToolTip = "Compara o que pode ser construído no lote e desenha a envoltória."
            });
            painel.AddItem(new PushButtonData("Prancheta.Cotas", "Cotas", Assembly.GetExecutingAssembly().Location, typeof(ComandoCotas).FullName)
            {
                ToolTip = "Numa planta, cota o lote e os recuos e escreve o recuo frontal e o alinhamento predial."
            });
            return Result.Succeeded;
        }

        public Result OnShutdown(UIControlledApplication app) => Result.Succeeded;
    }

    [Transaction(TransactionMode.Manual)]
    public class ComandoViabilidade : IExternalCommand
    {
        private static Janela _janela;

        public Result Execute(ExternalCommandData dados, ref string mensagem, ElementSet elementos)
        {
            if (_janela != null) { _janela.Activate(); return Result.Succeeded; }
            try
            {
                // O evento externo precisa ser criado aqui, dentro de um comando do Revit.
                var tarefa = new TarefaRevit();
                var consulta = new TarefaRevit();
                var janela = new Janela(tarefa, ExternalEvent.Create(tarefa), consulta, ExternalEvent.Create(consulta));
                new WindowInteropHelper(janela).Owner = dados.Application.MainWindowHandle;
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
