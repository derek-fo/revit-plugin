using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.ExtensibleStorage;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using Prancheta.Regras;

namespace Prancheta.Revit
{
    /// <summary>Passos 2.1.a e 2.1.b: grava a frente marcada na viabilidade e acha a frente entre as divisas.</summary>
    public static class Frente
    {
        private static readonly Guid Id = new Guid("6f0b8a52-3c1e-4d7a-9a35-1b7e2c4f9d10");
        private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

        /// <summary>Guarda os dois cantos da frente no projeto. Uma por projeto: a nova substitui a anterior.</summary>
        public static void Gravar(Document doc, XYZ esquerdo, XYZ direito, string marcacao)
        {
            try
            {
                using (var t = new Transaction(doc, "Guardar a frente do terreno"))
                {
                    t.Start();
                    var esquema = Esquema();
                    var dados = new Entity(esquema);
                    dados.Set(esquema.GetField("CantoEsquerdo"), esquerdo, UnitTypeId.Feet);
                    dados.Set(esquema.GetField("CantoDireito"), direito, UnitTypeId.Feet);
                    dados.Set(esquema.GetField("Marcacao"), marcacao ?? "");
                    doc.ProjectInformation.SetEntity(dados);
                    t.Commit();
                }
            }
            // Só ajuda as cotas, que sabem perguntar a frente. Não pode atrapalhar a marcação nem o desenho.
            catch (Autodesk.Revit.Exceptions.ApplicationException) { }
        }

        private static Schema Esquema()
        {
            var existente = Schema.Lookup(Id);
            if (existente != null) return existente;
            var novo = new SchemaBuilder(Id);
            novo.SetSchemaName("PranchetaFrente");
            novo.SetReadAccessLevel(AccessLevel.Public);
            novo.SetWriteAccessLevel(AccessLevel.Public);
            novo.AddSimpleField("CantoEsquerdo", typeof(XYZ)).SetSpec(SpecTypeId.Length);
            novo.AddSimpleField("CantoDireito", typeof(XYZ)).SetSpec(SpecTypeId.Length);
            novo.AddSimpleField("Marcacao", typeof(string));
            return novo.Finish();
        }

        /// <summary>Índice do lado da frente (-1 quando ninguém sabe) e de onde veio a resposta.</summary>
        public static (int Lado, string Origem) Achar(UIDocument uidoc, View vista, ResultadoDivisas divisas, List<string> avisos)
        {
            var doc = uidoc.Document;
            var lados = divisas.Contorno.Lados.Select(l => l.Trecho).ToList();

            var gravada = Ler(doc);
            if (gravada != null)
            {
                var i = Afastamentos.LadoPelosCantos(gravada.Value.A, gravada.Value.B, lados);
                if (i >= 0) return (i, "da marcação da viabilidade");
            }

            var pelo = PeloTexto(doc, vista, lados, avisos);
            if (pelo >= 0) return (pelo, "do texto Alinhamento predial");

            var ids = new HashSet<ElementId>(divisas.Contorno.Lados.SelectMany(l => l.Linhas).Select(k => divisas.Curvas[k].Id));
            try
            {
                var id = uidoc.Selection.PickObject(ObjectType.Element, new SoDivisas(ids), "Clique na divisa da FRENTE do lote (Esc para cotar sem frente)").ElementId;
                return (divisas.Contorno.Lados.FindIndex(l => l.Linhas.Any(k => divisas.Curvas[k].Id == id)), "escolhida na tela");
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException) { return (-1, "não informada"); }
        }

        private static (Ponto A, Ponto B)? Ler(Document doc)
        {
            var esquema = Schema.Lookup(Id);
            if (esquema == null) return null;
            var dados = doc.ProjectInformation.GetEntity(esquema);
            if (dados == null || !dados.IsValid()) return null;
            return (Divisas.EmMetros(dados.Get<XYZ>(esquema.GetField("CantoEsquerdo"), UnitTypeId.Feet)),
                Divisas.EmMetros(dados.Get<XYZ>(esquema.GetField("CantoDireito"), UnitTypeId.Feet)));
        }

        private static int PeloTexto(Document doc, View vista, List<Segmento> lados, List<string> avisos)
        {
            // Textos do próprio plugin podem ter ficado de outro lote.
            var textos = new FilteredElementCollector(doc, vista.Id).OfClass(typeof(TextNote)).Cast<TextNote>()
                .Where(n => !Marca.Tem(n) && Br.CompareInfo.IndexOf(n.Text, "alinhamento predial", CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0)
                .ToList();
            if (textos.Count > 1) avisos.Add($"há {textos.Count} textos \"Alinhamento predial\" na vista, então nenhum foi usado para achar a frente.");
            if (textos.Count != 1) return -1;

            var retas = new FilteredElementCollector(doc, vista.Id).OfClass(typeof(CurveElement)).Cast<CurveElement>()
                .Select(c => c.GeometryCurve).OfType<Line>().Where(l => l.IsBound)
                .Select(l => new Segmento(Divisas.EmMetros(l.GetEndPoint(0)), Divisas.EmMetros(l.GetEndPoint(1))))
                .ToList();
            return Afastamentos.FrentePeloTexto(Divisas.EmMetros(textos[0].Coord), lados, retas);
        }

        private class SoDivisas : ISelectionFilter
        {
            private readonly HashSet<ElementId> _ids;
            public SoDivisas(HashSet<ElementId> ids) { _ids = ids; }
            public bool AllowElement(Element e) => _ids.Contains(e.Id);
            public bool AllowReference(Reference r, XYZ p) => false;
        }
    }
}
