using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using Prancheta.Regras;

namespace Prancheta.Revit
{
    /// <summary>Linhas candidatas e o contorno montado com elas. As listas seguem o mesmo índice.</summary>
    public class ResultadoDivisas
    {
        public List<Segmento> Linhas { get; set; }
        public List<CurveElement> Curvas { get; set; }
        public List<Reference> Referencias { get; set; }
        public ContornoDoLote Contorno { get; set; }
    }

    /// <summary>Passo 1.1: acha as divisas do terreno entre as linhas da planta.</summary>
    public static class Divisas
    {
        public static List<(string Nome, int Linhas)> EstilosNaVista(Document doc, View vista) =>
            NaVista(doc, vista).GroupBy(c => c.LineStyle.Name).Select(g => (g.Key, g.Count())).OrderBy(g => g.Key).ToList();

        /// <summary>Com <paramref name="estilo"/> nulo, pede para selecionar as linhas na tela.</summary>
        public static ResultadoDivisas Coletar(UIDocument uidoc, View vista, string estilo)
        {
            var doc = uidoc.Document;
            var curvas = estilo == null ? Selecionar(uidoc) : NaVista(doc, vista).Where(c => c.LineStyle.Name == estilo).ToList();
            // Círculos e elipses inteiros não têm pontas, então não entram num contorno.
            curvas = curvas.Where(c => c.GeometryCurve.IsBound).ToList();
            if (curvas.Count == 0)
                throw new InvalidOperationException(estilo == null ? "Nenhuma linha foi selecionada." : $"Não há linhas com o estilo \"{estilo}\" nesta vista.");

            var linhas = curvas.Select(EmPlanta).ToList();
            return new ResultadoDivisas
            {
                Linhas = linhas,
                Curvas = curvas,
                Referencias = curvas.Select(c => c.GeometryCurve.Reference).ToList(),
                Contorno = Contorno.Montar(linhas)
            };
        }

        private static IEnumerable<CurveElement> NaVista(Document doc, View vista) =>
            new FilteredElementCollector(doc, vista.Id).OfClass(typeof(CurveElement)).Cast<CurveElement>().Where(c => c.LineStyle != null);

        private static List<CurveElement> Selecionar(UIDocument uidoc)
        {
            var doc = uidoc.Document;
            var antes = uidoc.Selection.GetElementIds().Select(doc.GetElement).OfType<CurveElement>().Select(c => new Reference(c)).ToList();
            var escolhidas = uidoc.Selection.PickObjects(ObjectType.Element, new SoLinhas(),
                "Selecione as linhas do terreno e clique em Concluir", antes);
            return escolhidas.Select(r => doc.GetElement(r)).OfType<CurveElement>().ToList();
        }

        /// <summary>Projeta a linha no plano XY, em metros.</summary>
        private static Segmento EmPlanta(CurveElement curva)
        {
            var g = curva.GeometryCurve;
            var pontos = g is Line ? new List<XYZ> { g.GetEndPoint(0), g.GetEndPoint(1) } : g.Tessellate().ToList();
            return new Segmento(EmMetros(pontos[0]), EmMetros(pontos[pontos.Count - 1]), $"linha {curva.Id}",
                pontos.Skip(1).Take(pontos.Count - 2).Select(EmMetros));
        }

        public static Ponto EmMetros(XYZ p) => new Ponto(
            UnitUtils.ConvertFromInternalUnits(p.X, UnitTypeId.Meters), UnitUtils.ConvertFromInternalUnits(p.Y, UnitTypeId.Meters));

        private class SoLinhas : ISelectionFilter
        {
            public bool AllowElement(Element e) => e is CurveElement;
            public bool AllowReference(Reference r, XYZ p) => false;
        }
    }
}
