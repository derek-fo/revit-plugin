using System;
using Autodesk.Revit.UI;
using Prancheta.Regras;

namespace Prancheta.Revit
{
    /// <summary>Executa uma tarefa quando o Revit está livre e devolve o resultado para a tela. Uma por vez.</summary>
    public class TarefaRevit : IExternalEventHandler
    {
        private Func<UIApplication, object> _tarefa;
        private Action<object, string> _aoTerminar;

        public string GetName() => Identidade.Nome;

        public bool Preparar(Func<UIApplication, object> tarefa, Action<object, string> aoTerminar)
        {
            if (_tarefa != null) return false;
            _tarefa = tarefa; _aoTerminar = aoTerminar;
            return true;
        }

        public void Cancelar() { _tarefa = null; _aoTerminar = null; }

        public void Execute(UIApplication app)
        {
            var tarefa = _tarefa; var terminar = _aoTerminar;
            if (tarefa == null) return;
            object resultado = null; string erro = null;
            try { resultado = tarefa(app); }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException) { erro = "Cancelado no Revit."; }
            catch (Exception e) { erro = e.Message; }
            Cancelar();
            terminar(resultado, erro);
        }
    }
}
