using System;
using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace Prancheta.Revit
{
    [Transaction(TransactionMode.Manual)]
    public class ComandoProjetoLegal : IExternalCommand
    {
        private static JanelaProjetoLegal _janela;

        public Result Execute(ExternalCommandData dados, ref string mensagem, ElementSet elementos)
        {
            if (_janela != null) { AuxiliarJanelaRevit.Reativar(_janela); return Result.Succeeded; }
            try
            {
                var doc = dados.Application.ActiveUIDocument?.Document
                    ?? throw new InvalidOperationException("Abra um projeto no Revit primeiro.");
                if (doc.IsFamilyDocument)
                    throw new InvalidOperationException("Abra um projeto (.rvt). O arquivo atual é uma família.");

                var tarefa = new TarefaRevit();
                var iniciais = ProjetoLegalGravado.SugerirIniciais(doc);
                var janela = new JanelaProjetoLegal(doc, doc.Title ?? "", tarefa, ExternalEvent.Create(tarefa), iniciais);
                AuxiliarJanelaRevit.ConfigurarJanelaNaoModal(janela, dados.Application.MainWindowHandle, () => janela.PermitirFecharAoEncerrar());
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
