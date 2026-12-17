using System;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.ExtensibleStorage;

namespace Prancheta.Revit
{
    /// <summary>Passo 3.3: marca o que o comando criou, para substituir só isso na próxima vez.</summary>
    public static class Marca
    {
        private static readonly Guid Id = new Guid("b2d4c7e9-5a18-4f63-8c0d-7e9a1f3b6c24");

        public static void Gravar(Element e)
        {
            var esquema = Esquema();
            var dados = new Entity(esquema);
            dados.Set(esquema.GetField("Origem"), "Prancheta.Cotas");
            e.SetEntity(dados);
        }

        public static bool Tem(Element e)
        {
            var esquema = Schema.Lookup(Id);
            if (esquema == null) return false;
            var dados = e.GetEntity(esquema);
            return dados != null && dados.IsValid();
        }

        /// <summary>Apaga as cotas e textos do plugin nesta vista. O que foi feito à mão fica.</summary>
        public static void Apagar(Document doc, View vista)
        {
            var antigos = new FilteredElementCollector(doc)
                .WherePasses(new LogicalOrFilter(new ElementClassFilter(typeof(Dimension)), new ElementClassFilter(typeof(TextNote))))
                .Where(e => e.OwnerViewId == vista.Id && Tem(e))
                .Select(e => e.Id).ToList();
            if (antigos.Count > 0) doc.Delete(antigos);
        }

        private static Schema Esquema()
        {
            var existente = Schema.Lookup(Id);
            if (existente != null) return existente;
            var novo = new SchemaBuilder(Id);
            novo.SetSchemaName("PranchetaCotas");
            novo.SetReadAccessLevel(AccessLevel.Public);
            novo.SetWriteAccessLevel(AccessLevel.Public);
            novo.AddSimpleField("Origem", typeof(string));
            return novo.Finish();
        }
    }
}
