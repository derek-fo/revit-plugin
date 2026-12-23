using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.ExtensibleStorage;

namespace Prancheta.Revit
{
    /// <summary>Marca e remove apenas elementos criados pelo comando Planos de área.</summary>
    internal static class MarcaPlanos
    {
        private static readonly Guid SchemaId = new Guid("b4e8d210-63f4-4c9a-8a11-7e5d9f0c2310");
        private const string CampoVersao = "Versao";

        private static Schema ObterSchema()
        {
            var existente = Schema.Lookup(SchemaId);
            if (existente != null) return existente;

            var b = new SchemaBuilder(SchemaId);
            b.SetReadAccessLevel(AccessLevel.Public);
            b.SetWriteAccessLevel(AccessLevel.Public);
            b.SetSchemaName("PranchetaPlanosArea");
            b.SetDocumentation("Marca vistas e linhas criadas pelo comando Planos de área.");
            b.AddSimpleField(CampoVersao, typeof(int));
            return b.Finish();
        }

        public static void Gravar(Element e)
        {
            var entidade = new Entity(ObterSchema());
            entidade.Set(CampoVersao, 1);
            e.SetEntity(entidade);
        }

        public static bool TemMarca(Element e)
        {
            var schema = Schema.Lookup(SchemaId);
            if (schema == null || e == null) return false;
            var ent = e.GetEntity(schema);
            return ent != null && ent.IsValid();
        }

        /// <summary>Apaga apenas linhas de limite da vista e áreas do esquema/nível marcadas pelo plugin, mesmo se ocultas na vista.</summary>
        public static int ApagarContorno(Document doc, ViewPlan vista)
        {
            var ids = new List<ElementId>();
            foreach (var c in new FilteredElementCollector(doc)
                .OfCategory(BuiltInCategory.OST_AreaSchemeLines)
                .WhereElementIsNotElementType())
            {
                if (c.OwnerViewId == vista.Id && TemMarca(c)) ids.Add(c.Id);
            }
            var esquemaId = vista.AreaScheme?.Id;
            var nivelId = vista.GenLevel?.Id;
            foreach (Area a in new FilteredElementCollector(doc)
                .OfCategory(BuiltInCategory.OST_Areas)
                .WhereElementIsNotElementType())
            {
                if (a.AreaScheme?.Id == esquemaId && a.LevelId == nivelId && TemMarca(a))
                    ids.Add(a.Id);
            }
            if (ids.Count > 0) doc.Delete(ids);
            return ids.Count;
        }
    }
}
