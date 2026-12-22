using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.Json;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.ExtensibleStorage;
using Prancheta.Regras;

namespace Prancheta.Revit
{
    /// <summary>Estudo de viabilidade gravado no projeto (.rvt) para uso posterior pelo quadro de áreas.</summary>
    public class RegistroEstudo
    {
        public Entrada Entrada { get; set; }
        public Limites Limites { get; set; }
        /// <summary>Cantos do lote em coordenadas do projeto (metros, XY), no sentido anti-horário.</summary>
        public List<Ponto> LoteMundo { get; set; }
        public string CenarioId { get; set; } = "";
        public string Data { get; set; } = "";
        public string Versao { get; set; } = "";
    }

    /// <summary>Grava e lê o estudo de viabilidade na ProjectInformation via Extensible Storage.</summary>
    public static class EstudoGravado
    {
        private static readonly Guid SchemaIdV1 = new Guid("7c2b9e41-4a8f-4e3a-9d61-5f8b3c2e1a40");
        private static readonly Guid SchemaId = new Guid("7c2b9e41-4a8f-4e3a-9d61-5f8b3c2e1a41");
        private const string CampoEntrada = "EntradaJson";
        private const string CampoLimites = "LimitesJson";
        private const string CampoLoteMundo = "LoteMundoJson";
        private const string CampoCenarioId = "CenarioId";
        private const string CampoData = "Data";
        private const string CampoVersao = "Versao";

        private static Schema ObterSchema()
        {
            var existente = Schema.Lookup(SchemaId);
            if (existente != null) return existente;

            var b = new SchemaBuilder(SchemaId);
            b.SetReadAccessLevel(AccessLevel.Public);
            b.SetWriteAccessLevel(AccessLevel.Public);
            b.SetSchemaName("PranchetaEstudoV2");
            b.SetDocumentation("Dados e limites do estudo de viabilidade do Prancheta.");
            b.AddSimpleField(CampoEntrada, typeof(string));
            b.AddSimpleField(CampoLimites, typeof(string));
            b.AddSimpleField(CampoLoteMundo, typeof(string));
            b.AddSimpleField(CampoCenarioId, typeof(string));
            b.AddSimpleField(CampoData, typeof(string));
            b.AddSimpleField(CampoVersao, typeof(string));
            return b.Finish();
        }

        /// <summary>Grava (ou substitui) o estudo na ProjectInformation. Deve ser chamado dentro de uma transação aberta.</summary>
        public static void Gravar(Document doc, Entrada entrada, Limites limites, List<Ponto> loteMundo, string cenarioId = "")
        {
            var schema = ObterSchema();
            var entidade = new Entity(schema);
            entidade.Set(CampoEntrada, JsonSerializer.Serialize(entrada, Json.Opcoes));
            entidade.Set(CampoLimites, JsonSerializer.Serialize(limites, Json.Opcoes));
            entidade.Set(CampoLoteMundo, JsonSerializer.Serialize(loteMundo ?? new List<Ponto>(), Json.Opcoes));
            entidade.Set(CampoCenarioId, cenarioId ?? "");
            entidade.Set(CampoData, DateTime.Now.ToString("dd/MM/yyyy HH:mm"));
            entidade.Set(CampoVersao, Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "0.3.0");
            doc.ProjectInformation.SetEntity(entidade);
        }

        /// <summary>Lê o estudo gravado no projeto, ou devolve null se ainda não houver.</summary>
        public static RegistroEstudo Ler(Document doc)
        {
            if (doc == null || doc.IsFamilyDocument || doc.ProjectInformation == null) return null;
            return LerComSchema(doc, SchemaId, temCenario: true) ?? LerComSchema(doc, SchemaIdV1, temCenario: false);
        }

        private static RegistroEstudo LerComSchema(Document doc, Guid id, bool temCenario)
        {
            var schema = Schema.Lookup(id);
            if (schema == null) return null;
            var entidade = doc.ProjectInformation.GetEntity(schema);
            if (entidade == null || !entidade.IsValid()) return null;

            try
            {
                var entradaJson = entidade.Get<string>(CampoEntrada);
                var limitesJson = entidade.Get<string>(CampoLimites);
                var loteJson = entidade.Get<string>(CampoLoteMundo);
                if (string.IsNullOrWhiteSpace(entradaJson) || string.IsNullOrWhiteSpace(limitesJson)) return null;

                return new RegistroEstudo
                {
                    Entrada = JsonSerializer.Deserialize<Entrada>(entradaJson, Json.Opcoes),
                    Limites = JsonSerializer.Deserialize<Limites>(limitesJson, Json.Opcoes),
                    LoteMundo = string.IsNullOrWhiteSpace(loteJson) ? new List<Ponto>() : JsonSerializer.Deserialize<List<Ponto>>(loteJson, Json.Opcoes),
                    CenarioId = temCenario ? (entidade.Get<string>(CampoCenarioId) ?? "") : "",
                    Data = entidade.Get<string>(CampoData) ?? "",
                    Versao = entidade.Get<string>(CampoVersao) ?? ""
                };
            }
            catch
            {
                return null;
            }
        }
    }
}
