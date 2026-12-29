using System;
using System.Collections.Generic;
using System.Text.Json;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.ExtensibleStorage;

namespace Prancheta.Revit
{
    internal class PreferenciasPermeaveis
    {
        public bool Configurado { get; set; }
        public List<string> TiposPiso { get; set; } = new List<string>();
        public List<string> TiposRegiao { get; set; } = new List<string>();
    }

    /// <summary>Guarda no ProjectInformation os tipos escolhidos para área permeável.</summary>
    internal static class PermeavelGravado
    {
        private static readonly Guid SchemaId = new Guid("7E3B5F92-4D8A-4A1E-9C63-2B8F1D5E4A10");
        private const string CampoJson = "DadosJson";

        public static PreferenciasPermeaveis Ler(Document doc)
        {
            if (doc?.ProjectInformation == null) return null;
            var schema = Schema.Lookup(SchemaId);
            if (schema == null) return null;
            var entidade = doc.ProjectInformation.GetEntity(schema);
            if (!entidade.IsValid()) return null;
            var json = entidade.Get<string>(CampoJson);
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                return JsonSerializer.Deserialize<PreferenciasPermeaveis>(json);
            }
            catch
            {
                return null;
            }
        }

        public static void Gravar(Document doc, PreferenciasPermeaveis prefs)
        {
            if (doc?.ProjectInformation == null || prefs == null) return;
            var schema = ObterOuCriarSchema();
            var entidade = new Entity(schema);
            entidade.Set(CampoJson, JsonSerializer.Serialize(prefs));
            doc.ProjectInformation.SetEntity(entidade);
        }

        private static Schema ObterOuCriarSchema()
        {
            var schema = Schema.Lookup(SchemaId);
            if (schema != null) return schema;

            var builder = new SchemaBuilder(SchemaId);
            builder.SetSchemaName("PranchetaPermeavel");
            builder.SetReadAccessLevel(AccessLevel.Public);
            builder.SetWriteAccessLevel(AccessLevel.Public);
            builder.AddSimpleField(CampoJson, typeof(string));
            return builder.Finish();
        }
    }
}
