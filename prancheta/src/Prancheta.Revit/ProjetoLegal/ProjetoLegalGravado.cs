using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.ExtensibleStorage;
using Prancheta.Regras;

namespace Prancheta.Revit
{
    internal class DadosProjetoLegalSalvos : DadosFormularioProjetoLegal
    {
    }

    /// <summary>Guarda no ProjectInformation os dados informados na janela do Projeto Legal (somente ao salvar).</summary>
    internal static class ProjetoLegalGravado
    {
        private static readonly Guid SchemaId = new Guid("8B4C6D21-9E3A-4F7B-8C12-5D9E1A3B4C20");
        private static readonly Guid SchemaConferenciaId = new Guid("9C5D7E32-1F4B-4A8C-9D23-6E0F2B4C5D31");
        private const string CampoJson = "DadosJson";
        private const string CampoConferenciasJson = "ConferenciasJson";

        public static DadosProjetoLegalSalvos Ler(Document doc)
        {
            if (doc?.ProjectInformation == null) return null;
            var schema = Schema.Lookup(SchemaId);
            if (schema == null) return null;
            var ent = doc.ProjectInformation.GetEntity(schema);
            if (!ent.IsValid()) return null;
            var json = ent.Get<string>(CampoJson);
            return DadosFormularioProjetoLegal.Desserializar<DadosProjetoLegalSalvos>(json);
        }

        public static void Gravar(Document doc, DadosProjetoLegalSalvos dados)
        {
            if (doc?.ProjectInformation == null || dados == null) return;
            VerificarPermissaoGravacao(doc);
            var schema = ObterOuCriarSchema();
            var ent = new Entity(schema);
            ent.Set(CampoJson, JsonSerializer.Serialize(dados));
            doc.ProjectInformation.SetEntity(ent);
        }

        /// <summary>Lê os registros de conferência manual salvos no projeto, distinguindo vazio de erro/corrupção (somente leitura, sem transação).</summary>
        public static LeituraConferenciasResultado LerConferenciasComStatus(Document doc)
        {
            if (doc?.ProjectInformation == null) return new LeituraConferenciasResultado();
            try
            {
                var schema = Schema.Lookup(SchemaConferenciaId);
                if (schema == null) return new LeituraConferenciasResultado();
                var ent = doc.ProjectInformation.GetEntity(schema);
                if (!ent.IsValid()) return new LeituraConferenciasResultado();
                var json = ent.Get<string>(CampoConferenciasJson);
                return AnaliseProjetoLegal.DesserializarConferenciasManuais(json);
            }
            catch (Exception ex)
            {
                return new LeituraConferenciasResultado
                {
                    FalhouLeitura = true,
                    ErroLeitura = $"Não foi possível ler as conferências manuais salvas no projeto ({ex.Message}). Nenhuma marcação será gravada por cima para não perder o histórico."
                };
            }
        }

        /// <summary>Lê os registros de conferência manual salvos no projeto (somente leitura, sem transação).</summary>
        public static List<RegistroConferenciaManual> LerConferencias(Document doc) =>
            LerConferenciasComStatus(doc).Registros;

        /// <summary>Grava os registros de conferência manual (somente hash/regra, versão, tipo, motivo e data). Recusa sobrescrever se os dados salvos estiverem ilegíveis.</summary>
        public static void GravarConferencias(Document doc, List<RegistroConferenciaManual> registros)
        {
            if (doc?.ProjectInformation == null) return;
            VerificarPermissaoGravacao(doc);
            var leituraAtual = LerConferenciasComStatus(doc);
            if (leituraAtual.FalhouLeitura)
                throw new InvalidOperationException(string.IsNullOrWhiteSpace(leituraAtual.ErroLeitura)
                    ? "Os registros de conferência manual salvos estão ilegíveis. Gravação bloqueada para evitar perda de dados."
                    : leituraAtual.ErroLeitura);

            var schema = ObterOuCriarSchemaConferencia();
            var ent = new Entity(schema);
            ent.Set(CampoConferenciasJson, AnaliseProjetoLegal.SerializarConferenciasManuais(registros));
            doc.ProjectInformation.SetEntity(ent);
        }

        public static void VerificarPermissaoGravacao(Document doc)
        {
            if (doc == null)
                throw new InvalidOperationException("Nenhum projeto aberto no Revit.");
            if (doc.IsReadOnly)
                throw new InvalidOperationException("Este projeto está aberto somente para leitura. Não foi possível gravar.");
            if (doc.ProjectInformation == null)
                throw new InvalidOperationException("Informações do projeto indisponíveis para gravação.");
            if (doc.IsWorkshared)
            {
                var status = WorksharingUtils.GetCheckoutStatus(doc, doc.ProjectInformation.Id, out var dono);
                if (status == CheckoutStatus.OwnedByOtherUser)
                {
                    var quem = string.IsNullOrWhiteSpace(dono) ? "outra pessoa" : dono;
                    throw new InvalidOperationException($"As informações do projeto estão em uso por {quem}. Peça para sincronizar antes de gravar.");
                }
            }
        }

        public static DadosProjetoLegalSalvos SugerirIniciais(Document doc)
        {
            var salvo = Ler(doc);
            if (salvo != null) return salvo;

            var info = doc?.ProjectInformation;
            var cliente = info != null ? LerParam(info, BuiltInParameter.CLIENT_NAME) : "";
            var endereco = info != null ? LerParam(info, BuiltInParameter.PROJECT_ADDRESS) : "";
            var estudo = EstudoGravado.Ler(doc);

            return DadosFormularioProjetoLegal.ResolverIniciais<DadosProjetoLegalSalvos>(
                null,
                cliente,
                endereco,
                estudo?.Entrada,
                estudo?.LoteMundo);
        }

        public static DadosProjetoLegal ConverterParaMotor(DadosProjetoLegalSalvos s, DateTime dataHoje) =>
            (s ?? new DadosProjetoLegalSalvos()).ParaDadosAnalise(dataHoje);

        /// <summary>Lê os dados de unidades e vagas salvos para montar o quadro de áreas (somente leitura, sem transação).</summary>
        public static DadosProgramaQuadro ObterProgramaParaQuadro(Document doc)
        {
            var salvo = Ler(doc);
            if (salvo == null || salvo.TipoProjeto != TipoProjetoLegal.Multifamiliar)
                return null;

            var pct = 3;
            try
            {
                var pastaCidades = Path.Combine(Aplicativo.Pasta, "cidades");
                var cfg = ConfigProjetoLegal.LerPasta(pastaCidades, "pelotas");
                if (cfg?.QuadroUnidades?.PercentualUnidadesPcdMin > 0)
                    pct = cfg.QuadroUnidades.PercentualUnidadesPcdMin;
            }
            catch { }

            return salvo.ParaProgramaQuadro(pct);
        }

        private static string LerParam(Element el, BuiltInParameter bip)
        {
            try
            {
                var p = el.get_Parameter(bip);
                if (p == null || !p.HasValue) return "";
                return p.StorageType == StorageType.String ? (p.AsString() ?? "") : (p.AsValueString() ?? "");
            }
            catch { return ""; }
        }

        private static Schema ObterOuCriarSchema()
        {
            var schema = Schema.Lookup(SchemaId);
            if (schema != null) return schema;
            var builder = new SchemaBuilder(SchemaId);
            builder.SetSchemaName("PranchetaProjetoLegalDados");
            builder.SetReadAccessLevel(AccessLevel.Public);
            builder.SetWriteAccessLevel(AccessLevel.Public);
            builder.AddSimpleField(CampoJson, typeof(string));
            return builder.Finish();
        }

        private static Schema ObterOuCriarSchemaConferencia()
        {
            var schema = Schema.Lookup(SchemaConferenciaId);
            if (schema != null) return schema;
            var builder = new SchemaBuilder(SchemaConferenciaId);
            builder.SetSchemaName("PranchetaProjetoLegalConferencia");
            builder.SetReadAccessLevel(AccessLevel.Public);
            builder.SetWriteAccessLevel(AccessLevel.Public);
            builder.AddSimpleField(CampoConferenciasJson, typeof(string));
            return builder.Finish();
        }
    }
}
