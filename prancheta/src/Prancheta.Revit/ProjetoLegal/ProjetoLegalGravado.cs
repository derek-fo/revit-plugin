using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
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
        private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

        public static DadosProjetoLegalSalvos Ler(Document doc)
        {
            if (doc?.ProjectInformation == null) return null;
            var schema = Schema.Lookup(SchemaId);
            if (schema == null) return null;
            var ent = doc.ProjectInformation.GetEntity(schema);
            if (!ent.IsValid()) return null;
            var json = ent.Get<string>(CampoJson);
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                return JsonSerializer.Deserialize<DadosProjetoLegalSalvos>(json);
            }
            catch
            {
                return null;
            }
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

            var sug = new DadosProjetoLegalSalvos();
            var info = doc?.ProjectInformation;
            if (info != null)
            {
                var cliente = LerParam(info, BuiltInParameter.CLIENT_NAME);
                sug.Proprietarios = EhTextoPadraoTemplate(cliente) ? "" : cliente;
                sug.Endereco = LerParam(info, BuiltInParameter.PROJECT_ADDRESS);
            }

            var estudo = EstudoGravado.Ler(doc);
            if (estudo?.Entrada != null)
            {
                if (estudo.Entrada.Uso == "multifamiliar")
                    sug.TipoProjeto = TipoProjetoLegal.Multifamiliar;
                else if (estudo.Entrada.Uso == "comercial")
                    sug.TipoProjeto = TipoProjetoLegal.Comercial;
                else
                    sug.TipoProjeto = TipoProjetoLegal.Casa;

                var medidas = new List<double>();
                if (estudo.LoteMundo != null && estudo.LoteMundo.Count >= 3)
                {
                    for (var i = 0; i < estudo.LoteMundo.Count; i++)
                    {
                        var a = estudo.LoteMundo[i];
                        var b = estudo.LoteMundo[(i + 1) % estudo.LoteMundo.Count];
                        var comp = Math.Sqrt(Math.Pow(b.X - a.X, 2) + Math.Pow(b.Y - a.Y, 2));
                        if (comp > 0.01) medidas.Add(Math.Round(comp, 2));
                    }
                }
                else
                {
                    if (estudo.Entrada.Testadas != null && estudo.Entrada.Testadas.Count > 0)
                        medidas.Add(Math.Round(estudo.Entrada.Testadas.Sum(), 2));
                    if (estudo.Entrada.Profundidade > 0.01)
                        medidas.Add(Math.Round(estudo.Entrada.Profundidade, 2));
                }

                if (medidas.Count > 0)
                    sug.MedidasTerreno = string.Join("; ", medidas.Distinct().Select(m => m.ToString("0.00", Br)));
            }

            return sug;
        }

        public static DadosProjetoLegal ConverterParaMotor(DadosProjetoLegalSalvos s, DateTime dataHoje)
        {
            s ??= new DadosProjetoLegalSalvos();
            var medidas = new List<double>();
            foreach (var parte in (s.MedidasTerreno ?? "").Split(new[] { ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var n = AnaliseProjetoLegal.ExtrairPrimeiroNumeroBr(parte);
                if (n.HasValue && n.Value > 0) medidas.Add(n.Value);
            }

            var largPasseio = AnaliseProjetoLegal.ExtrairPrimeiroNumeroBr(s.LarguraPasseio);
            var distEsquina = AnaliseProjetoLegal.ExtrairPrimeiroNumeroBr(s.DistanciaEsquina);
            var tipo = s.TipoProjeto ?? TipoProjetoLegal.Casa;
            var valProg = tipo == TipoProjetoLegal.Multifamiliar
                ? ResultadoValidacaoProgramaMultifamiliar.Validar(s.UnidadesPrivativas, s.UnidadesPcd, s.Vagas, s.VagasPcd)
                : null;

            return new DadosProjetoLegal
            {
                TipoProjeto = tipo,
                DataImpressaNoSelo = s.DataImpressaNoSelo,
                DataHoje = dataHoje.Date,
                Proprietarios = (s.Proprietarios ?? "").Split(new[] { ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0).ToList(),
                DocumentosProprietarios = (s.DocumentosProprietarios ?? "").Split(new[] { ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0).ToList(),
                Endereco = (s.Endereco ?? "").Trim(),
                NumeroEndereco = (s.NumeroEndereco ?? "").Trim(),
                MedidasTerreno = medidas,
                LarguraPasseioM = largPasseio.HasValue && largPasseio.Value > 0 ? largPasseio : null,
                DistanciaEsquinaM = distEsquina.HasValue && distEsquina.Value > 0 ? distEsquina : null,
                UnidadesPrivativas = valProg != null && string.IsNullOrEmpty(valProg.ErroUnidadesPrivativas) ? valProg.UnidadesPrivativas : null,
                UnidadesPcd = valProg != null && string.IsNullOrEmpty(valProg.ErroUnidadesPcd) ? valProg.UnidadesPcd : null,
                Vagas = valProg != null && string.IsNullOrEmpty(valProg.ErroVagas) ? valProg.Vagas : null,
                VagasPcd = valProg != null && string.IsNullOrEmpty(valProg.ErroVagasPcd) ? valProg.VagasPcd : null
            };
        }

        /// <summary>Lê os dados de unidades e vagas salvos para montar o quadro de áreas (somente leitura, sem transação).</summary>
        public static DadosProgramaQuadro ObterProgramaParaQuadro(Document doc)
        {
            var salvo = Ler(doc);
            if (salvo == null || salvo.TipoProjeto != TipoProjetoLegal.Multifamiliar)
                return null;

            var val = ResultadoValidacaoProgramaMultifamiliar.Validar(
                salvo.UnidadesPrivativas,
                salvo.UnidadesPcd,
                salvo.Vagas,
                salvo.VagasPcd);

            var unid = string.IsNullOrEmpty(val.ErroUnidadesPrivativas) ? val.UnidadesPrivativas : null;
            var unidPcd = string.IsNullOrEmpty(val.ErroUnidadesPcd) ? val.UnidadesPcd : null;
            var vag = string.IsNullOrEmpty(val.ErroVagas) ? val.Vagas : null;
            var vagPcd = string.IsNullOrEmpty(val.ErroVagasPcd) ? val.VagasPcd : null;

            if (!unid.HasValue && !vag.HasValue)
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

            return new DadosProgramaQuadro
            {
                EhMultifamiliar = true,
                UnidadesPrivativas = unid,
                UnidadesPcd = unidPcd,
                Vagas = vag,
                VagasPcd = vagPcd,
                PercentualUnidadesPcdMin = pct
            };
        }

        private static bool EhTextoPadraoTemplate(string valor)
        {
            if (string.IsNullOrWhiteSpace(valor)) return true;
            var norm = AnaliseProjetoLegal.NormalizarTexto(valor).Trim();
            return norm == "nome do cliente"
                || norm == "client name"
                || norm == "owner"
                || norm == "proprietario"
                || norm.Contains("insira aqui")
                || norm.Contains("digite aqui");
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
