using System;
using System.Collections.Generic;
using System.Text.Json;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.ExtensibleStorage;
using Prancheta.Regras;

namespace Prancheta.Revit
{
    internal class PreferenciasQuadro
    {
        public string NomeTipoTexto { get; set; } = "";
        public string NomeTipoTextoNegrito { get; set; } = "";
        public string NomeTipoTextoTitulo { get; set; } = "";
        public string NomeEstiloLinha { get; set; } = "";
        public double LarguraTotalMm { get; set; } = 170.0;
        public OpcoesQuadro Opcoes { get; set; } = new OpcoesQuadro();
        public List<string> PavimentosSeparados { get; set; } = new List<string>();
        public Dictionary<string, string> NomesPersonalizados { get; set; } = new Dictionary<string, string>();
        public Dictionary<string, string> ValoresManuais { get; set; } = new Dictionary<string, string>();
    }

    internal class MetaTextoQuadro
    {
        public string Chave { get; set; } = "";
        public string NomeLinha { get; set; } = "";
        public int Coluna { get; set; }
        public string TextoOriginal { get; set; } = "";
        public bool EhValorManual { get; set; }
    }

    /// <summary>Guarda preferências do quadro (estilos e nomes editados) e marcas dos elementos desenhados.</summary>
    internal static class QuadroGravado
    {
        private static readonly Guid SchemaPrefsId = new Guid("9A2E4C10-5B7F-4D8E-A123-6C9F8E2B4D10");
        private static readonly Guid SchemaVistaId = new Guid("4D1F8A30-2C9E-4B7A-8E55-1A3B5C7D9E01");
        private static readonly Guid SchemaElemId = new Guid("5E2A9B41-3D0F-4C8B-9F66-2B4C6D8E0F12");
        private static readonly Guid SchemaTextoId = new Guid("6F3B0C52-4E1A-4D9C-AF77-3C5D7E9F1023");

        private const string CampoJson = "DadosJson";
        private const string CampoVersao = "Versao";

        public static PreferenciasQuadro Ler(Document doc)
        {
            if (doc?.ProjectInformation == null) return new PreferenciasQuadro();
            var schema = Schema.Lookup(SchemaPrefsId);
            if (schema == null) return new PreferenciasQuadro();
            var ent = doc.ProjectInformation.GetEntity(schema);
            if (!ent.IsValid()) return new PreferenciasQuadro();
            var json = ent.Get<string>(CampoJson);
            if (string.IsNullOrWhiteSpace(json)) return new PreferenciasQuadro();
            try
            {
                return JsonSerializer.Deserialize<PreferenciasQuadro>(json) ?? new PreferenciasQuadro();
            }
            catch
            {
                return new PreferenciasQuadro();
            }
        }

        public static void Gravar(Document doc, PreferenciasQuadro prefs)
        {
            if (doc?.ProjectInformation == null || prefs == null) return;
            var schema = ObterSchemaSimples(SchemaPrefsId, "PranchetaQuadroPrefs", CampoJson, typeof(string));
            var ent = new Entity(schema);
            ent.Set(CampoJson, JsonSerializer.Serialize(prefs));
            doc.ProjectInformation.SetEntity(ent);
        }

        public static void MarcarVista(ViewDrafting vista)
        {
            var schema = ObterSchemaSimples(SchemaVistaId, "PranchetaQuadroVista", CampoVersao, typeof(int));
            var ent = new Entity(schema);
            ent.Set(CampoVersao, 1);
            vista.SetEntity(ent);
        }

        public static bool EhVistaDoPlugin(ViewDrafting vista)
        {
            var schema = Schema.Lookup(SchemaVistaId);
            if (schema == null || vista == null) return false;
            var ent = vista.GetEntity(schema);
            return ent != null && ent.IsValid();
        }

        public static void MarcarElemento(Element elem)
        {
            var schema = ObterSchemaSimples(SchemaElemId, "PranchetaQuadroElem", CampoVersao, typeof(int));
            var ent = new Entity(schema);
            ent.Set(CampoVersao, 1);
            elem.SetEntity(ent);
        }

        public static bool EhElementoDoPlugin(Element elem)
        {
            var schema = Schema.Lookup(SchemaElemId);
            if (schema != null && elem != null)
            {
                var ent = elem.GetEntity(schema);
                if (ent != null && ent.IsValid()) return true;
            }
            return LerMetaTexto(elem) != null;
        }

        public static void MarcarTexto(TextNote texto, MetaTextoQuadro meta)
        {
            var schema = ObterSchemaSimples(SchemaTextoId, "PranchetaQuadroTexto", CampoJson, typeof(string));
            var ent = new Entity(schema);
            ent.Set(CampoJson, JsonSerializer.Serialize(meta));
            texto.SetEntity(ent);
        }

        public static MetaTextoQuadro LerMetaTexto(Element elem)
        {
            var schema = Schema.Lookup(SchemaTextoId);
            if (schema == null || elem == null) return null;
            var ent = elem.GetEntity(schema);
            if (ent == null || !ent.IsValid()) return null;
            var json = ent.Get<string>(CampoJson);
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                return JsonSerializer.Deserialize<MetaTextoQuadro>(json);
            }
            catch
            {
                return null;
            }
        }

        private static Schema ObterSchemaSimples(Guid id, string nome, string campo, Type tipo)
        {
            var existente = Schema.Lookup(id);
            if (existente != null) return existente;

            var b = new SchemaBuilder(id);
            b.SetReadAccessLevel(AccessLevel.Public);
            b.SetWriteAccessLevel(AccessLevel.Public);
            b.SetSchemaName(nome);
            b.AddSimpleField(campo, tipo);
            return b.Finish();
        }
    }
}
