using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.ExtensibleStorage;
using Prancheta.Regras;

namespace Prancheta.Revit
{
    internal class DadosProjetoLegalSalvos
    {
        public TipoProjetoLegal TipoProjeto { get; set; } = TipoProjetoLegal.Casa;
        public string Proprietarios { get; set; } = "";
        public string DocumentosProprietarios { get; set; } = "";
        public string Endereco { get; set; } = "";
        public string NumeroEndereco { get; set; } = "";
        public string MedidasTerreno { get; set; } = "";
        public OrigemDataSelo DataImpressaNoSelo { get; set; } = OrigemDataSelo.DoProjeto;
    }

    /// <summary>Guarda no ProjectInformation os dados informados na janela do Projeto Legal (somente ao salvar).</summary>
    internal static class ProjetoLegalGravado
    {
        private static readonly Guid SchemaId = new Guid("8B4C6D21-9E3A-4F7B-8C12-5D9E1A3B4C20");
        private const string CampoJson = "DadosJson";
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
            var schema = ObterOuCriarSchema();
            var ent = new Entity(schema);
            ent.Set(CampoJson, JsonSerializer.Serialize(dados));
            doc.ProjectInformation.SetEntity(ent);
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

            return new DadosProjetoLegal
            {
                TipoProjeto = s.TipoProjeto,
                DataImpressaNoSelo = s.DataImpressaNoSelo,
                DataHoje = dataHoje.Date,
                Proprietarios = (s.Proprietarios ?? "").Split(new[] { ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0).ToList(),
                DocumentosProprietarios = (s.DocumentosProprietarios ?? "").Split(new[] { ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0).ToList(),
                Endereco = (s.Endereco ?? "").Trim(),
                NumeroEndereco = (s.NumeroEndereco ?? "").Trim(),
                MedidasTerreno = medidas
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
    }
}
