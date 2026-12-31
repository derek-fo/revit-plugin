using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Prancheta.Regras
{
    /// <summary>Motor puro do Passo 1A: analisa folhas lidas contra regras em JSON, sem depender do Revit.</summary>
    public static class AnaliseProjetoLegal
    {
        private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
        private static readonly Regex RegexNumeroBr = new Regex(@"-?(?:\d{1,3}(?:\.\d{3})+|\d+)(?:,\d+)?", RegexOptions.Compiled);
        private static readonly Regex RegexNomeInternoVista = new Regex(@"^[A-Za-z0-9]{1,6}\s*[-_]\s*N\d+\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex RegexTotalFolhasInteiro = new Regex(@"^\s*(\d+)\s*/\s*(\d+)\s*$", RegexOptions.Compiled);
        private static readonly Regex RegexEscalaNumero = new Regex(@"\b1\s*[:/]\s*(\d+)\b", RegexOptions.Compiled);
        private static readonly Regex RegexDataUs = new Regex(@"^\s*(\d{1,2})/(\d{1,2})/(\d{2,4})\s*$", RegexOptions.Compiled);
        private static readonly Regex RegexNivelTexto = new Regex(@"(?i)(?:\b(?:n[ií]vel\b\s*(?:[:=]\s*)?|n\s*=\s*)(?:±|[+-])?\s*\d+[,.]\d{2}|(?<![A-Za-z0-9,±+-])(?:±|[+-])\d+[,.]\d{2})(?!\s*(?:%|m²|m2))", RegexOptions.Compiled);
        public const int VersaoAssinaturaAtual = 2;

        private static readonly Regex RegexPontoDuplo = new Regex(@"(?<!\.)\.\.(?!\.)", RegexOptions.Compiled);
        private static readonly Regex RegexDataAtualAssinatura = new Regex(@"(?:data atual\s*\(\d{2}/\d{2}/\d{4}\)|hoje\s+\d{2}/\d{2}/\d{4})", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex RegexInclinacaoPct = new Regex(@"(?<![A-Za-z0-9])(\d{1,2}(?:[,.]\d{1,2})?)\s*%", RegexOptions.Compiled);
        private static readonly Regex RegexInclinacaoPrefixo = new Regex(@"(?i)(?<![\p{L}\p{N}])(?:inclin\p{L}*|decliv\p{L}*|i\s*=)", RegexOptions.Compiled);
        private static readonly Regex RegexAlturaTexto = new Regex(
            @"(?i)(?:(?<![\p{L}\p{N}])(?:h|alt(?:ura)?\.?)\s*[:=]?\s*(\d{1,3}(?:[,.]\d{1,2})?)\s*(cm|m)?(?![\p{L}\p{N}])|(?<![\p{L}\p{N}])(\d{2,3}(?:[,.]\d{1,2})?)\s*(cm)(?![\p{L}\p{N}])|(?<![\p{L}\p{N}])(\d{1,2}[,.]\d{1,2})\s*(m)(?![\p{L}\p{N}]))",
            RegexOptions.Compiled);
        private static readonly Regex RegexAreaM2Texto = new Regex(@"(?i)(?:\d+(?:[.,]\d+)?\s*m(?:²|2)|(?<![\p{L}\p{N}])m(?:²|2))(?![\p{L}\p{N}])", RegexOptions.Compiled);
        private static readonly Regex RegexBoxVaga = new Regex(@"(?i)(?<![\p{L}\p{N}])box(?:(?:\s*(?:n[º°o]?\.?\s*)?(?:[-–:]\s*)?\d{1,4}[a-z]?)|(?:\s+(?:n[º°o]?\.?\s*)?(?:[-–:]\s*)?(?:[a-z]\d+|[a-z](?=\s*(?:$|[/\-,;:(\r\n]|\d)))))(?![\p{L}\p{N}])", RegexOptions.Compiled);
        private static readonly Regex RegexVagaComId = new Regex(@"(?i)(?<![\p{L}\p{N}])vaga(?:(?:\s*(?:(?:n[º°o]?\.?|pcd|pne|comum|coberta|descoberta|simples|dupla|auto|carro|moto|visitante|idoso|acessivel|deficiente|especial|privativa|rotativa)\s+)*(?:[-–:]\s*)?\d{1,4}[a-z]?)|(?:\s+(?:(?:n[º°o]?\.?|pcd|pne|comum|coberta|descoberta|simples|dupla|auto|carro|moto|visitante|idoso|acessivel|deficiente|especial|privativa|rotativa)\s+)*(?:[-–:]\s*)?(?:[a-z]\d+|[a-z](?=\s*(?:$|[/\-,;:(\r\n]|\d)))))(?![\p{L}\p{N}])", RegexOptions.Compiled);
        private static readonly Regex RegexVagaSingular = new Regex(@"(?i)(?<![\p{L}\p{N}])vaga(?![\p{L}\p{N}])", RegexOptions.Compiled);
        private static readonly string[] QualificadoresVagaSingular =
        {
            "pcd", "pne", "visitante", "idoso", "acessivel", "deficiente", "especial",
            "moto", "motocicleta", "bicicleta", "carro", "auto", "automovel", "veiculo",
            "coberta", "descoberta", "simples", "dupla", "gaveta", "presa", "livre",
            "rotativa", "privativa", "comum", "carga", "descarga", "ambulancia", "escolar",
            "eletrica", "eletrico"
        };
        private static readonly Regex RegexContaMatematica = new Regex(
            @"(?i)(?:(?:\d+(?:[.,]\d+)?|(?<![\p{L}\p{N}])[hlr](?![\p{L}\p{N}]))\s*[x×*/÷]\s*(?:\d+(?:[.,]\d+)?|(?<![\p{L}\p{N}])[hlr](?![\p{L}\p{N}]))|\d+(?:[.,]\d+)?\s*[+-]\s*\d+(?:[.,]\d+)?)",
            RegexOptions.Compiled);
        private static readonly Regex RegexNumeroVaga = new Regex(@"(?i)(?<![\p{L}\p{N}])(?:vaga|box)\s*(?:(?:n[º°o]?\.?|pcd|pne|comum|coberta|descoberta|simples|dupla|auto|carro)\s+)*0*(\d{1,4})(?!\s*[.,xX×])(?![\p{L}\p{N}])", RegexOptions.Compiled);
        private static readonly Regex RegexMedidasVaga = new Regex(@"(?i)(?<![\p{L}\p{N}])(?<a>\d{1,3}(?:[.,]\d{1,2})?)\s*(?<ua>cm|m)?\s*[xX×]\s*(?<b>\d{1,3}(?:[.,]\d{1,2})?)\s*(?<ub>cm|m)?(?![\p{L}\p{N}])", RegexOptions.Compiled);
        private static readonly Regex RegexMedidaLinearTexto = new Regex(@"(?i)(?<!(?:art\.?|pd|co|lei|§|n[º°]?\.?)\s*)(?<![\p{L}\p{N}])(?<v>\d{1,3}(?:[.,]\d{1,2})?)\s*(?<u>cm|m)?(?![\p{L}\p{N}%²])", RegexOptions.Compiled);
        private static readonly Regex RegexParenteses = new Regex(@"\(([^)]*)\)", RegexOptions.Compiled);
        private static readonly Regex RegexParentesesIgnorarRua = new Regex(
            @"(?i)(?<![\p{L}\p{N}])(?:lote|lt\.?|quadra|qd\.?|bloco|bl\.?|apto\.?|apartamento|casa|sala|loja|condominio|cond\.?|bairro|centro|zona|setor|cep|matricula|esquina|fundos|frente|n[º°o]?\.?|numero|s\s*/\s*n)(?![\p{L}\p{N}])",
            RegexOptions.Compiled);
        private static readonly ConcurrentDictionary<string, Regex> CacheRegexPalavraInteira = new ConcurrentDictionary<string, Regex>(StringComparer.Ordinal);
        private static readonly HashSet<string> RegrasQuadroAntigo = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "PER-2", "QUA-1", "QUA-5", "ALT-2", "QUA-2" };

        private static readonly string[] RegrasAtivas =
        {
            "FOL-1", "FOL-2", "FOL-3", "FOL-4", "FOL-5", "FOL-6", "FOL-7", "FOL-8", "FOL-9", "FOL-10", "FOL-11", "FOL-12", "FOL-13",
            "SEL-1", "SEL-2", "SIT-5", "SIT-2", "PAS-1", "FEC-1", "PER-1", "QUA-1", "QUA-5", "QUA-2", "PER-2", "ESQ-1", "ESQ-3", "ESC-1", "ALT-2",
            "NIV-1", "ESC-2", "VAG-1", "VAG-2", "PER-3", "REC-1", "PED-1", "ACE-2", "FOT-1"
        };

        public static int ContarPavimentosPlantas(IEnumerable<FolhaLida> folhas)
        {
            if (folhas == null) return 0;
            return folhas
                .Where(f => !f.Placeholder && !EhCapa(f) && f.Vistas.FoiLido)
                .SelectMany(f => f.Vistas.Itens.Where(v => v.Tipo == TipoVistaLegal.Planta))
                .Select(v => !string.IsNullOrWhiteSpace(v.NivelNome) ? v.NivelNome.Trim() : (v.Nome ?? "").Trim())
                .Where(n => n.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count();
        }

        public static ResultadoProjetoLegal Executar(
            IList<FolhaLida> folhas,
            DadosProjetoLegal dados,
            Cidade cidade,
            ConfigProjetoLegal config = null)
        {
            folhas ??= new List<FolhaLida>();
            dados ??= new DadosProjetoLegal();
            config ??= new ConfigProjetoLegal();

            var ordenadas = folhas
                .OrderBy(f => ExtrairNumeroFolha(f.Numero) ?? int.MaxValue)
                .ThenBy(f => f.Numero ?? "", StringComparer.OrdinalIgnoreCase)
                .ToList();

            var resultado = new ResultadoProjetoLegal();
            var tipoCodigo = dados.TipoProjeto switch
            {
                TipoProjetoLegal.Casa => "C",
                TipoProjetoLegal.Multifamiliar => "M",
                TipoProjetoLegal.Comercial => "N",
                _ => "C"
            };
            resultado.TipoAnalisadoNome = dados.TipoProjeto switch
            {
                TipoProjetoLegal.Multifamiliar => "Multifamiliar",
                TipoProjetoLegal.Comercial => "Comercial",
                _ => "Casa"
            };
            if (config.Regras != null && config.Regras.Count > 0)
            {
                resultado.RegrasNaoAplicaveisAoTipo = config.Regras.Count(r =>
                    r.Tipos != null && r.Tipos.Count > 0
                    && !r.Tipos.Contains("T", StringComparer.OrdinalIgnoreCase)
                    && !r.Tipos.Contains(tipoCodigo, StringComparer.OrdinalIgnoreCase));
            }

            var quadroAntigo = EhQuadroAntigo(dados);
            var quadroAntigoEmitido = false;

            foreach (var id in RegrasAtivas)
            {
                var regra = config.Regras?.FirstOrDefault(r => string.Equals(r.Id, id, StringComparison.OrdinalIgnoreCase))
                    ?? new RegraProjetoLegal { Id = id, Titulo = id, Prioridade = "Normal", Tipos = new List<string> { "T" }, Modo = "A" };

                if (regra.Tipos != null && regra.Tipos.Count > 0
                    && !regra.Tipos.Contains("T", StringComparer.OrdinalIgnoreCase)
                    && !regra.Tipos.Contains(tipoCodigo, StringComparer.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (quadroAntigo && RegrasQuadroAntigo.Contains(id))
                {
                    if (!quadroAntigoEmitido)
                    {
                        quadroAntigoEmitido = true;
                        resultado.Achados.Add(CriarAchadoQuadroAntigo(dados, ordenadas, config));
                    }
                    continue;
                }

                resultado.Achados.AddRange(AvaliarRegra(id, regra, ordenadas, dados, cidade, config));
            }

            foreach (var a in resultado.Achados)
                a.Assinatura = CalcularAssinatura(a);

            resultado.Achados = resultado.Achados
                .OrderBy(a => a.Situacao == SituacaoAchado.Corrigir ? 0 : (a.Situacao == SituacaoAchado.ConferirAMao ? 1 : (a.Situacao == SituacaoAchado.Ok ? 2 : 3)))
                .ThenBy(a => a.Prioridade)
                .ThenBy(a => a.RegraId, StringComparer.Ordinal)
                .ToList();

            return resultado;
        }

        /// <summary>
        /// Calcula hash SHA-256 estável do achado (versão, regra, situação, base completa/mensagem/encontrado e elementos com descrição),
        /// independente da data de hoje e da ordem de leitura.
        /// </summary>
        public static string CalcularAssinatura(AchadoProjetoLegal a)
        {
            if (a == null) return "";
            var regra = (a.RegraId ?? "").Trim().ToUpperInvariant();
            var sit = a.Situacao.ToString();

            static string CanonizarTextoOrdenado(string texto)
            {
                var limpo = RegexDataAtualAssinatura.Replace(texto ?? "", "data atual");
                var partes = limpo
                    .Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(p => Regex.Replace(p.Trim(), @"\s+", " "))
                    .Where(p => p.Length > 0)
                    .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                return string.Join(";", partes);
            }

            var encCanon = CanonizarTextoOrdenado(a.Encontrado);
            var msgCanon = CanonizarTextoOrdenado(a.Mensagem);

            var baseOrdenada = (a.BaseAssinatura ?? Enumerable.Empty<string>())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => Regex.Replace(RegexDataAtualAssinatura.Replace(x, "data atual").Trim(), @"\s+", " "))
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var baseCanon = string.Join("\n", baseOrdenada);

            var elemChaves = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(a.ElementoId))
                elemChaves.Add("id:" + a.ElementoId.Trim());
            foreach (var f in a.Folhas ?? Enumerable.Empty<string>())
            {
                if (!string.IsNullOrWhiteSpace(f)) elemChaves.Add("f:" + f.Trim());
            }
            foreach (var l in a.Locais ?? Enumerable.Empty<LocalAchado>())
            {
                if (l == null) continue;
                var desc = Regex.Replace((l.Descricao ?? "").Trim(), @"\s+", " ");
                var baseLoc = $"{(l.Folha ?? "").Trim()}|{(l.Vista ?? "").Trim()}|{(l.VistaId ?? "").Trim()}|{(l.ElementoId ?? "").Trim()}|{desc}";
                if (baseLoc != "||||") elemChaves.Add("l:" + baseLoc);
                if (!string.IsNullOrWhiteSpace(l.ElementoId))
                    elemChaves.Add("id:" + l.ElementoId.Trim());
                foreach (var eid in l.ElementoIds ?? Enumerable.Empty<string>())
                {
                    if (!string.IsNullOrWhiteSpace(eid)) elemChaves.Add("id:" + eid.Trim());
                }
            }
            var elemCanon = string.Join(";", elemChaves.OrderBy(x => x, StringComparer.OrdinalIgnoreCase));

            var payload = $"v{VersaoAssinaturaAtual}\n{regra}\n{sit}\n{encCanon}\n{msgCanon}\n{baseCanon}\n{elemCanon}";
            using var sha = SHA256.Create();
            var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(payload));
            var sb = new StringBuilder(bytes.Length * 2);
            foreach (var b in bytes) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }

        /// <summary>Desserializa registros salvos diferenciando vazio de conteúdo corrompido/ilegível.</summary>
        public static LeituraConferenciasResultado DesserializarConferenciasManuais(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return new LeituraConferenciasResultado();

            try
            {
                var lista = System.Text.Json.JsonSerializer.Deserialize<List<RegistroConferenciaManual>>(json);
                if (lista == null)
                {
                    return new LeituraConferenciasResultado
                    {
                        FalhouLeitura = true,
                        ErroLeitura = "Os registros de conferência manual salvos no projeto não puderam ser lidos (conteúdo nulo). Nenhuma marcação será gravada para evitar perda de dados."
                    };
                }
                return new LeituraConferenciasResultado { Registros = lista };
            }
            catch
            {
                return new LeituraConferenciasResultado
                {
                    FalhouLeitura = true,
                    ErroLeitura = "Os registros de conferência manual salvos no projeto estão ilegíveis ou corrompidos. Nenhuma marcação será gravada por cima para não perder o histórico."
                };
            }
        }

        /// <summary>Serializa apenas os campos permitidos (regra, hash, versão, tipo, motivo e data), nunca a base nem dados pessoais.</summary>
        public static string SerializarConferenciasManuais(IEnumerable<RegistroConferenciaManual> registros)
        {
            var limpos = (registros ?? Enumerable.Empty<RegistroConferenciaManual>())
                .Where(r => r != null && !string.IsNullOrWhiteSpace(r.Assinatura))
                .Select(r => new RegistroConferenciaManual
                {
                    RegraId = r.RegraId ?? "",
                    Assinatura = r.Assinatura ?? "",
                    Versao = r.Versao > 0 ? r.Versao : VersaoAssinaturaAtual,
                    Tipo = r.Tipo,
                    Motivo = r.Motivo ?? "",
                    Data = r.Data ?? ""
                })
                .ToList();
            return System.Text.Json.JsonSerializer.Serialize(limpos);
        }

        /// <summary>Valida que o conteúdo salvo atual é legível antes de serializar novos registros (recusa sobrescrever conteúdo corrompido).</summary>
        public static string PrepararGravacaoConferenciasManuais(string jsonAtual, IEnumerable<RegistroConferenciaManual> novosRegistros)
        {
            var leitura = DesserializarConferenciasManuais(jsonAtual);
            if (leitura.FalhouLeitura)
                throw new InvalidOperationException(string.IsNullOrWhiteSpace(leitura.ErroLeitura)
                    ? "Os registros de conferência manual salvos estão ilegíveis. Gravação bloqueada."
                    : leitura.ErroLeitura);
            return SerializarConferenciasManuais(novosRegistros);
        }

        /// <summary>Aplica registros de conferência manual ao resultado; versão anterior ou assinatura diferente volta a pendente com MudouDesdeConferencia.</summary>
        public static void AplicarConferenciasManuais(ResultadoProjetoLegal resultado, IEnumerable<RegistroConferenciaManual> registros)
        {
            if (resultado?.Achados == null) return;
            var listaReg = (registros ?? Enumerable.Empty<RegistroConferenciaManual>())
                .Where(r => r != null && !string.IsNullOrWhiteSpace(r.Assinatura))
                .ToList();

            foreach (var a in resultado.Achados)
            {
                a.ConferenciaManual = null;
                a.MudouDesdeConferencia = false;
                if (string.IsNullOrWhiteSpace(a.Assinatura))
                    a.Assinatura = CalcularAssinatura(a);
            }

            if (listaReg.Count == 0) return;

            var usados = new HashSet<int>();
            var pendentes = resultado.Achados
                .Where(a => a.Situacao == SituacaoAchado.Corrigir || a.Situacao == SituacaoAchado.ConferirAMao)
                .ToList();

            // 1. Casamento exato por versão atual + assinatura + tipo compatível
            foreach (var a in pendentes)
            {
                for (var i = 0; i < listaReg.Count; i++)
                {
                    if (usados.Contains(i)) continue;
                    var r = listaReg[i];
                    if (r.Versao != VersaoAssinaturaAtual) continue;
                    if (!string.Equals(r.Assinatura, a.Assinatura, StringComparison.OrdinalIgnoreCase)) continue;
                    if (a.Situacao == SituacaoAchado.Corrigir && r.Tipo == TipoConferenciaManual.JaConferido) continue;
                    a.ConferenciaManual = r;
                    usados.Add(i);
                    break;
                }
            }

            // 2. Achado pendente sem casamento exato, mas com registro anterior da mesma regra (ou versão antiga) -> mudou desde a última conferência
            foreach (var a in pendentes.Where(x => !x.EstaConferidoManualmente))
            {
                var teveAnterior = listaReg.Where((r, idx) => !usados.Contains(idx))
                    .Any(r => string.Equals(r.RegraId, a.RegraId, StringComparison.OrdinalIgnoreCase));
                if (teveAnterior)
                    a.MudouDesdeConferencia = true;
            }
        }

        public static List<RegistroConferenciaManual> MarcarConferenciaManual(
            IEnumerable<RegistroConferenciaManual> atuais,
            AchadoProjetoLegal achado,
            TipoConferenciaManual tipo,
            string motivo,
            string dataTexto)
        {
            if (achado == null) throw new ArgumentNullException(nameof(achado));
            if (achado.Situacao != SituacaoAchado.Corrigir && achado.Situacao != SituacaoAchado.ConferirAMao)
                throw new InvalidOperationException("Somente achados pendentes podem ser conferidos manualmente.");
            if (achado.Situacao == SituacaoAchado.Corrigir && tipo == TipoConferenciaManual.JaConferido)
                throw new InvalidOperationException("Achados em Corrigir só aceitam \"Não se aplica\".");

            var mot = (motivo ?? "").Trim();
            if (tipo == TipoConferenciaManual.NaoSeAplica && string.IsNullOrWhiteSpace(mot))
                throw new ArgumentException("Informe o motivo para marcar como \"Não se aplica\".");

            var assinatura = string.IsNullOrWhiteSpace(achado.Assinatura) ? CalcularAssinatura(achado) : achado.Assinatura;
            var novaLista = (atuais ?? Enumerable.Empty<RegistroConferenciaManual>())
                .Where(r => r != null && !string.Equals(r.Assinatura, assinatura, StringComparison.OrdinalIgnoreCase))
                .ToList();

            // Se estava marcado como "mudou", remove o registro obsoleto da mesma regra para evitar aviso preso
            if (achado.MudouDesdeConferencia)
            {
                var idxObsoleto = novaLista.FindIndex(r => string.Equals(r.RegraId, achado.RegraId, StringComparison.OrdinalIgnoreCase));
                if (idxObsoleto >= 0) novaLista.RemoveAt(idxObsoleto);
            }

            novaLista.Add(new RegistroConferenciaManual
            {
                RegraId = achado.RegraId ?? "",
                Assinatura = assinatura,
                Versao = VersaoAssinaturaAtual,
                Tipo = tipo,
                Motivo = mot,
                Data = string.IsNullOrWhiteSpace(dataTexto) ? DateTime.Now.ToString("dd/MM/yyyy HH:mm", Br) : dataTexto.Trim()
            });
            return novaLista;
        }

        public static List<RegistroConferenciaManual> DesfazerConferenciaManual(
            IEnumerable<RegistroConferenciaManual> atuais,
            string assinatura)
        {
            return (atuais ?? Enumerable.Empty<RegistroConferenciaManual>())
                .Where(r => r != null && !string.Equals(r.Assinatura, assinatura, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        private static List<AchadoProjetoLegal> AvaliarRegra(
            string id,
            RegraProjetoLegal regra,
            List<FolhaLida> folhas,
            DadosProjetoLegal dados,
            Cidade cidade,
            ConfigProjetoLegal config)
        {
            return id switch
            {
                "FOL-1" => Lista(AvaliarFol1(regra, folhas)),
                "FOL-2" => AvaliarFol2(regra, folhas, dados, config),
                "FOL-3" => Lista(AvaliarFol3(regra, folhas, config)),
                "FOL-4" => AvaliarFol4(regra, folhas),
                "FOL-5" => Lista(AvaliarFol5(regra, folhas)),
                "FOL-6" => Lista(AvaliarFol6(regra, folhas)),
                "FOL-7" => Lista(AvaliarFol7(regra, folhas)),
                "FOL-8" => AvaliarFol8(regra, folhas),
                "FOL-9" => Lista(AvaliarFol9(regra, folhas)),
                "FOL-10" => AvaliarFol10(regra, folhas, dados),
                "FOL-11" => AvaliarFol11(regra, folhas, dados, config),
                "FOL-12" => AvaliarFol12(regra, folhas),
                "FOL-13" => AvaliarFol13(regra, folhas),
                "SEL-1" => AvaliarSel1(regra, folhas, dados),
                "SEL-2" => AvaliarSel2(regra, folhas, dados),
                "SIT-5" => AvaliarSit5(regra, folhas, dados, config.Tolerancias),
                "SIT-2" => Lista(AvaliarSit2(regra, folhas, dados, config, config.Tolerancias)),
                "PAS-1" => Lista(AvaliarPas1(regra, folhas, dados, config, config.Tolerancias)),
                "FEC-1" => Lista(AvaliarFec1(regra, folhas, config)),
                "PER-1" => Lista(AvaliarPer1(regra, folhas, config)),
                "QUA-1" => Lista(AvaliarQua1(regra, dados, config.Tolerancias)),
                "QUA-5" => Lista(AvaliarQua5(regra, dados, config.Tolerancias)),
                "QUA-2" => AvaliarQuaUnidadesEVagas(regra, folhas, dados, config),
                "PER-2" => Lista(AvaliarPer2(regra, folhas, dados, cidade, config)),
                "ESQ-1" => Lista(AvaliarEsq1(regra, folhas)),
                "ESQ-3" => AvaliarEsq3(regra, folhas, config.Tolerancias),
                "ESC-1" => Lista(AvaliarEsc1(regra, folhas, dados, config)),
                "ALT-2" => Lista(AvaliarAlt2(regra, folhas, dados, config.Tolerancias)),
                "NIV-1" => AvaliarNiv1(regra, folhas, dados, config, config.Tolerancias),
                "ESC-2" => Lista(AvaliarEsc2(regra, folhas, config, config.Tolerancias)),
                "VAG-1" => Lista(AvaliarVag1(regra, folhas, config, config.Tolerancias)),
                "VAG-2" => Lista(AvaliarVag2(regra, folhas, config, config.Tolerancias)),
                "PER-3" => Lista(AvaliarPer3(regra, folhas, config)),
                "REC-1" => Lista(AvaliarRecuosEDivisas(regra, folhas, dados, cidade, config)),
                "PED-1" => Lista(AvaliarAlturasEProtecoes(regra, folhas, dados, config, config.Tolerancias)),
                "ACE-2" => Lista(AvaliarAcessibilidade(regra, folhas, dados, config)),
                "FOT-1" => Lista(AvaliarLembretesFinais(regra, folhas, dados, config)),
                _ => new List<AchadoProjetoLegal>()
            };
        }

        private static AchadoProjetoLegal CriarAchado(
            RegraProjetoLegal regra,
            SituacaoAchado situacao,
            string mensagem,
            string encontrado,
            IEnumerable<LocalAchado> locais = null,
            IEnumerable<string> folhasFallback = null,
            IEnumerable<string> baseAssinatura = null)
        {
            var prio = regra.Prioridade?.ToLowerInvariant() switch
            {
                "alta" => PrioridadeRegra.Alta,
                "media" or "média" => PrioridadeRegra.Media,
                _ => PrioridadeRegra.Normal
            };
            var listaLocais = locais?.Where(l => l != null).ToList() ?? new List<LocalAchado>();
            var folhas = listaLocais.Select(l => l.Folha)
                .Concat(folhasFallback ?? Array.Empty<string>())
                .Where(f => !string.IsNullOrWhiteSpace(f))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            var primeiro = listaLocais.FirstOrDefault();

            return new AchadoProjetoLegal
            {
                RegraId = regra.Id,
                Titulo = regra.Titulo,
                Prioridade = prio,
                Situacao = situacao,
                Folhas = folhas,
                Locais = listaLocais,
                Vista = primeiro?.Vista ?? "",
                ElementoId = primeiro?.ElementoId ?? "",
                PosicaoMm = primeiro?.PosicaoMm,
                Mensagem = LimparPontuacaoMensagem(mensagem),
                Encontrado = encontrado ?? "",
                Artigo = regra.Artigo ?? "",
                BaseAssinatura = baseAssinatura?.Where(x => !string.IsNullOrWhiteSpace(x)).ToList() ?? new List<string>()
            };
        }

        private static string LimparPontuacaoMensagem(string msg) =>
            string.IsNullOrEmpty(msg) ? "" : RegexPontoDuplo.Replace(msg, ".");

        private static string CapitalizarPrimeiraLetra(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return char.ToUpper(s[0], Br) + s.Substring(1);
        }

        private static bool EhQuadroAntigo(DadosProjetoLegal dados) =>
            dados?.Quadro != null
            && dados.Quadro.FoiLido
            && dados.Quadro.Presente
            && !dados.Quadro.QuadroForaDasFolhas
            && (dados.Quadro.QuadroAntigoTextosSoltos || !dados.Quadro.EhDoPlugin);

        private static AchadoProjetoLegal CriarAchadoQuadroAntigo(DadosProjetoLegal dados, List<FolhaLida> folhas, ConfigProjetoLegal config)
        {
            var ids = new List<string> { "PER-2", "QUA-1", "QUA-5", "ALT-2" };
            var extrasMsg = new List<string>();
            if (dados?.TipoProjeto == TipoProjetoLegal.Multifamiliar)
            {
                ids.Add("QUA-2");
                extrasMsg.Add("unidades privativas, unidades PcD e vagas (QUA-2)");
            }
            else if (dados?.TipoProjeto == TipoProjetoLegal.Comercial)
            {
                ids.Add("QUA-3");
                extrasMsg.Add("unidades comerciais, área privativa de cada uma e vagas (QUA-3)");
            }

            var reformaAchados = DetectarIndicacoesReforma(folhas, dados, config);
            if (reformaAchados.Count > 0)
            {
                ids.Add("QUA-4");
                extrasMsg.Add("existente com Habite-se, a regularizar, a demolir, a construir e total (QUA-4)");
            }

            var idsTexto = string.Join(", ", ids);
            var idsFrase = ids.Count > 1
                ? string.Join(", ", ids.Take(ids.Count - 1)) + " e " + ids[ids.Count - 1]
                : ids[0];
            var regraUnica = new RegraProjetoLegal
            {
                Id = idsTexto,
                Titulo = "Quadro de áreas antigo",
                Prioridade = "Alta",
                Modo = "P",
                Artigo = "CO 21; parecer; CO 17 a 20"
            };
            var baseAssinatura = (dados?.Quadro?.TextosQuadroAntigo ?? new List<string>())
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Select(t => "quadro:" + InventarioFolhas.ResumirTexto(t, 0))
                .OrderBy(t => t, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var semTextosQuadro = baseAssinatura.Count == 0;
            baseAssinatura.Add($"tipo:{dados?.TipoProjeto}");
            foreach (var r in reformaAchados)
                baseAssinatura.Add($"ref:{r.Chave}");

            var avisoSemTextos = semTextosQuadro
                ? " Atenção: não foi possível identificar os textos deste quadro, portanto o plugin não percebe mudanças feitas nele."
                : "";
            var complementoExtras = extrasMsg.Count > 0
                ? $" Conferir também no quadro: {string.Join("; ", extrasMsg)}."
                : "";

            return CriarAchado(
                regraUnica,
                SituacaoAchado.ConferirAMao,
                $"Quadro antigo em textos soltos: não foi possível conferir {idsFrase} automaticamente. Confira à mão ou desenhe o quadro pelo plugin.{complementoExtras}{avisoSemTextos}",
                $"quadro antigo ({idsTexto})",
                reformaAchados.Select(r => r.Local).Where(l => l != null),
                baseAssinatura: baseAssinatura);
        }

        private static List<AchadoProjetoLegal> Lista(AchadoProjetoLegal a) => new List<AchadoProjetoLegal> { a };
        private static LocalAchado Loc(string folha, string vista = "", string elemId = "", PontoMm pos = null, string vistaId = "", string descricao = "") =>
            new LocalAchado { Folha = folha ?? "", Vista = vista ?? "", VistaId = vistaId ?? "", ElementoId = elemId ?? "", Descricao = descricao ?? "", PosicaoMm = pos };

        // FOL-1: Numeração sem falha ou repetição e total correto, se o selo tiver total
        private static AchadoProjetoLegal AvaliarFol1(RegraProjetoLegal regra, List<FolhaLida> folhas)
        {
            var pranchas = folhas.Where(f => !EhCapa(f)).ToList();
            if (pranchas.Count == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma folha PL- (além da capa) informada.", "0 folhas");

            var locais = pranchas.Select(f => Loc(f.Numero)).ToList();
            var numeros = pranchas.Select(f => (f.Numero, Num: ExtrairNumeroFolha(f.Numero))).ToList();
            if (numeros.Any(x => !x.Num.HasValue))
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nem todas as folhas têm número sequencial legível após PL-.", string.Join(", ", pranchas.Select(f => f.Numero)), locais);

            var duplicados = numeros.GroupBy(x => x.Num.Value).Where(g => g.Count() > 1).Select(g => $"{g.Key} ({string.Join(", ", g.Select(x => x.Numero))})").ToList();
            if (duplicados.Count > 0)
                return CriarAchado(regra, SituacaoAchado.Corrigir, $"Numeração repetida nas folhas PL-: {string.Join("; ", duplicados)}.", string.Join(", ", pranchas.Select(f => f.Numero)), locais);

            var ordenados = numeros.Select(x => x.Num.Value).OrderBy(n => n).ToList();
            var falhas = new List<int>();
            for (var esperado = 1; esperado <= ordenados.Max(); esperado++)
            {
                if (!ordenados.Contains(esperado)) falhas.Add(esperado);
            }
            if (falhas.Count > 0)
                return CriarAchado(regra, SituacaoAchado.Corrigir, $"Falta(m) folha(s) na sequência: {string.Join(", ", falhas.Select(n => $"PL-{n:000}"))}.", string.Join(", ", pranchas.Select(f => f.Numero)), locais);

            var totaisErrados = new List<string>();
            var locaisTotal = new List<LocalAchado>();
            foreach (var f in pranchas)
            {
                var tot = ExtrairTotalFolhasSelo(f);
                if (tot.HasValue && tot.Value != pranchas.Count)
                {
                    totaisErrados.Add($"{f.Numero} (informa {tot.Value}, existem {pranchas.Count})");
                    locaisTotal.Add(Loc(f.Numero));
                }
            }
            if (totaisErrados.Count > 0)
                return CriarAchado(regra, SituacaoAchado.Corrigir, $"Total de folhas divergente no selo: {string.Join("; ", totaisErrados)}.", $"{pranchas.Count} folha(s)", locaisTotal);

            return CriarAchado(regra, SituacaoAchado.Ok, "Numeração sequencial sem falhas nem repetições.", $"{pranchas.Count} folha(s): {string.Join(", ", pranchas.Select(f => f.Numero))}", locais);
        }

        // FOL-2: Data e revisão iguais em todas as folhas PL- (ignora placeholder e capa PL-000)
        private static List<AchadoProjetoLegal> AvaliarFol2(RegraProjetoLegal regra, List<FolhaLida> folhas, DadosProjetoLegal dados, ConfigProjetoLegal config)
        {
            var ativas = folhas.Where(f => !f.Placeholder && !EhCapa(f)).ToList();
            if (ativas.Count == 0)
                return Lista(CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma folha PL- não-placeholder informada.", "0 folhas"));

            var locais = ativas.Select(f => Loc(f.Numero)).ToList();
            var datas = ativas.Select(f => (f.Numero, Val: (f.DataEmissao ?? "").Trim())).ToList();
            var dataProj = ObterDataEmissaoProjeto(dados);
            var revs = ativas.Select(f => (f.Numero, Val: ObterRevisaoEfetiva(f))).ToList();
            var modo = dados?.DataImpressaNoSelo ?? OrigemDataSelo.DoProjeto;

            if (ativas.Any(f => f.RevisoesNaoLidas && string.IsNullOrWhiteSpace(f.RevisaoAtual)))
                return Lista(CriarAchado(regra, SituacaoAchado.ConferirAMao, "Não foi possível ler as revisões de todas as folhas.", "não lido", locais));

            var revsDistintas = revs.Select(r => r.Val).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var erros = new List<string>();
            if (revsDistintas.Count > 1)
                erros.Add($"revisões diferentes ({string.Join(" / ", revs.Select(r => $"{r.Numero}: {(string.IsNullOrEmpty(r.Val) ? "vazio" : r.Val)}"))})");

            if (modo == OrigemDataSelo.DoProjeto)
            {
                if (string.IsNullOrEmpty(dataProj) || EhTextoPadraoModelo(dataProj, config))
                    erros.Add("preencha a \"Data de emissão do projeto\" em Informações do projeto");

                if (erros.Count > 0)
                    return Lista(CriarAchado(regra, SituacaoAchado.Corrigir, $"Divergência no selo/folhas: {string.Join("; ", erros)}.", string.Join("; ", erros), locais));

                return Lista(CriarAchado(regra, SituacaoAchado.Ok,
                    "Data do projeto preenchida e revisão igual em todas as folhas PL-.",
                    $"Data do projeto: {dataProj} | Revisão: {(string.IsNullOrEmpty(revs[0].Val) ? "—" : revs[0].Val)}",
                    locais));
            }

            if (modo == OrigemDataSelo.DaFolha)
            {
                if (datas.All(d => string.IsNullOrEmpty(d.Val)) && revs.All(r => string.IsNullOrEmpty(r.Val)))
                    return Lista(CriarAchado(regra, SituacaoAchado.ConferirAMao, "Data de emissão e revisão não preenchidas nas folhas.", "vazio", locais));

                var datasDistintas = datas.Select(d => d.Val).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                if (datasDistintas.Count > 1)
                    erros.Insert(0, $"datas diferentes ({string.Join(" / ", datas.Select(d => $"{d.Numero}: {(string.IsNullOrEmpty(d.Val) ? "vazio" : d.Val)}"))})");

                if (erros.Count > 0)
                    return Lista(CriarAchado(regra, SituacaoAchado.Corrigir, $"Divergência entre folhas: {string.Join("; ", erros)}.", string.Join("; ", erros), locais));

                if (datas.All(d => string.IsNullOrEmpty(d.Val)))
                    return Lista(CriarAchado(regra, SituacaoAchado.ConferirAMao, "Data de emissão não preenchida nas folhas.", $"Revisão: {revs[0].Val}", locais));

                return Lista(CriarAchado(regra, SituacaoAchado.Ok, "Data e revisão iguais em todas as folhas PL-.", $"Data: {datas[0].Val} | Revisão: {(string.IsNullOrEmpty(revs[0].Val) ? "—" : revs[0].Val)}", locais));
            }

            // OrigemDataSelo.NaoSei: revisões diferentes (Corrigir) e datas diferentes (ConferirAMao) aparecem juntos se ambos divergirem
            var resNaoSei = new List<AchadoProjetoLegal>();
            if (erros.Count > 0)
                resNaoSei.Add(CriarAchado(regra, SituacaoAchado.Corrigir, $"Divergência entre folhas: {string.Join("; ", erros)}.", string.Join("; ", erros), locais));

            var todasDatasDistintas = datas.Select(d => d.Val).Append(dataProj).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (todasDatasDistintas.Count > 1)
            {
                var resumoFolhas = string.Join(" / ", datas.Select(d => $"{d.Numero}: {(string.IsNullOrEmpty(d.Val) ? "vazio" : d.Val)}"));
                var projTxt = string.IsNullOrEmpty(dataProj) ? "vazio" : dataProj;
                resNaoSei.Add(CriarAchado(regra, SituacaoAchado.ConferirAMao,
                    $"A API não informa se o selo imprime a data da folha ou do projeto. Datas lidas — Projeto: {projTxt} | Folhas: {resumoFolhas}.",
                    $"Projeto: {projTxt} | Folhas: {resumoFolhas}",
                    locais));
            }
            else if (string.IsNullOrEmpty(dataProj))
            {
                resNaoSei.Add(CriarAchado(regra, SituacaoAchado.ConferirAMao,
                    datas.All(d => string.IsNullOrEmpty(d.Val)) && revs.All(r => string.IsNullOrEmpty(r.Val))
                        ? "Data de emissão e revisão não preenchidas."
                        : "Data de emissão não preenchida nas folhas nem no projeto.",
                    revs.All(r => string.IsNullOrEmpty(r.Val)) ? "vazio" : $"Revisão: {revs[0].Val}",
                    locais));
            }

            if (resNaoSei.Count > 0)
                return resNaoSei;

            return Lista(CriarAchado(regra, SituacaoAchado.Ok, "Data e revisão iguais em todas as folhas PL- e no projeto.", $"Data: {dataProj} | Revisão: {(string.IsNullOrEmpty(revs[0].Val) ? "—" : revs[0].Val)}", locais));
        }

        // FOL-4: Escala escrita igual à da vista (ignorando legendas e capa PL-000). Uma escala com "Como indicada" = ConferirAMao.
        private static List<AchadoProjetoLegal> AvaliarFol4(RegraProjetoLegal regra, List<FolhaLida> folhas)
        {
            var ativas = folhas.Where(f => !f.Placeholder && !EhCapa(f)).ToList();
            if (ativas.Count == 0)
                return Lista(CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma folha não-placeholder para conferir escala.", "0 folhas"));

            var semDados = new List<(string Folha, string Motivo)>();
            var erradas = new List<(string Folha, string Motivo)>();
            var ok = new List<LocalAchado>();

            foreach (var f in ativas)
            {
                if (!f.Vistas.FoiLido) { semDados.Add((f.Numero, $"{f.Numero} (vistas não lidas)")); continue; }
                if (string.IsNullOrWhiteSpace(f.EscalaFolha)) { semDados.Add((f.Numero, $"{f.Numero} (escala da folha vazia)")); continue; }

                var escalas = f.Vistas.Itens
                    .Where(v => v.Tipo != TipoVistaLegal.Legenda && v.Escala > 0)
                    .Select(v => v.Escala)
                    .Distinct()
                    .OrderBy(e => e)
                    .ToList();
                if (escalas.Count == 0) { semDados.Add((f.Numero, $"{f.Numero} (sem vistas com escala)")); continue; }

                var escNorm = NormalizarTexto(f.EscalaFolha);
                var escalasEscritas = ExtrairEscalas(f.EscalaFolha);

                if (escalas.Count == 1)
                {
                    if (escNorm.Contains("indicada") && escalasEscritas.Count == 0)
                        semDados.Add((f.Numero, $"{f.Numero}: uma única escala (1:{escalas[0]}), escrito \"{f.EscalaFolha}\""));
                    else if (escalasEscritas.Contains(escalas[0]) && escalasEscritas.All(e => e == escalas[0]))
                        ok.Add(Loc(f.Numero));
                    else
                        erradas.Add((f.Numero, $"{f.Numero}: escrito \"{f.EscalaFolha}\", vista em 1:{escalas[0]}"));
                }
                else
                {
                    if (!escNorm.Contains("indicada"))
                        erradas.Add((f.Numero, $"{f.Numero}: vistas em {string.Join(", ", escalas.Select(e => $"1:{e}"))}, escrito \"{f.EscalaFolha}\" (deve indicar 'indicada')"));
                    else
                        ok.Add(Loc(f.Numero));
                }
            }

            var res = new List<AchadoProjetoLegal>();
            if (erradas.Count > 0)
                res.Add(CriarAchado(regra, SituacaoAchado.Corrigir, $"Escala da folha não corresponde às vistas: {string.Join("; ", erradas.Select(e => e.Motivo))}.", string.Join("; ", erradas.Select(e => e.Motivo)), erradas.Select(e => Loc(e.Folha))));
            if (semDados.Count > 0)
                res.Add(CriarAchado(regra, SituacaoAchado.ConferirAMao, $"Conferir escala manualmente: {string.Join("; ", semDados.Select(s => s.Motivo))}.", string.Join("; ", semDados.Select(s => s.Motivo)), semDados.Select(s => Loc(s.Folha))));
            if (res.Count == 0 && ok.Count > 0)
                res.Add(CriarAchado(regra, SituacaoAchado.Ok, "Escala escrita compatível com as vistas em todas as folhas.", $"{ok.Count} folha(s)", ok));
            return res;
        }

        // FOL-5: Marcas de corte apontam para folha existente que contém a vista com nome ou título igual ao da marca
        private static AchadoProjetoLegal AvaliarFol5(RegraProjetoLegal regra, List<FolhaLida> folhas)
        {
            var vistasNaoLidas = new List<LocalAchado>();
            var marcas = new List<(string FolhaOrigem, string VistaOrigem, string VistaOrigemId, MarcaVistaLida Marca)>();

            foreach (var f in folhas.Where(x => !x.Placeholder && x.Vistas.FoiLido))
            {
                foreach (var v in f.Vistas.Itens)
                {
                    if (!v.MarcasVista.FoiLido) { vistasNaoLidas.Add(Loc(f.Numero, v.Nome, vistaId: v.VistaId)); continue; }
                    foreach (var m in v.MarcasVista.Itens)
                        marcas.Add((f.Numero, v.Nome, v.VistaId, m));
                }
            }

            if (vistasNaoLidas.Count > 0 && marcas.Count == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, $"Marcas de corte não lidas em: {string.Join(", ", vistasNaoLidas.Select(l => $"{l.Folha}/{l.Vista}"))}.", "não lido", vistasNaoLidas);

            if (marcas.Count == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma marca de corte/elevação encontrada nas vistas.", "0 marcas");

            var erros = new List<string>();
            var locaisErro = new List<LocalAchado>();

            foreach (var (folhaOrig, vistaOrig, vistaOrigId, m) in marcas)
            {
                if (string.IsNullOrWhiteSpace(m.FolhaDestino))
                {
                    erros.Add($"{m.Nome} em {folhaOrig} ({vistaOrig}) sem folha de destino");
                    locaisErro.Add(Loc(folhaOrig, vistaOrig, m.ElementoId, m.PosicaoMm, vistaId: vistaOrigId));
                    continue;
                }
                var destino = folhas.FirstOrDefault(f => Compactar(f.Numero) == Compactar(m.FolhaDestino));
                if (destino == null)
                {
                    erros.Add($"{m.Nome} em {folhaOrig} aponta para folha inexistente \"{m.FolhaDestino}\"");
                    locaisErro.Add(Loc(folhaOrig, vistaOrig, m.ElementoId, m.PosicaoMm, vistaId: vistaOrigId));
                    continue;
                }
                if (!destino.Vistas.FoiLido)
                    return CriarAchado(regra, SituacaoAchado.ConferirAMao, $"Folha de destino {destino.Numero} não teve suas vistas lidas.", destino.Numero, new[] { Loc(folhaOrig, vistaOrig, m.ElementoId, m.PosicaoMm, vistaId: vistaOrigId), Loc(destino.Numero) });

                var nomeMarca = (m.Nome ?? "").Trim();
                var temVistaCorrespondente = destino.Vistas.Itens.Any(v =>
                    string.Equals((v.Nome ?? "").Trim(), nomeMarca, StringComparison.OrdinalIgnoreCase)
                    || string.Equals((v.TituloNaFolha ?? "").Trim(), nomeMarca, StringComparison.OrdinalIgnoreCase));

                if (!temVistaCorrespondente)
                {
                    erros.Add($"{m.Nome} aponta para {destino.Numero}, mas não há vista com esse nome ou título nela");
                    locaisErro.Add(Loc(folhaOrig, vistaOrig, m.ElementoId, m.PosicaoMm, vistaId: vistaOrigId));
                }
            }

            if (erros.Count > 0)
                return CriarAchado(regra, SituacaoAchado.Corrigir, string.Join("; ", erros) + ".", $"{erros.Count} marca(s) inválida(s)", locaisErro);

            if (vistasNaoLidas.Count > 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, $"Marcas lidas estão corretas, mas não foi possível ler: {string.Join(", ", vistasNaoLidas.Select(l => $"{l.Folha}/{l.Vista}"))}.", $"{marcas.Count} marca(s)", vistasNaoLidas);

            return CriarAchado(regra, SituacaoAchado.Ok, "Todas as marcas de corte apontam para folhas existentes com a vista correspondente.", $"{marcas.Count} marca(s) conferida(s)", marcas.Select(m => Loc(m.FolhaOrigem, m.VistaOrigem, m.Marca.ElementoId, m.Marca.PosicaoMm, vistaId: m.VistaOrigemId)));
        }

        // FOL-7: Ambientes com nome e área nas plantas
        private static AchadoProjetoLegal AvaliarFol7(RegraProjetoLegal regra, List<FolhaLida> folhas)
        {
            var plantas = new List<(string Folha, VistaLida Vista)>();
            foreach (var f in folhas.Where(x => !x.Placeholder && x.Vistas.FoiLido))
                foreach (var v in f.Vistas.Itens.Where(v => v.Tipo == TipoVistaLegal.Planta))
                    plantas.Add((f.Numero, v));

            if (plantas.Count == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma planta encontrada para conferir ambientes.", "0 plantas");

            var naoLidas = plantas.Where(p => !p.Vista.Ambientes.FoiLido).ToList();
            if (naoLidas.Count > 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Ambientes não puderam ser lidos em todas as plantas.", "não lido", naoLidas.Select(p => Loc(p.Folha, p.Vista.Nome, vistaId: p.Vista.VistaId)));

            var todosAmb = plantas.SelectMany(p => p.Vista.Ambientes.Itens.Select(a => (p.Folha, p.Vista.Nome, p.Vista.VistaId, Amb: a))).ToList();
            if (todosAmb.Count == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhum ambiente encontrado nas plantas.", "0 ambientes", plantas.Select(p => Loc(p.Folha, p.Vista.Nome, vistaId: p.Vista.VistaId)));

            var invalidos = todosAmb.Where(x =>
                string.IsNullOrWhiteSpace(x.Amb.Nome)
                || string.Equals(x.Amb.Nome.Trim(), "Ambiente", StringComparison.OrdinalIgnoreCase)
                || string.Equals(x.Amb.Nome.Trim(), "Room", StringComparison.OrdinalIgnoreCase)
                || x.Amb.AreaM2 <= 0).ToList();

            if (invalidos.Count > 0)
            {
                var invOrd = invalidos
                    .OrderBy(i => i.Folha, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(i => i.Nome, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(i => i.Amb.ElementoId, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                var baseFol7 = invOrd.Select(i => string.Format(CultureInfo.InvariantCulture, "inv:{0}|{1}|{2}|{3}|{4:0.00}", i.Folha, i.VistaId, i.Amb.ElementoId, i.Amb.Nome, i.Amb.AreaM2)).ToList();
                return CriarAchado(regra, SituacaoAchado.Corrigir,
                    $"{invOrd.Count} ambiente(s) sem nome válido ou sem área > 0.",
                    string.Join("; ", invOrd.Take(5).Select(i => string.Format(Br, "{0}/{1}: \"{2}\" ({3:0.00} m²)", i.Folha, i.Nome, i.Amb.Nome, i.Amb.AreaM2))),
                    invOrd.Select(i => Loc(i.Folha, i.Nome, i.Amb.ElementoId, i.Amb.PosicaoMm, vistaId: i.VistaId)),
                    baseAssinatura: baseFol7);
            }

            var baseFol7Ok = todosAmb.Select(a => string.Format(CultureInfo.InvariantCulture, "ok:{0}|{1}|{2}|{3}|{4:0.00}", a.Folha, a.VistaId, a.Amb.ElementoId, a.Amb.Nome, a.Amb.AreaM2)).ToList();
            return CriarAchado(regra, SituacaoAchado.Ok, "Todos os ambientes nas plantas possuem nome e área.", $"{todosAmb.Count} ambiente(s)", todosAmb.Select(a => Loc(a.Folha, a.Nome, a.Amb.ElementoId, a.Amb.PosicaoMm, vistaId: a.VistaId)), baseAssinatura: baseFol7Ok);
        }

        // FOL-8: Cota com valor digitado por cima ou texto vazio (sem perder cotas lidas quando outra falha)
        private static List<AchadoProjetoLegal> AvaliarFol8(RegraProjetoLegal regra, List<FolhaLida> folhas)
        {
            var naoLidas = new List<LocalAchado>();
            var motivosFalha = new List<string>();
            var cotas = new List<(string Folha, string Vista, string VistaId, CotaLida Cota)>();

            foreach (var f in folhas.Where(x => !x.Placeholder))
            {
                if (!f.CotasNaFolha.FoiLido)
                {
                    naoLidas.Add(Loc(f.Numero));
                    if (!string.IsNullOrWhiteSpace(f.CotasNaFolha.MotivoNaoLido)) motivosFalha.Add(f.CotasNaFolha.MotivoNaoLido);
                }
                else
                {
                    cotas.AddRange(f.CotasNaFolha.Itens.Select(c => (f.Numero, "", "", c)));
                    if (f.CotasNaFolha.QuantidadeComFalha > 0)
                    {
                        naoLidas.Add(Loc(f.Numero));
                        motivosFalha.Add($"{f.CotasNaFolha.QuantidadeComFalha} cota(s) em {f.Numero}: {f.CotasNaFolha.MotivoFalhasParciais}");
                    }
                }

                if (f.Vistas.FoiLido)
                {
                    foreach (var v in f.Vistas.Itens)
                    {
                        if (!v.Cotas.FoiLido)
                        {
                            naoLidas.Add(Loc(f.Numero, v.Nome, vistaId: v.VistaId));
                            if (!string.IsNullOrWhiteSpace(v.Cotas.MotivoNaoLido)) motivosFalha.Add($"{f.Numero}/{v.Nome}: {v.Cotas.MotivoNaoLido}");
                        }
                        else
                        {
                            cotas.AddRange(v.Cotas.Itens.Select(c => (f.Numero, v.Nome, v.VistaId, c)));
                            if (v.Cotas.QuantidadeComFalha > 0)
                            {
                                naoLidas.Add(Loc(f.Numero, v.Nome, vistaId: v.VistaId));
                                motivosFalha.Add($"{v.Cotas.QuantidadeComFalha} cota(s) em {f.Numero}/{v.Nome}: {v.Cotas.MotivoFalhasParciais}");
                            }
                        }
                    }
                }
            }

            string FormatarLocais(IEnumerable<LocalAchado> locs) =>
                string.Join(", ", locs.Select(l => string.IsNullOrWhiteSpace(l.Vista) ? l.Folha : $"{l.Folha}/{l.Vista}").Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase));

            var res = new List<AchadoProjetoLegal>();
            var alteradas = cotas.Where(x => x.Cota.ComTextoSubstituido > 0 || x.Cota.ComTextoVazio > 0)
                .OrderBy(a => a.Folha, StringComparer.OrdinalIgnoreCase)
                .ThenBy(a => a.Vista, StringComparer.OrdinalIgnoreCase)
                .ThenBy(a => a.Cota.ElementoId, StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (alteradas.Count > 0)
            {
                var sub = alteradas.Sum(x => x.Cota.ComTextoSubstituido);
                var vaz = alteradas.Sum(x => x.Cota.ComTextoVazio);
                var baseFol8 = alteradas.Select(a => $"alt:{a.Folha}|{a.VistaId}|{a.Cota.ElementoId}|{a.Cota.ComTextoSubstituido}|{a.Cota.ComTextoVazio}|{a.Cota.Exemplo}").ToList();
                res.Add(CriarAchado(regra, SituacaoAchado.Corrigir,
                    $"Há cotas com texto substituído ({sub}) ou vazio ({vaz}).",
                    string.Join("; ", alteradas.Take(5).Select(a => $"{a.Folha}: {a.Cota.Exemplo}")),
                    alteradas.Select(a => Loc(a.Folha, a.Vista, a.Cota.ElementoId, a.Cota.PosicaoMm, vistaId: a.VistaId)),
                    baseAssinatura: baseFol8));
            }

            if (naoLidas.Count > 0)
            {
                var listaLocs = FormatarLocais(naoLidas);
                var detMotivo = motivosFalha.Count > 0 ? $" Motivo: {string.Join("; ", motivosFalha.Distinct().OrderBy(x => x, StringComparer.OrdinalIgnoreCase))}." : "";
                res.Add(CriarAchado(regra, SituacaoAchado.ConferirAMao,
                    $"Cotas não puderam ser lidas em: {listaLocs}.{detMotivo}",
                    listaLocs, naoLidas, baseAssinatura: motivosFalha));
            }

            if (res.Count == 0 && cotas.Count == 0)
                res.Add(CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma cota encontrada nas folhas e vistas.", "0 cotas"));
            else if (res.Count == 0)
                res.Add(CriarAchado(regra, SituacaoAchado.Ok, "Nenhuma cota com texto digitado por cima ou vazio.", $"{cotas.Count} cota(s) conferida(s)", cotas.Select(c => Loc(c.Folha, c.Vista, c.Cota.ElementoId, c.Cota.PosicaoMm, vistaId: c.VistaId)),
                    baseAssinatura: cotas.Select(c => $"cota:{c.Folha}|{c.VistaId}|{c.Cota.ElementoId}")));

            return res;
        }

        // FOL-9: Título de vista (ou nome da vista se título vazio) com nome interno do Revit (ex.: PL - N1 - Térreo, AP - N3 - Cobertura)
        private static AchadoProjetoLegal AvaliarFol9(RegraProjetoLegal regra, List<FolhaLida> folhas)
        {
            var vistas = new List<(string Folha, VistaLida Vista)>();
            foreach (var f in folhas.Where(x => !x.Placeholder && x.Vistas.FoiLido))
                foreach (var v in f.Vistas.Itens.Where(v => v.MostrarTituloNaFolha))
                    vistas.Add((f.Numero, v));

            if (vistas.Count == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma vista encontrada para conferir títulos.", "0 vistas");

            var internas = new List<(string Folha, VistaLida Vista, string Efetivo)>();
            var vazios = new List<(string Folha, VistaLida Vista)>();
            foreach (var (folha, vista) in vistas)
            {
                var efetivo = !string.IsNullOrWhiteSpace(vista.TituloNaFolha) ? vista.TituloNaFolha.Trim() : (vista.Nome ?? "").Trim();
                if (string.IsNullOrEmpty(efetivo))
                    vazios.Add((folha, vista));
                else if (RegexNomeInternoVista.IsMatch(efetivo))
                    internas.Add((folha, vista, efetivo));
            }

            if (internas.Count > 0)
                return CriarAchado(regra, SituacaoAchado.Corrigir,
                    "Título na folha (ou nome da vista impresso) com padrão interno do Revit.",
                    string.Join("; ", internas.Select(i => $"{i.Folha}: \"{i.Efetivo}\"")),
                    internas.Select(i => Loc(i.Folha, i.Vista.Nome, vistaId: i.Vista.VistaId)));

            if (vazios.Count > 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao,
                    "Há vista(s) sem título nem nome preenchido.",
                    string.Join("; ", vazios.Select(v => v.Folha)),
                    vazios.Select(v => Loc(v.Folha, v.Vista.Nome, vistaId: v.Vista.VistaId)));

            return CriarAchado(regra, SituacaoAchado.Ok, "Todos os títulos de vista estão fora do padrão interno do Revit.", $"{vistas.Count} vista(s)", vistas.Select(v => Loc(v.Folha, v.Vista.Nome, vistaId: v.Vista.VistaId)));
        }

        // FOL-10: Data de revisão ou de emissão no futuro, ou anterior à da revisão que ela sucede (ignora placeholder; não perde ilegíveis)
        private static List<AchadoProjetoLegal> AvaliarFol10(RegraProjetoLegal regra, List<FolhaLida> folhas, DadosProjetoLegal dados)
        {
            var ativas = folhas.Where(f => !f.Placeholder && !EhCapa(f)).ToList();
            var hoje = dados.DataHoje.Date;
            var dataProj = ObterDataEmissaoProjeto(dados);
            var modo = dados?.DataImpressaNoSelo ?? OrigemDataSelo.DoProjeto;
            var erros = new List<string>();
            var locaisErro = new List<LocalAchado>();
            var invalidas = new List<string>();
            var locaisInvalidas = new List<LocalAchado>();
            var qtdDatasValidas = 0;
            var teveDataAmericana = false;

            if (modo != OrigemDataSelo.DaFolha && !string.IsNullOrEmpty(dataProj))
            {
                if (EhDataPadraoAmericano(dataProj))
                {
                    teveDataAmericana = true;
                }
                else if (TentarLerDataPtBr(dataProj, out var dtProj))
                {
                    qtdDatasValidas++;
                    if (dtProj > hoje)
                        erros.Add(string.Format(Br, "Projeto: data de emissão ({0}) no futuro (hoje {1:dd/MM/yyyy})", dataProj, hoje));
                }
                else if (modo == OrigemDataSelo.DoProjeto)
                {
                    invalidas.Add($"Projeto: \"{dataProj}\"");
                }
            }

            foreach (var f in ativas)
            {
                if (modo == OrigemDataSelo.DaFolha && !string.IsNullOrWhiteSpace(f.DataEmissao))
                {
                    if (EhDataPadraoAmericano(f.DataEmissao))
                    {
                        teveDataAmericana = true;
                    }
                    else if (TentarLerDataPtBr(f.DataEmissao, out var dtEmissao))
                    {
                        qtdDatasValidas++;
                        if (dtEmissao > hoje)
                        {
                            erros.Add(string.Format(Br, "{0}: data de emissão ({1}) no futuro (hoje {2:dd/MM/yyyy})", f.Numero, f.DataEmissao, hoje));
                            locaisErro.Add(Loc(f.Numero));
                        }
                    }
                    else
                    {
                        invalidas.Add($"{f.Numero}: \"{f.DataEmissao}\"");
                        locaisInvalidas.Add(Loc(f.Numero));
                    }
                }
                else if (modo == OrigemDataSelo.NaoSei && string.IsNullOrEmpty(dataProj) && !string.IsNullOrWhiteSpace(f.DataEmissao))
                {
                    if (EhDataPadraoAmericano(f.DataEmissao))
                        teveDataAmericana = true;
                    else if (TentarLerDataPtBr(f.DataEmissao, out var dtEmissao))
                    {
                        qtdDatasValidas++;
                        if (dtEmissao > hoje)
                        {
                            erros.Add(string.Format(Br, "{0}: data de emissão ({1}) no futuro (hoje {2:dd/MM/yyyy})", f.Numero, f.DataEmissao, hoje));
                            locaisErro.Add(Loc(f.Numero));
                        }
                    }
                }

                if (f.RevisoesNaoLidas)
                {
                    invalidas.Add($"{f.Numero}: revisões não lidas");
                    locaisInvalidas.Add(Loc(f.Numero));
                }

                DateTime? anterior = null;
                foreach (var r in f.Revisoes.OrderBy(x => x.Sequencia))
                {
                    if (string.IsNullOrWhiteSpace(r.Data)) continue;
                    if (EhDataPadraoAmericano(r.Data))
                    {
                        teveDataAmericana = true;
                        continue;
                    }
                    if (!TentarLerDataPtBr(r.Data, out var dtRev))
                    {
                        invalidas.Add($"{f.Numero} rev.{r.Numero}: \"{r.Data}\"");
                        locaisInvalidas.Add(Loc(f.Numero));
                        continue;
                    }
                    qtdDatasValidas++;
                    if (dtRev > hoje)
                    {
                        erros.Add($"{f.Numero}: revisão {r.Numero} ({r.Data}) no futuro");
                        locaisErro.Add(Loc(f.Numero));
                    }
                    if (anterior.HasValue && dtRev < anterior.Value)
                    {
                        erros.Add(string.Format(Br, "{0}: revisão {1} ({2}) anterior à revisão precedente ({3:dd/MM/yyyy})", f.Numero, r.Numero, r.Data, anterior.Value));
                        locaisErro.Add(Loc(f.Numero));
                    }
                    anterior = dtRev;
                }
            }

            var res = new List<AchadoProjetoLegal>();
            if (erros.Count > 0)
                res.Add(CriarAchado(regra, SituacaoAchado.Corrigir, string.Join("; ", erros) + ".", string.Join("; ", erros), locaisErro));
            if (invalidas.Count > 0)
                res.Add(CriarAchado(regra, SituacaoAchado.ConferirAMao, $"Data ilegível ou fora do padrão dd/MM/aaaa: {string.Join("; ", invalidas)}.", string.Join("; ", invalidas), locaisInvalidas));
            if (res.Count == 0 && qtdDatasValidas == 0)
            {
                if (teveDataAmericana)
                    res.Add(CriarAchado(regra, SituacaoAchado.NaoSeAplica, "Datas apenas no padrão americano do modelo (ver FOL-11).", "ver FOL-11"));
                else
                    res.Add(CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma data de emissão ou revisão encontrada para conferir.", "0 datas"));
            }
            else if (res.Count == 0)
                res.Add(CriarAchado(regra, SituacaoAchado.Ok, "Datas de emissão e revisão consistentes e não futuras.", $"{qtdDatasValidas} data(s) conferida(s)", ativas.Select(f => Loc(f.Numero))));
            return res;
        }

        // FOL-11: Valor padrão do modelo: padrão americano (ex.: 01/17/19) ou texto "insira aqui" na folha/selo/vistas (Corrigir);
        // texto padrão só nos parâmetros do Projeto (ConferirAMao em cartão separado); emissão > 365 dias anterior a DataHoje (ConferirAMao)
        private static List<AchadoProjetoLegal> AvaliarFol11(RegraProjetoLegal regra, List<FolhaLida> folhas, DadosProjetoLegal dados, ConfigProjetoLegal config)
        {
            var diasLimite = config.Tolerancias?.DiasDataMuitoAnterior > 0 ? config.Tolerancias.DiasDataMuitoAnterior : 365;
            var achadosPadrao = new List<string>();
            var basePadrao = new List<string>();
            var locaisErro = new List<LocalAchado>();
            var achadosPadraoProjeto = new List<string>();
            var basePadraoProjeto = new List<string>();
            var achadosAntigos = new List<string>();
            var baseAntigos = new List<string>();
            var locaisAntigos = new List<LocalAchado>();
            var teveConteudo = false;

            var modo = dados?.DataImpressaNoSelo ?? OrigemDataSelo.DoProjeto;
            var dataProj = ObterDataEmissaoProjeto(dados);

            void VerificarTexto(string folhaNum, string vistaNome, string elemId, PontoMm pos, string origem, string valor)
            {
                if (string.IsNullOrWhiteSpace(valor)) return;
                teveConteudo = true;
                if (EhTextoPadraoModelo(valor, config))
                {
                    achadosPadrao.Add($"{folhaNum} ({origem}): \"{InventarioFolhas.ResumirTexto(valor, 60)}\"");
                    basePadrao.Add($"pad:{folhaNum}|{vistaNome}|{elemId}|{origem}|{InventarioFolhas.ResumirTexto(valor, 0)}");
                    if (!string.IsNullOrWhiteSpace(folhaNum))
                        locaisErro.Add(Loc(folhaNum, vistaNome, elemId, pos));
                }
            }

            void VerificarTextoProjeto(string origem, string valor)
            {
                if (string.IsNullOrWhiteSpace(valor)) return;
                teveConteudo = true;
                if (EhTextoPadraoModelo(valor, config))
                {
                    achadosPadraoProjeto.Add($"Projeto ({origem}): \"{InventarioFolhas.ResumirTexto(valor, 60)}\"");
                    basePadraoProjeto.Add($"proj:{origem}|{InventarioFolhas.ResumirTexto(valor, 0)}");
                }
            }

            void VerificarData(string folhaNum, string dataTexto, bool ehDataEmissao)
            {
                if (string.IsNullOrWhiteSpace(dataTexto)) return;
                teveConteudo = true;
                if (EhDataPadraoAmericano(dataTexto))
                {
                    achadosPadrao.Add($"{folhaNum}: data \"{dataTexto}\" no padrão americano (mês/dia) do modelo");
                    basePadrao.Add($"us:{folhaNum}|{dataTexto}");
                    if (!string.IsNullOrWhiteSpace(folhaNum)) locaisErro.Add(Loc(folhaNum));
                    return;
                }
                if (ehDataEmissao && TentarLerDataPtBr(dataTexto, out var dt) && dt < dados.DataHoje.Date.AddDays(-diasLimite))
                {
                    achadosAntigos.Add(string.Format(Br, "{0}: data de emissão ({1}) mais de {2} dias anterior à data atual ({3:dd/MM/yyyy})", folhaNum, dataTexto, diasLimite, dados.DataHoje.Date));
                    baseAntigos.Add($"ant:{folhaNum}|{dataTexto}");
                    if (!string.IsNullOrWhiteSpace(folhaNum)) locaisAntigos.Add(Loc(folhaNum));
                }
            }

            foreach (var p in dados.ParametrosProjeto)
                VerificarTextoProjeto(p.Nome, p.Valor);

            if (modo != OrigemDataSelo.DaFolha && !string.IsNullOrEmpty(dataProj))
                VerificarData("Projeto", dataProj, ehDataEmissao: true);

            foreach (var f in folhas.Where(x => !x.Placeholder))
            {
                foreach (var p in f.ParametrosFolha)
                    VerificarTexto(f.Numero, "", "", null, p.Nome, p.Valor);

                if (!EhCapa(f) && (modo == OrigemDataSelo.DaFolha || (modo == OrigemDataSelo.NaoSei && string.IsNullOrEmpty(dataProj))))
                    VerificarData(f.Numero, f.DataEmissao, ehDataEmissao: true);
                foreach (var r in f.Revisoes)
                    VerificarData(f.Numero, r.Data, ehDataEmissao: false);

                if (f.Selos.FoiLido)
                {
                    foreach (var s in f.Selos.Itens)
                    {
                        foreach (var p in s.Parametros) VerificarTexto(f.Numero, "", s.ElementoId, null, $"Selo.{p.Nome}", p.Valor);
                        foreach (var t in s.TextosFixos) VerificarTexto(f.Numero, "", s.ElementoId, null, "Selo.TextoFixo", t);
                    }
                }
                if (f.TextosNaFolha.FoiLido)
                    foreach (var t in f.TextosNaFolha.Itens) VerificarTexto(f.Numero, "", t.ElementoId, t.PosicaoMm, "TextoNaFolha", t.Texto);

                if (f.Vistas.FoiLido)
                {
                    foreach (var v in f.Vistas.Itens)
                    {
                        if (v.Textos.FoiLido)
                            foreach (var t in v.Textos.Itens) VerificarTexto(f.Numero, v.Nome, t.ElementoId, t.PosicaoMm, v.Nome, t.Texto);
                    }
                }
            }

            var res = new List<AchadoProjetoLegal>();
            if (achadosPadrao.Count > 0)
            {
                var ord = achadosPadrao.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
                res.Add(CriarAchado(regra, SituacaoAchado.Corrigir, "Encontrados indícios de valor padrão do modelo.", string.Join("; ", ord), locaisErro, baseAssinatura: basePadrao));
            }

            if (achadosPadraoProjeto.Count > 0)
            {
                var ord = achadosPadraoProjeto.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
                res.Add(CriarAchado(regra, SituacaoAchado.ConferirAMao, "Campo do projeto com texto padrão do modelo; corrija se ele aparecer no selo.", string.Join("; ", ord), baseAssinatura: basePadraoProjeto));
            }

            if (achadosAntigos.Count > 0)
            {
                var ord = achadosAntigos.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
                res.Add(CriarAchado(regra, SituacaoAchado.ConferirAMao, string.Join("; ", ord) + ".", string.Join("; ", ord), locaisAntigos, baseAssinatura: baseAntigos));
            }

            if (res.Count > 0)
                return res;

            if (!teveConteudo)
                return Lista(CriarAchado(regra, SituacaoAchado.ConferirAMao, "Sem campos ou textos lidos para verificar valores padrão do modelo.", "vazio"));

            return Lista(CriarAchado(regra, SituacaoAchado.Ok, "Nenhum campo com texto padrão de modelo ou data antiga detectado.", "conferido", folhas.Where(x => !x.Placeholder).Select(f => Loc(f.Numero))));
        }

        // FOL-12: Só situação, localização, plantas e a própria folha; um achado por vínculo; 0 vínculos lidos -> NaoSeAplica
        private static List<AchadoProjetoLegal> AvaliarFol12(RegraProjetoLegal regra, List<FolhaLida> folhas)
        {
            var ativas = folhas.Where(x => !x.Placeholder).ToList();
            if (ativas.Count == 0)
                return Lista(CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma folha para conferir vínculos.", "0 folhas"));

            var naoLidos = new List<LocalAchado>();
            var vinculos = new List<(string Folha, string Vista, string VistaId, VinculoLido V)>();

            foreach (var f in ativas)
            {
                if (!f.VinculosNaFolha.FoiLido) naoLidos.Add(Loc(f.Numero));
                else vinculos.AddRange(f.VinculosNaFolha.Itens.Select(v => (f.Numero, "", "", v)));

                if (f.Vistas.FoiLido)
                {
                    foreach (var v in f.Vistas.Itens.Where(v => v.Tipo == TipoVistaLegal.Situacao || v.Tipo == TipoVistaLegal.Localizacao || v.Tipo == TipoVistaLegal.Planta))
                    {
                        if (!v.Vinculos.FoiLido) naoLidos.Add(Loc(f.Numero, v.Nome, vistaId: v.VistaId));
                        else vinculos.AddRange(v.Vinculos.Itens.Select(vl => (f.Numero, v.Nome, v.VistaId, vl)));
                    }
                }
                else
                {
                    naoLidos.Add(Loc(f.Numero));
                }
            }

            var res = new List<AchadoProjetoLegal>();
            static EstadoVinculo ObterEstadoVinculo(VinculoLido v) =>
                v.Estado ?? (v.NaoEncontrado ? EstadoVinculo.NaoEncontrado : EstadoVinculo.Carregado);
            static string ObterChaveArquivoVinculo(VinculoLido v) =>
                !string.IsNullOrWhiteSpace(v.Caminho)
                    ? $"{v.Tipo}|{v.Caminho.Trim()}"
                    : $"{v.Tipo}|{v.Nome}";
            static string ObterNomeExibicaoVinculo(VinculoLido v)
            {
                var n = (v.Nome ?? "").Trim();
                if (string.IsNullOrEmpty(n)) return "(sem nome)";
                var sep = n.LastIndexOfAny(new[] { '\\', '/' });
                return sep >= 0 && sep + 1 < n.Length ? n.Substring(sep + 1) : n;
            }

            foreach (var grupo in vinculos.GroupBy(x => (
                Chave: ObterChaveArquivoVinculo(x.V),
                Estado: ObterEstadoVinculo(x.V),
                Detalhe: x.V.DetalheEstado ?? "")))
            {
                var v = grupo.First().V;
                var nomeExibicao = ObterNomeExibicaoVinculo(v);
                var estado = grupo.Key.Estado;
                var locaisGrupo = grupo.Select(x => Loc(x.Folha, x.Vista, x.V.ElementoId, x.V.PosicaoMm, vistaId: x.VistaId)).ToList();

                if (estado == EstadoVinculo.NaoEncontrado)
                {
                    res.Add(CriarAchado(regra, SituacaoAchado.Corrigir,
                        $"Vínculo não encontrado — o arquivo pode ter sido movido ou apagado ({v.Tipo} \"{nomeExibicao}\").",
                        $"{v.Tipo} \"{nomeExibicao}\" (não encontrado)", locaisGrupo));
                }
                else if (estado == EstadoVinculo.Descarregado)
                {
                    var det = string.IsNullOrWhiteSpace(v.DetalheEstado) ? "descarregado" : v.DetalheEstado;
                    res.Add(CriarAchado(regra, SituacaoAchado.Corrigir,
                        $"Vínculo {det} — recarregue antes de imprimir ({v.Tipo} \"{nomeExibicao}\").",
                        $"{v.Tipo} \"{nomeExibicao}\" ({det})", locaisGrupo));
                }
                else if (estado == EstadoVinculo.OutroEstado || estado == EstadoVinculo.NaoLido)
                {
                    var det = string.IsNullOrWhiteSpace(v.DetalheEstado) ? "não lido" : v.DetalheEstado;
                    res.Add(CriarAchado(regra, SituacaoAchado.ConferirAMao,
                        $"Situação do vínculo não pôde ser confirmada ({det}): {v.Tipo} \"{nomeExibicao}\".",
                        $"{v.Tipo} \"{nomeExibicao}\" ({det})", locaisGrupo));
                }
                else
                {
                    res.Add(CriarAchado(regra, SituacaoAchado.Ok,
                        $"Vínculo carregado ({v.Tipo} \"{nomeExibicao}\").",
                        $"{v.Tipo} \"{nomeExibicao}\"", locaisGrupo));
                }
            }

            if (naoLidos.Count > 0)
            {
                res.Add(CriarAchado(regra, SituacaoAchado.ConferirAMao,
                    $"Vínculos não puderam ser lidos em: {string.Join(", ", naoLidos.Select(l => string.IsNullOrEmpty(l.Vista) ? l.Folha : $"{l.Folha}/{l.Vista}").Distinct().OrderBy(x => x, StringComparer.OrdinalIgnoreCase))}.",
                    "não lido", naoLidos));
            }
            else if (res.Count == 0)
            {
                res.Add(CriarAchado(regra, SituacaoAchado.NaoSeAplica, "Folhas sem vínculos DWG, imagens ou PDFs.", "0 vínculos", ativas.Select(f => Loc(f.Numero))));
            }

            return res;
        }

        // FOL-13: Cotas e SpotElevation em metros nas vistas principais (ignora detalhe, desenho, ângulo, inclinação e Level)
        private static List<AchadoProjetoLegal> AvaliarFol13(RegraProjetoLegal regra, List<FolhaLida> folhas)
        {
            var vistas = folhas.Where(f => !f.Placeholder && !EhCapa(f) && f.Vistas.FoiLido)
                .SelectMany(f => f.Vistas.Itens
                    .Where(v => v.Tipo == TipoVistaLegal.Situacao
                        || v.Tipo == TipoVistaLegal.Localizacao
                        || v.Tipo == TipoVistaLegal.Planta
                        || v.Tipo == TipoVistaLegal.Cobertura
                        || v.Tipo == TipoVistaLegal.Corte
                        || v.Tipo == TipoVistaLegal.Fachada)
                    .Select(v => (f.Numero, Vista: v)))
                .ToList();

            if (vistas.Count == 0)
                return Lista(CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma vista principal encontrada para conferir unidade das cotas.", "0 vistas"));

            var naoLidos = new List<LocalAchado>();
            var naoMetros = new List<(string NomeTipo, string UnidadeTipo, LocalAchado Local)>();
            var qtdEmMetros = 0;

            foreach (var (folha, vista) in vistas)
            {
                if (!vista.Cotas.FoiLido || !vista.Niveis.FoiLido)
                    naoLidos.Add(Loc(folha, vista.Nome, vistaId: vista.VistaId));

                if (vista.Cotas.FoiLido)
                {
                    foreach (var c in vista.Cotas.Itens)
                    {
                        if (!c.TipoEmMetros.HasValue)
                            naoLidos.Add(Loc(folha, vista.Nome, c.ElementoId, c.PosicaoMm, vista.VistaId));
                        else if (c.TipoEmMetros.Value)
                            qtdEmMetros++;
                        else
                        {
                            var nome = string.IsNullOrWhiteSpace(c.NomeTipo) ? "(tipo sem nome)" : c.NomeTipo;
                            var unid = string.IsNullOrWhiteSpace(c.UnidadeTipo) ? "não metros" : c.UnidadeTipo;
                            naoMetros.Add((nome, unid, Loc(folha, vista.Nome, c.ElementoId, c.PosicaoMm, vista.VistaId, nome)));
                        }
                    }
                }

                if (vista.Niveis.FoiLido)
                {
                    foreach (var n in vista.Niveis.Itens.Where(x => x.EhSpotElevation))
                    {
                        if (!n.TipoEmMetros.HasValue)
                            naoLidos.Add(Loc(folha, vista.Nome, n.ElementoId, n.PosicaoMm, vista.VistaId));
                        else if (n.TipoEmMetros.Value)
                            qtdEmMetros++;
                        else
                        {
                            var nome = string.IsNullOrWhiteSpace(n.NomeTipo) ? "(elevação de ponto)" : n.NomeTipo;
                            var unid = string.IsNullOrWhiteSpace(n.UnidadeTipo) ? "não metros" : n.UnidadeTipo;
                            naoMetros.Add((nome, unid, Loc(folha, vista.Nome, n.ElementoId, n.PosicaoMm, vista.VistaId, nome)));
                        }
                    }
                }
            }

            var res = new List<AchadoProjetoLegal>();
            foreach (var grupo in naoMetros.GroupBy(x => (x.NomeTipo, x.UnidadeTipo)))
            {
                var totalOcorrencias = grupo.Count();
                var locsPorVista = grupo
                    .GroupBy(x => $"{x.Local.Folha}|{x.Local.Vista}|{x.Local.VistaId}".ToLowerInvariant())
                    .Select(g =>
                    {
                        var prim = g.First().Local;
                        var ids = g.Select(x => x.Local.ElementoId)
                            .Where(id => !string.IsNullOrWhiteSpace(id))
                            .Distinct(StringComparer.Ordinal)
                            .ToList();
                        var qtd = g.Count();
                        return new LocalAchado
                        {
                            Folha = prim.Folha,
                            Vista = prim.Vista,
                            VistaId = prim.VistaId,
                            ElementoId = ids.FirstOrDefault() ?? "",
                            ElementoIds = ids,
                            Descricao = qtd == 1 ? "1 cota" : $"{qtd} cotas",
                            PosicaoMm = prim.PosicaoMm
                        };
                    })
                    .ToList();
                var baseGrupo = grupo.Select(x => $"{x.Local.Folha}|{x.Local.VistaId}|{x.Local.ElementoId}|{x.NomeTipo}|{x.UnidadeTipo}").ToList();
                res.Add(CriarAchado(regra, SituacaoAchado.ConferirAMao,
                    $"Tipo \"{grupo.Key.NomeTipo}\" em {grupo.Key.UnidadeTipo} ({totalOcorrencias} ocorrência(s)); o padrão das folhas é em metros.",
                    $"{grupo.Key.NomeTipo} ({grupo.Key.UnidadeTipo}: {totalOcorrencias})",
                    locsPorVista, baseAssinatura: baseGrupo));
            }

            if (naoLidos.Count > 0)
            {
                res.Add(CriarAchado(regra, SituacaoAchado.ConferirAMao,
                    "Não foi possível ler o tipo/unidade de todas as cotas e elevações de ponto.",
                    "tipo não lido", naoLidos));
            }

            if (res.Count > 0)
                return res;

            if (qtdEmMetros == 0)
                return Lista(CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma cota ou elevação de ponto encontrada nas vistas principais.", "0 cotas"));

            return Lista(CriarAchado(regra, SituacaoAchado.Ok,
                "Todas as cotas e elevações de ponto das vistas principais estão em metros.",
                $"{qtdEmMetros} em metros",
                vistas.Select(v => Loc(v.Numero, v.Vista.Nome, vistaId: v.Vista.VistaId))));
        }

        private static string FormatarFolhasAgrupadas(IEnumerable<string> numeros)
        {
            var lista = numeros
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (lista.Count == 0) return "";
            if (lista.Count == 1) return $"1 folha ({lista[0]})";

            var nums = lista.Select(ExtrairNumeroFolha).ToList();
            if (nums.All(n => n.HasValue))
            {
                var ord = lista.Zip(nums, (f, n) => (Folha: f, Num: n.Value)).OrderBy(x => x.Num).ToList();
                var sequencial = true;
                for (var i = 1; i < ord.Count; i++)
                {
                    if (ord[i].Num != ord[i - 1].Num + 1) { sequencial = false; break; }
                }
                if (sequencial)
                    return $"{ord.Count} folhas ({ord[0].Folha} a {ord[ord.Count - 1].Folha})";
            }
            return $"{lista.Count} folhas ({string.Join(", ", lista)})";
        }

        // SEL-1: Selo de todas as pranchas com nome e CPF/CNPJ dos proprietários
        private static List<AchadoProjetoLegal> AvaliarSel1(RegraProjetoLegal regra, List<FolhaLida> folhas, DadosProjetoLegal dados)
        {
            var ativas = folhas.Where(f => !f.Placeholder && !EhCapa(f)).ToList();
            if (ativas.Count == 0)
                return Lista(CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma folha para conferir selo.", "0 folhas"));

            var propsInf = dados.Proprietarios?.Where(p => !string.IsNullOrWhiteSpace(p)).ToList() ?? new List<string>();
            var docsInf = dados.DocumentosProprietarios?.Where(d => !string.IsNullOrWhiteSpace(d)).ToList() ?? new List<string>();

            var erros = new List<string>();
            var locaisErro = new List<LocalAchado>();
            var locaisSemDoc = new List<LocalAchado>();
            var locaisFalhaLeitura = new List<LocalAchado>();
            var locaisDocSeloSemJanela = new List<LocalAchado>();
            var docsSeloSemJanela = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var locaisDocAmbiguo = new List<LocalAchado>();
            var docsAmbiguos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var locaisOk = new List<LocalAchado>();
            var fontesDocEncontradas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var achouDocSoEmParametro = false;

            foreach (var f in ativas)
            {
                if (!f.Selos.FoiLido)
                    return Lista(CriarAchado(regra, SituacaoAchado.ConferirAMao, $"Selo não lido na folha {f.Numero}.", "não lido", new[] { Loc(f.Numero) }));
                if (f.Selos.EstaVazio)
                {
                    erros.Add($"{f.Numero}: folha sem selo");
                    locaisErro.Add(Loc(f.Numero));
                    continue;
                }

                var seloId = f.Selos.Itens.FirstOrDefault()?.ElementoId ?? "";
                var falhaLeitura = dados.ParametrosProjetoNaoLidos || f.ParametrosNaoLidos
                    || f.Selos.Itens.Any(s => s.ParametrosNaoLidos || s.TextosFixosNaoLidos);
                var teveErroFolha = false;
                var teveConfFolha = false;

                // 1. Nomes dos proprietários
                if (propsInf.Count > 0)
                {
                    var textosProprietario = ColetarTextosSelo(f, dados, ehEndereco: false);
                    var faltandoNome = propsInf.Where(p => !textosProprietario.Any(t => NormalizarTexto(t).Contains(NormalizarTexto(p)))).ToList();
                    if (faltandoNome.Count > 0)
                    {
                        if (falhaLeitura)
                        {
                            locaisFalhaLeitura.Add(Loc(f.Numero, "", seloId));
                            teveConfFolha = true;
                        }
                        else
                        {
                            erros.Add($"{f.Numero}: proprietário(s) ausente(s) ou diferente(s) ({string.Join(", ", faltandoNome)})");
                            locaisErro.Add(Loc(f.Numero, "", seloId));
                            teveErroFolha = true;
                        }
                    }
                }

                // 2. CPF/CNPJ
                if (docsInf.Count == 0)
                {
                    teveConfFolha = true;
                    var docSeloProp = ProcurarOutroDocumentoProprietario(f, dados, "");
                    if (!string.IsNullOrEmpty(docSeloProp))
                    {
                        var term = TerminacaoDocumento(docSeloProp);
                        if (!string.IsNullOrEmpty(term)) docsSeloSemJanela.Add(term);
                        locaisDocSeloSemJanela.Add(Loc(f.Numero, "", seloId));
                    }
                    else
                    {
                        var docAmb = ProcurarDocumentoTitularIncerto(f, dados);
                        if (!string.IsNullOrEmpty(docAmb))
                        {
                            var term = TerminacaoDocumento(docAmb);
                            if (!string.IsNullOrEmpty(term)) docsAmbiguos.Add(term);
                            locaisDocAmbiguo.Add(Loc(f.Numero, "", seloId));
                        }
                        else
                        {
                            locaisSemDoc.Add(Loc(f.Numero, "", seloId));
                        }
                    }
                }
                else
                {
                    var (textosDoc, paramsDoc) = ColetarFontesCpfCnpj(f, dados);
                    foreach (var docInf in docsInf)
                    {
                        var digInf = SomenteDigitos(docInf);
                        if (string.IsNullOrEmpty(digInf)) continue;

                        var emTexto = textosDoc.FirstOrDefault(t => SomenteDigitos(t.Valor).Contains(digInf));
                        if (!string.IsNullOrEmpty(emTexto.Origem))
                        {
                            fontesDocEncontradas.Add(emTexto.Origem);
                            continue;
                        }

                        var emParam = paramsDoc.FirstOrDefault(p => SomenteDigitos(p.Valor).Contains(digInf));
                        if (!string.IsNullOrEmpty(emParam.Origem))
                        {
                            achouDocSoEmParametro = true;
                            fontesDocEncontradas.Add(emParam.Origem);
                            continue;
                        }

                        var outroDoc = ProcurarOutroDocumentoProprietario(f, dados, digInf);
                        if (!string.IsNullOrEmpty(outroDoc))
                        {
                            erros.Add($"{f.Numero}: {MascararDocumento(outroDoc)} no selo, o informado termina em {UltimosDoisDigitos(digInf)}");
                            locaisErro.Add(Loc(f.Numero, "", seloId));
                            teveErroFolha = true;
                        }
                        else
                        {
                            locaisSemDoc.Add(Loc(f.Numero, "", seloId));
                            teveConfFolha = true;
                        }
                    }
                }

                if (!teveErroFolha && !teveConfFolha)
                    locaisOk.Add(Loc(f.Numero, "", seloId));
            }

            var res = new List<AchadoProjetoLegal>();
            if (erros.Count > 0)
                res.Add(CriarAchado(regra, SituacaoAchado.Corrigir, string.Join("; ", erros) + ".", string.Join("; ", erros), locaisErro));

            var motivosAgrupados = new List<string>();
            var locaisAgrupados = new List<LocalAchado>();

            if (propsInf.Count > 1 && docsInf.Count > 0 && docsInf.Count < propsInf.Count)
            {
                motivosAgrupados.Add($"Informado(s) {docsInf.Count} CPF/CNPJ para {propsInf.Count} proprietários (falta(m) {propsInf.Count - docsInf.Count})");
            }
            if (locaisFalhaLeitura.Count > 0)
            {
                motivosAgrupados.Add($"falha ao ler parâmetros/textos do selo em {FormatarFolhasAgrupadas(locaisFalhaLeitura.Select(l => l.Folha))}");
                locaisAgrupados.AddRange(locaisFalhaLeitura);
            }
            if (locaisDocSeloSemJanela.Count > 0)
            {
                var infoDoc = docsSeloSemJanela.Count > 0 ? $" ({string.Join(", ", docsSeloSemJanela.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))})" : "";
                motivosAgrupados.Add($"há um CPF/CNPJ no selo{infoDoc}; preencha o campo na janela para comparar ({FormatarFolhasAgrupadas(locaisDocSeloSemJanela.Select(l => l.Folha))})");
                locaisAgrupados.AddRange(locaisDocSeloSemJanela);
            }
            if (locaisDocAmbiguo.Count > 0)
            {
                var infoDoc = docsAmbiguos.Count > 0 ? $" ({string.Join(", ", docsAmbiguos.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))})" : "";
                motivosAgrupados.Add($"encontrado CPF/CNPJ{infoDoc} sem confirmação de quem é o titular; preencha o campo na janela ({FormatarFolhasAgrupadas(locaisDocAmbiguo.Select(l => l.Folha))})");
                locaisAgrupados.AddRange(locaisDocAmbiguo);
            }
            if (locaisSemDoc.Count > 0)
            {
                var flTxt = FormatarFolhasAgrupadas(locaisSemDoc.Select(l => l.Folha));
                motivosAgrupados.Add(docsInf.Count == 0
                    ? $"CPF/CNPJ não localizado no selo em {flTxt}; a prefeitura exige"
                    : $"CPF/CNPJ não localizado em {flTxt}; confira no selo");
                locaisAgrupados.AddRange(locaisSemDoc);
            }

            if (motivosAgrupados.Count > 0)
            {
                var msgConf = CapitalizarPrimeiraLetra(string.Join("; ", motivosAgrupados)) + ".";
                res.Add(CriarAchado(regra, SituacaoAchado.ConferirAMao, msgConf, msgConf, locaisAgrupados));
            }

            if (res.Count == 0)
            {
                var docsResumo = docsInf.Count > 0 ? $" | {string.Join(", ", docsInf.Select(MascararDocumento))}" : "";
                var onde = string.Join(", ", fontesDocEncontradas.OrderBy(x => x, StringComparer.OrdinalIgnoreCase));
                var suf = achouDocSoEmParametro || propsInf.Count > 0 ? " — confirme se aparece no selo." : ".";
                var msgOk = !string.IsNullOrEmpty(onde)
                    ? $"CPF/CNPJ encontrado em {onde}{suf}"
                    : "Proprietários e CPF/CNPJ conferidos — confirme se aparece no selo.";
                res.Add(CriarAchado(regra, SituacaoAchado.Ok,
                    msgOk,
                    $"{string.Join(", ", propsInf)}{docsResumo}".Trim(' ', '|'),
                    locaisOk));
            }

            return res;
        }

        // SEL-2: Endereço e número no MESMO campo de endereço (com número como palavra inteira), lendo também textos fixos do selo (e status do projeto se presente)
        private static List<AchadoProjetoLegal> AvaliarSel2(RegraProjetoLegal regra, List<FolhaLida> folhas, DadosProjetoLegal dados)
        {
            var ativas = folhas.Where(f => !f.Placeholder && !EhCapa(f)).ToList();
            var res = new List<AchadoProjetoLegal>();
            var statusAchado = AvaliarStatusSelo(regra, ativas, dados);
            if (statusAchado != null) res.Add(statusAchado);

            if (ativas.Count == 0)
            {
                res.Add(CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma folha para conferir endereço.", "0 folhas"));
                return res;
            }

            if (string.IsNullOrWhiteSpace(dados.Endereco))
            {
                res.Add(CriarAchado(regra, SituacaoAchado.ConferirAMao, "Endereço não informado para conferir o selo.", "sem endereço informado"));
                return res;
            }

            var endNorm = NormalizarTexto(dados.Endereco);
            var numTrim = (dados.NumeroEndereco ?? "").Trim();
            var regexNum = !string.IsNullOrEmpty(numTrim)
                ? new Regex($@"(?<![A-Za-z0-9]){Regex.Escape(NormalizarTexto(numTrim))}(?![A-Za-z0-9])", RegexOptions.Compiled)
                : null;

            var erros = new List<string>();
            var locaisErro = new List<LocalAchado>();
            var naoLidos = new List<LocalAchado>();
            var locaisOk = new List<LocalAchado>();

            foreach (var f in ativas)
            {
                if (!f.Selos.FoiLido)
                {
                    res.Add(CriarAchado(regra, SituacaoAchado.ConferirAMao, $"Selo não lido na folha {f.Numero}.", "não lido", new[] { Loc(f.Numero) }));
                    return res;
                }
                if (f.Selos.EstaVazio)
                {
                    erros.Add($"{f.Numero}: folha sem selo");
                    locaisErro.Add(Loc(f.Numero));
                    continue;
                }

                var camposEndereco = ColetarTextosSelo(f, dados, ehEndereco: true);
                var achouNoMesmoCampo = camposEndereco.Any(campo =>
                {
                    var norm = NormalizarTexto(campo);
                    if (!norm.Contains(endNorm)) return false;
                    return regexNum == null || regexNum.IsMatch(norm);
                });

                if (!achouNoMesmoCampo)
                {
                    var falhaLeitura = dados.ParametrosProjetoNaoLidos || f.ParametrosNaoLidos
                        || f.Selos.Itens.Any(s => s.ParametrosNaoLidos || s.TextosFixosNaoLidos);
                    if (falhaLeitura)
                    {
                        naoLidos.Add(Loc(f.Numero, "", f.Selos.Itens.FirstOrDefault()?.ElementoId));
                        continue;
                    }
                    erros.Add($"{f.Numero}: endereço/número vazio ou diferente no campo de endereço do selo");
                    locaisErro.Add(Loc(f.Numero, "", f.Selos.Itens.FirstOrDefault()?.ElementoId));
                }
                else
                {
                    locaisOk.Add(Loc(f.Numero, "", f.Selos.Itens.FirstOrDefault()?.ElementoId));
                }
            }

            if (naoLidos.Count > 0 && erros.Count == 0)
            {
                res.Add(CriarAchado(regra, SituacaoAchado.ConferirAMao, "Falha ao ler parâmetros ou textos fixos do selo para conferir endereço.", "não lido", naoLidos));
                return res;
            }

            if (erros.Count > 0)
            {
                res.Add(CriarAchado(regra, SituacaoAchado.Corrigir, $"Divergência no endereço do selo: {string.Join("; ", erros)}.", string.Join("; ", erros), locaisErro));
                return res;
            }

            res.Add(CriarAchado(regra, SituacaoAchado.Ok,
                "Endereço e número preenchidos e iguais aos informados em todas as pranchas (confirme se aparece no selo).",
                $"{dados.Endereco} {dados.NumeroEndereco}".Trim(),
                locaisOk));
            return res;
        }

        private static bool EhCapa(FolhaLida f) => f != null && ExtrairNumeroFolha(f.Numero) == 0;

        private static bool EhTextoPadraoModelo(string valor, ConfigProjetoLegal config)
        {
            if (string.IsNullOrWhiteSpace(valor)) return false;
            var termos = (config?.TermosModeloPadrao != null && config.TermosModeloPadrao.Count > 0)
                ? config.TermosModeloPadrao
                : new List<string> { "insira aqui", "digite aqui", "texto de exemplo", "lorem ipsum", "xx/xx/xxxx", "00/00/0000" };
            var norm = NormalizarTexto(valor);
            return termos.Any(t => norm.Contains(NormalizarTexto(t)));
        }

        private static string ObterDataEmissaoProjeto(DadosProjetoLegal dados)
        {
            if (!string.IsNullOrWhiteSpace(dados?.DataEmissaoProjeto))
                return dados.DataEmissaoProjeto.Trim();
            var p = dados?.ParametrosProjeto?.FirstOrDefault(x =>
            {
                var n = NormalizarTexto(x.Nome);
                return n == "data de emissao do projeto" || n == "project issue date";
            });
            return (p?.Valor ?? "").Trim();
        }

        private static bool EhStatusProjetoLegal(string valor)
        {
            var norm = NormalizarTexto(valor);
            return norm.Contains("legal") || norm.Contains("aprovacao") || norm.Contains("prefeitura") || norm.Contains("alvara");
        }

        private static AchadoProjetoLegal AvaliarStatusSelo(RegraProjetoLegal regra, List<FolhaLida> ativas, DadosProjetoLegal dados)
        {
            static bool EhParamStatus(string nome)
            {
                var n = NormalizarTexto(nome);
                return n == "status do projeto" || n == "project status" || n == "status";
            }

            var statusProj = !string.IsNullOrWhiteSpace(dados?.StatusProjeto)
                ? dados.StatusProjeto.Trim()
                : (dados?.ParametrosProjeto?.FirstOrDefault(p => EhParamStatus(p.Nome))?.Valor ?? "").Trim();

            var encontrados = new List<(string Valor, LocalAchado Local)>();
            foreach (var f in ativas)
            {
                if (!f.Selos.FoiLido || f.Selos.EstaVazio) continue;
                var seloId = f.Selos.Itens.FirstOrDefault()?.ElementoId ?? "";
                var val = f.Selos.Itens
                    .SelectMany(s => s.Parametros)
                    .FirstOrDefault(p => EhParamStatus(p.Nome) && !string.IsNullOrWhiteSpace(p.Valor))?.Valor?.Trim()
                    ?? f.ParametrosFolha.FirstOrDefault(p => EhParamStatus(p.Nome) && !string.IsNullOrWhiteSpace(p.Valor))?.Valor?.Trim()
                    ?? statusProj;

                if (!string.IsNullOrWhiteSpace(val) && !EhStatusProjetoLegal(val))
                    encontrados.Add((val, Loc(f.Numero, "", seloId)));
            }

            if (encontrados.Count == 0) return null;
            var valores = string.Join(" / ", encontrados.Select(e => e.Valor).Distinct(StringComparer.OrdinalIgnoreCase));
            return CriarAchado(regra, SituacaoAchado.ConferirAMao,
                $"Status do projeto no selo está como \"{valores}\" (não indica projeto legal); confira se precisa atualizar.",
                valores,
                encontrados.Select(e => e.Local));
        }

        // SIT-5: Medidas informadas (matrícula) conferidas nas cotas (segmentos e total) da situação (Corrigir) e localização/plantas (ConferirAMao)
        private static List<AchadoProjetoLegal> AvaliarSit5(RegraProjetoLegal regra, List<FolhaLida> folhas, DadosProjetoLegal dados, ToleranciasProjetoLegal tol)
        {
            var medidas = dados.MedidasTerreno?.Where(m => m > 0).ToList() ?? new List<double>();
            if (medidas.Count == 0)
                return Lista(CriarAchado(regra, SituacaoAchado.ConferirAMao, "Medidas do terreno (matrícula) não informadas na análise.", "sem medidas informadas"));

            var situacoes = new List<(string Folha, VistaLida Vista, List<double> Valores)>();
            var situacoesComFalha = new List<(LocalAchado Local, string Motivo)>();
            var existeSituacao = false;
            var locEPlantas = new List<(string Folha, VistaLida Vista, List<double> Valores)>();
            var locEPlantasComFalha = new List<(LocalAchado Local, string Motivo)>();

            foreach (var f in folhas.Where(x => !x.Placeholder && x.Vistas.FoiLido))
            {
                foreach (var v in f.Vistas.Itens.Where(v => v.Tipo == TipoVistaLegal.Situacao || v.Tipo == TipoVistaLegal.Localizacao || v.Tipo == TipoVistaLegal.Planta))
                {
                    if (v.Tipo == TipoVistaLegal.Situacao) existeSituacao = true;
                    if (!v.Cotas.FoiLido)
                    {
                        var motivo = string.IsNullOrWhiteSpace(v.Cotas.MotivoNaoLido) ? "cotas não lidas" : v.Cotas.MotivoNaoLido;
                        if (v.Tipo == TipoVistaLegal.Situacao) situacoesComFalha.Add((Loc(f.Numero, v.Nome, vistaId: v.VistaId), motivo));
                        else locEPlantasComFalha.Add((Loc(f.Numero, v.Nome, vistaId: v.VistaId), motivo));
                        continue;
                    }
                    var vals = ExtrairTodosValoresCotas(v.Cotas.Itens);
                    if (v.Tipo == TipoVistaLegal.Situacao)
                    {
                        situacoes.Add((f.Numero, v, vals));
                        if (v.Cotas.QuantidadeComFalha > 0)
                            situacoesComFalha.Add((Loc(f.Numero, v.Nome, vistaId: v.VistaId), $"{v.Cotas.QuantidadeComFalha} cota(s): {v.Cotas.MotivoFalhasParciais}"));
                    }
                    else
                    {
                        locEPlantas.Add((f.Numero, v, vals));
                        if (v.Cotas.QuantidadeComFalha > 0)
                            locEPlantasComFalha.Add((Loc(f.Numero, v.Nome, vistaId: v.VistaId), $"{v.Cotas.QuantidadeComFalha} cota(s): {v.Cotas.MotivoFalhasParciais}"));
                    }
                }
            }

            bool ContemMedida(List<double> vals, double m) =>
                vals.Any(v => Math.Abs(v - m) <= tol.DistanciaM + 1e-9);

            var res = new List<AchadoProjetoLegal>();

            if (!existeSituacao)
            {
                res.Add(CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma planta de situação encontrada para conferir as medidas do terreno.", "sem situação"));
            }
            else if (situacoes.Count == 0 && situacoesComFalha.Count > 0)
            {
                var motivos = string.Join("; ", situacoesComFalha.Select(s => $"{s.Local.Folha}/{s.Local.Vista}: {s.Motivo}"));
                res.Add(CriarAchado(regra, SituacaoAchado.ConferirAMao,
                    $"Planta de situação encontrada, mas as cotas não puderam ser lidas ({motivos}).",
                    "não lido", situacoesComFalha.Select(s => s.Local)));
            }
            else
            {
                var faltouSit = medidas.Where(m => !situacoes.Any(s => ContemMedida(s.Valores, m))).ToList();
                if (faltouSit.Count > 0)
                {
                    var txt = string.Join("; ", faltouSit.Select(m => string.Format(Br, "{0:0.00} m", m)));
                    if (situacoesComFalha.Count > 0)
                    {
                        var motivos = string.Join("; ", situacoesComFalha.Select(s => $"{s.Local.Folha}/{s.Local.Vista}: {s.Motivo}"));
                        res.Add(CriarAchado(regra, SituacaoAchado.ConferirAMao,
                            $"Algumas cotas da situação falharam na leitura ({motivos}); não foi possível confirmar: {txt}.",
                            txt, situacoesComFalha.Select(s => s.Local)));
                    }
                    else
                    {
                        res.Add(CriarAchado(regra, SituacaoAchado.Corrigir,
                            $"Medida(s) do terreno não encontrada(s) nas cotas da situação: {txt}.",
                            txt, situacoes.Select(s => Loc(s.Folha, s.Vista.Nome, vistaId: s.Vista.VistaId))));
                    }
                }
            }

            if (locEPlantas.Count > 0 || locEPlantasComFalha.Count > 0)
            {
                var todasValsLocPlanta = locEPlantas.SelectMany(x => x.Valores).ToList();
                var faltouOutras = medidas.Where(m => !ContemMedida(todasValsLocPlanta, m)).ToList();
                if (faltouOutras.Count > 0)
                {
                    var txt = string.Join("; ", faltouOutras.Select(m => string.Format(Br, "{0:0.00} m", m)));
                    var extraFalha = locEPlantasComFalha.Count > 0
                        ? $" (falha ao ler cotas: {string.Join("; ", locEPlantasComFalha.Select(x => x.Motivo))})"
                        : "";
                    res.Add(CriarAchado(regra, SituacaoAchado.ConferirAMao,
                        $"Medida(s) do terreno não encontrada(s) na localização ou plantas: {txt}{extraFalha}.",
                        txt, locEPlantas.Select(s => Loc(s.Folha, s.Vista.Nome, vistaId: s.Vista.VistaId)).Concat(locEPlantasComFalha.Select(x => x.Local))));
                }
                else if (locEPlantasComFalha.Count > 0 && res.Count == 0)
                {
                    var motivos = string.Join("; ", locEPlantasComFalha.Select(x => x.Motivo));
                    res.Add(CriarAchado(regra, SituacaoAchado.ConferirAMao,
                        $"Algumas cotas de localização/plantas falharam na leitura ({motivos}).",
                        "falha parcial", locEPlantasComFalha.Select(x => x.Local)));
                }
            }
            else if (existeSituacao)
            {
                res.Add(CriarAchado(regra, SituacaoAchado.ConferirAMao, "Sem localização ou planta baixa para conferir as medidas do terreno.", "sem localização/planta"));
            }

            if (res.Count == 0)
            {
                var locs = situacoes.Select(s => Loc(s.Folha, s.Vista.Nome, vistaId: s.Vista.VistaId)).Concat(locEPlantas.Select(o => Loc(o.Folha, o.Vista.Nome, vistaId: o.Vista.VistaId)));
                res.Add(CriarAchado(regra, SituacaoAchado.Ok,
                    "Todas as medidas informadas do terreno constam nas cotas da situação e das plantas/localização.",
                    string.Format(Br, "{0}", string.Join("; ", medidas.Select(m => string.Format(Br, "{0:0.00} m", m)))), locs));
            }

            return res;
        }

        private static List<double> ExtrairTodosValoresCotas(IEnumerable<CotaLida> cotas)
        {
            var vals = new List<double>();
            foreach (var c in cotas)
            {
                if (c.ValorM.HasValue && c.ValorM.Value > 0) vals.Add(c.ValorM.Value);
                if (c.ValorTotalM.HasValue && c.ValorTotalM.Value > 0) vals.Add(c.ValorTotalM.Value);
                if (c.ValoresSegmentosM != null)
                {
                    foreach (var s in c.ValoresSegmentosM)
                        if (s > 0) vals.Add(s);
                }
            }
            return vals;
        }

        private static AchadoProjetoLegal VerificarQuadroDisponivel(RegraProjetoLegal regra, DadosProjetoLegal dados)
        {
            if (dados.Quadro == null || !dados.Quadro.FoiLido || !dados.Quadro.Presente)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Quadro de áreas do plugin não encontrado ou não lido.", "sem quadro");
            if (dados.Quadro.QuadroForaDasFolhas)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Quadro de áreas desenhado pelo plugin está fora das folhas PL-.", "quadro fora das folhas PL-");
            if (dados.Quadro.QuadroAntigoTextosSoltos || !dados.Quadro.EhDoPlugin)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Quadro antigo em textos soltos: conferir à mão ou desenhar pelo plugin.", "quadro antigo");
            return null;
        }

        private static string ProcurarDocumentoTitularIncerto(FolhaLida f, DadosProjetoLegal dados)
        {
            static bool EhCampoRt(string nomeParam)
            {
                var n = NormalizarTexto(nomeParam);
                return n.Contains("responsavel") || n.Contains("autor") || n.Contains("crea") || n.Contains("cau") || n.Contains("empresa") || n.Contains("escritorio");
            }

            var (textosDoc, paramsDoc) = ColetarFontesCpfCnpj(f, dados);
            foreach (var item in textosDoc.Concat(paramsDoc))
            {
                if (EhCampoRt(item.Origem) || EhCampoRt(item.Valor)) continue;
                foreach (Match m in RegexCpfCnpjValido.Matches(item.Valor ?? ""))
                {
                    var dig = SomenteDigitos(m.Value);
                    if (dig.Length == 11 || dig.Length == 14)
                        return dig;
                }
            }
            return null;
        }

        // QUA-1: Tolerância de 0,005 m² por parcela somada + 0,005 do total
        private static AchadoProjetoLegal AvaliarQua1(RegraProjetoLegal regra, DadosProjetoLegal dados, ToleranciasProjetoLegal tol)
        {
            var indisp = VerificarQuadroDisponivel(regra, dados);
            if (indisp != null) return indisp;

            var terreno = ExtrairPrimeiroNumeroBr(dados.Quadro.ObterValor("terreno.area"));
            var projecao = ExtrairPrimeiroNumeroBr(dados.Quadro.ObterValor("projecao.area"));
            var total = ExtrairPrimeiroNumeroBr(dados.Quadro.ObterValor("areas.total"));
            var pavs = dados.Quadro.Linhas
                .Where(l => l.Chave.StartsWith("areas.pav.", StringComparison.OrdinalIgnoreCase))
                .Select(l => ExtrairPrimeiroNumeroBr(l.Valor))
                .ToList();

            if (!terreno.HasValue || !total.HasValue || pavs.Count == 0 || pavs.Any(p => !p.HasValue))
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Faltam valores medidos no quadro (terreno, pavimentos ou total).", "dados incompletos");

            var somaPavs = pavs.Sum(p => p.Value);
            var tolSoma = Math.Max(tol.AreaM2, pavs.Count * 0.005 + 0.005);
            var erros = new List<string>();
            if (Math.Abs(somaPavs - total.Value) > tolSoma + 1e-9)
                erros.Add(string.Format(Br, "soma dos pavimentos ({0:0.00} m²) difere do total ({1:0.00} m²)", somaPavs, total.Value));

            var toExist = dados.Quadro.ObterValor("indices.to.exist");
            if (projecao.HasValue && !string.IsNullOrWhiteSpace(toExist) && toExist != "—")
            {
                var (pctTo, areaTo) = ExtrairPercentualEArea(toExist);
                var pctEsperado = projecao.Value / terreno.Value * 100.0;
                if (pctTo.HasValue && Math.Abs(pctTo.Value - pctEsperado) > tol.Percentual + 1e-9)
                    erros.Add(string.Format(Br, "TO escrita ({0:0.00} %) difere da calculada ({1:0.00} %)", pctTo.Value, pctEsperado));
                if (areaTo.HasValue && Math.Abs(areaTo.Value - projecao.Value) > tol.AreaM2 + 1e-9)
                    erros.Add(string.Format(Br, "área da TO ({0:0.00} m²) difere da projeção ({1:0.00} m²)", areaTo.Value, projecao.Value));
            }

            var ia = ExtrairPrimeiroNumeroBr(dados.Quadro.ObterValor("indices.ia"));
            if (ia.HasValue)
            {
                var iaEsperado = total.Value / terreno.Value;
                if (Math.Abs(ia.Value - iaEsperado) > 0.01 + 1e-9)
                    erros.Add(string.Format(Br, "índice escrito ({0:0.00}) difere do calculado ({1:0.00})", ia.Value, iaEsperado));
            }

            var baseQua1 = (dados.Quadro.Linhas ?? new List<LinhaQuadroLida>())
                .Select(l => $"linha:{l.Chave}|{l.Valor}")
                .ToList();

            if (erros.Count > 0)
                return CriarAchado(regra, SituacaoAchado.Corrigir, string.Join("; ", erros) + ".", string.Join("; ", erros), baseAssinatura: baseQua1);

            return CriarAchado(regra, SituacaoAchado.Ok, "Somas, taxa de ocupação e índice de aproveitamento do quadro fecham.",
                string.Format(Br, "Total {0:0.00} m² | Terreno {1:0.00} m²", total.Value, terreno.Value), baseAssinatura: baseQua1);
        }

        // QUA-5: Limites do quadro coerentes: o valor em m² corresponde ao percentual sobre o terreno
        private static AchadoProjetoLegal AvaliarQua5(RegraProjetoLegal regra, DadosProjetoLegal dados, ToleranciasProjetoLegal tol)
        {
            var indisp = VerificarQuadroDisponivel(regra, dados);
            if (indisp != null) return indisp;

            var terreno = ExtrairPrimeiroNumeroBr(dados.Quadro.ObterValor("terreno.area"));
            if (!terreno.HasValue || terreno.Value <= 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Área do terreno ausente no quadro.", "sem terreno");

            var conferidos = 0;
            var erros = new List<string>();
            foreach (var (chave, rotulo) in new[] { ("indices.to.max", "TO máxima"), ("indices.perm.min", "Permeabilidade mínima") })
            {
                var (pct, m2) = ExtrairPercentualEArea(dados.Quadro.ObterValor(chave));
                if (!pct.HasValue || !m2.HasValue) continue;
                conferidos++;
                var esperado = pct.Value / 100.0 * terreno.Value;
                if (Math.Abs(m2.Value - esperado) > tol.AreaM2 + 1e-9)
                    erros.Add(string.Format(Br, "{0}: {1:0.00} % de {2:0.00} m² é {3:0.00} m², mas consta {4:0.00} m²", rotulo, pct.Value, terreno.Value, esperado, m2.Value));
            }

            if (conferidos == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Sem limites em % e m² no quadro para conferir.", "sem limites");

            var baseQua5 = new List<string>
            {
                $"terreno:{dados.Quadro.ObterValor("terreno.area")}",
                $"to_max:{dados.Quadro.ObterValor("indices.to.max")}",
                $"perm_min:{dados.Quadro.ObterValor("indices.perm.min")}"
            };

            if (erros.Count > 0)
                return CriarAchado(regra, SituacaoAchado.Corrigir, string.Join("; ", erros) + ".", string.Join("; ", erros), baseAssinatura: baseQua5);

            return CriarAchado(regra, SituacaoAchado.Ok, "Limites em % e m² no quadro estão coerentes com a área do terreno.", $"{conferidos} limite(s) conferido(s)", baseAssinatura: baseQua5);
        }

        // PER-2: Deduplicar por ElementoId; não somar ambientes com regiões/pisos (se ambos existirem e diferirem -> ConferirAMao)
        private static AchadoProjetoLegal AvaliarPer2(RegraProjetoLegal regra, List<FolhaLida> folhas, DadosProjetoLegal dados, Cidade cidade, ConfigProjetoLegal config)
        {
            var indisp = VerificarQuadroDisponivel(regra, dados);
            if (indisp != null) return indisp;

            var terreno = ExtrairPrimeiroNumeroBr(dados.Quadro.ObterValor("terreno.area"));
            var (_, permQuadro) = ExtrairPercentualEArea(dados.Quadro.ObterValor("indices.perm.exist"));
            if (!permQuadro.HasValue) permQuadro = ExtrairPrimeiroNumeroBr(dados.Quadro.ObterValor("indices.perm.exist"));

            if (!terreno.HasValue || terreno.Value <= 0 || !permQuadro.HasValue)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Terreno ou área permeável ausente no quadro.", "dados incompletos no quadro");

            var plantas = folhas.Where(f => !f.Placeholder && f.Vistas.FoiLido)
                .SelectMany(f => f.Vistas.Itens.Where(v => v.Tipo == TipoVistaLegal.Planta).Select(v => (f.Numero, Vista: v)))
                .ToList();

            if (plantas.Count == 0 || plantas.Any(p => !p.Vista.Ambientes.FoiLido || !p.Vista.PermeavelPisosERegioes.FoiLido))
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Plantas, ambientes ou pisos/regiões permeáveis não lidos.", "não lido");

            var ambDedup = DeduplicarMelhorPorElementoId(
                plantas.SelectMany(p => p.Vista.Ambientes.Itens.Where(a => a.EhPermeavel && !a.NaoComputavel).Select(a => (p.Numero, p.Vista, a))),
                x => x.a.ElementoId,
                x => x.Vista,
                x => x.a.MesmoNivelVista);

            var pisosRegDedup = DeduplicarMelhorPorElementoId(
                plantas.SelectMany(p => p.Vista.PermeavelPisosERegioes.Itens.Select(pr => (p.Numero, p.Vista, pr))),
                x => x.pr.ElementoId,
                x => x.Vista,
                x => x.pr.MesmoNivelVista);

            var somaAmbientes = ambDedup.Sum(x => x.a.AreaM2);
            var somaRegioes = pisosRegDedup.Sum(x => x.pr.AreaM2);
            var tol = config.Tolerancias;

            var basePer2 = new List<string>
            {
                string.Format(CultureInfo.InvariantCulture, "terreno:{0:0.00}", terreno.Value),
                string.Format(CultureInfo.InvariantCulture, "quadro_perm:{0:0.00}", permQuadro.Value)
            };
            basePer2.AddRange(ambDedup.Select(x => string.Format(CultureInfo.InvariantCulture, "amb:{0}|{1}|{2:0.00}", x.Numero, x.a.ElementoId, x.a.AreaM2)));
            basePer2.AddRange(pisosRegDedup.Select(x => string.Format(CultureInfo.InvariantCulture, "pr:{0}|{1}|{2:0.00}", x.Numero, x.pr.ElementoId, x.pr.AreaM2)));

            if (somaAmbientes > 0 && somaRegioes > 0 && Math.Abs(somaAmbientes - somaRegioes) > tol.AreaM2 + 1e-9)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao,
                    string.Format(Br, "Áreas permeáveis em ambientes ({0:0.00} m²) e em regiões/pisos ({1:0.00} m²) diferem entre si.", somaAmbientes, somaRegioes),
                    string.Format(Br, "Ambientes {0:0.00} m² | Regiões {1:0.00} m²", somaAmbientes, somaRegioes),
                    ambDedup.Select(x => Loc(x.Numero, x.Vista.Nome, x.a.ElementoId, x.a.PosicaoMm, x.Vista.VistaId)),
                    baseAssinatura: basePer2);

            var somaPlantas = somaAmbientes > 0 ? somaAmbientes : somaRegioes;
            if (somaPlantas <= 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma área permeável computável encontrada nas plantas.", "0,00 m²", baseAssinatura: basePer2);

            var minFrac = cidade?.Permeabilidade?.Valor ?? 0.20;
            var minPct = minFrac <= 1.0 ? minFrac * 100.0 : minFrac;
            var pctPlantas = somaPlantas / terreno.Value * 100.0;

            var erros = new List<string>();
            if (Math.Abs(somaPlantas - permQuadro.Value) > tol.AreaM2 + 1e-9)
                erros.Add(string.Format(Br, "soma nas plantas ({0:0.00} m²) difere do quadro ({1:0.00} m²)", somaPlantas, permQuadro.Value));
            if (pctPlantas + tol.Percentual < minPct)
                erros.Add(string.Format(Br, "permeabilidade ({0:0.00} %) abaixo do mínimo ({1:0.00} %)", pctPlantas, minPct));

            var locais = ambDedup.Count > 0
                ? ambDedup.Select(x => Loc(x.Numero, x.Vista.Nome, x.a.ElementoId, x.a.PosicaoMm, x.Vista.VistaId))
                : pisosRegDedup.Select(x => Loc(x.Numero, x.Vista.Nome, x.pr.ElementoId, x.pr.PosicaoMm, x.Vista.VistaId));

            if (erros.Count > 0)
                return CriarAchado(regra, SituacaoAchado.Corrigir, string.Join("; ", erros) + ".",
                    string.Format(Br, "Plantas {0:0.00} m² ({1:0.00} %) | Quadro {2:0.00} m²", somaPlantas, pctPlantas, permQuadro.Value), locais, baseAssinatura: basePer2);

            return CriarAchado(regra, SituacaoAchado.Ok, "Área permeável das plantas igual à do quadro e dentro do mínimo.",
                string.Format(Br, "{0:0.00} m² ({1:0.00} %)", somaPlantas, pctPlantas), locais, baseAssinatura: basePer2);
        }

        // ESQ-1: Exige TemDimensoes (identificador na vista), não medida da família; deduplica por ElementoId
        private static AchadoProjetoLegal AvaliarEsq1(RegraProjetoLegal regra, List<FolhaLida> folhas)
        {
            var plantas = folhas.Where(f => !f.Placeholder && f.Vistas.FoiLido)
                .SelectMany(f => f.Vistas.Itens.Where(v => v.Tipo == TipoVistaLegal.Planta).Select(v => (f.Numero, Vista: v)))
                .ToList();

            if (plantas.Count == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma planta encontrada para conferir esquadrias.", "0 plantas");

            if (plantas.Any(p => !p.Vista.Portas.FoiLido || !p.Vista.Janelas.FoiLido))
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Portas ou janelas não puderam ser lidas em todas as plantas.", "não lido");

            var esquadrias = DeduplicarMelhorPorElementoId(
                plantas.SelectMany(p => p.Vista.Portas.Itens.Concat(p.Vista.Janelas.Itens).Select(e => (p.Numero, p.Vista, Esq: e))),
                x => x.Esq.ElementoId,
                x => x.Vista,
                x => x.Esq.MesmoNivelVista);

            if (esquadrias.Count == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma porta ou janela encontrada nas plantas.", "0 esquadrias");

            var semDim = esquadrias.Where(x => !x.Esq.TemDimensoes)
                .OrderBy(s => s.Numero, StringComparer.OrdinalIgnoreCase)
                .ThenBy(s => s.Vista.Nome, StringComparer.OrdinalIgnoreCase)
                .ThenBy(s => s.Esq.ElementoId, StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (semDim.Count > 0)
            {
                var baseEsq = semDim.Select(s => $"{s.Numero}|{s.Vista.VistaId}|{s.Esq.ElementoId}|{s.Esq.Codigo}|{s.Esq.EhPorta}").ToList();
                return CriarAchado(regra, SituacaoAchado.Corrigir,
                    $"{semDim.Count} esquadria(s) sem dimensões escritas no identificador na planta.",
                    string.Join("; ", semDim.Take(5).Select(s => $"{s.Numero}: {(string.IsNullOrWhiteSpace(s.Esq.Codigo) ? (s.Esq.EhPorta ? "Porta sem código" : "Janela sem código") : s.Esq.Codigo)}")),
                    semDim.Select(s => Loc(s.Numero, s.Vista.Nome, s.Esq.ElementoId, s.Esq.PosicaoMm, s.Vista.VistaId, DescreverEsquadriaCurta(s.Esq))),
                    baseAssinatura: baseEsq);
            }

            return CriarAchado(regra, SituacaoAchado.Ok, "Todas as portas e janelas possuem dimensões escritas na planta.", $"{esquadrias.Count} esquadria(s)",
                esquadrias.Select(e => Loc(e.Numero, e.Vista.Nome, e.Esq.ElementoId, e.Esq.PosicaoMm, e.Vista.VistaId, DescreverEsquadriaCurta(e.Esq))));
        }

        // ESQ-3: Mesmo código em esquadrias de medidas diferentes; deduplica por ElementoId preferindo planta do nível
        private static List<AchadoProjetoLegal> AvaliarEsq3(RegraProjetoLegal regra, List<FolhaLida> folhas, ToleranciasProjetoLegal tol)
        {
            var plantas = folhas.Where(f => !f.Placeholder && f.Vistas.FoiLido)
                .SelectMany(f => f.Vistas.Itens.Where(v => v.Tipo == TipoVistaLegal.Planta || v.Tipo == TipoVistaLegal.Cobertura).Select(v => (f.Numero, Vista: v)))
                .ToList();

            if (plantas.Count == 0 || plantas.Any(p => !p.Vista.Portas.FoiLido || !p.Vista.Janelas.FoiLido))
                return Lista(CriarAchado(regra, SituacaoAchado.ConferirAMao, "Esquadrias não lidas para comparar códigos.", "não lido"));

            var comCodigo = DeduplicarMelhorPorElementoId(
                plantas.SelectMany(p => p.Vista.Portas.Itens.Concat(p.Vista.Janelas.Itens)
                    .Where(e => !string.IsNullOrWhiteSpace(e.Codigo) && e.LarguraM.HasValue && e.AlturaM.HasValue)
                    .Select(e => (p.Numero, p.Vista, Esq: e))),
                x => x.Esq.ElementoId,
                x => x.Vista,
                x => x.Esq.MesmoNivelVista);

            if (comCodigo.Count < 2)
                return Lista(CriarAchado(regra, SituacaoAchado.ConferirAMao, "Códigos de esquadria insuficientes para comparar.", $"{comCodigo.Count} com código"));

            static string FormatarMedidaEsq(EsquadriaLida e) =>
                string.Format(Br, "{0:0.00}x{1:0.00}", e.LarguraM, e.AlturaM)
                + (e.PeitorilM.HasValue ? string.Format(Br, "/{0:0.00}", e.PeitorilM) : "");

            var achadosConflito = new List<AchadoProjetoLegal>();

            foreach (var grupo in comCodigo.GroupBy(x => x.Esq.Codigo.Trim(), StringComparer.OrdinalIgnoreCase))
            {
                var clusters = new List<List<(string Numero, VistaLida Vista, EsquadriaLida Esq)>>();
                foreach (var item in grupo)
                {
                    var destino = clusters.FirstOrDefault(c =>
                        Math.Abs(item.Esq.LarguraM.Value - c[0].Esq.LarguraM.Value) <= tol.DistanciaM + 1e-9
                        && Math.Abs(item.Esq.AlturaM.Value - c[0].Esq.AlturaM.Value) <= tol.DistanciaM + 1e-9
                        && Math.Abs((item.Esq.PeitorilM ?? 0) - (c[0].Esq.PeitorilM ?? 0)) <= tol.DistanciaM + 1e-9);
                    if (destino == null)
                    {
                        destino = new List<(string, VistaLida, EsquadriaLida)>();
                        clusters.Add(destino);
                    }
                    destino.Add(item);
                }

                if (clusters.Count > 1)
                {
                    var maisParaMenos = clusters.OrderByDescending(c => c.Count).ThenBy(c => FormatarMedidaEsq(c[0].Esq), StringComparer.OrdinalIgnoreCase).ToList();
                    var menosParaMais = clusters.OrderBy(c => c.Count).ThenBy(c => FormatarMedidaEsq(c[0].Esq), StringComparer.OrdinalIgnoreCase).ToList();
                    var resumoMedidas = string.Join(" · ", maisParaMenos.Select(c => $"{FormatarMedidaEsq(c[0].Esq)} ({c.Count})"));
                    var textoCodigo = $"{grupo.Key}: {resumoMedidas}";
                    var locaisOrdenados = menosParaMais
                        .SelectMany(c => c)
                        .Select(x => Loc(x.Numero, x.Vista.Nome, x.Esq.ElementoId, x.Esq.PosicaoMm, x.Vista.VistaId, DescreverEsquadriaCurta(x.Esq)))
                        .ToList();
                    var baseEsq3 = grupo.Select(x => $"{x.Numero}|{x.Vista.VistaId}|{x.Esq.ElementoId}|{x.Esq.Codigo}|{FormatarMedidaEsq(x.Esq)}").ToList();

                    achadosConflito.Add(CriarAchado(regra, SituacaoAchado.Corrigir,
                        $"Mesmo código usado para esquadrias com medidas diferentes — {textoCodigo}.",
                        textoCodigo,
                        locaisOrdenados,
                        baseAssinatura: baseEsq3));
                }
            }

            if (achadosConflito.Count > 0)
                return achadosConflito;

            return Lista(CriarAchado(regra, SituacaoAchado.Ok, "Cada código de esquadria corresponde a uma única medida.",
                $"{comCodigo.Select(c => c.Esq.Codigo).Distinct(StringComparer.OrdinalIgnoreCase).Count()} código(s)",
                comCodigo.Select(c => Loc(c.Numero, c.Vista.Nome, c.Esq.ElementoId, c.Esq.PosicaoMm, c.Vista.VistaId, DescreverEsquadriaCurta(c.Esq)))));
        }

        // ESC-1: Deduplica por ElementoId; casa sem escada -> NaoSeAplica; limites do JSON com conferidoNaLei
        private static AchadoProjetoLegal AvaliarEsc1(RegraProjetoLegal regra, List<FolhaLida> folhas, DadosProjetoLegal dados, ConfigProjetoLegal config)
        {
            var vistas = folhas.Where(f => !f.Placeholder && f.Vistas.FoiLido)
                .SelectMany(f => f.Vistas.Itens.Select(v => (f.Numero, Vista: v)))
                .ToList();

            if (vistas.Count == 0 || vistas.Any(v => !v.Vista.Escadas.FoiLido))
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Escadas não lidas em todas as vistas.", "não lido");

            var escadas = DeduplicarMelhorPorElementoId(
                vistas.SelectMany(v => v.Vista.Escadas.Itens.Select(e => (v.Numero, v.Vista, Escada: e))),
                x => x.Escada.ElementoId,
                x => x.Vista,
                x => x.Escada.MesmoNivelVista);

            if (escadas.Count == 0)
            {
                return dados.TipoProjeto == TipoProjetoLegal.Casa
                    ? CriarAchado(regra, SituacaoAchado.NaoSeAplica, "Casa sem escada.", "0 escadas")
                    : CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma escada encontrada nas vistas.", "0 escadas");
            }

            var tol = config.Tolerancias;
            var limEsc = config.Escada ?? new LimitesEscadaProjetoLegal();
            var errosConta = new List<string>();
            var locaisConta = new List<LocalAchado>();
            var avisosMedida = new List<string>();
            var locaisMedida = new List<LocalAchado>();
            var incompletas = new List<LocalAchado>();

            foreach (var (folhaNum, vistaObj, esc) in escadas)
            {
                var vistaNome = vistaObj.Nome;
                if (esc.NumeroDegraus <= 0 || esc.AlturaDegrauM <= 0 || esc.DesnivelM <= 0)
                {
                    incompletas.Add(Loc(folhaNum, vistaNome, esc.ElementoId, esc.PosicaoMm, vistaObj.VistaId));
                    continue;
                }

                var calc = esc.NumeroDegraus * esc.AlturaDegrauM;
                var tolTotal = esc.NumeroDegraus * tol.EscadaPorDegrauM;
                if (Math.Abs(calc - esc.DesnivelM) > tolTotal + 1e-9)
                {
                    errosConta.Add(string.Format(Br, "{0}: {1} × {2:0.000} m = {3:0.00} m (desnível {4:0.00} m)", folhaNum, esc.NumeroDegraus, esc.AlturaDegrauM, calc, esc.DesnivelM));
                    locaisConta.Add(Loc(folhaNum, vistaNome, esc.ElementoId, esc.PosicaoMm, vistaObj.VistaId));
                    continue;
                }

                if (dados.TipoProjeto != TipoProjetoLegal.Casa)
                {
                    if (esc.AlturaDegrauM > limEsc.EspelhoMaximoM + 1e-4)
                    {
                        avisosMedida.Add(string.Format(Br, "{0}: espelho de {1:0.000} m excede {2:0.00} m", folhaNum, esc.AlturaDegrauM, limEsc.EspelhoMaximoM));
                        locaisMedida.Add(Loc(folhaNum, vistaNome, esc.ElementoId, esc.PosicaoMm, vistaObj.VistaId));
                    }
                    else if (esc.PisoM > 0 && esc.PisoM < limEsc.PisoMinimoM - 1e-4)
                    {
                        avisosMedida.Add(string.Format(Br, "{0}: piso de {1:0.00} m menor que {2:0.00} m", folhaNum, esc.PisoM, limEsc.PisoMinimoM));
                        locaisMedida.Add(Loc(folhaNum, vistaNome, esc.ElementoId, esc.PosicaoMm, vistaObj.VistaId));
                    }
                }
            }

            if (errosConta.Count > 0)
                return CriarAchado(regra, SituacaoAchado.Corrigir, string.Join("; ", errosConta) + ".", string.Join("; ", errosConta), locaisConta);

            if (avisosMedida.Count > 0)
                return CriarAchado(regra, limEsc.ConferidoNaLei ? SituacaoAchado.Corrigir : SituacaoAchado.ConferirAMao,
                    string.Join("; ", avisosMedida) + (limEsc.ConferidoNaLei ? "." : " (limites da lei ainda não conferidos)."),
                    string.Join("; ", avisosMedida), locaisMedida);

            if (incompletas.Count > 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, $"Escada sem dados completos de degraus ou desnível em: {string.Join(", ", incompletas.Select(l => $"{l.Folha}/{l.Vista}"))}.", "dados incompletos", incompletas);

            return CriarAchado(regra, SituacaoAchado.Ok, "Escada(s) com conta degraus × altura compatível com o desnível.", $"{escadas.Count} escada(s)",
                escadas.Select(e => Loc(e.Numero, e.Vista.Nome, e.Escada.ElementoId, e.Escada.PosicaoMm, e.Vista.VistaId)));
        }

        // ALT-2 (modo P): se alguma cota dos cortes bater com a do quadro -> OK; se nenhuma bater -> ConferirAMao (nunca Corrigir)
        private static AchadoProjetoLegal AvaliarAlt2(RegraProjetoLegal regra, List<FolhaLida> folhas, DadosProjetoLegal dados, ToleranciasProjetoLegal tol)
        {
            var indisp = VerificarQuadroDisponivel(regra, dados);
            if (indisp != null) return indisp;

            var altQuadro = ExtrairPrimeiroNumeroBr(dados.Quadro.ObterValor("altura.exist"));
            if (!altQuadro.HasValue)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Altura da edificação não preenchida no quadro.", "sem altura no quadro");

            var cortes = folhas.Where(f => !f.Placeholder && f.Vistas.FoiLido)
                .SelectMany(f => f.Vistas.Itens.Where(v => v.Tipo == TipoVistaLegal.Corte).Select(v => (f.Numero, Vista: v)))
                .ToList();

            if (cortes.Count == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhum corte encontrado para conferir a altura.", "sem cortes");

            var falhasCota = cortes
                .Where(c => !c.Vista.Cotas.FoiLido || c.Vista.Cotas.QuantidadeComFalha > 0)
                .Select(c => $"{c.Numero}/{c.Vista.Nome}: {(!c.Vista.Cotas.FoiLido ? c.Vista.Cotas.MotivoNaoLido : c.Vista.Cotas.MotivoFalhasParciais)}")
                .ToList();

            var cotasAltura = cortes
                .Where(c => c.Vista.Cotas.FoiLido)
                .SelectMany(c => c.Vista.Cotas.Itens.Where(ct => ct.EhCotaAltura && ct.ValorM.HasValue).Select(ct => (c.Numero, c.Vista, Cota: ct)))
                .ToList();

            var iguais = cotasAltura.Where(c => Math.Abs(c.Cota.ValorM.Value - altQuadro.Value) <= tol.DistanciaM + 1e-9).ToList();
            if (iguais.Count > 0)
                return CriarAchado(regra, SituacaoAchado.Ok, "Altura do quadro coincide com cota de altura nos cortes.",
                    string.Format(Br, "{0:0.00} m", altQuadro.Value),
                    iguais.Select(i => Loc(i.Numero, i.Vista.Nome, i.Cota.ElementoId, i.Cota.PosicaoMm, vistaId: i.Vista.VistaId)));

            if (falhasCota.Count > 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao,
                    $"Cotas de corte com falha na leitura ({string.Join("; ", falhasCota)}); altura do quadro: {string.Format(Br, "{0:0.00} m", altQuadro.Value)}.",
                    "falha parcial", cortes.Select(c => Loc(c.Numero, c.Vista.Nome, vistaId: c.Vista.VistaId)));

            if (cotasAltura.Count == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma cota de altura identificada nos cortes.", "sem cota de altura", cortes.Select(c => Loc(c.Numero, c.Vista.Nome, vistaId: c.Vista.VistaId)));

            var valoresCortesOrd = cotasAltura.Select(c => string.Format(Br, "{0:0.00} m", c.Cota.ValorM.Value))
                .Distinct()
                .OrderBy(v => v, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var valoresCortes = string.Join("; ", valoresCortesOrd);
            var baseAlt = new List<string> { string.Format(CultureInfo.InvariantCulture, "quadro:{0:0.00}", altQuadro.Value) };
            baseAlt.AddRange(cotasAltura.Select(c => string.Format(CultureInfo.InvariantCulture, "corte:{0}|{1}|{2}|{3:0.00}", c.Numero, c.Vista.VistaId, c.Cota.ElementoId, c.Cota.ValorM.Value)));
            return CriarAchado(regra, SituacaoAchado.ConferirAMao,
                string.Format(Br, "Altura no quadro ({0:0.00} m) difere das cotadas nos cortes ({1}); lembre que o telhado pode não contar.", altQuadro.Value, valoresCortes),
                string.Format(Br, "Quadro {0:0.00} m | Cortes {1}", altQuadro.Value, valoresCortes),
                cotasAltura.Select(c => Loc(c.Numero, c.Vista.Nome, c.Cota.ElementoId, c.Cota.PosicaoMm, vistaId: c.Vista.VistaId)),
                baseAssinatura: baseAlt);
        }

        // --- Passo 1B (primeira parte) ---

        private static bool ContemComSinonimos(string texto, IEnumerable<string> termos, ConfigProjetoLegal config)
        {
            if (string.IsNullOrWhiteSpace(texto)) return false;
            var norm = NormalizarTexto(texto);
            var expandidos = new HashSet<string>(StringComparer.Ordinal);
            foreach (var t in termos ?? Enumerable.Empty<string>())
            {
                var tn = NormalizarTexto(t);
                if (tn.Length == 0) continue;
                expandidos.Add(tn);
                if (config?.Sinonimos == null) continue;
                foreach (var par in config.Sinonimos)
                {
                    var k = NormalizarTexto(par.Key);
                    var grupo = new List<string> { k };
                    if (par.Value != null) grupo.AddRange(par.Value.Select(NormalizarTexto));
                    if (grupo.Any(g => !string.IsNullOrEmpty(g) && tn.Contains(g)))
                    {
                        foreach (var g in grupo.Where(x => !string.IsNullOrEmpty(x)))
                            expandidos.Add(tn.Replace(grupo.First(x => !string.IsNullOrEmpty(x) && tn.Contains(x)), g));
                    }
                }
            }
            return expandidos.Any(e => norm.Contains(e));
        }

        /// <summary>
        /// Casa palavra inteira nos cartões novos (Passeio, Muros, Situação, PER-1), aceitando plural em português e abreviações com ponto.
        /// Ex.: "Pav." não casa "av."; "terraço" não casa "terra"; "degradê" não casa "grade".
        /// </summary>
        public static bool ContemTermoPalavraInteira(string texto, IEnumerable<string> termos, ConfigProjetoLegal config, bool expandirSinonimos = true)
        {
            if (string.IsNullOrWhiteSpace(texto)) return false;
            var norm = NormalizarTexto(texto);
            var expandidos = new HashSet<string>(StringComparer.Ordinal);

            foreach (var t in termos ?? Enumerable.Empty<string>())
            {
                var tn = NormalizarTexto(t).Trim();
                if (tn.Length == 0) continue;
                expandidos.Add(tn);

                if (!expandirSinonimos || config?.Sinonimos == null) continue;
                foreach (var par in config.Sinonimos)
                {
                    var grupo = new List<string> { NormalizarTexto(par.Key).Trim() };
                    if (par.Value != null)
                        grupo.AddRange(par.Value.Select(v => NormalizarTexto(v).Trim()));
                    grupo = grupo.Where(x => x.Length > 0).Distinct(StringComparer.Ordinal).ToList();

                    var achadoNoTermo = grupo.FirstOrDefault(g => CriarRegexTermoPalavraInteira(g).IsMatch(tn));
                    if (achadoNoTermo == null) continue;
                    var rxSubst = CriarRegexTermoPalavraInteira(achadoNoTermo);
                    foreach (var g in grupo)
                    {
                        if (g == achadoNoTermo) continue;
                        var variante = rxSubst.Replace(tn, g).Trim();
                        if (variante.Length > 0) expandidos.Add(variante);
                    }
                }
            }

            return expandidos.Any(e => CriarRegexTermoPalavraInteira(e).IsMatch(norm));
        }

        private static Regex CriarRegexTermoPalavraInteira(string termoNormalizado)
        {
            return CacheRegexPalavraInteira.GetOrAdd(termoNormalizado, key =>
            {
                var tokens = Regex.Split(key.Trim(), @"[\s\-]+").Where(x => x.Length > 0).ToList();
                if (tokens.Count == 0)
                    return new Regex("(?!)", RegexOptions.Compiled);

                var partes = tokens.Select(tok => tok.EndsWith(".", StringComparison.Ordinal)
                    ? Regex.Escape(tok)
                    : CriarPadraoPalavraPtBr(tok));

                var corpo = string.Join(@"[\s\-]+", partes);
                return new Regex($@"(?<![\p{{L}}\p{{N}}]){corpo}(?![\p{{L}}\p{{N}}])", RegexOptions.Compiled);
            });
        }

        private static string CriarPadraoPalavraPtBr(string tok)
        {
            if (string.IsNullOrEmpty(tok) || tok.Length <= 2)
                return Regex.Escape(tok);

            if (tok.EndsWith("ao", StringComparison.Ordinal) && tok.Length > 3)
                return Regex.Escape(tok.Substring(0, tok.Length - 2)) + "(?:ao|oes|aes|aos)";

            if ((tok.EndsWith("oes", StringComparison.Ordinal) || tok.EndsWith("aes", StringComparison.Ordinal)) && tok.Length > 4)
                return Regex.Escape(tok.Substring(0, tok.Length - 3)) + "(?:ao|oes|aes|aos)";

            if (tok.EndsWith("il", StringComparison.Ordinal) && tok.Length > 3)
                return Regex.Escape(tok.Substring(0, tok.Length - 2)) + "(?:il|is|eis)";

            if ((tok.EndsWith("al", StringComparison.Ordinal) || tok.EndsWith("el", StringComparison.Ordinal)
                || tok.EndsWith("ol", StringComparison.Ordinal) || tok.EndsWith("ul", StringComparison.Ordinal)) && tok.Length > 3)
                return Regex.Escape(tok.Substring(0, tok.Length - 1)) + "(?:l|is)";

            if (tok.EndsWith("m", StringComparison.Ordinal) && tok.Length > 2)
                return Regex.Escape(tok.Substring(0, tok.Length - 1)) + "(?:m|ns)";

            if ((tok.EndsWith("r", StringComparison.Ordinal) || tok.EndsWith("z", StringComparison.Ordinal)) && tok.Length > 2)
                return Regex.Escape(tok) + "(?:es|s)?";

            if (tok.EndsWith("s", StringComparison.Ordinal) && tok.Length > 3)
                return Regex.Escape(tok.Substring(0, tok.Length - 1)) + "s?";

            return Regex.Escape(tok) + "s?";
        }

        private static string NormalizarChaveLogradouro(string texto)
        {
            if (string.IsNullOrWhiteSpace(texto)) return "";
            var norm = NormalizarTexto(texto);
            norm = Regex.Replace(norm, @"(?<![\p{L}\p{N}])r\.(?![\p{L}\p{N}])", "rua");
            norm = Regex.Replace(norm, @"(?<![\p{L}\p{N}])av\.(?![\p{L}\p{N}])", "avenida");
            norm = Regex.Replace(norm, @"(?<![\p{L}\p{N}])tv\.(?![\p{L}\p{N}])", "travessa");
            norm = Regex.Replace(norm, @"(?<![\p{L}\p{N}])est\.(?![\p{L}\p{N}])", "estrada");
            norm = Regex.Replace(norm, @"(?<![\p{L}\p{N}])rod\.(?![\p{L}\p{N}])", "rodovia");
            norm = Regex.Replace(norm, @"(?<![\p{L}\p{N}])p(?:c|ca)\.(?![\p{L}\p{N}])", "praca");
            norm = Regex.Replace(norm, @"(?<![\p{L}\p{N}])al\.(?![\p{L}\p{N}])", "alameda");
            norm = Regex.Replace(norm, @"[^\p{L}\p{N}]+", " ").Trim();
            return norm;
        }

        private static string ExtrairNucleoSimplesLogradouro(string texto)
        {
            if (string.IsNullOrWhiteSpace(texto)) return "";
            var norm = NormalizarTexto(texto).Trim();
            if (norm.Length == 0) return "";

            // Corta em vírgula, separador de bairro (" - ", " – ", " / ") ou palavra "bairro" / "cep"
            var idxCorte = norm.IndexOf(',');
            if (idxCorte >= 0) norm = norm.Substring(0, idxCorte);
            norm = Regex.Replace(norm, @"\s+(?:[-–/]|bairro\b|cep\b).*$", "").Trim();

            // Remove indicação de número no fim ("nº 123", "n. 123", "s/n" ou número solto no fim quando há letras antes)
            norm = Regex.Replace(norm, @"(?:\s+(?:n[º°o]?\.?|numero)\s*\d+[a-z]?|\s+s\s*/\s*n)$", "").Trim();
            if (Regex.IsMatch(norm, @"[a-z]"))
                norm = Regex.Replace(norm, @"\s+\d+[a-z]?$", "").Trim();

            // Remove qualificadores antigos e tipo de logradouro inicial
            norm = Regex.Replace(norm, @"^(?:antig[ao]|ex|atual)(?![\p{L}\p{N}])[\s\-]*", "").Trim();
            norm = Regex.Replace(norm, @"^(?:rua|r\.|avenida|av\.|travessa|tv\.|estrada|est\.|rodovia|rod\.|praca|p(?:c|ca)\.|alameda|al\.|largo|passagem|logradouro|via)(?![\p{L}\p{N}])\s*", "").Trim();

            norm = Regex.Replace(norm, @"[^\p{L}\p{N}]+", " ").Trim();
            return norm;
        }

        /// <summary>Extrai o núcleo principal e eventuais nomes alternativos entre parênteses do campo Endereço (ignorando parênteses sem nome de rua).</summary>
        public static List<string> ExtrairNucleosLogradouro(string endereco)
        {
            var resultado = new List<string>();
            if (string.IsNullOrWhiteSpace(endereco)) return resultado;

            var semParenteses = RegexParenteses.Replace(endereco, " ");
            var principal = ExtrairNucleoSimplesLogradouro(semParenteses);
            if (!string.IsNullOrEmpty(principal))
                resultado.Add(principal);

            foreach (Match m in RegexParenteses.Matches(endereco))
            {
                var dentro = (m.Groups[1].Value ?? "").Trim();
                if (dentro.Length == 0) continue;
                var dentroNorm = NormalizarTexto(dentro);
                if (!Regex.IsMatch(dentroNorm, @"[a-z]")) continue;
                if (RegexParentesesIgnorarRua.IsMatch(dentroNorm)) continue;

                var alt = ExtrairNucleoSimplesLogradouro(dentro);
                if (alt.Length >= 3 && Regex.IsMatch(alt, @"[a-z]") && !resultado.Contains(alt, StringComparer.Ordinal))
                    resultado.Add(alt);
            }

            return resultado;
        }

        /// <summary>Extrai o núcleo principal do nome da rua do campo Endereço, sem tipo de logradouro, parênteses, número, bairro, acentos ou maiúsculas.</summary>
        public static string ExtrairNucleoLogradouro(string endereco) =>
            ExtrairNucleosLogradouro(endereco).FirstOrDefault() ?? "";

        private static bool LinhaContemNucleoRua(string linha, string nucleoRua)
        {
            if (string.IsNullOrWhiteSpace(linha) || string.IsNullOrWhiteSpace(nucleoRua)) return false;
            var normLinha = Regex.Replace(NormalizarTexto(linha), @"[^\p{L}\p{N}]+", " ").Trim();
            if (normLinha.Length == 0) return false;
            if (nucleoRua.Length < 3)
                return string.Equals(normLinha, nucleoRua, StringComparison.Ordinal);

            var tokens = nucleoRua.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0) return false;
            var padrao = @"(?<![\p{L}\p{N}])" + string.Join(@"[\s\-]+", tokens.Select(Regex.Escape)) + @"(?![\p{L}\p{N}])";
            return Regex.IsMatch(normLinha, padrao);
        }

        private enum ClassificacaoPlantaPasseio
        {
            Confirmada,
            Indeterminada,
            OutroPavimento
        }

        private static ClassificacaoPlantaPasseio ClassificarVistaParaLarguraPasseio(VistaLida vista)
        {
            if (vista == null) return ClassificacaoPlantaPasseio.Indeterminada;
            if (vista.Tipo == TipoVistaLegal.Situacao || vista.Tipo == TipoVistaLegal.Localizacao)
                return ClassificacaoPlantaPasseio.Confirmada;
            if (vista.Tipo != TipoVistaLegal.Planta)
                return ClassificacaoPlantaPasseio.OutroPavimento;

            var texto = NormalizarTexto($"{vista.TituloNaFolha} {vista.Nome} {vista.NivelNome}");
            if (Regex.IsMatch(texto, @"(?<![\p{L}\p{N}])terreo(?![\p{L}\p{N}])"))
                return ClassificacaoPlantaPasseio.Confirmada;

            var ehOutro = Regex.IsMatch(texto,
                @"(?<![\p{L}\p{N}])(?:superior|subsolo|mezanino|atico|barrilete|cobertura|telhado|tipo|pavimento\s+tipo|segundo|terceiro|quarto|quinto|sexto|[2-9][º°o]?\s*(?:pav(?:imento)?|piso|andar)|(?:pav(?:imento)?|piso|andar)\s*[2-9]|n[2-9]|p[2-9])(?![\p{L}\p{N}])");
            if (ehOutro)
                return ClassificacaoPlantaPasseio.OutroPavimento;

            if (Regex.IsMatch(texto, @"(?<![\p{L}\p{N}])(?:nivel\s*0|piso\s*0|n0)(?![\p{L}\p{N}])"))
                return ClassificacaoPlantaPasseio.Confirmada;

            return ClassificacaoPlantaPasseio.Indeterminada;
        }

        /// <summary>Decide se a linha "Encontrado" da janela só repete o que já está na mensagem (não altera a assinatura).</summary>
        public static bool DeveOcultarLinhaEncontrado(string mensagem, string encontrado)
        {
            if (string.IsNullOrWhiteSpace(encontrado)) return true;
            var msgNorm = Regex.Replace(NormalizarTexto(mensagem ?? ""), @"\s+", " ").Trim().TrimEnd('.');
            var encNorm = Regex.Replace(NormalizarTexto(encontrado), @"\s+", " ").Trim().TrimEnd('.');
            if (encNorm.Length == 0) return true;
            if (msgNorm.Contains(encNorm)) return true;

            if (encNorm == "sem indicacao" && (msgNorm.Contains("nenhum item localizado") || msgNorm.Contains("sem indicacao")))
                return true;
            if (encNorm == "nao lido" && (msgNorm.Contains("nao lido") || msgNorm.Contains("nao lidos") || msgNorm.Contains("nao puderam ser lidos")))
                return true;

            var partes = Regex.Split(encNorm, @"\s*;\s*|,\s+")
                .Select(p => p.Trim().TrimEnd('.'))
                .Where(p => p.Length > 0)
                .ToList();
            return partes.Count > 1 && partes.All(p => msgNorm.Contains(p));
        }

        /// <summary>Troca quebras de linha, tabulações e o símbolo "↵" (de ResumirTexto) por espaço nos rótulos de links da janela (não altera ResumirTexto nem a assinatura).</summary>
        public static string FormatarRotuloLink(string texto)
        {
            if (string.IsNullOrEmpty(texto)) return "";
            var s = Regex.Replace(texto, @"[\r\n\u2028\u2029\t↵]+", " ");
            s = Regex.Replace(s, @"\s+", " ").Trim();
            s = Regex.Replace(s, @"\s+…$", "…");
            return s;
        }

        private static (int? Numero, double? ComprimentoM, double? LarguraM, bool EhPcd) InterpretarTextoVaga(string texto, ConfigProjetoLegal config)
        {
            if (string.IsNullOrWhiteSpace(texto)) return (null, null, null, false);
            var ehPcd = ContemTermoPalavraInteira(texto, new[] { "pcd", "pne" }, config);

            int? numero = null;
            var mNum = RegexNumeroVaga.Match(texto);
            if (mNum.Success && int.TryParse(mNum.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n > 0)
                numero = n;

            double? compM = null;
            double? largM = null;
            var mMed = RegexMedidasVaga.Match(texto);
            if (mMed.Success)
            {
                var sa = mMed.Groups["a"].Value.Replace('.', ',');
                var sb = mMed.Groups["b"].Value.Replace('.', ',');
                var ua = mMed.Groups["ua"].Value;
                var ub = mMed.Groups["ub"].Value;
                if (double.TryParse(sa, NumberStyles.Number, Br, out var va)
                    && double.TryParse(sb, NumberStyles.Number, Br, out var vb))
                {
                    var parEmCm = string.Equals(ua, "cm", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(ub, "cm", StringComparison.OrdinalIgnoreCase);
                    if (parEmCm || va >= 20.0) va /= 100.0;
                    if (parEmCm || vb >= 20.0) vb /= 100.0;
                    if (va >= 1.0 && va <= 15.0 && vb >= 1.0 && vb <= 15.0)
                    {
                        compM = Math.Max(va, vb);
                        largM = Math.Min(va, vb);
                    }
                }
            }

            return (numero, compM, largM, ehPcd);
        }

        private static List<double> ExtrairMedidasLinearesM(string texto, double minM = 0.10, double maxM = 30.0)
        {
            var vals = new List<double>();
            if (string.IsNullOrWhiteSpace(texto)) return vals;
            // Remove referências a artigos/leis (ex.: "art. 124", "PD 123", "CO 132") para não confundir com medidas
            var limpo = Regex.Replace(texto, @"(?i)\b(?:art(?:igo)?\.?|pd|co|lei|nbr|cc|c[oó]digo\s+civil)\s*\d+(?:[.,]\d+)?", " ");
            foreach (Match m in RegexMedidaLinearTexto.Matches(limpo))
            {
                var vs = m.Groups["v"].Value;
                var u = m.Groups["u"].Value;
                if (string.IsNullOrEmpty(u) && !vs.Contains(",") && !vs.Contains("."))
                    continue; // número inteiro solto sem unidade (ex.: "1" ou "2") não é medida confiável
                if (!double.TryParse(vs.Replace('.', ','), NumberStyles.Number, Br, out var val)) continue;
                if (string.Equals(u, "cm", StringComparison.OrdinalIgnoreCase)) val /= 100.0;
                if (val >= minM && val <= maxM)
                    vals.Add(Math.Round(val, 2));
            }
            return vals;
        }

        private static bool TextoIndicaVaga(string texto, IEnumerable<string> termosVaga, ConfigProjetoLegal config)
        {
            if (string.IsNullOrWhiteSpace(texto)) return false;
            var lista = (termosVaga ?? Enumerable.Empty<string>()).ToList();
            var temBox = lista.Any(t => string.Equals(NormalizarTexto(t).Trim(), "box", StringComparison.Ordinal));
            var outros = lista.Where(t => !string.Equals(NormalizarTexto(t).Trim(), "box", StringComparison.Ordinal)).ToList();

            if (outros.Count > 0 && ContemTermoPalavraInteira(texto, outros, config))
                return true;
            if (temBox && RegexBoxVaga.IsMatch(NormalizarTexto(texto)))
                return true;
            return false;
        }

        /// <summary>Texto conta como vaga individual apenas se tiver "vaga" ou "box" com número/letra, ou "vaga" no singular com medida ou qualificador.</summary>
        private static bool TextoEhVagaIndividual(string texto, ConfigProjetoLegal config)
        {
            if (string.IsNullOrWhiteSpace(texto)) return false;
            var norm = NormalizarTexto(texto);
            if (RegexBoxVaga.IsMatch(norm)) return true;
            if (RegexVagaComId.IsMatch(norm)) return true;
            if (RegexVagaSingular.IsMatch(norm))
            {
                if (RegexMedidasVaga.IsMatch(texto)) return true;
                if (ContemTermoPalavraInteira(texto, QualificadoresVagaSingular, config)) return true;
            }
            return false;
        }

        private static List<string> DividirSegmentosRecuo(string texto)
        {
            var resultado = new List<string>();
            if (string.IsNullOrWhiteSpace(texto)) return resultado;

            var linhas = texto.Split(new[] { "\r\n", "\n", "\r", ";" }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var linha in linhas)
            {
                var atual = new StringBuilder();
                var depth = 0;
                for (var i = 0; i < linha.Length; i++)
                {
                    var ch = linha[i];
                    if (ch == '(') { depth++; atual.Append(ch); continue; }
                    if (ch == ')') { if (depth > 0) depth--; atual.Append(ch); continue; }

                    if (ch == '/' && depth == 0)
                    {
                        var esq = atual.ToString().Trim();
                        var dir = linha.Substring(i + 1).TrimStart();
                        var esqTemNumero = esq.Any(char.IsDigit);
                        var dirComecaComNumero = dir.Length > 0 && char.IsDigit(dir[0]);
                        var dirVariavelUnica = dir.Length > 0 && char.IsLetter(dir[0]) && (dir.Length == 1 || !char.IsLetter(dir[1]));
                        if (esqTemNumero && !dirComecaComNumero && !dirVariavelUnica && dir.Length > 0)
                        {
                            if (!string.IsNullOrWhiteSpace(esq)) resultado.Add(esq);
                            atual.Clear();
                            continue;
                        }
                    }

                    atual.Append(ch);
                }

                var fim = atual.ToString().Trim();
                if (!string.IsNullOrWhiteSpace(fim)) resultado.Add(fim);
            }

            return resultado;
        }

        private static List<double> ExtrairMedidasTrechoRecuo(string trecho, double minM = 0.10, double maxM = 30.0)
        {
            if (string.IsNullOrWhiteSpace(trecho)) return new List<double>();
            var alvo = trecho;
            var posIgual = trecho.LastIndexOf('=');
            if (posIgual >= 0)
            {
                alvo = trecho.Substring(posIgual + 1);
                if (string.IsNullOrWhiteSpace(alvo) || RegexContaMatematica.IsMatch(alvo))
                    return new List<double>();
                return ExtrairMedidasLinearesM(alvo, minM, maxM);
            }

            if (RegexContaMatematica.IsMatch(alvo))
                return new List<double>();

            return ExtrairMedidasLinearesM(alvo, minM, maxM);
        }

        private static bool SegmentoEhSoMedidaOuConta(string trecho)
        {
            if (string.IsNullOrWhiteSpace(trecho)) return false;
            var norm = NormalizarTexto(trecho);
            // Remove unidades, variáveis de fórmula comuns e termos curtos de mínimo/igualdade
            var sem = Regex.Replace(norm, @"\b(?:cm|m|min\.?|minimo|max\.?|maximo|r|h|l)\b", " ");
            sem = Regex.Replace(sem, @"[\d.,=x×*/÷+\-():\s]", "");
            return sem.Length == 0 && norm.Any(char.IsDigit);
        }

        private static double? ExtrairAlturaEmMetros(Match m)
        {
            if (m == null || !m.Success) return null;
            string valStr;
            string unid;
            if (!string.IsNullOrEmpty(m.Groups[1].Value))
            {
                valStr = m.Groups[1].Value;
                unid = m.Groups[2].Value;
            }
            else if (!string.IsNullOrEmpty(m.Groups[3].Value))
            {
                valStr = m.Groups[3].Value;
                unid = m.Groups[4].Value;
            }
            else
            {
                valStr = m.Groups[5].Value;
                unid = m.Groups[6].Value;
            }

            if (string.IsNullOrWhiteSpace(valStr)) return null;
            var normalizado = valStr.Replace('.', ',');
            if (!double.TryParse(normalizado, NumberStyles.Number, Br, out var val)) return null;

            if (string.Equals(unid, "cm", StringComparison.OrdinalIgnoreCase))
                val /= 100.0;

            return val > 0 && val <= 10.0 ? val : (double?)null;
        }

        private static (List<CotaLida> Proximas, bool SemPosicao) EncontrarCotasProximas(
            IEnumerable<PontoMm> posicoesIndicacao,
            IEnumerable<CotaLida> cotas,
            Func<CotaLida, bool> filtroCota,
            double distMaxMm)
        {
            var inds = posicoesIndicacao.ToList();
            var cands = cotas.Where(filtroCota).ToList();
            var proximas = new List<CotaLida>();
            if (inds.Count == 0 || cands.Count == 0) return (proximas, false);

            var algumaSemPos = false;
            var vistasIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var c in cands)
            {
                if (c.PosicaoMm == null) { algumaSemPos = true; continue; }
                var perto = false;
                foreach (var pos in inds)
                {
                    if (pos == null) { algumaSemPos = true; continue; }
                    var dx = c.PosicaoMm.X - pos.X;
                    var dy = c.PosicaoMm.Y - pos.Y;
                    if (dx * dx + dy * dy <= distMaxMm * distMaxMm)
                    {
                        perto = true;
                        break;
                    }
                }
                if (perto)
                {
                    var chave = !string.IsNullOrWhiteSpace(c.ElementoId) ? c.ElementoId : $"{c.PosicaoMm.X}|{c.PosicaoMm.Y}|{c.ValorM}";
                    if (vistasIds.Add(chave))
                        proximas.Add(c);
                }
            }
            return (proximas, proximas.Count == 0 && algumaSemPos);
        }

        private static bool PareceSimboloNivel(string texto)
        {
            var norm = NormalizarTexto(texto);
            return norm.Contains("nivel") || norm.Contains("spot") || norm.Contains("elevacao");
        }

        private static (List<double> SpotsM, bool TemIndicacaoTexto, List<string> SpotsSemValor) ExtrairNiveisDeVista(VistaLida v)
        {
            var spots = new List<double>();
            var spotsSemValor = new List<string>();
            var temTextoNivel = false;
            if (v.Niveis.FoiLido)
            {
                foreach (var n in v.Niveis.Itens)
                {
                    if (n.EhSpotElevation)
                    {
                        if (n.ValorM.HasValue) spots.Add(n.ValorM.Value);
                        else spotsSemValor.Add(n.ElementoId);
                    }
                    else if (n.ValorM.HasValue || (!string.IsNullOrWhiteSpace(n.Texto) && (RegexNivelTexto.IsMatch(n.Texto) || PareceSimboloNivel(n.Texto))))
                    {
                        temTextoNivel = true;
                    }
                }
            }
            if (v.Textos.FoiLido && v.Textos.Itens.Any(t => RegexNivelTexto.IsMatch(t.Texto ?? "")))
                temTextoNivel = true;
            if (v.Anotacoes.FoiLido && v.Anotacoes.Itens.Any(t => RegexNivelTexto.IsMatch(t.Texto ?? "") || PareceSimboloNivel(t.Texto ?? "")))
                temTextoNivel = true;

            return (spots, temTextoNivel, spotsSemValor);
        }

        // NIV-1: Níveis nas plantas (inclusive garagem) e iguais aos dos cortes
        private static List<AchadoProjetoLegal> AvaliarNiv1(RegraProjetoLegal regra, List<FolhaLida> folhas, DadosProjetoLegal dados, ConfigProjetoLegal config, ToleranciasProjetoLegal tol)
        {
            var ativas = folhas.Where(f => !f.Placeholder && !EhCapa(f) && f.Vistas.FoiLido).ToList();
            var plantas = ativas.SelectMany(f => f.Vistas.Itens.Where(v => v.Tipo == TipoVistaLegal.Planta).Select(v => (f.Numero, Vista: v))).ToList();
            var cortes = ativas.SelectMany(f => f.Vistas.Itens.Where(v => v.Tipo == TipoVistaLegal.Corte).Select(v => (f.Numero, Vista: v))).ToList();

            if (plantas.Count == 0)
                return Lista(CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma planta baixa encontrada para conferir níveis.", "0 plantas"));

            var naoLidos = new List<LocalAchado>();
            foreach (var p in plantas)
            {
                if (!p.Vista.Niveis.FoiLido || !p.Vista.Textos.FoiLido || !p.Vista.Anotacoes.FoiLido || !p.Vista.Ambientes.FoiLido)
                    naoLidos.Add(Loc(p.Numero, p.Vista.Nome, vistaId: p.Vista.VistaId));
            }
            foreach (var c in cortes)
            {
                if (!c.Vista.Niveis.FoiLido || !c.Vista.Textos.FoiLido || !c.Vista.Anotacoes.FoiLido)
                    naoLidos.Add(Loc(c.Numero, c.Vista.Nome, vistaId: c.Vista.VistaId));
            }
            if (naoLidos.Count > 0)
                return Lista(CriarAchado(regra, SituacaoAchado.ConferirAMao, "Níveis, textos, anotações ou ambientes não puderam ser lidos em todas as vistas.", "não lido", naoLidos));

            var res = new List<AchadoProjetoLegal>();
            var semNivel = new List<LocalAchado>();
            var soTextoNivel = new List<LocalAchado>();
            var spotsSemValorLocais = new List<LocalAchado>();
            var garagensSemNivel = new List<LocalAchado>();
            var externas = new List<LocalAchado>();
            var semSeparacaoExterna = false;
            var valoresPlantas = new List<(string Folha, VistaLida Vista, double Valor, LocalAchado Local)>();
            var qtdGaragens = 0;

            foreach (var (folha, vista) in plantas)
            {
                var (spotsM, temTextoNivel, spotsSemVal) = ExtrairNiveisDeVista(vista);
                var temAlgumaSpot = vista.Niveis.Itens.Any(n => n.EhSpotElevation);
                if (!temAlgumaSpot && !temTextoNivel)
                    semNivel.Add(Loc(folha, vista.Nome, vistaId: vista.VistaId));
                else if (!temAlgumaSpot && temTextoNivel)
                    soTextoNivel.Add(Loc(folha, vista.Nome, vistaId: vista.VistaId));

                foreach (var sid in spotsSemVal)
                    spotsSemValorLocais.Add(Loc(folha, vista.Nome, sid, vistaId: vista.VistaId));

                var temAmbientes = vista.Ambientes.FoiLido && vista.Ambientes.Itens.Count > 0;
                if (!temAmbientes && vista.Niveis.Itens.Any(n => n.EhSpotElevation && n.ValorM.HasValue))
                    semSeparacaoExterna = true;

                foreach (var n in vista.Niveis.Itens.Where(x => x.EhSpotElevation && x.ValorM.HasValue))
                {
                    var valTxt = string.Format(Br, "{0:+0.00;-0.00;0.00} m", n.ValorM.Value);
                    var locMarca = Loc(folha, vista.Nome, n.ElementoId, n.PosicaoMm, vista.VistaId, valTxt);
                    if (temAmbientes && !n.DentroDeAmbiente)
                        externas.Add(locMarca);
                    else
                        valoresPlantas.Add((folha, vista, n.ValorM.Value, locMarca));
                }

                var termosGaragem = regra.TermosBusca?.Count > 0 ? regra.TermosBusca : new List<string> { "garagem", "estacionamento" };
                foreach (var amb in vista.Ambientes.Itens.Where(a => ContemComSinonimos(a.Nome, termosGaragem, config)))
                {
                    qtdGaragens++;
                    var temDentro = vista.Niveis.Itens.Any(n => n.AmbientesQueContem != null && n.AmbientesQueContem.Contains(amb.ElementoId));
                    if (!temDentro)
                        garagensSemNivel.Add(Loc(folha, vista.Nome, amb.ElementoId, amb.PosicaoMm, vista.VistaId, amb.Nome));
                }
            }

            if (semNivel.Count > 0)
            {
                var semOrd = semNivel.OrderBy(l => l.Folha, StringComparer.OrdinalIgnoreCase).ThenBy(l => l.Vista, StringComparer.OrdinalIgnoreCase).ToList();
                res.Add(CriarAchado(regra, SituacaoAchado.Corrigir,
                    $"Planta(s) sem indicação de nível: {string.Join(", ", semOrd.Select(l => $"{l.Folha}/{l.Vista}"))}.",
                    $"{semOrd.Count} planta(s) sem nível", semOrd,
                    baseAssinatura: semOrd.Select(l => $"sem_nivel:{l.Folha}|{l.VistaId}|{l.Vista}")));
            }

            if (soTextoNivel.Count > 0)
            {
                var soOrd = soTextoNivel.OrderBy(l => l.Folha, StringComparer.OrdinalIgnoreCase).ThenBy(l => l.Vista, StringComparer.OrdinalIgnoreCase).ToList();
                res.Add(CriarAchado(regra, SituacaoAchado.ConferirAMao,
                    $"Planta(s) sem SpotElevation, mas com indício de nível em texto ou símbolo: {string.Join(", ", soOrd.Select(l => $"{l.Folha}/{l.Vista}"))}.",
                    "indício sem SpotElevation", soOrd,
                    baseAssinatura: soOrd.Select(l => $"so_texto:{l.Folha}|{l.VistaId}|{l.Vista}")));
            }

            if (spotsSemValorLocais.Count > 0)
                res.Add(CriarAchado(regra, SituacaoAchado.ConferirAMao,
                    "SpotElevation sem posição/valor legível; não foi possível comparar com os cortes.",
                    $"{spotsSemValorLocais.Count} marca(s) sem valor", spotsSemValorLocais,
                    baseAssinatura: spotsSemValorLocais.Select(l => $"sem_val:{l.Folha}|{l.VistaId}|{l.ElementoId}")));

            if (garagensSemNivel.Count > 0)
                res.Add(CriarAchado(regra, SituacaoAchado.ConferirAMao,
                    "Ambiente de garagem ou estacionamento sem cota de nível dentro do seu contorno.",
                    $"{garagensSemNivel.Count} ambiente(s)", garagensSemNivel,
                    baseAssinatura: garagensSemNivel.Select(l => $"gar_sem:{l.Folha}|{l.VistaId}|{l.ElementoId}|{l.Descricao}")));
            else if (qtdGaragens == 0 && (dados.TipoProjeto == TipoProjetoLegal.Multifamiliar || dados.TipoProjeto == TipoProjetoLegal.Comercial))
                res.Add(CriarAchado(regra, SituacaoAchado.ConferirAMao,
                    "Nenhum ambiente de garagem encontrado; confira os níveis dela.",
                    "sem ambiente de garagem",
                    plantas.Select(p => Loc(p.Numero, p.Vista.Nome, vistaId: p.Vista.VistaId))));

            if (externas.Count > 0)
                res.Add(CriarAchado(regra, SituacaoAchado.ConferirAMao,
                    $"{externas.Count} marca(s) externa(s) não comparada(s).",
                    $"{externas.Count} externa(s)", externas,
                    baseAssinatura: externas.Select(l => $"ext:{l.Folha}|{l.VistaId}|{l.ElementoId}|{l.Descricao}")));

            if (cortes.Count == 0)
            {
                res.Add(CriarAchado(regra, SituacaoAchado.ConferirAMao,
                    "Nenhum corte encontrado para comparar com os níveis das plantas.",
                    "sem cortes",
                    plantas.Select(p => Loc(p.Numero, p.Vista.Nome, vistaId: p.Vista.VistaId))));
            }
            else if (valoresPlantas.Count > 0)
            {
                var valoresCortes = cortes.SelectMany(c => ExtrairNiveisDeVista(c.Vista).SpotsM).ToList();
                var tolDist = Math.Max(tol?.DistanciaM ?? 0.01, 0.02);
                var faltantes = valoresPlantas
                    .Where(p => !valoresCortes.Any(vc => Math.Abs(vc - p.Valor) <= tolDist + 1e-9))
                    .ToList();
                if (faltantes.Count > 0)
                {
                    var listaVals = string.Join("; ", faltantes.Select(x => string.Format(Br, "{0:+0.00;-0.00;0.00} m", x.Valor)).Distinct().OrderBy(v => v, StringComparer.OrdinalIgnoreCase));
                    var sufSep = semSeparacaoExterna ? " (não foi possível separar as marcas externas)" : "";
                    res.Add(CriarAchado(regra, SituacaoAchado.ConferirAMao,
                        $"Nível(is) de planta não encontrado(s) nos cortes: {listaVals}{sufSep}.",
                        listaVals,
                        faltantes.Select(x => x.Local),
                        baseAssinatura: faltantes.Select(x => string.Format(CultureInfo.InvariantCulture, "falt:{0}|{1}|{2}|{3:0.00}", x.Folha, x.Vista.VistaId, x.Local.ElementoId, x.Valor))));
                }
                else if (semSeparacaoExterna)
                {
                    res.Add(CriarAchado(regra, SituacaoAchado.ConferirAMao,
                        "Níveis comparados com os cortes, mas não foi possível separar as marcas externas (sem ambientes lidos na planta).",
                        "sem separação externa",
                        valoresPlantas.Select(p => p.Local),
                        baseAssinatura: valoresPlantas.Select(x => string.Format(CultureInfo.InvariantCulture, "pl:{0}|{1}|{2}|{3:0.00}", x.Folha, x.Vista.VistaId, x.Local.ElementoId, x.Valor))));
                }
            }

            var msgGar = qtdGaragens > 0 && garagensSemNivel.Count == 0
                ? " Garagem(ns) com cota de nível dentro do contorno."
                : "";
            if (res.Count == 0)
            {
                res.Add(CriarAchado(regra, SituacaoAchado.Ok,
                    $"Níveis presentes nas plantas e cortes.{msgGar}",
                    $"{valoresPlantas.Count} nível(is) conferido(s)",
                    valoresPlantas.Select(p => p.Local),
                    baseAssinatura: valoresPlantas.Select(x => string.Format(CultureInfo.InvariantCulture, "ok:{0}|{1}|{2}|{3:0.00}", x.Folha, x.Vista.VistaId, x.Local.ElementoId, x.Valor))));
            }
            else if (!string.IsNullOrEmpty(msgGar))
            {
                var alvo = res.FirstOrDefault(a => a.Situacao == SituacaoAchado.ConferirAMao) ?? res[res.Count - 1];
                alvo.Mensagem = LimparPontuacaoMensagem(alvo.Mensagem + msgGar);
            }

            return res;
        }

        // ESC-2: Área de resgate indicada e cotada junto à escada (sempre ConferirAMao)
        private static AchadoProjetoLegal AvaliarEsc2(RegraProjetoLegal regra, List<FolhaLida> folhas, ConfigProjetoLegal config, ToleranciasProjetoLegal tol)
        {
            var vistas = folhas.Where(f => !f.Placeholder && !EhCapa(f) && f.Vistas.FoiLido)
                .SelectMany(f => f.Vistas.Itens.Where(v => v.Tipo == TipoVistaLegal.Planta || v.Tipo == TipoVistaLegal.Cobertura).Select(v => (f.Numero, Vista: v)))
                .ToList();

            if (vistas.Count == 0 || vistas.Any(v => !v.Vista.Textos.FoiLido || !v.Vista.Anotacoes.FoiLido || !v.Vista.Cotas.FoiLido || !v.Vista.Ambientes.FoiLido))
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Textos, anotações, ambientes ou cotas não lidos para conferir área de resgate.", "não lido");

            var distMaxMm = (tol?.DistanciaCotaProximaM > 0 ? tol.DistanciaCotaProximaM : 5.0) * 1000.0;
            var termos = regra.TermosBusca?.Count > 0 ? regra.TermosBusca : new List<string> { "area de resgate", "resgate", "espaco de resgate" };
            var locais = new List<LocalAchado>();
            var baseAssinatura = new List<string>();
            var temIndicacao = false;
            var temCotaProxima = false;
            var semPosicao = false;

            foreach (var (folha, vista) in vistas)
            {
                var posicoes = new List<PontoMm>();
                foreach (var t in vista.Textos.Itens.Concat(vista.Anotacoes.Itens).Where(t => ContemComSinonimos(t.Texto, termos, config)))
                {
                    temIndicacao = true;
                    posicoes.Add(t.PosicaoMm);
                    locais.Add(Loc(folha, vista.Nome, t.ElementoId, t.PosicaoMm, vista.VistaId));
                    baseAssinatura.Add($"txt:{folha}|{vista.VistaId}|{t.ElementoId}|{InventarioFolhas.ResumirTexto(t.Texto, 0)}");
                }
                foreach (var a in vista.Ambientes.Itens.Where(a => ContemComSinonimos(a.Nome, termos, config)))
                {
                    temIndicacao = true;
                    posicoes.Add(a.PosicaoMm);
                    locais.Add(Loc(folha, vista.Nome, a.ElementoId, a.PosicaoMm, vista.VistaId));
                    baseAssinatura.Add(string.Format(CultureInfo.InvariantCulture, "amb:{0}|{1}|{2}|{3}|{4:0.00}", folha, vista.VistaId, a.ElementoId, a.Nome, a.AreaM2));
                }

                if (posicoes.Count > 0)
                {
                    var (proximas, sPos) = EncontrarCotasProximas(posicoes, vista.Cotas.Itens, _ => true, distMaxMm);
                    if (proximas.Count > 0)
                    {
                        temCotaProxima = true;
                        foreach (var c in proximas)
                            baseAssinatura.Add(string.Format(CultureInfo.InvariantCulture, "cota:{0}|{1}|{2}|{3:0.00}", folha, vista.VistaId, c.ElementoId, c.ValorM ?? c.ValorTotalM ?? 0));
                    }
                    if (sPos) semPosicao = true;
                }
            }

            if (!temIndicacao)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao,
                    "Encontrado: nenhum item localizado. Falta: indicação de área de resgate e cota próxima junto à escada.",
                    "sem indicação", baseAssinatura: baseAssinatura);

            if (temCotaProxima)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao,
                    "Encontrado: área de resgate indicada e cota próxima na vista. Conferir à mão junto à escada.",
                    "indicado + cota próxima", locais, baseAssinatura: baseAssinatura);

            var msgFalta = semPosicao
                ? "não foi possível relacionar a cota próxima por falta de posição."
                : "cota próxima junto à escada.";
            return CriarAchado(regra, SituacaoAchado.ConferirAMao,
                $"Encontrado: área de resgate indicada. Falta: {msgFalta}",
                semPosicao ? "sem posição da cota" : "sem cota próxima", locais, baseAssinatura: baseAssinatura);
        }

        // PAS-1 a PAS-5 (cartão único "Passeio", absorve PAS-5): sempre ConferirAMao
        private static AchadoProjetoLegal AvaliarPas1(RegraProjetoLegal regra, List<FolhaLida> folhas, DadosProjetoLegal dados, ConfigProjetoLegal config, ToleranciasProjetoLegal tol)
        {
            const string LembreteLindeiros = "Lembrando que, se os lindeiros já tiverem piso tátil, deve seguir o deles.";
            var vistas = folhas.Where(f => !f.Placeholder && !EhCapa(f) && f.Vistas.FoiLido)
                .SelectMany(f => f.Vistas.Itens.Where(v => v.Tipo == TipoVistaLegal.Situacao || v.Tipo == TipoVistaLegal.Localizacao || v.Tipo == TipoVistaLegal.Planta).Select(v => (f.Numero, Vista: v)))
                .ToList();

            if (vistas.Count == 0 || vistas.Any(v => !v.Vista.Textos.FoiLido || !v.Vista.Anotacoes.FoiLido || !v.Vista.Cotas.FoiLido))
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, $"Textos, anotações ou cotas não lidos para conferir passeio. {LembreteLindeiros}", "não lido");

            var cfgPas = config.Passeio ?? new LimitesPasseioProjetoLegal();
            var distMaxMm = (tol?.DistanciaCotaProximaM > 0 ? tol.DistanciaCotaProximaM : 5.0) * 1000.0;
            var tolDist = tol?.DistanciaM ?? 0.01;
            var distTatilTxt = string.Format(Br, "{0:0.00} m", cfgPas.DistanciaPisoTatilM);

            var termosPiso = cfgPas.TermosTipoPiso?.Count > 0
                ? cfgPas.TermosTipoPiso
                : new List<string> { "paver", "basalto", "concreto", "lajota", "pedra", "bloco intertravado", "piso drenante", "cimentado" };
            var termosRampa = cfgPas.TermosRampaVeiculos?.Count > 0
                ? cfgPas.TermosRampaVeiculos
                : new List<string> { "rampa de veiculos", "rampa veicular", "rebaixo de meio-fio", "rebaixo de guia", "acesso de veiculos" };
            var termosTatil = cfgPas.TermosPisoTatil?.Count > 0
                ? cfgPas.TermosPisoTatil
                : new List<string> { "piso tatil", "tatil direcional", "piso direcional", "sinalizacao tatil" };
            var termosPasseio = new List<string> { "passeio", "calcada" };

            var locais = new List<LocalAchado>();
            var locaisPossiveisPiso = new List<LocalAchado>();
            var locaisPossiveisIncl = new List<LocalAchado>();
            var locaisPossiveisLargura = new List<LocalAchado>();
            var baseAssinatura = new List<string>();
            var tiposPisoAchados = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var tiposPisoPossiveis = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var inclinacoesAchadas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var inclinacoesPossiveis = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var temRampa = false;
            var temPisoTatil = false;
            var temCotaTatilProxima = false;
            var tatilSemPosicao = false;
            var temCotaLarguraIgual = false;
            var temCotaLarguraPossivel = false;
            var temTextoPasseio = false;

            if (dados.LarguraPasseioM.HasValue && dados.LarguraPasseioM.Value > 0)
                baseAssinatura.Add(string.Format(CultureInfo.InvariantCulture, "largura_inf:{0:0.00}", dados.LarguraPasseioM.Value));

            foreach (var (folha, vista) in vistas)
            {
                var posTatil = new List<PontoMm>();
                foreach (var t in vista.Textos.Itens.Concat(vista.Anotacoes.Itens))
                {
                    if (string.IsNullOrWhiteSpace(t.Texto)) continue;
                    var citouPasseio = ContemTermoPalavraInteira(t.Texto, termosPasseio, config);
                    if (citouPasseio) temTextoPasseio = true;

                    var achouConfirmado = false;
                    var achouPossivelPiso = false;
                    var achouPossivelIncl = false;

                    foreach (var tp in termosPiso)
                    {
                        if (ContemTermoPalavraInteira(t.Texto, new[] { tp }, config))
                        {
                            if (citouPasseio)
                            {
                                tiposPisoAchados.Add(tp);
                                achouConfirmado = true;
                            }
                            else
                            {
                                tiposPisoPossiveis.Add(tp);
                                achouPossivelPiso = true;
                            }
                        }
                    }

                    if (ContemTermoPalavraInteira(t.Texto, termosRampa, config))
                    {
                        temRampa = true;
                        achouConfirmado = true;
                    }

                    if (ContemTermoPalavraInteira(t.Texto, termosTatil, config))
                    {
                        temPisoTatil = true;
                        posTatil.Add(t.PosicaoMm);
                        achouConfirmado = true;
                    }

                    var norm = NormalizarTexto(t.Texto);
                    if (citouPasseio || RegexInclinacaoPrefixo.IsMatch(norm))
                    {
                        foreach (Match m in RegexInclinacaoPct.Matches(t.Texto))
                        {
                            var valIncl = m.Groups[1].Value.Replace('.', ',') + " %";
                            if (citouPasseio)
                            {
                                inclinacoesAchadas.Add(valIncl);
                                achouConfirmado = true;
                            }
                            else
                            {
                                inclinacoesPossiveis.Add(valIncl);
                                achouPossivelIncl = true;
                            }
                        }
                    }

                    var locTxt = Loc(folha, vista.Nome, t.ElementoId, t.PosicaoMm, vista.VistaId, InventarioFolhas.ResumirTexto(t.Texto, 40));
                    if (achouConfirmado)
                    {
                        locais.Add(locTxt);
                        baseAssinatura.Add($"txt:{folha}|{vista.VistaId}|{t.ElementoId}|{InventarioFolhas.ResumirTexto(t.Texto, 0)}");
                    }
                    else
                    {
                        if (achouPossivelPiso)
                        {
                            locaisPossiveisPiso.Add(locTxt);
                            baseAssinatura.Add($"poss_piso:{folha}|{vista.VistaId}|{t.ElementoId}|{InventarioFolhas.ResumirTexto(t.Texto, 0)}");
                        }
                        if (achouPossivelIncl)
                        {
                            locaisPossiveisIncl.Add(locTxt);
                            baseAssinatura.Add($"poss_incl:{folha}|{vista.VistaId}|{t.ElementoId}|{InventarioFolhas.ResumirTexto(t.Texto, 0)}");
                        }
                    }
                }

                if (vista.Ambientes.FoiLido)
                {
                    foreach (var a in vista.Ambientes.Itens.Where(a => ContemTermoPalavraInteira(a.Nome, termosTatil, config)))
                    {
                        temPisoTatil = true;
                        posTatil.Add(a.PosicaoMm);
                        locais.Add(Loc(folha, vista.Nome, a.ElementoId, a.PosicaoMm, vista.VistaId, a.Nome));
                        baseAssinatura.Add($"amb_tatil:{folha}|{vista.VistaId}|{a.ElementoId}|{a.Nome}");
                    }
                }

                if (posTatil.Count > 0)
                {
                    var (cotasTatil, sPos) = EncontrarCotasProximas(
                        posTatil,
                        vista.Cotas.Itens,
                        c => ExtrairTodosValoresCotas(new[] { c }).Any(v => Math.Abs(v - cfgPas.DistanciaPisoTatilM) <= tolDist + 1e-9),
                        distMaxMm);
                    if (cotasTatil.Count > 0)
                    {
                        temCotaTatilProxima = true;
                        foreach (var c in cotasTatil)
                        {
                            locais.Add(Loc(folha, vista.Nome, c.ElementoId, c.PosicaoMm, vista.VistaId, $"piso tátil {distTatilTxt}"));
                            baseAssinatura.Add($"cota_tatil:{folha}|{vista.VistaId}|{c.ElementoId}|{distTatilTxt}");
                        }
                    }
                    if (sPos) tatilSemPosicao = true;
                }

                if (dados.LarguraPasseioM.HasValue && dados.LarguraPasseioM.Value > 0)
                {
                    var classLarg = ClassificarVistaParaLarguraPasseio(vista);
                    if (classLarg != ClassificacaoPlantaPasseio.OutroPavimento)
                    {
                        var largVal = string.Format(Br, "{0:0.00} m", dados.LarguraPasseioM.Value);
                        foreach (var c in vista.Cotas.Itens)
                        {
                            if (!ExtrairTodosValoresCotas(new[] { c }).Any(v => Math.Abs(v - dados.LarguraPasseioM.Value) <= tolDist + 1e-9))
                                continue;

                            var locLarg = Loc(folha, vista.Nome, c.ElementoId, c.PosicaoMm, vista.VistaId, largVal);
                            if (classLarg == ClassificacaoPlantaPasseio.Confirmada)
                            {
                                temCotaLarguraIgual = true;
                                locais.Add(locLarg);
                                baseAssinatura.Add($"cota_larg:{folha}|{vista.VistaId}|{c.ElementoId}|{largVal}");
                            }
                            else
                            {
                                temCotaLarguraPossivel = true;
                                locaisPossiveisLargura.Add(locLarg);
                                baseAssinatura.Add($"cota_larg_poss:{folha}|{vista.VistaId}|{c.ElementoId}|{largVal}");
                            }
                        }
                    }
                }
            }

            var tiposPisoOrd = tiposPisoAchados.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
            var tiposPisoPossOrd = tiposPisoPossiveis.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
            var inclOrd = inclinacoesAchadas.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
            var inclPossOrd = inclinacoesPossiveis.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();

            var encontrados = new List<string>();
            var possiveis = new List<string>();
            var faltam = new List<string>();

            if (tiposPisoOrd.Count > 0)
                encontrados.Add($"tipo de piso ({string.Join(", ", tiposPisoOrd.Take(4))})");
            else
            {
                faltam.Add("tipo de piso do passeio");
                if (tiposPisoPossOrd.Count > 0)
                {
                    possiveis.Add($"tipo de piso ({string.Join(", ", tiposPisoPossOrd.Take(4))})");
                    locais.AddRange(locaisPossiveisPiso);
                }
            }

            if (dados.LarguraPasseioM.HasValue && dados.LarguraPasseioM.Value > 0)
            {
                var largTxt = string.Format(Br, "{0:0.00} m", dados.LarguraPasseioM.Value);
                if (temCotaLarguraIgual)
                    encontrados.Add($"cota de largura igual à informada ({largTxt})");
                else
                {
                    faltam.Add($"cota de largura igual à informada ({largTxt})");
                    if (temCotaLarguraPossivel)
                    {
                        possiveis.Add($"cota de largura ({largTxt})");
                        locais.AddRange(locaisPossiveisLargura);
                    }
                }
            }
            else
            {
                faltam.Add("largura do passeio não informada na janela");
            }

            var faixaIncl = string.Format(Br, "{0:0.##} % a {1:0.##} %", cfgPas.InclinacaoMinPct, cfgPas.InclinacaoMaxPct);
            if (inclOrd.Count > 0)
                encontrados.Add($"inclinação transversal ({string.Join(", ", inclOrd)}; faixa exigida {faixaIncl})");
            else
            {
                faltam.Add($"inclinação transversal ({faixaIncl})");
                if (inclPossOrd.Count > 0)
                {
                    possiveis.Add($"inclinação ({string.Join(", ", inclPossOrd)})");
                    locais.AddRange(locaisPossiveisIncl);
                }
            }

            if (temRampa)
                encontrados.Add(string.Format(Br, "rampa de veículos (até {0:0.00} m na transversal e {1:0} % da testada)", cfgPas.RampaTransversalMaxM, cfgPas.RampaTestadaMaxPct));
            else
                faltam.Add("rampa de veículos");

            if (temPisoTatil && temCotaTatilProxima)
                encontrados.Add($"piso tátil direcional e cota de {distTatilTxt} próxima");
            else if (temPisoTatil)
            {
                encontrados.Add("piso tátil direcional");
                faltam.Add(tatilSemPosicao
                    ? $"não foi possível relacionar a cota de {distTatilTxt} por falta de posição"
                    : $"cota de {distTatilTxt} do piso tátil");
            }
            else
            {
                faltam.Add($"piso tátil direcional e cota de {distTatilTxt}");
            }

            if (encontrados.Count == 0 && temTextoPasseio)
                encontrados.Add("menção a passeio/calçada");

            baseAssinatura.AddRange(tiposPisoOrd.Select(x => "piso_ok:" + x));
            baseAssinatura.AddRange(tiposPisoPossOrd.Select(x => "piso_poss:" + x));
            baseAssinatura.AddRange(inclOrd.Select(x => "incl_ok:" + x));
            baseAssinatura.AddRange(inclPossOrd.Select(x => "incl_poss:" + x));
            baseAssinatura.AddRange(encontrados.Select(x => "enc:" + x));
            baseAssinatura.AddRange(possiveis.Select(x => "poss:" + x));
            baseAssinatura.AddRange(faltam.Select(x => "falta:" + x));

            var txtEnc = encontrados.Count > 0 ? string.Join("; ", encontrados) : "nenhum item localizado";
            var blocoPoss = possiveis.Count > 0 ? $" Possível, confirme se é do passeio: {string.Join("; ", possiveis)}." : "";
            var msg = faltam.Count > 0
                ? $"Encontrado: {txtEnc}.{blocoPoss} Falta: {string.Join("; ", faltam)}. {LembreteLindeiros}"
                : $"Encontrado: {txtEnc}.{blocoPoss} Conferir à mão. {LembreteLindeiros}";
            var resumoEnc = encontrados.Count > 0 ? string.Join(", ", encontrados.Take(3)) : "sem indicação";

            return CriarAchado(regra, SituacaoAchado.ConferirAMao, msg, resumoEnc, locais, baseAssinatura: baseAssinatura);
        }

        // FEC-1 a FEC-3 (cartão único "Muros e fechamentos"): sempre ConferirAMao
        private static AchadoProjetoLegal AvaliarFec1(RegraProjetoLegal regra, List<FolhaLida> folhas, ConfigProjetoLegal config)
        {
            var cfgFec = config.Fechamentos ?? new LimitesFechamentosProjetoLegal();
            var lembrete = string.Format(Br,
                "Lembrar: altura indicada em todas as faces; fechamento frontal vazado com no mínimo {0:0} % de vazios; portão basculante com recuo mínimo de {1:0.00} m do alinhamento.",
                cfgFec.VaziosMinPct, cfgFec.RecuoPortaoBasculanteM);

            var vistas = folhas.Where(f => !f.Placeholder && !EhCapa(f) && f.Vistas.FoiLido)
                .SelectMany(f => f.Vistas.Itens.Where(v => v.Tipo == TipoVistaLegal.Situacao || v.Tipo == TipoVistaLegal.Localizacao || v.Tipo == TipoVistaLegal.Planta).Select(v => (f.Numero, Vista: v)))
                .ToList();

            if (vistas.Count == 0 || vistas.Any(v => !v.Vista.Textos.FoiLido || !v.Vista.Anotacoes.FoiLido))
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, $"Textos ou anotações não lidos para conferir muros e fechamentos. {lembrete}", "não lido");

            var termosMuro = cfgFec.TermosMuroOuGradil?.Count > 0
                ? cfgFec.TermosMuroOuGradil
                : new List<string> { "muro", "gradil", "grade", "cerca", "fechamento" };
            var termosPortao = cfgFec.TermosPortao?.Count > 0
                ? cfgFec.TermosPortao
                : new List<string> { "portao", "basculante", "deslizante" };
            var termosSemFec = cfgFec.TermosSemFechamento?.Count > 0
                ? cfgFec.TermosSemFechamento
                : new List<string> { "sem fechamento", "sem muro" };

            var locais = new List<LocalAchado>();
            var baseAssinatura = new List<string>();
            var alturas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var temMuroOuGradil = false;
            var temPortao = false;
            var temSemFechamento = false;

            foreach (var (folha, vista) in vistas)
            {
                foreach (var t in vista.Textos.Itens.Concat(vista.Anotacoes.Itens))
                {
                    if (string.IsNullOrWhiteSpace(t.Texto)) continue;
                    var ehSemFec = ContemTermoPalavraInteira(t.Texto, termosSemFec, config);
                    var ehMuro = !ehSemFec && ContemTermoPalavraInteira(t.Texto, termosMuro, config);
                    var ehPortao = ContemTermoPalavraInteira(t.Texto, termosPortao, config);
                    if (!ehSemFec && !ehMuro && !ehPortao) continue;

                    if (ehSemFec) temSemFechamento = true;
                    if (ehMuro) temMuroOuGradil = true;
                    if (ehPortao) temPortao = true;

                    foreach (Match m in RegexAlturaTexto.Matches(t.Texto))
                    {
                        var valM = ExtrairAlturaEmMetros(m);
                        if (valM.HasValue)
                        {
                            var hTxt = string.Format(Br, "{0:0.00} m", valM.Value);
                            alturas.Add(hTxt);
                            baseAssinatura.Add($"altura:{folha}|{vista.VistaId}|{t.ElementoId}|{hTxt}");
                        }
                    }

                    locais.Add(Loc(folha, vista.Nome, t.ElementoId, t.PosicaoMm, vista.VistaId, InventarioFolhas.ResumirTexto(t.Texto, 40)));
                    baseAssinatura.Add($"txt:{folha}|{vista.VistaId}|{t.ElementoId}|{InventarioFolhas.ResumirTexto(t.Texto, 0)}");
                }
            }

            var alturasOrd = alturas.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
            var encontrados = new List<string>();
            var faltam = new List<string>();

            if (temMuroOuGradil) encontrados.Add("muro/gradil/fechamento");
            if (temSemFechamento) encontrados.Add("indicação de \"sem fechamento\"");
            if (temPortao) encontrados.Add("portão");
            if (alturasOrd.Count > 0) encontrados.Add($"altura(s) escrita(s): {string.Join(", ", alturasOrd)}");

            if (!temMuroOuGradil && !temSemFechamento) faltam.Add("textos de muro, gradil ou \"sem fechamento\"");
            if (temMuroOuGradil && alturasOrd.Count == 0) faltam.Add("alturas escritas nos textos de muros/fechamentos");
            if (!temPortao) faltam.Add("tipo de portão de veículos");

            baseAssinatura.AddRange(alturasOrd.Select(h => "h:" + h));
            baseAssinatura.AddRange(encontrados.Select(x => "enc:" + x));
            baseAssinatura.AddRange(faltam.Select(x => "falta:" + x));

            var txtEnc = encontrados.Count > 0 ? string.Join("; ", encontrados) : "nenhum item localizado";
            var msg = faltam.Count > 0
                ? $"Encontrado: {txtEnc}. Falta: {string.Join("; ", faltam)}. {lembrete}"
                : $"Encontrado: {txtEnc}. Conferir à mão. {lembrete}";
            var resumoEnc = encontrados.Count > 0 ? string.Join(", ", encontrados.Take(3)) : "sem indicação";

            return CriarAchado(regra, SituacaoAchado.ConferirAMao, msg, resumoEnc, locais, baseAssinatura: baseAssinatura);
        }

        // SIT-2 a SIT-4 (cartão único "Situação"): norte, logradouros, distância até a esquina (cota única ou soma de trechos) e limites
        private static AchadoProjetoLegal AvaliarSit2(RegraProjetoLegal regra, List<FolhaLida> folhas, DadosProjetoLegal dados, ConfigProjetoLegal config, ToleranciasProjetoLegal tol)
        {
            var cfgSit = config.Situacao ?? new ConfigSituacaoProjetoLegal();
            var vistasSit = folhas.Where(f => !f.Placeholder && !EhCapa(f) && f.Vistas.FoiLido)
                .SelectMany(f => f.Vistas.Itens.Where(v => v.Tipo == TipoVistaLegal.Situacao || v.Tipo == TipoVistaLegal.Localizacao).Select(v => (f.Numero, Vista: v)))
                .ToList();

            if (vistasSit.Count == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma planta de situação ou localização encontrada para conferir norte, logradouros e distância até a esquina.", "sem situação/localização");

            if (vistasSit.Any(v => !v.Vista.Textos.FoiLido || !v.Vista.Anotacoes.FoiLido || !v.Vista.Cotas.FoiLido))
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Textos, anotações ou cotas não lidos na situação/localização.", "não lido");

            var termosNorte = cfgSit.TermosNorte?.Count > 0
                ? cfgSit.TermosNorte
                : new List<string> { "norte", "simbolo de norte", "seta de norte", "rosa dos ventos", "north" };
            var termosLog = cfgSit.TermosLogradouro?.Count > 0
                ? cfgSit.TermosLogradouro
                : new List<string> { "rua", "r.", "avenida", "av.", "travessa", "tv.", "estrada", "rodovia", "praca", "alameda" };
            var minLogs = cfgSit.LogradourosMinimos > 0 ? cfgSit.LogradourosMinimos : 3;
            var tolDist = tol?.DistanciaM ?? 0.01;

            var locais = new List<LocalAchado>();
            var baseAssinatura = new List<string>();
            var temNorte = false;
            var logradourosPorChave = new Dictionary<string, string>(StringComparer.Ordinal);
            var temCotaEsquinaUnica = false;
            var somasEsquina = new List<string>();
            var nucleosRuaLote = ExtrairNucleosLogradouro(dados.Endereco);
            var chaveRuaLote = nucleosRuaLote.Count > 0 ? ("lote:" + nucleosRuaLote[0]) : "";
            var achouRuaLote = false;

            if (nucleosRuaLote.Count > 0)
                baseAssinatura.Add($"rua_lote_inf:{string.Join("|", nucleosRuaLote)}");

            if (dados.DistanciaEsquinaM.HasValue && dados.DistanciaEsquinaM.Value > 0)
                baseAssinatura.Add(string.Format(CultureInfo.InvariantCulture, "esquina_inf:{0:0.00}", dados.DistanciaEsquinaM.Value));

            void ProcessarTextoSit(string folha, VistaLida vista, TextoLido item, bool ehAnotacao)
            {
                if (string.IsNullOrWhiteSpace(item.Texto)) return;
                var linhas = item.Texto.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.RemoveEmptyEntries);
                var achou = false;

                foreach (var rawLinha in linhas)
                {
                    var linha = rawLinha.Trim();
                    if (linha.Length == 0) continue;

                    var ehLog = ContemTermoPalavraInteira(linha, termosLog, config);
                    var ehRuaLote = nucleosRuaLote.Count > 0 && nucleosRuaLote.Any(n => LinhaContemNucleoRua(linha, n));
                    if (ehRuaLote) achouRuaLote = true;

                    if (ehLog || ehRuaLote)
                    {
                        var chave = ehRuaLote ? chaveRuaLote : NormalizarChaveLogradouro(linha);
                        if (chave.Length > 0)
                        {
                            var rotulo = InventarioFolhas.ResumirTexto(linha, 50);
                            if (!logradourosPorChave.TryGetValue(chave, out var existente)
                                || rotulo.Length > existente.Length
                                || (rotulo.Length == existente.Length && string.Compare(rotulo, existente, StringComparison.OrdinalIgnoreCase) < 0))
                            {
                                logradourosPorChave[chave] = rotulo;
                            }
                        }
                        achou = true;
                        // Nome de rua que contém "Norte" (ex.: "Rua Norte") não conta como indicação de norte.
                        continue;
                    }

                    var normL = NormalizarTexto(linha).Trim();
                    if ((ehAnotacao && normL == "n") || ContemTermoPalavraInteira(linha, termosNorte, config))
                    {
                        temNorte = true;
                        achou = true;
                    }
                }

                if (achou)
                {
                    locais.Add(Loc(folha, vista.Nome, item.ElementoId, item.PosicaoMm, vista.VistaId, InventarioFolhas.ResumirTexto(item.Texto, 40)));
                    baseAssinatura.Add($"txt:{folha}|{vista.VistaId}|{item.ElementoId}|{InventarioFolhas.ResumirTexto(item.Texto, 0)}");
                }
            }

            foreach (var (folha, vista) in vistasSit)
            {
                foreach (var t in vista.Textos.Itens)
                    ProcessarTextoSit(folha, vista, t, ehAnotacao: false);
                foreach (var a in vista.Anotacoes.Itens)
                    ProcessarTextoSit(folha, vista, a, ehAnotacao: true);

                if (dados.DistanciaEsquinaM.HasValue && dados.DistanciaEsquinaM.Value > 0)
                {
                    var alvo = dados.DistanciaEsquinaM.Value;
                    foreach (var c in vista.Cotas.Itens)
                    {
                        var individuais = c.ValoresSegmentosM != null && c.ValoresSegmentosM.Count > 0
                            ? c.ValoresSegmentosM
                            : (c.ValorM.HasValue ? new List<double> { c.ValorM.Value } : new List<double>());

                        if (individuais.Any(v => Math.Abs(v - alvo) <= tolDist + 1e-9))
                        {
                            temCotaEsquinaUnica = true;
                            var descCota = string.Format(Br, "esquina {0:0.00} m", alvo);
                            locais.Add(Loc(folha, vista.Nome, c.ElementoId, c.PosicaoMm, vista.VistaId, descCota));
                            baseAssinatura.Add($"cota_esq:{folha}|{vista.VistaId}|{c.ElementoId}|{descCota}");
                            continue;
                        }

                        if (c.ValoresSegmentosM != null && c.ValoresSegmentosM.Count >= 2)
                        {
                            var trecho = EncontrarSomaTrechosCadeia(c.ValoresSegmentosM, alvo, tolDist);
                            if (trecho != null)
                            {
                                var somaTxt = string.Join(" + ", trecho.Select(v => v.ToString("0.00", Br))) + string.Format(Br, " = {0:0.00} m", trecho.Sum());
                                somasEsquina.Add(somaTxt);
                                locais.Add(Loc(folha, vista.Nome, c.ElementoId, c.PosicaoMm, vista.VistaId, somaTxt));
                                baseAssinatura.Add($"soma_esq:{folha}|{vista.VistaId}|{c.ElementoId}|{somaTxt}");
                            }
                        }
                    }
                }
            }

            var logradourosOrd = logradourosPorChave.Values
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var somaEsquinaTexto = somasEsquina.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).FirstOrDefault();

            var encontrados = new List<string>();
            var faltam = new List<string>();

            if (temNorte) encontrados.Add("norte indicado");
            else faltam.Add("indicação do norte");

            if (logradourosOrd.Count > 0)
                encontrados.Add($"{logradourosOrd.Count} logradouro(s) ({string.Join(", ", logradourosOrd.Take(3))})");
            if (logradourosOrd.Count < minLogs)
                faltam.Add($"encontrados {logradourosOrd.Count} de {minLogs} logradouros");

            if (nucleosRuaLote.Count > 0)
            {
                if (achouRuaLote)
                    encontrados.Add("rua do endereço do lote");
                else
                    faltam.Add("a rua do endereço do lote (pode estar dentro do DWG, que o plugin não lê)");
            }

            if (dados.DistanciaEsquinaM.HasValue && dados.DistanciaEsquinaM.Value > 0)
            {
                var distTxt = string.Format(Br, "{0:0.00} m", dados.DistanciaEsquinaM.Value);
                if (temCotaEsquinaUnica)
                {
                    encontrados.Add($"distância até a esquina igual à informada ({distTxt})");
                }
                else if (!string.IsNullOrEmpty(somaEsquinaTexto))
                {
                    encontrados.Add($"soma dos trechos até a esquina ({somaEsquinaTexto})");
                    faltam.Add($"escrever o total da distância até a esquina ({distTxt})");
                }
                else
                {
                    faltam.Add($"cota de distância até a esquina igual à informada ({distTxt})");
                }
            }
            else
            {
                faltam.Add("distância até a esquina não informada na janela");
            }

            baseAssinatura.Add($"norte:{temNorte}");
            baseAssinatura.AddRange(logradourosPorChave.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => $"log:{kv.Key}|{kv.Value}"));
            baseAssinatura.AddRange(encontrados.Select(x => "enc:" + x));
            baseAssinatura.AddRange(faltam.Select(x => "falta:" + x));

            var txtEnc = encontrados.Count > 0 ? string.Join("; ", encontrados) : "nenhum item localizado";
            const string LembreteLimites = "Confirme também se os limites do lote nas plantas baixas batem com a situação.";
            var msg = faltam.Count > 0
                ? $"Encontrado: {txtEnc}. Falta: {string.Join("; ", faltam)}. {LembreteLimites}"
                : $"Encontrado: {txtEnc}. Conferir à mão. {LembreteLimites}";
            var resumoEnc = encontrados.Count > 0 ? string.Join(", ", encontrados.Take(3)) : "sem indicação";

            return CriarAchado(regra, SituacaoAchado.ConferirAMao, msg, resumoEnc, locais, baseAssinatura: baseAssinatura);
        }

        private static List<double> EncontrarSomaTrechosCadeia(List<double> segs, double alvo, double tolDist)
        {
            for (var i = 0; i < segs.Count; i++)
            {
                var soma = segs[i];
                for (var j = i + 1; j < segs.Count; j++)
                {
                    soma += segs[j];
                    var qtd = j - i + 1;
                    var tol = Math.Max(tolDist, qtd * 0.005 + 0.005);
                    if (Math.Abs(soma - alvo) <= tol + 1e-9)
                        return segs.GetRange(i, qtd);
                }
            }
            return null;
        }

        // PER-1: Áreas permeáveis nas plantas com m² e tipo de revestimento (sempre ConferirAMao)
        private static AchadoProjetoLegal AvaliarPer1(RegraProjetoLegal regra, List<FolhaLida> folhas, ConfigProjetoLegal config)
        {
            var plantas = folhas.Where(f => !f.Placeholder && !EhCapa(f) && f.Vistas.FoiLido)
                .SelectMany(f => f.Vistas.Itens.Where(v => v.Tipo == TipoVistaLegal.Planta).Select(v => (f.Numero, Vista: v)))
                .ToList();

            if (plantas.Count == 0 || plantas.Any(p => !p.Vista.Ambientes.FoiLido || !p.Vista.Textos.FoiLido || !p.Vista.Anotacoes.FoiLido || !p.Vista.PermeavelPisosERegioes.FoiLido))
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Plantas, ambientes, textos, anotações ou pisos/regiões permeáveis não lidos.", "não lido");

            var revestimentos = config.RevestimentosPermeaveis?.Count > 0
                ? config.RevestimentosPermeaveis
                : new List<string> { "grama", "gramado", "jardim", "vegetacao", "piso drenante", "pisograma", "brita", "pedrisco", "terra", "solo natural", "canteiro" };
            var distMaxMm = (config?.Tolerancias?.DistanciaCotaProximaM > 0 ? config.Tolerancias.DistanciaCotaProximaM : 5.0) * 1000.0;

            var ambPerm = DeduplicarMelhorPorElementoId(
                plantas.SelectMany(p => p.Vista.Ambientes.Itens.Where(a => a.EhPermeavel && !a.NaoComputavel).Select(a => (p.Numero, p.Vista, Amb: a))),
                x => x.Amb.ElementoId,
                x => x.Vista,
                x => x.Amb.MesmoNivelVista);

            var pisosPerm = DeduplicarMelhorPorElementoId(
                plantas.SelectMany(p => p.Vista.PermeavelPisosERegioes.Itens.Select(pr => (p.Numero, p.Vista, Pr: pr))),
                x => x.Pr.ElementoId,
                x => x.Vista,
                x => x.Pr.MesmoNivelVista);

            var locais = new List<LocalAchado>();
            var baseAssinatura = new List<string>();
            var completas = 0;
            var semArea = new List<string>();
            var semRevest = new List<string>();
            var semPosicaoLista = new List<string>();

            bool TemRevestimentoEspecifico(string texto) =>
                ContemTermoPalavraInteira(texto, revestimentos, config, expandirSinonimos: false);

            foreach (var item in ambPerm)
            {
                var temArea = item.Amb.AreaM2 > 0.001;
                var temRev = TemRevestimentoEspecifico(item.Amb.Nome);
                var desc = temArea
                    ? string.Format(Br, "{0} ({1:0.00} m²)", item.Amb.Nome, item.Amb.AreaM2)
                    : item.Amb.Nome;
                locais.Add(Loc(item.Numero, item.Vista.Nome, item.Amb.ElementoId, item.Amb.PosicaoMm, item.Vista.VistaId, desc));
                baseAssinatura.Add(string.Format(CultureInfo.InvariantCulture, "amb:{0}|{1}|{2}|{3}|{4:0.00}|{5}|{6}",
                    item.Numero, item.Vista.VistaId, item.Amb.ElementoId, item.Amb.Nome, item.Amb.AreaM2, temArea, temRev));

                if (temArea && temRev) completas++;
                else
                {
                    if (!temArea) semArea.Add($"{item.Numero}/{item.Vista.Nome}: {item.Amb.Nome}");
                    if (!temRev) semRevest.Add($"{item.Numero}/{item.Vista.Nome}: {item.Amb.Nome}");
                }
            }

            if (ambPerm.Count == 0 && pisosPerm.Count > 0)
            {
                foreach (var item in pisosPerm)
                {
                    var desc = string.Format(Br, "piso/região ({0:0.00} m²)", item.Pr.AreaM2);
                    locais.Add(Loc(item.Numero, item.Vista.Nome, item.Pr.ElementoId, item.Pr.PosicaoMm, item.Vista.VistaId, desc));

                    if (item.Pr.PosicaoMm == null)
                    {
                        semPosicaoLista.Add($"{item.Numero}/{item.Vista.Nome} ({desc})");
                        baseAssinatura.Add(string.Format(CultureInfo.InvariantCulture, "pr_sem_pos:{0}|{1}|{2}|{3:0.00}",
                            item.Numero, item.Vista.VistaId, item.Pr.ElementoId, item.Pr.AreaM2));
                        continue;
                    }

                    var textosVista = item.Vista.Textos.Itens.Concat(item.Vista.Anotacoes.Itens).ToList();
                    var textosProximos = new List<TextoLido>();
                    var temAreaSemPos = false;
                    var temRevSemPos = false;

                    foreach (var t in textosVista)
                    {
                        if (string.IsNullOrWhiteSpace(t.Texto)) continue;
                        if (t.PosicaoMm == null)
                        {
                            if (RegexAreaM2Texto.IsMatch(t.Texto)) temAreaSemPos = true;
                            if (TemRevestimentoEspecifico(t.Texto)) temRevSemPos = true;
                            continue;
                        }
                        var dx = t.PosicaoMm.X - item.Pr.PosicaoMm.X;
                        var dy = t.PosicaoMm.Y - item.Pr.PosicaoMm.Y;
                        if (dx * dx + dy * dy <= distMaxMm * distMaxMm)
                            textosProximos.Add(t);
                    }

                    var textosAreaProx = textosProximos.Where(t => RegexAreaM2Texto.IsMatch(t.Texto)).ToList();
                    var textosRevProx = textosProximos.Where(t => TemRevestimentoEspecifico(t.Texto)).ToList();
                    var temArea = item.Pr.AreaM2 > 0.001 && textosAreaProx.Count > 0;
                    var temRev = textosRevProx.Count > 0;

                    baseAssinatura.Add(string.Format(CultureInfo.InvariantCulture, "pr:{0}|{1}|{2}|{3:0.00}|{4}|{5}",
                        item.Numero, item.Vista.VistaId, item.Pr.ElementoId, item.Pr.AreaM2, temArea, temRev));
                    foreach (var t in textosAreaProx.Concat(textosRevProx).GroupBy(x => $"{x.ElementoId}|{x.Texto}").Select(g => g.First()))
                        baseAssinatura.Add($"pr_txt:{item.Pr.ElementoId}|{t.ElementoId}|{InventarioFolhas.ResumirTexto(t.Texto, 0)}");

                    if (temArea && temRev) completas++;
                    else
                    {
                        if (!temArea)
                        {
                            if (temAreaSemPos) semPosicaoLista.Add($"{item.Numero}/{item.Vista.Nome} ({desc}): m²");
                            else semArea.Add($"{item.Numero}/{item.Vista.Nome} ({desc})");
                        }
                        if (!temRev)
                        {
                            if (temRevSemPos) semPosicaoLista.Add($"{item.Numero}/{item.Vista.Nome} ({desc}): revestimento");
                            else semRevest.Add($"{item.Numero}/{item.Vista.Nome} ({desc})");
                        }
                    }
                }
            }

            var totalAreas = ambPerm.Count > 0 ? ambPerm.Count : pisosPerm.Count;
            if (totalAreas == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao,
                    "Encontrado: nenhuma área permeável localizada nas plantas. Falta: indicar cada área permeável em planta com m² e tipo de revestimento.",
                    "0 áreas permeáveis", baseAssinatura: baseAssinatura);

            var semAreaOrd = semArea.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
            var semRevestOrd = semRevest.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
            var semPosOrd = semPosicaoLista.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();

            var encontrados = new List<string> { $"{totalAreas} área(s) permeável(is) ({completas} com m² e tipo de revestimento)" };
            var faltam = new List<string>();
            if (semAreaOrd.Count > 0) faltam.Add($"sem indicação de m² ({string.Join("; ", semAreaOrd.Take(5))})");
            if (semRevestOrd.Count > 0) faltam.Add($"sem tipo de revestimento ({string.Join("; ", semRevestOrd.Take(5))})");
            if (semPosOrd.Count > 0) faltam.Add($"não foi possível relacionar texto próximo por falta de posição ({string.Join("; ", semPosOrd.Take(5))})");

            baseAssinatura.AddRange(semAreaOrd.Select(x => "sem_area:" + x));
            baseAssinatura.AddRange(semRevestOrd.Select(x => "sem_rev:" + x));
            baseAssinatura.AddRange(semPosOrd.Select(x => "sem_pos:" + x));

            var msg = faltam.Count > 0
                ? $"Encontrado: {string.Join("; ", encontrados)}. Falta: {string.Join("; ", faltam)}."
                : $"Encontrado: {string.Join("; ", encontrados)}. Conferir à mão se todas estão identificadas nas plantas.";

            return CriarAchado(regra, SituacaoAchado.ConferirAMao, msg, $"{completas}/{totalAreas} completas", locais, baseAssinatura: baseAssinatura);
        }

        // FOL-6: Conjunto mínimo de vistas (situação, localização, cobertura, plantas, cortes e fachadas); capa não conta
        private static AchadoProjetoLegal AvaliarFol6(RegraProjetoLegal regra, List<FolhaLida> folhas)
        {
            var ativas = folhas.Where(f => !f.Placeholder && !EhCapa(f)).ToList();
            if (ativas.Count == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma folha PL- (além da capa) encontrada para conferir conjunto mínimo de vistas.", "0 folhas");

            var naoLidas = ativas.Where(f => !f.Vistas.FoiLido).Select(f => Loc(f.Numero)).ToList();
            if (naoLidas.Count > 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Vistas não puderam ser lidas em todas as folhas para conferir conjunto mínimo.", "não lido", naoLidas);

            var todasVistas = ativas.SelectMany(f => f.Vistas.Itens.Select(v => (Folha: f.Numero, Vista: v))).ToList();
            var grupos = new (TipoVistaLegal Tipo, string Rotulo)[]
            {
                (TipoVistaLegal.Situacao, "situação"),
                (TipoVistaLegal.Localizacao, "localização"),
                (TipoVistaLegal.Cobertura, "cobertura"),
                (TipoVistaLegal.Planta, "plantas"),
                (TipoVistaLegal.Corte, "cortes"),
                (TipoVistaLegal.Fachada, "fachadas")
            };

            var encontrados = new List<string>();
            var faltam = new List<string>();
            var locais = new List<LocalAchado>();
            var baseAssinatura = new List<string>();

            foreach (var (tipo, rotulo) in grupos)
            {
                var achadas = todasVistas.Where(x => x.Vista.Tipo == tipo).ToList();
                if (achadas.Count > 0)
                {
                    encontrados.Add(rotulo);
                    locais.AddRange(achadas.Select(x => Loc(x.Folha, x.Vista.Nome, vistaId: x.Vista.VistaId)));
                    baseAssinatura.AddRange(achadas.Select(x => $"vista:{rotulo}|{x.Folha}|{x.Vista.VistaId}|{x.Vista.Nome}"));
                }
                else
                {
                    faltam.Add(rotulo);
                    baseAssinatura.Add("falta:" + rotulo);
                }
            }

            if (faltam.Count == 0)
                return CriarAchado(regra, SituacaoAchado.Ok,
                    $"Conjunto mínimo presente: {string.Join(", ", encontrados)}.",
                    $"{encontrados.Count}/6 grupos", locais, baseAssinatura: baseAssinatura);

            var txtEnc = encontrados.Count > 0 ? string.Join(", ", encontrados) : "nenhum grupo localizado";
            return CriarAchado(regra, SituacaoAchado.ConferirAMao,
                $"Encontrado: {txtEnc}. Falta: {string.Join(", ", faltam)}.",
                $"Falta: {string.Join(", ", faltam)}", locais, baseAssinatura: baseAssinatura);
        }

        // VAG-2: Vaga PcD indicada, com faixa de transição e dimensões (sempre ConferirAMao)
        private static AchadoProjetoLegal AvaliarVag2(RegraProjetoLegal regra, List<FolhaLida> folhas, ConfigProjetoLegal config, ToleranciasProjetoLegal tol)
        {
            var vistas = folhas.Where(f => !f.Placeholder && !EhCapa(f) && f.Vistas.FoiLido)
                .SelectMany(f => f.Vistas.Itens.Where(v => v.Tipo == TipoVistaLegal.Situacao || v.Tipo == TipoVistaLegal.Localizacao || v.Tipo == TipoVistaLegal.Planta).Select(v => (f.Numero, Vista: v)))
                .ToList();

            if (vistas.Count == 0 || vistas.Any(v => !v.Vista.Textos.FoiLido || !v.Vista.Anotacoes.FoiLido || !v.Vista.Cotas.FoiLido || !v.Vista.Ambientes.FoiLido))
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Textos, anotações, ambientes ou cotas não lidos para conferir vaga PcD.", "não lido");

            var cfgVag = config.Vagas ?? new LimitesVagasProjetoLegal();
            var largPcdComFaixaMin = cfgVag.LarguraPcdComFaixaMinM > 0 ? cfgVag.LarguraPcdComFaixaMinM : 3.60;
            var largFaixa = cfgVag.LarguraFaixaTransicaoM > 0 ? cfgVag.LarguraFaixaTransicaoM : 1.20;
            var tolDist = tol?.DistanciaM ?? 0.01;
            var distMaxMm = (tol?.DistanciaCotaProximaM > 0 ? tol.DistanciaCotaProximaM : 5.0) * 1000.0;
            var locais = new List<LocalAchado>();
            var baseAssinatura = new List<string>();
            var temVaga = false;
            var temFaixa = false;
            var temDimensoes = false;
            var semPosicao = false;
            var pcdLarguraIncluiFaixa = false;

            static bool EhTextoVagaPcd(string texto, bool dentroDeGaragem, ConfigProjetoLegal cfg)
            {
                var temPcd = ContemComSinonimos(texto, new[] { "pcd", "pne" }, cfg);
                if (!temPcd) return false;
                if (dentroDeGaragem) return true;
                return ContemComSinonimos(texto, new[] { "vaga", "estacionamento" }, cfg)
                    || RegexBoxVaga.IsMatch(NormalizarTexto(texto));
            }

            var termosFaixa = new[] { "faixa de transicao", "faixa segura", "area de transferencia", "embarque" };

            foreach (var (folha, vista) in vistas)
            {
                var posicoesNaVista = new List<PontoMm>();
                foreach (var t in vista.Textos.Itens.Concat(vista.Anotacoes.Itens))
                {
                    var achou = false;
                    if (EhTextoVagaPcd(t.Texto, t.DentroDeGaragem, config))
                    {
                        temVaga = true;
                        achou = true;
                        var parsed = InterpretarTextoVaga(t.Texto, config);
                        if (parsed.LarguraM.HasValue)
                        {
                            baseAssinatura.Add(string.Format(CultureInfo.InvariantCulture, "pcd_med:{0}|{1:0.00}x{2:0.00}", t.ElementoId, parsed.ComprimentoM, parsed.LarguraM));
                            if (parsed.LarguraM.Value >= largPcdComFaixaMin - tolDist - 1e-9)
                                pcdLarguraIncluiFaixa = true;
                        }
                    }
                    if (ContemComSinonimos(t.Texto, termosFaixa, config)) { temFaixa = true; achou = true; }
                    if (achou)
                    {
                        posicoesNaVista.Add(t.PosicaoMm);
                        locais.Add(Loc(folha, vista.Nome, t.ElementoId, t.PosicaoMm, vista.VistaId, InventarioFolhas.ResumirTexto(t.Texto, 30)));
                        baseAssinatura.Add($"txt:{folha}|{vista.VistaId}|{t.ElementoId}|{InventarioFolhas.ResumirTexto(t.Texto, 0)}");
                    }
                }
                foreach (var a in vista.Ambientes.Itens)
                {
                    var achou = false;
                    if (EhTextoVagaPcd(a.Nome, dentroDeGaragem: false, config))
                    {
                        temVaga = true;
                        achou = true;
                        var parsed = InterpretarTextoVaga(a.Nome, config);
                        if (parsed.LarguraM.HasValue)
                        {
                            baseAssinatura.Add(string.Format(CultureInfo.InvariantCulture, "pcd_amb_med:{0}|{1:0.00}x{2:0.00}", a.ElementoId, parsed.ComprimentoM, parsed.LarguraM));
                            if (parsed.LarguraM.Value >= largPcdComFaixaMin - tolDist - 1e-9)
                                pcdLarguraIncluiFaixa = true;
                        }
                    }
                    if (ContemComSinonimos(a.Nome, termosFaixa, config)) { temFaixa = true; achou = true; }
                    if (achou)
                    {
                        posicoesNaVista.Add(a.PosicaoMm);
                        locais.Add(Loc(folha, vista.Nome, a.ElementoId, a.PosicaoMm, vista.VistaId, a.Nome));
                        baseAssinatura.Add($"amb:{folha}|{vista.VistaId}|{a.ElementoId}|{a.Nome}");
                    }
                }

                if (posicoesNaVista.Count > 0)
                {
                    var (proximas, sPos) = EncontrarCotasProximas(
                        posicoesNaVista,
                        vista.Cotas.Itens,
                        c => ExtrairTodosValoresCotas(new[] { c }).Any(v => v >= 1.15),
                        distMaxMm);
                    if (proximas.Count > 0)
                    {
                        temDimensoes = true;
                        var valsProximos = new List<double>();
                        foreach (var c in proximas)
                        {
                            var valRef = c.ValorM ?? c.ValorTotalM ?? 0;
                            baseAssinatura.Add(string.Format(CultureInfo.InvariantCulture, "cota:{0}|{1}|{2}|{3:0.00}", folha, vista.VistaId, c.ElementoId, valRef));
                            valsProximos.AddRange(ExtrairTodosValoresCotas(new[] { c }).Where(v => v >= 1.15));
                        }
                        var distintos = valsProximos.Select(v => Math.Round(v, 2)).Distinct().OrderBy(v => v).ToList();
                        if (distintos.Count >= 2 && distintos[0] >= largPcdComFaixaMin - tolDist - 1e-9 && distintos[distintos.Count - 1] >= (cfgVag.ComprimentoMinM > 0 ? cfgVag.ComprimentoMinM : 5.0) - tolDist - 1e-9)
                            pcdLarguraIncluiFaixa = true;
                    }
                    if (sPos) semPosicao = true;
                }
            }

            var encontrados = new List<string>();
            if (temVaga) encontrados.Add("vaga PcD");
            if (temFaixa) encontrados.Add("faixa de transição");
            if (temDimensoes) encontrados.Add("dimensões");

            var possiveis = new List<string>();
            var faltam = new List<string>();
            if (!temVaga) faltam.Add("indicação da vaga PcD");
            if (!temFaixa)
            {
                if (pcdLarguraIncluiFaixa)
                    possiveis.Add(string.Format(Br, "a largura pode já incluir a faixa de {0:0.00} m; confirme se ela está desenhada", largFaixa));
                else
                    faltam.Add("faixa de transição");
            }
            if (!temDimensoes)
                faltam.Add(semPosicao ? "não foi possível relacionar a cota de dimensões por falta de posição" : "dimensões");

            baseAssinatura.Add($"inclui_faixa:{pcdLarguraIncluiFaixa}");
            baseAssinatura.AddRange(possiveis.Select(x => "poss:" + x));
            baseAssinatura.AddRange(faltam.Select(x => "falta:" + x));

            var txtEnc = encontrados.Count > 0 ? string.Join(", ", encontrados) : "nenhum item localizado";
            var blocoPoss = possiveis.Count > 0 ? $" Possível: {string.Join("; ", possiveis)}." : "";
            if (faltam.Count == 0 && possiveis.Count == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao,
                    $"Encontrado: {txtEnc}. Conferir à mão as medidas da NBR 9050.",
                    "3 partes encontradas", locais, baseAssinatura: baseAssinatura);

            if (faltam.Count == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao,
                    $"Encontrado: {txtEnc}.{blocoPoss} Conferir à mão as medidas da NBR 9050.",
                    "faixa possível", locais, baseAssinatura: baseAssinatura);

            return CriarAchado(regra, SituacaoAchado.ConferirAMao,
                $"Encontrado: {txtEnc}.{blocoPoss} Falta: {string.Join(", ", faltam)}.",
                $"Falta: {string.Join(", ", faltam)}", locais, baseAssinatura: baseAssinatura);
        }

        // PER-3: Vegetação com arborização indicada. Sempre ConferirAMao.
        private static AchadoProjetoLegal AvaliarPer3(RegraProjetoLegal regra, List<FolhaLida> folhas, ConfigProjetoLegal config)
        {
            var vistas = folhas.Where(f => !f.Placeholder && !EhCapa(f) && f.Vistas.FoiLido)
                .SelectMany(f => f.Vistas.Itens.Where(v => v.Tipo == TipoVistaLegal.Situacao || v.Tipo == TipoVistaLegal.Localizacao || v.Tipo == TipoVistaLegal.Planta).Select(v => (f.Numero, Vista: v)))
                .ToList();

            var naoLido = vistas.Any(v => !v.Vista.Textos.FoiLido || !v.Vista.Anotacoes.FoiLido || !v.Vista.Ambientes.FoiLido);
            var locais = new List<LocalAchado>();
            var baseAssinatura = new List<string>();
            var temArborizacao = false;

            var termosArb = new[] { "arborizacao", "arvore", "vegetacao" };

            foreach (var (folha, vista) in vistas)
            {
                if (vista.Textos.FoiLido)
                    foreach (var t in vista.Textos.Itens.Where(t => ContemComSinonimos(t.Texto, termosArb, config)))
                    {
                        temArborizacao = true;
                        locais.Add(Loc(folha, vista.Nome, t.ElementoId, t.PosicaoMm, vista.VistaId, InventarioFolhas.ResumirTexto(t.Texto, 30)));
                        baseAssinatura.Add($"txt:{folha}|{vista.VistaId}|{t.ElementoId}|{InventarioFolhas.ResumirTexto(t.Texto, 0)}");
                    }
                if (vista.Anotacoes.FoiLido)
                    foreach (var t in vista.Anotacoes.Itens.Where(t => ContemComSinonimos(t.Texto, termosArb, config)))
                    {
                        temArborizacao = true;
                        locais.Add(Loc(folha, vista.Nome, t.ElementoId, t.PosicaoMm, vista.VistaId, InventarioFolhas.ResumirTexto(t.Texto, 30)));
                        baseAssinatura.Add($"anot:{folha}|{vista.VistaId}|{t.ElementoId}|{InventarioFolhas.ResumirTexto(t.Texto, 0)}");
                    }
                if (vista.Ambientes.FoiLido)
                    foreach (var a in vista.Ambientes.Itens.Where(a => ContemComSinonimos(a.Nome, termosArb, config)))
                    {
                        temArborizacao = true;
                        locais.Add(Loc(folha, vista.Nome, a.ElementoId, a.PosicaoMm, vista.VistaId, a.Nome));
                        baseAssinatura.Add($"amb:{folha}|{vista.VistaId}|{a.ElementoId}|{a.Nome}");
                    }
            }

            var partes = new List<string>();
            if (naoLido) partes.Add("alguns textos, anotações ou ambientes não puderam ser lidos");
            partes.Add(temArborizacao
                ? "Encontrado: indicação de vegetação/arborização — confirme se a arborização está representada"
                : "Falta: indicação de vegetação com arborização");
            return CriarAchado(regra, SituacaoAchado.ConferirAMao, string.Join("; ", partes) + ".", temArborizacao ? "vegetação indicada" : "sem indicação", locais, baseAssinatura: baseAssinatura);
        }

        // A. Recuos e divisas (REC-1, REC-2, REC-3, REC-4, BAL-1, JAN-1): sempre ConferirAMao
        private static AchadoProjetoLegal AvaliarRecuosEDivisas(
            RegraProjetoLegal regra,
            List<FolhaLida> folhas,
            DadosProjetoLegal dados,
            Cidade cidade,
            ConfigProjetoLegal config)
        {
            var cfgRec = config.Recuos ?? new LimitesRecuosProjetoLegal();
            var altMaxFundos = cfgRec.AlturaMaxConstrucaoFundosM > 0 ? cfgRec.AlturaMaxConstrucaoFundosM : 4.00;
            var termosRecuo = cfgRec.TermosRecuo?.Count > 0
                ? cfgRec.TermosRecuo
                : new List<string> { "recuo", "afastamento", "recuo frontal", "recuo de frente", "recuo lateral", "recuo de fundos" };
            var termosBalanco = cfgRec.TermosBalanco?.Count > 0
                ? cfgRec.TermosBalanco
                : new List<string> { "balanco", "sacada em balanco", "marquise", "projecao em balanco" };
            var termosPergolado = cfgRec.TermosPergolado?.Count > 0
                ? cfgRec.TermosPergolado
                : new List<string> { "pergolado", "pergola" };
            var termosSemCobertura = cfgRec.TermosSemCobertura?.Count > 0
                ? cfgRec.TermosSemCobertura
                : new List<string> { "sem cobertura" };
            var termosConstrucaoFundos = cfgRec.TermosConstrucaoFundos?.Count > 0
                ? cfgRec.TermosConstrucaoFundos
                : new List<string> { "edicula", "quiosque", "construcao nos fundos", "construcao no recuo" };

            var vistas = folhas.Where(f => !f.Placeholder && !EhCapa(f) && f.Vistas.FoiLido)
                .SelectMany(f => f.Vistas.Itens
                    .Where(v => v.Tipo == TipoVistaLegal.Situacao || v.Tipo == TipoVistaLegal.Localizacao || v.Tipo == TipoVistaLegal.Planta || v.Tipo == TipoVistaLegal.Cobertura || v.Tipo == TipoVistaLegal.Corte || v.Tipo == TipoVistaLegal.Fachada)
                    .Select(v => (f.Numero, Vista: v)))
                .ToList();

            var naoLidos = new List<string>();
            var locais = new List<LocalAchado>();
            var baseAssinatura = new List<string> { $"tipo:{dados.TipoProjeto}" };
            if (dados.AlturaEstudoGravadoM.HasValue)
                baseAssinatura.Add(string.Format(CultureInfo.InvariantCulture, "h_estudo:{0:0.00}", dados.AlturaEstudoGravadoM.Value));
            if (dados.BalancoMaximoEstudoGravadoM.HasValue)
                baseAssinatura.Add(string.Format(CultureInfo.InvariantCulture, "bal_estudo:{0:0.00}", dados.BalancoMaximoEstudoGravadoM.Value));

            var temRecuo = false;
            var temBalanco = false;
            var temPergoladoComSemCob = false;
            var temPergoladoSemAviso = false;
            var temConstrucaoFundos = false;
            var recuosFrontais = new HashSet<double>();
            var recuosLaterais = new HashSet<double>();
            var recuosFundos = new HashSet<double>();
            var recuosSemPos = new HashSet<double>();
            var recuosBalancoDivisa = new HashSet<double>();
            var tolDist = config?.Tolerancias?.DistanciaM ?? 0.01;

            var termosFrontal = new[] { "frontal", "frente", "ajardinamento", "alinhamento" };
            var termosLateral = new[] { "lateral", "laterais", "direito", "esquerdo", "direita", "esquerda" };
            var termosFundos = new[] { "fundos", "fundo", "posterior" };

            if (folhas.Where(f => !f.Placeholder && !EhCapa(f)).Any(f => !f.Vistas.FoiLido))
                naoLidos.Add("vistas");

            foreach (var (folha, vista) in vistas)
            {
                if (!vista.Textos.FoiLido) naoLidos.Add($"textos ({folha}/{vista.Nome})");
                if (!vista.Anotacoes.FoiLido) naoLidos.Add($"anotações ({folha}/{vista.Nome})");

                var textosVista = (vista.Textos.FoiLido ? vista.Textos.Itens : Enumerable.Empty<TextoLido>())
                    .Concat(vista.Anotacoes.FoiLido ? vista.Anotacoes.Itens : Enumerable.Empty<TextoLido>());

                foreach (var t in textosVista)
                {
                    if (string.IsNullOrWhiteSpace(t.Texto)) continue;
                    var achou = false;

                    if (ContemTermoPalavraInteira(t.Texto, termosRecuo, config))
                    {
                        temRecuo = true;
                        achou = true;
                        baseAssinatura.Add($"rec:{folha}|{vista.VistaId}|{t.ElementoId}|{InventarioFolhas.ResumirTexto(t.Texto, 0)}");

                        var segmentos = DividirSegmentosRecuo(t.Texto);
                        var antFrontal = false;
                        var antLateral = false;
                        var antFundos = false;
                        var antRecuo = false;
                        foreach (var seg in segmentos)
                        {
                            var temPosFrontal = ContemTermoPalavraInteira(seg, termosFrontal, config);
                            var temPosLateral = ContemTermoPalavraInteira(seg, termosLateral, config);
                            var temPosFundos = ContemTermoPalavraInteira(seg, termosFundos, config);
                            var temRecSeg = ContemTermoPalavraInteira(seg, termosRecuo, config);

                            bool usarFrontal, usarLateral, usarFundos, processar;
                            if (temRecSeg || temPosFrontal || temPosLateral || temPosFundos)
                            {
                                usarFrontal = temPosFrontal;
                                usarLateral = temPosLateral;
                                usarFundos = temPosFundos;
                                antFrontal = temPosFrontal;
                                antLateral = temPosLateral;
                                antFundos = temPosFundos;
                                antRecuo = temRecSeg;
                                processar = true;
                            }
                            else if ((antFrontal || antLateral || antFundos || antRecuo) && SegmentoEhSoMedidaOuConta(seg))
                            {
                                usarFrontal = antFrontal;
                                usarLateral = antLateral;
                                usarFundos = antFundos;
                                processar = true;
                            }
                            else
                            {
                                antFrontal = antLateral = antFundos = antRecuo = false;
                                usarFrontal = usarLateral = usarFundos = false;
                                processar = false;
                            }

                            if (!processar) continue;

                            var meds = ExtrairMedidasTrechoRecuo(seg);
                            foreach (var val in meds)
                            {
                                if (usarFrontal) { recuosFrontais.Add(val); baseAssinatura.Add(string.Format(CultureInfo.InvariantCulture, "rec_frente:{0:0.00}", val)); }
                                if (usarLateral) { recuosLaterais.Add(val); baseAssinatura.Add(string.Format(CultureInfo.InvariantCulture, "rec_lat:{0:0.00}", val)); }
                                if (usarFundos) { recuosFundos.Add(val); baseAssinatura.Add(string.Format(CultureInfo.InvariantCulture, "rec_fundos:{0:0.00}", val)); }
                                if (!usarFrontal && !usarLateral && !usarFundos) { recuosSemPos.Add(val); baseAssinatura.Add(string.Format(CultureInfo.InvariantCulture, "rec_sempos:{0:0.00}", val)); }
                            }
                        }
                    }
                    if (ContemTermoPalavraInteira(t.Texto, termosBalanco, config))
                    {
                        temBalanco = true;
                        achou = true;
                        baseAssinatura.Add($"bal:{folha}|{vista.VistaId}|{t.ElementoId}|{InventarioFolhas.ResumirTexto(t.Texto, 0)}");

                        if (ContemTermoPalavraInteira(t.Texto, new[] { "balanco permitido" }, config))
                        {
                            foreach (var valBal in ExtrairMedidasTrechoRecuo(t.Texto, minM: 0.0))
                            {
                                recuosBalancoDivisa.Add(valBal);
                                baseAssinatura.Add(string.Format(CultureInfo.InvariantCulture, "rec_bal_div:{0:0.00}", valBal));
                            }
                        }
                    }
                    if (ContemTermoPalavraInteira(t.Texto, termosPergolado, config))
                    {
                        achou = true;
                        if (ContemTermoPalavraInteira(t.Texto, termosSemCobertura, config))
                        {
                            temPergoladoComSemCob = true;
                            baseAssinatura.Add($"perg_ok:{folha}|{vista.VistaId}|{t.ElementoId}|{InventarioFolhas.ResumirTexto(t.Texto, 0)}");
                        }
                        else
                        {
                            temPergoladoSemAviso = true;
                            baseAssinatura.Add($"perg_sem:{folha}|{vista.VistaId}|{t.ElementoId}|{InventarioFolhas.ResumirTexto(t.Texto, 0)}");
                        }
                    }
                    if (ContemTermoPalavraInteira(t.Texto, termosConstrucaoFundos, config))
                    {
                        temConstrucaoFundos = true;
                        achou = true;
                        baseAssinatura.Add($"fundos:{folha}|{vista.VistaId}|{t.ElementoId}|{InventarioFolhas.ResumirTexto(t.Texto, 0)}");
                    }

                    if (achou)
                        locais.Add(Loc(folha, vista.Nome, t.ElementoId, t.PosicaoMm, vista.VistaId, InventarioFolhas.ResumirTexto(t.Texto, 40)));
                }
            }

            // REC-4: mantém sempre 2,60 m e 3,00 m; em Casa sem estudo não manda rodar Viabilidade
            string textoRec4;
            var temEstudoAltura = dados.AlturaEstudoGravadoM.HasValue && dados.AlturaEstudoGravadoM.Value > 0;
            var ehRegimeAte10 = temEstudoAltura && dados.AlturaEstudoGravadoM.Value <= 10.0 + 0.01;
            var rReferenciaFundos = temEstudoAltura && !ehRegimeAte10
                ? Math.Round(0.4 * dados.AlturaEstudoGravadoM.Value / 2.0, 2)
                : 2.60;

            if (temEstudoAltura)
            {
                var h = dados.AlturaEstudoGravadoM.Value;
                if (ehRegimeAte10)
                    textoRec4 = string.Format(Br, "Recuo de fundos (REC-4) — estudo gravado ({0:0.00} m, até 10 m): mínimo de 3,00 m (PD 123, V; no regime de 13 m seria 2,60 m).", h);
                else
                    textoRec4 = string.Format(Br, "Recuo de fundos (REC-4) — estudo gravado ({0:0.00} m): R = 0,4 × {0:0.00} / 2 = {1:0.00} m (PD 124, §1º, a; regime de 13 m: 2,60 m); um analista já pediu 3,00 m; confirme com a prefeitura.", h, rReferenciaFundos);
            }
            else if (dados.TipoProjeto == TipoProjetoLegal.Casa)
            {
                textoRec4 = "Recuo de fundos (REC-4): até 10 m, fundos de 3,00 m (PD 123, V); regime de 13 m, 2,60 m (PD 124, §1º, a), um analista já pediu 3,00 m, confirme com a prefeitura.";
            }
            else
            {
                textoRec4 = "Recuo de fundos (REC-4): sem estudo de viabilidade gravado — rode a Viabilidade para apurar a altura. Até 10 m: fundos de 3,00 m (PD 123, V). Regime de 13 m: R = 0,4 × H / 2 = 2,60 m (PD 124, §1º, a; um analista já pediu 3,00 m; confirme com a prefeitura).";
            }

            var encontrados = new List<string>();
            var possiveis = new List<string>();
            var faltam = new List<string>();

            var partesRecuo = new List<string>();
            string FormatarVals(HashSet<double> set) => string.Join(", ", set.OrderBy(v => v).Select(v => string.Format(Br, "{0:0.00} m", v)));
            if (recuosFrontais.Count > 0) partesRecuo.Add($"frontal: {FormatarVals(recuosFrontais)}");
            if (recuosLaterais.Count > 0) partesRecuo.Add($"lateral: {FormatarVals(recuosLaterais)}");
            if (recuosFundos.Count > 0) partesRecuo.Add($"fundos: {FormatarVals(recuosFundos)}");
            if (recuosSemPos.Count > 0) partesRecuo.Add($"sem posição: {FormatarVals(recuosSemPos)}");
            if (recuosBalancoDivisa.Count > 0) partesRecuo.Add($"balanço até a divisa: {FormatarVals(recuosBalancoDivisa)}");

            if (partesRecuo.Count > 0)
                encontrados.Add($"recuos escritos ({string.Join("; ", partesRecuo)}; REC-1)");
            else if (temRecuo)
                encontrados.Add("textos de recuo (REC-1)");
            else
                faltam.Add("indicação e cotas de recuos (REC-1)");

            // Comparar SÓ o recuo de fundos com REC-4
            foreach (var fVal in recuosFundos.OrderBy(v => v))
            {
                var fTxt = string.Format(Br, "{0:0.00} m", fVal);
                if (ehRegimeAte10)
                {
                    if (fVal < 3.00 - tolDist - 1e-9)
                        faltam.Add($"ATENÇÃO: recuo de fundos ({fTxt}) abaixo do mínimo de 3,00 m para o regime até 10 m (PD 123, V; REC-4)");
                    else
                        encontrados.Add($"recuo de fundos ({fTxt}) atende ao mínimo de 3,00 m (PD 123, V; REC-4)");
                }
                else
                {
                    var rTxt = string.Format(Br, "{0:0.00} m", rReferenciaFundos);
                    if (fVal < rReferenciaFundos - tolDist - 1e-9)
                        faltam.Add($"ATENÇÃO: recuo de fundos ({fTxt}) abaixo de {rTxt} (REC-4)");
                    else if (rReferenciaFundos < 3.00 - tolDist - 1e-9 && fVal < 3.00 - tolDist - 1e-9)
                        possiveis.Add($"recuo de fundos ({fTxt}): atende ao art. 124; um analista já pediu 3,00 m (REC-4)");
                    else
                        encontrados.Add($"recuo de fundos ({fTxt}) atende aos dois ({rTxt} e 3,00 m; REC-4)");
                }
            }

            var divisorBal = cidade?.Balanco?.Divisor > 0 ? cidade.Balanco.Divisor : 20.0;
            var artBal = !string.IsNullOrWhiteSpace(cidade?.Balanco?.Artigo) ? cidade.Balanco.Artigo : "CO 132";
            var limiteBalTxt = dados.BalancoMaximoEstudoGravadoM.HasValue && dados.BalancoMaximoEstudoGravadoM.Value > 0
                ? string.Format(Br, "limite do estudo {0:0.00} m ({1})", dados.BalancoMaximoEstudoGravadoM.Value, artBal)
                : string.Format(Br, "máximo de 1/{0:0} da largura da via ({1})", divisorBal, artBal);
            if (temBalanco) encontrados.Add($"balanço/sacada em balanço ({limiteBalTxt}; BAL-1)");

            if (temPergoladoComSemCob) encontrados.Add("pergolado indicado como \"sem cobertura\" (REC-3)");
            if (temPergoladoSemAviso) faltam.Add("pergolado sem indicação de \"sem cobertura\" no texto (REC-3)");

            if (temConstrucaoFundos) possiveis.Add($"possível construção no recuo de fundos — indicar altura (parecer limitou a {altMaxFundos.ToString("0.00", Br)} m, a confirmar; REC-2)");

            var naoLidosOrd = naoLidos.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
            if (naoLidosOrd.Count > 0)
            {
                faltam.Add($"grupos não lidos ({string.Join(", ", naoLidosOrd.Take(4))})");
                baseAssinatura.AddRange(naoLidosOrd.Select(x => "nl:" + x));
            }

            var lembretes = new List<string>
            {
                textoRec4,
                string.Format(Br, "Construção no recuo de fundos (REC-2): lembrar de indicar a altura (um parecer limitou a {0:0.00} m, a confirmar).", altMaxFundos),
                "Janela voltada para a divisa (JAN-1): lembrar de cotar a distância até o terreno vizinho (Código Civil 1301)."
            };
            if (!temBalanco)
                lembretes.Add($"Balanço (BAL-1): se houver balanço ou sacada em balanço, indicar e cotar dentro do limite ({limiteBalTxt}).");

            baseAssinatura.AddRange(encontrados.Select(x => "enc:" + x));
            baseAssinatura.AddRange(possiveis.Select(x => "poss:" + x));
            baseAssinatura.AddRange(faltam.Select(x => "falta:" + x));

            var txtEnc = encontrados.Count > 0 ? string.Join("; ", encontrados) : "nenhum item localizado";
            var blocoPoss = possiveis.Count > 0 ? $" Possível: {string.Join("; ", possiveis)}." : "";
            var blocoFalta = faltam.Count > 0 ? $" Falta: {string.Join("; ", faltam)}." : "";
            var msg = $"Encontrado: {txtEnc}.{blocoPoss}{blocoFalta} {string.Join(" ", lembretes)}";
            var resumo = naoLidosOrd.Count > 0 && encontrados.Count == 0
                ? "não lido"
                : (encontrados.Count > 0 ? string.Join(", ", encontrados.Take(3)) : "conferir recuos e divisas");

            var regraCartao = new RegraProjetoLegal
            {
                Id = regra.Id,
                Titulo = "Recuos e divisas",
                Prioridade = regra.Prioridade,
                Tipos = regra.Tipos,
                Modo = "P",
                Artigo = regra.Artigo
            };
            return CriarAchado(regraCartao, SituacaoAchado.ConferirAMao, msg, resumo, locais, baseAssinatura: baseAssinatura);
        }

        // B. Alturas e proteções (PED-1, GUA-1, SAC-1, PAR-1, ALT-1): sempre ConferirAMao
        private static AchadoProjetoLegal AvaliarAlturasEProtecoes(
            RegraProjetoLegal regra,
            List<FolhaLida> folhas,
            DadosProjetoLegal dados,
            ConfigProjetoLegal config,
            ToleranciasProjetoLegal tol)
        {
            var cfgAlt = config.AlturasProtecoes ?? new LimitesAlturasProtecoesProjetoLegal();
            var pdMin = cfgAlt.PeDireitoMinM > 0 ? cfgAlt.PeDireitoMinM : 2.50;
            var guaMin = cfgAlt.GuardaCorpoMinM > 0 ? cfgAlt.GuardaCorpoMinM : 1.10;
            var parMin = cfgAlt.ParedeExternaMinM > 0 ? cfgAlt.ParedeExternaMinM : 0.22;
            var parRevMax = cfgAlt.ParedeRevestimentoMaxM > 0 ? cfgAlt.ParedeRevestimentoMaxM : 0.08;
            var ehCasa = dados.TipoProjeto == TipoProjetoLegal.Casa;

            var termosPd = cfgAlt.TermosPeDireito?.Count > 0
                ? cfgAlt.TermosPeDireito
                : new List<string> { "pe-direito", "pe direito", "p.d." };
            var termosGua = cfgAlt.TermosGuardaCorpo?.Count > 0
                ? cfgAlt.TermosGuardaCorpo
                : new List<string> { "guarda-corpo", "guarda corpo" };
            var termosSac = cfgAlt.TermosSacada?.Count > 0
                ? cfgAlt.TermosSacada
                : new List<string> { "sacada", "varanda" };
            var termosDivSac = cfgAlt.TermosDivisoriaSacada?.Count > 0
                ? cfgAlt.TermosDivisoriaSacada
                : new List<string> { "divisoria de sacada", "divisoria da sacada", "divisoria lateral", "parede divisoria", "divisoria" };
            var termosMuroTipo = cfgAlt.TermosMuroNomeTipo?.Count > 0
                ? cfgAlt.TermosMuroNomeTipo
                : new List<string> { "muro", "mureta", "fechamento", "divisa", "gradil" };

            var ativas = folhas.Where(f => !f.Placeholder && !EhCapa(f)).ToList();
            var naoLidos = new List<string>();
            if (ativas.Any(f => !f.Vistas.FoiLido)) naoLidos.Add("vistas");

            var vistas = ativas.Where(f => f.Vistas.FoiLido)
                .SelectMany(f => f.Vistas.Itens.Select(v => (Folha: f.Numero, Vista: v)))
                .ToList();
            var plantas = vistas.Where(x => x.Vista.Tipo == TipoVistaLegal.Planta).ToList();
            var cortes = vistas.Where(x => x.Vista.Tipo == TipoVistaLegal.Corte).ToList();
            var fachadas = vistas.Where(x => x.Vista.Tipo == TipoVistaLegal.Fachada).ToList();

            var locaisSacadaIndicadores = new List<LocalAchado>();
            var locaisGuardaEDiv = new List<LocalAchado>();
            var locaisParedes = new List<LocalAchado>();
            var locaisPeDireito = new List<LocalAchado>();
            var baseAssinatura = new List<string> { $"tipo:{dados.TipoProjeto}" };
            var encontrados = new List<string>();
            var possiveis = new List<string>();
            var faltam = new List<string>();

            // 1. PED-1: nos cortes, texto de pé-direito e cotas >= 2,50 m (tratadas só como possíveis; 1 link por valor diferente em cada corte)
            var textosPdAchados = new List<string>();
            var cotasPdPossiveis = new List<(string Folha, VistaLida Vista, CotaLida Cota, double Val)>();
            var cotasAlturaCortes = new List<double>();
            foreach (var (folha, vista) in cortes)
            {
                if (!vista.Textos.FoiLido) naoLidos.Add($"textos ({folha}/{vista.Nome})");
                if (!vista.Anotacoes.FoiLido) naoLidos.Add($"anotações ({folha}/{vista.Nome})");
                if (!vista.Cotas.FoiLido) naoLidos.Add($"cotas ({folha}/{vista.Nome})");

                var textosCorte = (vista.Textos.FoiLido ? vista.Textos.Itens : Enumerable.Empty<TextoLido>())
                    .Concat(vista.Anotacoes.FoiLido ? vista.Anotacoes.Itens : Enumerable.Empty<TextoLido>());
                foreach (var t in textosCorte)
                {
                    if (string.IsNullOrWhiteSpace(t.Texto)) continue;
                    if (ContemTermoPalavraInteira(t.Texto, termosPd, config))
                    {
                        var resTxt = InventarioFolhas.ResumirTexto(t.Texto, 40);
                        textosPdAchados.Add(resTxt);
                        locaisPeDireito.Add(Loc(folha, vista.Nome, t.ElementoId, t.PosicaoMm, vista.VistaId, resTxt));
                        baseAssinatura.Add($"pd_txt:{folha}|{vista.VistaId}|{t.ElementoId}|{InventarioFolhas.ResumirTexto(t.Texto, 0)}");
                    }
                }

                if (vista.Cotas.FoiLido)
                {
                    foreach (var c in vista.Cotas.Itens)
                    {
                        if (c.EhCotaAltura && c.ValorM.HasValue && c.ValorM.Value > 0)
                            cotasAlturaCortes.Add(c.ValorM.Value);

                        var vals = ExtrairTodosValoresCotas(new[] { c });
                        var validosPd = vals.Where(v => v >= pdMin - (tol?.DistanciaM ?? 0.01) - 1e-9).ToList();
                        if (validosPd.Count > 0)
                        {
                            var menor = validosPd.Min();
                            cotasPdPossiveis.Add((folha, vista, c, menor));
                            baseAssinatura.Add(string.Format(CultureInfo.InvariantCulture, "pd_cota:{0}|{1}|{2}|{3:0.00}", folha, vista.VistaId, c.ElementoId, menor));
                        }
                    }
                }
            }

            foreach (var grpCota in cotasPdPossiveis
                .GroupBy(x => (x.Folha, x.Vista.VistaId, x.Vista.Nome, Val: Math.Round(x.Val, 2)))
                .OrderBy(g => g.Key.Folha, StringComparer.OrdinalIgnoreCase)
                .ThenBy(g => g.Key.Nome, StringComparer.OrdinalIgnoreCase)
                .ThenBy(g => g.Key.Val))
            {
                var itensOrd = grpCota.OrderBy(x => x.Cota.ElementoId, StringComparer.OrdinalIgnoreCase).ToList();
                var prim = itensOrd[0];
                var ids = itensOrd.Select(x => x.Cota.ElementoId).Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).ToList();
                var descCota = itensOrd.Count == 1
                    ? string.Format(Br, "possível PD {0:0.00} m", grpCota.Key.Val)
                    : string.Format(Br, "possível PD {0:0.00} m ({1} cotas)", grpCota.Key.Val, itensOrd.Count);
                locaisPeDireito.Add(new LocalAchado
                {
                    Folha = grpCota.Key.Folha,
                    Vista = grpCota.Key.Nome,
                    VistaId = grpCota.Key.VistaId,
                    ElementoId = ids.FirstOrDefault() ?? "",
                    ElementoIds = ids,
                    Descricao = descCota,
                    PosicaoMm = prim.Cota.PosicaoMm
                });
            }

            if (textosPdAchados.Count > 0)
                possiveis.Add($"pé-direito citado nos cortes ({textosPdAchados.Count} texto(s); conferir mínimo de {pdMin.ToString("0.00", Br)} m; PED-1)");
            if (cotasPdPossiveis.Count > 0)
            {
                var valsPdResumo = string.Join(", ", cotasPdPossiveis.Select(x => string.Format(Br, "{0:0.00} m", x.Val)).Distinct().OrderBy(x => x, StringComparer.OrdinalIgnoreCase).Take(4));
                possiveis.Add($"cotas nos cortes a partir de {pdMin.ToString("0.00", Br)} m ({valsPdResumo}; confirme se são pé-direito; PED-1)");
            }
            if (textosPdAchados.Count == 0 && cotasPdPossiveis.Count == 0)
                faltam.Add($"pé-direito nos cortes (mínimo de {pdMin.ToString("0.00", Br)} m; PED-1)");

            // 2. Sacada, GUA-1 e SAC-1
            var temSacada = false;
            var guaAlturasOk = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var guaAlturasBaixas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var guaSemAltura = false;
            var divSacAlturas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var divSacSemAltura = false;

            foreach (var (folha, vista) in plantas.Concat(cortes).Concat(fachadas))
            {
                if (vista.Tipo == TipoVistaLegal.Planta)
                {
                    if (!vista.Ambientes.FoiLido) naoLidos.Add($"ambientes ({folha}/{vista.Nome})");
                    if (!vista.Textos.FoiLido) naoLidos.Add($"textos ({folha}/{vista.Nome})");
                    if (!vista.Anotacoes.FoiLido) naoLidos.Add($"anotações ({folha}/{vista.Nome})");
                }
                else if (vista.Tipo == TipoVistaLegal.Fachada)
                {
                    if (!vista.Textos.FoiLido) naoLidos.Add($"textos ({folha}/{vista.Nome})");
                    if (!vista.Anotacoes.FoiLido) naoLidos.Add($"anotações ({folha}/{vista.Nome})");
                }

                if (vista.Ambientes.FoiLido)
                {
                    foreach (var a in vista.Ambientes.Itens.Where(a => ContemTermoPalavraInteira(a.Nome, termosSac, config)))
                    {
                        temSacada = true;
                        locaisSacadaIndicadores.Add(Loc(folha, vista.Nome, a.ElementoId, a.PosicaoMm, vista.VistaId, a.Nome));
                        baseAssinatura.Add($"sac_amb:{folha}|{vista.VistaId}|{a.ElementoId}|{a.Nome}");
                    }
                }

                var textosVista = (vista.Textos.FoiLido ? vista.Textos.Itens : Enumerable.Empty<TextoLido>())
                    .Concat(vista.Anotacoes.FoiLido ? vista.Anotacoes.Itens : Enumerable.Empty<TextoLido>());

                foreach (var t in textosVista)
                {
                    if (string.IsNullOrWhiteSpace(t.Texto)) continue;
                    var citouSacada = ContemTermoPalavraInteira(t.Texto, termosSac, config);
                    if (citouSacada)
                    {
                        temSacada = true;
                        locaisSacadaIndicadores.Add(Loc(folha, vista.Nome, t.ElementoId, t.PosicaoMm, vista.VistaId, InventarioFolhas.ResumirTexto(t.Texto, 40)));
                        baseAssinatura.Add($"sac_txt:{folha}|{vista.VistaId}|{t.ElementoId}|{InventarioFolhas.ResumirTexto(t.Texto, 0)}");
                    }

                    if (ContemTermoPalavraInteira(t.Texto, termosGua, config))
                    {
                        var achouAlt = false;
                        foreach (Match m in RegexAlturaTexto.Matches(t.Texto))
                        {
                            var valM = ExtrairAlturaEmMetros(m);
                            if (!valM.HasValue) continue;
                            achouAlt = true;
                            var hTxt = string.Format(Br, "{0:0.00} m", valM.Value);
                            if (valM.Value < guaMin - 1e-4) guaAlturasBaixas.Add(hTxt);
                            else guaAlturasOk.Add(hTxt);
                            baseAssinatura.Add($"gua_h:{folha}|{vista.VistaId}|{t.ElementoId}|{hTxt}");
                        }
                        if (!achouAlt) guaSemAltura = true;
                        locaisGuardaEDiv.Add(Loc(folha, vista.Nome, t.ElementoId, t.PosicaoMm, vista.VistaId, InventarioFolhas.ResumirTexto(t.Texto, 40)));
                        baseAssinatura.Add($"gua_txt:{folha}|{vista.VistaId}|{t.ElementoId}|{InventarioFolhas.ResumirTexto(t.Texto, 0)}");
                    }

                    var ehDivSac = ContemTermoPalavraInteira(t.Texto, termosDivSac, config);
                    if (ehDivSac && (citouSacada || ContemTermoPalavraInteira(t.Texto, new[] { "divisoria de sacada", "divisoria da sacada", "divisoria lateral", "parede divisoria" }, config)))
                    {
                        var achouAlt = false;
                        foreach (Match m in RegexAlturaTexto.Matches(t.Texto))
                        {
                            var valM = ExtrairAlturaEmMetros(m);
                            if (!valM.HasValue) continue;
                            achouAlt = true;
                            var hTxt = string.Format(Br, "{0:0.00} m", valM.Value);
                            divSacAlturas.Add(hTxt);
                            baseAssinatura.Add($"sac_div_h:{folha}|{vista.VistaId}|{t.ElementoId}|{hTxt}");
                        }
                        if (!achouAlt) divSacSemAltura = true;
                        locaisGuardaEDiv.Add(Loc(folha, vista.Nome, t.ElementoId, t.PosicaoMm, vista.VistaId, InventarioFolhas.ResumirTexto(t.Texto, 40)));
                        baseAssinatura.Add($"sac_div_txt:{folha}|{vista.VistaId}|{t.ElementoId}|{InventarioFolhas.ResumirTexto(t.Texto, 0)}");
                    }
                }
            }

            var cobrouGuaOuSac = false;
            if (guaAlturasBaixas.Count > 0)
            {
                cobrouGuaOuSac = true;
                var baixasOrd = string.Join(", ", guaAlturasBaixas.OrderBy(x => x, StringComparer.OrdinalIgnoreCase));
                faltam.Add($"ATENÇÃO: guarda-corpo abaixo de {guaMin.ToString("0.00", Br)} m ({baixasOrd}) — lembrar de somar a mureta e o guarda-corpo sobre ela (NBR 14718; GUA-1)");
            }
            if (guaAlturasOk.Count > 0)
            {
                var okOrd = string.Join(", ", guaAlturasOk.OrderBy(x => x, StringComparer.OrdinalIgnoreCase));
                encontrados.Add($"guarda-corpo indicado ({okOrd}; GUA-1)");
            }
            else if (guaSemAltura)
            {
                cobrouGuaOuSac = true;
                encontrados.Add("menção a guarda-corpo (GUA-1)");
                faltam.Add($"altura do guarda-corpo (mínimo de {guaMin.ToString("0.00", Br)} m, somando mureta e guarda-corpo; GUA-1)");
            }
            else if (temSacada && guaAlturasBaixas.Count == 0)
            {
                cobrouGuaOuSac = true;
                faltam.Add($"guarda-corpo de sacada com altura mínima de {guaMin.ToString("0.00", Br)} m (somar mureta e guarda-corpo; GUA-1)");
            }

            if (divSacAlturas.Count > 0)
            {
                var divOrd = string.Join(", ", divSacAlturas.OrderBy(x => x, StringComparer.OrdinalIgnoreCase));
                encontrados.Add($"divisória de sacada com altura ({divOrd}; SAC-1)");
            }
            else if (divSacSemAltura)
            {
                cobrouGuaOuSac = true;
                encontrados.Add("menção a divisória de sacada (SAC-1)");
                faltam.Add("altura da divisória da sacada voltada para o vizinho (CO 133; CC 1301; SAC-1)");
            }
            else if (temSacada)
            {
                cobrouGuaOuSac = true;
                faltam.Add("divisória de sacada voltada para o vizinho com altura indicada (CO 133; CC 1301; SAC-1)");
            }

            // 3. PAR-1: paredes externas (função Exterior, sem cortina e sem muro pelo nome do tipo)
            // Até 0,08 m: provável revestimento, fora da conta principal e listado à parte; entre >0,08 e <0,22 m: agrupadas por tipo e espessura; 1 link por grupo
            var paredesNaoLidas = false;
            var paredesTodas = new List<(string Folha, VistaLida Vista, ParedeExternaLida Parede)>();
            foreach (var (folha, vista) in plantas)
            {
                if (!vista.ParedesExternas.FoiLido)
                {
                    paredesNaoLidas = true;
                    naoLidos.Add($"paredes externas ({folha}/{vista.Nome})");
                    continue;
                }
                foreach (var p in vista.ParedesExternas.Itens)
                    paredesTodas.Add((folha, vista, p));
            }

            var paredesDedup = DeduplicarMelhorPorElementoId(
                paredesTodas.Where(x => !x.Parede.EhParedeCortina && !ContemTermoPalavraInteira(x.Parede.NomeTipo, termosMuroTipo, config)),
                x => x.Parede.ElementoId,
                x => x.Vista,
                x => x.Parede.MesmoNivelVista);

            foreach (var p in paredesDedup)
                baseAssinatura.Add(string.Format(CultureInfo.InvariantCulture, "par:{0}|{1}|{2}|{3}|{4:0.000}", p.Folha, p.Vista.VistaId, p.Parede.ElementoId, p.Parede.NomeTipo, p.Parede.EspessuraM));

            var paredesRevestimento = paredesDedup
                .Where(x => x.Parede.EspessuraM > 0 && x.Parede.EspessuraM <= parRevMax + 1e-4)
                .ToList();
            var paredesFinas = paredesDedup
                .Where(x => x.Parede.EspessuraM > parRevMax + 1e-4 && x.Parede.EspessuraM < parMin - 1e-4)
                .ToList();
            var paredesGrossas = paredesDedup
                .Where(x => x.Parede.EspessuraM >= parMin - 1e-4)
                .ToList();

            static LocalAchado CriarLinkGrupoParede(List<(string Folha, VistaLida Vista, ParedeExternaLida Parede)> grupo, string rotuloGrupo)
            {
                var melhorVista = grupo
                    .GroupBy(x => (x.Folha, x.Vista.VistaId, x.Vista.Nome))
                    .OrderByDescending(g => g.Count())
                    .ThenBy(g => g.Key.Folha, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(g => g.Key.Nome, StringComparer.OrdinalIgnoreCase)
                    .First();
                var itensVista = melhorVista.OrderBy(x => x.Parede.ElementoId, StringComparer.OrdinalIgnoreCase).ToList();
                var ids = itensVista.Select(x => x.Parede.ElementoId).Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).ToList();
                return new LocalAchado
                {
                    Folha = melhorVista.Key.Folha,
                    Vista = melhorVista.Key.Nome,
                    VistaId = melhorVista.Key.VistaId,
                    ElementoId = ids.FirstOrDefault() ?? "",
                    ElementoIds = ids,
                    Descricao = rotuloGrupo,
                    PosicaoMm = itensVista[0].Parede.PosicaoMm
                };
            }

            if (paredesFinas.Count > 0)
            {
                var gruposFinas = paredesFinas
                    .GroupBy(x => (Esp: Math.Round(x.Parede.EspessuraM, 2), Nome: string.IsNullOrWhiteSpace(x.Parede.NomeTipo) ? "sem tipo" : x.Parede.NomeTipo.Trim()), EqualityComparer<(double Esp, string Nome)>.Default)
                    .OrderBy(g => g.Key.Esp)
                    .ThenBy(g => g.Key.Nome, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                var rotulosFinas = new List<string>();
                foreach (var g in gruposFinas)
                {
                    var rot = string.Format(Br, "{0} de {1:0.00} m ({2})", g.Count(), g.Key.Esp, g.Key.Nome);
                    rotulosFinas.Add(rot);
                    locaisParedes.Add(CriarLinkGrupoParede(g.ToList(), rot));
                }
                encontrados.Add($"paredes externas abaixo de {parMin.ToString("0.00", Br)} m: {string.Join(", ", rotulosFinas)} — lembrar do laudo técnico e da ART do laudo (CO 127, par. único; PAR-1)");
            }
            else if (!paredesNaoLidas && paredesGrossas.Count > 0)
            {
                encontrados.Add($"paredes externas lidas ({paredesGrossas.Count}) com espessura a partir de {parMin.ToString("0.00", Br)} m (PAR-1)");
            }

            if (paredesRevestimento.Count > 0)
            {
                var gruposRev = paredesRevestimento
                    .GroupBy(x => (Esp: Math.Round(x.Parede.EspessuraM, 2), Nome: string.IsNullOrWhiteSpace(x.Parede.NomeTipo) ? "sem tipo" : x.Parede.NomeTipo.Trim()))
                    .OrderBy(g => g.Key.Esp)
                    .ThenBy(g => g.Key.Nome, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                var rotulosRev = new List<string>();
                foreach (var g in gruposRev)
                {
                    var rot = string.Format(Br, "{0} de {1:0.00} m ({2})", g.Count(), g.Key.Esp, g.Key.Nome);
                    rotulosRev.Add(rot);
                    locaisParedes.Add(CriarLinkGrupoParede(g.ToList(), rot + " — revestimento"));
                }
                possiveis.Add($"paredes externas até {parRevMax.ToString("0.00", Br)} m ({string.Join(", ", rotulosRev)}): provável revestimento, não contadas; se o revestimento for modelado separado, somar as camadas (PAR-1)");
            }

            // 4. ALT-1: só em Multifamiliar e Comercial (compara com estudo gravado)
            if (dados.TipoProjeto == TipoProjetoLegal.Multifamiliar || dados.TipoProjeto == TipoProjetoLegal.Comercial)
            {
                var limAlt = dados.AlturaMaximaEstudoGravadoM.HasValue && dados.AlturaMaximaEstudoGravadoM.Value > 0
                    ? dados.AlturaMaximaEstudoGravadoM
                    : (dados.AlturaEstudoGravadoM.HasValue && dados.AlturaEstudoGravadoM.Value > 0 ? dados.AlturaEstudoGravadoM : null);

                if (!limAlt.HasValue)
                {
                    faltam.Add("sem estudo de viabilidade gravado para conferir o limite de altura (ALT-1)");
                    baseAssinatura.Add("alt1:sem_estudo");
                }
                else
                {
                    var detLim = dados.AlturaEstudoGravadoM.HasValue && dados.AlturaMaximaEstudoGravadoM.HasValue && Math.Abs(dados.AlturaMaximaEstudoGravadoM.Value - dados.AlturaEstudoGravadoM.Value) > 0.01
                        ? string.Format(Br, "regime {0:0.00} m, máxima física {1:0.00} m", dados.AlturaEstudoGravadoM.Value, dados.AlturaMaximaEstudoGravadoM.Value)
                        : string.Format(Br, "limite {0:0.00} m", limAlt.Value);
                    baseAssinatura.Add(string.Format(CultureInfo.InvariantCulture, "alt1_lim:{0:0.00}|{1:0.00}", dados.AlturaEstudoGravadoM ?? 0, dados.AlturaMaximaEstudoGravadoM ?? 0));

                    double? altQuadro = null;
                    if (dados.Quadro != null && dados.Quadro.FoiLido && dados.Quadro.Presente && dados.Quadro.EhDoPlugin && !dados.Quadro.QuadroForaDasFolhas)
                        altQuadro = ExtrairPrimeiroNumeroBr(dados.Quadro.ObterValor("altura.exist"));

                    if (altQuadro.HasValue)
                    {
                        baseAssinatura.Add(string.Format(CultureInfo.InvariantCulture, "alt1_quadro:{0:0.00}", altQuadro.Value));
                        var tolDist = tol?.DistanciaM ?? 0.01;
                        if (altQuadro.Value <= limAlt.Value + tolDist + 1e-9)
                            encontrados.Add(string.Format(Br, "altura no quadro ({0:0.00} m) dentro do estudo gravado ({1}; ALT-1)", altQuadro.Value, detLim));
                        else
                            faltam.Add(string.Format(Br, "altura no quadro ({0:0.00} m) acima do estudo gravado ({1}; ALT-1)", altQuadro.Value, detLim));
                    }
                    else if (cotasAlturaCortes.Count > 0)
                    {
                        var maiorCorte = cotasAlturaCortes.Max();
                        baseAssinatura.Add(string.Format(CultureInfo.InvariantCulture, "alt1_corte:{0:0.00}", maiorCorte));
                        possiveis.Add(string.Format(Br, "maior cota de altura nos cortes ({0:0.00} m) frente ao estudo gravado ({1}; ALT-1)", maiorCorte, detLim));
                    }
                    else
                    {
                        faltam.Add($"conferir altura da edificação com o limite do estudo gravado ({detLim}; ALT-1)");
                    }
                }
            }

            var naoLidosOrd = naoLidos.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
            if (naoLidosOrd.Count > 0)
            {
                faltam.Add($"grupos não lidos ({string.Join(", ", naoLidosOrd.Take(4))})");
                baseAssinatura.AddRange(naoLidosOrd.Select(x => "nl:" + x));
            }

            baseAssinatura.Add($"sacada:{temSacada}");
            baseAssinatura.AddRange(encontrados.Select(x => "enc:" + x));
            baseAssinatura.AddRange(possiveis.Select(x => "poss:" + x));
            baseAssinatura.AddRange(faltam.Select(x => "falta:" + x));

            // Ordem dos links: 1. sacada e guarda-corpo, 2. paredes, 3. pé-direito
            var locais = new List<LocalAchado>();
            if (cobrouGuaOuSac) locais.AddRange(locaisSacadaIndicadores);
            locais.AddRange(locaisGuardaEDiv);
            locais.AddRange(locaisParedes);
            locais.AddRange(locaisPeDireito);

            var txtEnc = encontrados.Count > 0 ? string.Join("; ", encontrados) : "nenhum item localizado";
            var blocoPoss = possiveis.Count > 0 ? $" Possível: {string.Join("; ", possiveis)}." : "";
            var blocoFalta = faltam.Count > 0 ? $" Falta: {string.Join("; ", faltam)}." : "";
            var notaCasaFim = ehCasa ? " PED-1 e PAR-1 (recomendação para casa unifamiliar, CO 102)." : "";
            var msg = $"Encontrado: {txtEnc}.{blocoPoss}{blocoFalta}{notaCasaFim}";
            var resumo = naoLidosOrd.Count > 0 && encontrados.Count == 0 && possiveis.Count == 0
                ? "não lido"
                : (encontrados.Count > 0 ? string.Join(", ", encontrados.Take(3)) : (possiveis.Count > 0 ? "itens possíveis" : "conferir alturas e proteções"));

            var regraCartao = new RegraProjetoLegal
            {
                Id = regra.Id,
                Titulo = "Alturas e proteções",
                Prioridade = regra.Prioridade,
                Tipos = regra.Tipos,
                Modo = "P",
                Artigo = regra.Artigo
            };
            return CriarAchado(regraCartao, SituacaoAchado.ConferirAMao, msg, resumo, locais, baseAssinatura: baseAssinatura);
        }

        private sealed class ColetaVagasPlantas
        {
            public int VistasCount { get; set; }
            public List<string> NaoLidos { get; set; } = new List<string>();
            public List<LocalAchado> Locais { get; set; } = new List<LocalAchado>();
            public List<string> BaseAssinatura { get; set; } = new List<string>();
            public int TotalVagasTexto { get; set; }
            public int QtdPcdTexto { get; set; }
            public int QtdSemNumero { get; set; }
            public int QtdSemMedida { get; set; }
            public int QtdIndicacoesGaragemTexto { get; set; }
            public int QtdAmbientesGaragem { get; set; }
            public int TotalFamiliasVaga { get; set; }
            public List<string> MedidasAgrupadas { get; set; } = new List<string>();
            public List<(string Folha, VistaLida Vista, string ElementoId, string Texto, int? Numero, double? CompM, double? LargM, bool EhPcd)> VagasCurtas { get; set; } = new List<(string, VistaLida, string, string, int?, double?, double?, bool)>();
            public List<int> RepetidosMesmaVista { get; set; } = new List<int>();
            public List<int> FaltandoSequencia { get; set; } = new List<int>();
            public int QtdCotas5mProximas { get; set; }
            public bool SemPosicaoCota { get; set; }
        }

        private static ColetaVagasPlantas ColetarVagasPlantas(
            List<FolhaLida> folhas,
            ConfigProjetoLegal config,
            ToleranciasProjetoLegal tol,
            bool incluirCotasProximas)
        {
            var cfgVag = config?.Vagas ?? new LimitesVagasProjetoLegal();
            var compMin = cfgVag.ComprimentoMinM > 0 ? cfgVag.ComprimentoMinM : 5.00;
            var distMaxMm = (tol?.DistanciaCotaProximaM > 0 ? tol.DistanciaCotaProximaM : 5.0) * 1000.0;
            var tolDist = tol?.DistanciaM ?? 0.01;
            var termosVaga = cfgVag.TermosVaga?.Count > 0
                ? cfgVag.TermosVaga
                : new List<string> { "vaga", "estacionamento", "box", "garagem" };

            var folhasValidas = (folhas ?? Enumerable.Empty<FolhaLida>())
                .Where(f => !f.Placeholder && !EhCapa(f))
                .ToList();

            var vistas = folhasValidas
                .Where(f => f.Vistas.FoiLido)
                .SelectMany(f => f.Vistas.Itens
                    .Where(v => v.Tipo == TipoVistaLegal.Situacao || v.Tipo == TipoVistaLegal.Localizacao || v.Tipo == TipoVistaLegal.Planta)
                    .Select(v => (f.Numero, Vista: v)))
                .ToList();

            var coleta = new ColetaVagasPlantas { VistasCount = vistas.Count };
            if (folhasValidas.Any(f => !f.Vistas.FoiLido))
                coleta.NaoLidos.Add("vistas");

            var vagasTextoLidas = new List<(string Folha, VistaLida Vista, string ElementoId, PontoMm Pos, string Texto, int? Numero, double? CompM, double? LargM, bool EhPcd)>();
            var familiasVaga = new List<(string Folha, VistaLida Vista, VagaFamiliaLida Vaga)>();

            foreach (var (folha, vista) in vistas)
            {
                if (!vista.Textos.FoiLido) coleta.NaoLidos.Add($"textos ({folha}/{vista.Nome})");
                if (!vista.Anotacoes.FoiLido) coleta.NaoLidos.Add($"anotações ({folha}/{vista.Nome})");
                if (!vista.Ambientes.FoiLido) coleta.NaoLidos.Add($"ambientes ({folha}/{vista.Nome})");
                if (!vista.Cotas.FoiLido) coleta.NaoLidos.Add($"cotas ({folha}/{vista.Nome})");
                if (!vista.VagasFamilia.FoiLido) coleta.NaoLidos.Add($"famílias de vaga ({folha}/{vista.Nome})");

                var posicoesVaga = new List<PontoMm>();
                void ProcessarTextoOuAnotacao(TextoLido t, string prefixo)
                {
                    if (string.IsNullOrWhiteSpace(t.Texto)) return;
                    if (TextoEhVagaIndividual(t.Texto, config))
                    {
                        var p = InterpretarTextoVaga(t.Texto, config);
                        vagasTextoLidas.Add((folha, vista, t.ElementoId, t.PosicaoMm, t.Texto, p.Numero, p.ComprimentoM, p.LarguraM, p.EhPcd));
                        posicoesVaga.Add(t.PosicaoMm);
                        coleta.Locais.Add(Loc(folha, vista.Nome, t.ElementoId, t.PosicaoMm, vista.VistaId, InventarioFolhas.ResumirTexto(t.Texto, 40)));
                        coleta.BaseAssinatura.Add($"{prefixo}:{folha}|{vista.VistaId}|{t.ElementoId}|{p.Numero}|{p.ComprimentoM:0.00}|{p.LarguraM:0.00}|{p.EhPcd}|{InventarioFolhas.ResumirTexto(t.Texto, 0)}");
                    }
                    else if (TextoIndicaVaga(t.Texto, termosVaga, config))
                    {
                        coleta.QtdIndicacoesGaragemTexto++;
                        posicoesVaga.Add(t.PosicaoMm);
                        coleta.Locais.Add(Loc(folha, vista.Nome, t.ElementoId, t.PosicaoMm, vista.VistaId, InventarioFolhas.ResumirTexto(t.Texto, 40)));
                        coleta.BaseAssinatura.Add($"{prefixo}_gar:{folha}|{vista.VistaId}|{t.ElementoId}|{InventarioFolhas.ResumirTexto(t.Texto, 0)}");
                    }
                }

                if (vista.Textos.FoiLido)
                    foreach (var t in vista.Textos.Itens)
                        ProcessarTextoOuAnotacao(t, "txt");
                if (vista.Anotacoes.FoiLido)
                    foreach (var t in vista.Anotacoes.Itens)
                        ProcessarTextoOuAnotacao(t, "anot");
                if (vista.Ambientes.FoiLido)
                    foreach (var a in vista.Ambientes.Itens.Where(a => TextoIndicaVaga(a.Nome, termosVaga, config)))
                    {
                        coleta.QtdAmbientesGaragem++;
                        posicoesVaga.Add(a.PosicaoMm);
                        coleta.Locais.Add(Loc(folha, vista.Nome, a.ElementoId, a.PosicaoMm, vista.VistaId, a.Nome));
                        coleta.BaseAssinatura.Add($"amb:{folha}|{vista.VistaId}|{a.ElementoId}|{a.Nome}");
                    }
                if (vista.VagasFamilia.FoiLido)
                    foreach (var vf in vista.VagasFamilia.Itens)
                    {
                        familiasVaga.Add((folha, vista, vf));
                        posicoesVaga.Add(vf.PosicaoMm);
                    }

                if (incluirCotasProximas && posicoesVaga.Count > 0 && vista.Cotas.FoiLido)
                {
                    var (proximas, sPos) = EncontrarCotasProximas(
                        posicoesVaga,
                        vista.Cotas.Itens,
                        c => ExtrairTodosValoresCotas(new[] { c }).Any(v => v >= compMin - tolDist - 1e-9),
                        distMaxMm);
                    foreach (var c in proximas)
                    {
                        coleta.QtdCotas5mProximas++;
                        var maiorVal = ExtrairTodosValoresCotas(new[] { c }).Where(v => v >= compMin - tolDist - 1e-9).DefaultIfEmpty(compMin).Min();
                        coleta.Locais.Add(Loc(folha, vista.Nome, c.ElementoId, c.PosicaoMm, vista.VistaId, string.Format(Br, "cota vaga {0:0.00} m", maiorVal)));
                        coleta.BaseAssinatura.Add(string.Format(CultureInfo.InvariantCulture, "cota:{0}|{1}|{2}|{3:0.00}", folha, vista.VistaId, c.ElementoId, maiorVal));
                    }
                    if (sPos) coleta.SemPosicaoCota = true;
                }
            }

            var familiasDedup = DeduplicarMelhorPorElementoId(
                familiasVaga,
                x => x.Vaga.ElementoId,
                x => x.Vista,
                x => x.Vaga.MesmoNivelVista);
            coleta.TotalFamiliasVaga = familiasDedup.Count;
            foreach (var f in familiasDedup)
            {
                coleta.Locais.Add(Loc(f.Folha, f.Vista.Nome, f.Vaga.ElementoId, f.Vaga.PosicaoMm, f.Vista.VistaId, string.IsNullOrWhiteSpace(f.Vaga.Nome) ? "Família de vaga" : f.Vaga.Nome));
                coleta.BaseAssinatura.Add($"fam:{f.Folha}|{f.Vista.VistaId}|{f.Vaga.ElementoId}|{f.Vaga.Nome}");
            }

            // Análise dos textos de vaga individual: deduplica mesma vaga entre vistas/folhas; repetição só quando há 2+ elementos com o mesmo número na MESMA vista
            var numeradas = vagasTextoLidas.Where(v => v.Numero.HasValue).ToList();
            var semNumero = vagasTextoLidas.Where(v => !v.Numero.HasValue).ToList();

            coleta.RepetidosMesmaVista = numeradas
                .GroupBy(v => (v.Folha, v.Vista.VistaId, Num: v.Numero.Value))
                .Where(g => g.Count() > 1)
                .Select(g => g.Key.Num)
                .Distinct()
                .OrderBy(n => n)
                .ToList();

            var vagasNumeradasUnicas = numeradas
                .GroupBy(v => v.Numero.Value)
                .OrderBy(g => g.Key)
                .Select(g =>
                {
                    var melhor = g
                        .OrderByDescending(x => x.CompM.HasValue ? 1 : 0)
                        .ThenByDescending(x => x.Vista.Tipo == TipoVistaLegal.Planta ? 1 : 0)
                        .ThenBy(x => x.Folha, StringComparer.OrdinalIgnoreCase)
                        .ThenBy(x => x.ElementoId, StringComparer.OrdinalIgnoreCase)
                        .First();
                    var ehPcd = g.Any(x => x.EhPcd);
                    return (melhor.Folha, melhor.Vista, melhor.ElementoId, melhor.Texto, Numero: (int?)g.Key, melhor.CompM, melhor.LargM, EhPcd: ehPcd);
                })
                .ToList();

            var semNumeroUnicas = DeduplicarMelhorPorElementoId(
                semNumero,
                x => x.ElementoId,
                x => x.Vista,
                _ => true)
                .Select(x => (x.Folha, x.Vista, x.ElementoId, x.Texto, Numero: (int?)null, x.CompM, x.LargM, x.EhPcd))
                .ToList();

            var todasVagasTextoUnicas = vagasNumeradasUnicas.Concat(semNumeroUnicas).ToList();
            coleta.TotalVagasTexto = todasVagasTextoUnicas.Count;
            coleta.QtdPcdTexto = todasVagasTextoUnicas.Count(v => v.EhPcd);
            coleta.QtdSemNumero = semNumeroUnicas.Count;
            coleta.QtdSemMedida = todasVagasTextoUnicas.Count(v => !v.CompM.HasValue);

            coleta.MedidasAgrupadas = todasVagasTextoUnicas
                .Where(v => v.CompM.HasValue && v.LargM.HasValue)
                .GroupBy(v => (Comp: Math.Round(v.CompM.Value, 2), Larg: Math.Round(v.LargM.Value, 2)))
                .OrderBy(g => g.Key.Comp)
                .ThenBy(g => g.Key.Larg)
                .Select(g => string.Format(Br, "{0} de {1:0.00} × {2:0.00} m", g.Count(), g.Key.Comp, g.Key.Larg))
                .ToList();

            coleta.VagasCurtas = todasVagasTextoUnicas
                .Where(v => v.CompM.HasValue && v.CompM.Value < compMin - tolDist - 1e-9)
                .OrderBy(v => v.Numero ?? int.MaxValue)
                .ThenBy(v => v.CompM.Value)
                .ToList();

            if (vagasNumeradasUnicas.Count > 0)
            {
                var numsSet = vagasNumeradasUnicas.Select(v => v.Numero.Value).ToHashSet();
                var maxNum = numsSet.Max();
                if (maxNum >= 2 && maxNum <= 500)
                {
                    for (var k = 1; k <= maxNum; k++)
                        if (!numsSet.Contains(k)) coleta.FaltandoSequencia.Add(k);
                }
            }

            return coleta;
        }

        // C. Vagas (VAG-1, VAG-3; tipos M e N): sempre ConferirAMao (VAG-2 continua separado)
        private static AchadoProjetoLegal AvaliarVag1(RegraProjetoLegal regra, List<FolhaLida> folhas, ConfigProjetoLegal config, ToleranciasProjetoLegal tol)
        {
            const string LembreteManobra = "Lembrar: sem manobra de veículos sobre o passeio (VAG-3).";
            var cfgVag = config.Vagas ?? new LimitesVagasProjetoLegal();
            var compMin = cfgVag.ComprimentoMinM > 0 ? cfgVag.ComprimentoMinM : 5.00;

            var coleta = ColetarVagasPlantas(folhas, config, tol, incluirCotasProximas: true);

            if (coleta.VistasCount == 0 && coleta.NaoLidos.Count == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, $"Nenhuma planta, situação ou localização encontrada para conferir vagas. {LembreteManobra}", "sem vistas");

            var encontrados = new List<string>();
            var faltam = new List<string>();
            var temAlgumaVaga = coleta.TotalVagasTexto > 0 || coleta.QtdAmbientesGaragem > 0 || coleta.TotalFamiliasVaga > 0;

            if (coleta.TotalVagasTexto > 0)
            {
                var detPcd = coleta.QtdPcdTexto > 0 ? $" ({coleta.QtdPcdTexto} PcD/PNE)" : "";
                encontrados.Add($"{coleta.TotalVagasTexto} vaga(s) em textos{detPcd}");
                if (coleta.MedidasAgrupadas.Count > 0)
                    encontrados.Add($"medidas nos textos: {string.Join("; ", coleta.MedidasAgrupadas)}");
            }
            if (coleta.TotalFamiliasVaga > 0) encontrados.Add($"{coleta.TotalFamiliasVaga} família(s) de vaga");
            if (coleta.QtdAmbientesGaragem > 0) encontrados.Add($"{coleta.QtdAmbientesGaragem} ambiente(s) de estacionamento/garagem");
            if (coleta.QtdIndicacoesGaragemTexto > 0) encontrados.Add($"{coleta.QtdIndicacoesGaragemTexto} indicação(ões) de garagem/estacionamento em textos");

            var compMinTxt = string.Format(Br, "{0:0.00} m", compMin);
            if (coleta.VagasCurtas.Count > 0)
            {
                var descCurtas = string.Join(", ", coleta.VagasCurtas.Take(6).Select(v =>
                    v.Numero.HasValue
                        ? string.Format(Br, "nº {0} ({1:0.00} × {2:0.00} m)", v.Numero.Value, v.CompM.Value, v.LargM.Value)
                        : string.Format(Br, "{0:0.00} × {1:0.00} m", v.CompM.Value, v.LargM.Value)));
                faltam.Add($"{coleta.VagasCurtas.Count} vaga(s) com comprimento menor que {compMinTxt} ({descCurtas}; CO 159; VAG-1)");
            }
            if (coleta.RepetidosMesmaVista.Count > 0)
                faltam.Add($"números repetidos na mesma vista: {string.Join(", ", coleta.RepetidosMesmaVista)}");
            if (coleta.FaltandoSequencia.Count > 0)
                faltam.Add($"números faltando na sequência: {string.Join(", ", coleta.FaltandoSequencia.Take(10))}{(coleta.FaltandoSequencia.Count > 10 ? "…" : "")}");
            if (coleta.QtdSemNumero > 0)
                faltam.Add($"{coleta.QtdSemNumero} texto(s) de vaga sem número");
            if (coleta.TotalVagasTexto > 0 && coleta.QtdSemMedida > 0)
                faltam.Add($"{coleta.QtdSemMedida} vaga(s) sem medida no texto");

            if (coleta.QtdCotas5mProximas > 0)
                encontrados.Add($"cota(s) de {compMinTxt} ou mais próxima(s) ({coleta.QtdCotas5mProximas})");
            else if (temAlgumaVaga && coleta.MedidasAgrupadas.Count == 0)
                faltam.Add(coleta.SemPosicaoCota
                    ? $"não foi possível relacionar cota de {compMinTxt} ou mais por falta de posição (VAG-1)"
                    : $"cota de comprimento mínimo de {compMinTxt} próxima às vagas (CO 159; VAG-1)");
            else if (!temAlgumaVaga)
                faltam.Add($"indicação de vagas (textos, ambientes ou famílias) e cota de {compMinTxt} ou mais (CO 159; VAG-1)");

            var naoLidosOrd = coleta.NaoLidos.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
            if (naoLidosOrd.Count > 0)
            {
                faltam.Add($"grupos não lidos ({string.Join(", ", naoLidosOrd.Take(4))})");
                coleta.BaseAssinatura.AddRange(naoLidosOrd.Select(x => "nl:" + x));
            }

            coleta.BaseAssinatura.Add($"tot_txt:{coleta.TotalVagasTexto}|pcd:{coleta.QtdPcdTexto}|sem_num:{coleta.QtdSemNumero}|sem_med:{coleta.QtdSemMedida}|gar_txt:{coleta.QtdIndicacoesGaragemTexto}");
            coleta.BaseAssinatura.AddRange(coleta.RepetidosMesmaVista.Select(n => $"rep:{n}"));
            coleta.BaseAssinatura.AddRange(coleta.FaltandoSequencia.Select(n => $"seq_falta:{n}"));
            coleta.BaseAssinatura.AddRange(coleta.VagasCurtas.Select(v => string.Format(CultureInfo.InvariantCulture, "curta:{0}|{1:0.00}", v.Numero, v.CompM)));
            coleta.BaseAssinatura.AddRange(encontrados.Select(x => "enc:" + x));
            coleta.BaseAssinatura.AddRange(faltam.Select(x => "falta:" + x));

            var txtEnc = encontrados.Count > 0 ? string.Join("; ", encontrados) : "nenhum item localizado";
            var blocoFalta = faltam.Count > 0 ? $" Falta: {string.Join("; ", faltam)}." : " Conferir à mão.";
            var msg = $"Encontrado: {txtEnc}.{blocoFalta} {LembreteManobra}";
            var resumo = naoLidosOrd.Count > 0 && !temAlgumaVaga && coleta.QtdIndicacoesGaragemTexto == 0
                ? "não lido"
                : (encontrados.Count > 0 ? string.Join(", ", encontrados.Take(3)) : "sem indicação");

            var regraCartao = new RegraProjetoLegal
            {
                Id = regra.Id,
                Titulo = "Vagas",
                Prioridade = regra.Prioridade,
                Tipos = regra.Tipos,
                Modo = "P",
                Artigo = regra.Artigo
            };
            return CriarAchado(regraCartao, SituacaoAchado.ConferirAMao, msg, resumo, coleta.Locais, baseAssinatura: coleta.BaseAssinatura);
        }

        private static List<(string Chave, LocalAchado Local)> DetectarIndicacoesReforma(List<FolhaLida> folhas, DadosProjetoLegal dados, ConfigProjetoLegal config)
        {
            var cfgQ = config?.QuadroUnidades ?? new ConfigQuadroUnidadesProjetoLegal();
            var termosRef = cfgQ.TermosReforma?.Count > 0
                ? cfgQ.TermosReforma
                : new List<string> { "reforma", "a regularizar", "a demolir" };

            var achados = new List<(string Chave, LocalAchado Local)>();
            var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void Tentar(string origem, string texto, LocalAchado loc)
            {
                if (string.IsNullOrWhiteSpace(texto)) return;
                if (!ContemTermoPalavraInteira(texto, termosRef, config)) return;
                var chave = $"{origem}|{InventarioFolhas.ResumirTexto(texto, 0)}";
                if (vistos.Add(chave))
                    achados.Add((chave, loc));
            }

            if (dados != null)
            {
                Tentar("status", dados.StatusProjeto, null);
                foreach (var p in dados.ParametrosProjeto ?? Enumerable.Empty<ParametroInventario>())
                    Tentar($"proj:{p.Nome}", p.Valor, null);
                if (dados.Quadro?.Linhas != null)
                    foreach (var l in dados.Quadro.Linhas)
                        Tentar($"q:{l.Chave}", $"{l.Nome} {l.Valor}", null);
                if (dados.Quadro?.TextosQuadroAntigo != null)
                    foreach (var t in dados.Quadro.TextosQuadroAntigo)
                        Tentar("qant", t, null);
            }

            foreach (var f in (folhas ?? Enumerable.Empty<FolhaLida>()).Where(x => !x.Placeholder))
            {
                Tentar($"folha:{f.Numero}", f.Nome, Loc(f.Numero));
                foreach (var p in f.ParametrosFolha)
                    Tentar($"pf:{f.Numero}:{p.Nome}", p.Valor, Loc(f.Numero));
                if (f.Selos.FoiLido)
                    foreach (var s in f.Selos.Itens)
                    {
                        foreach (var p in s.Parametros) Tentar($"sp:{f.Numero}:{s.ElementoId}:{p.Nome}", p.Valor, Loc(f.Numero, "", s.ElementoId));
                        foreach (var t in s.TextosFixos) Tentar($"st:{f.Numero}:{s.ElementoId}", t, Loc(f.Numero, "", s.ElementoId));
                    }
                if (f.TextosNaFolha.FoiLido)
                    foreach (var t in f.TextosNaFolha.Itens)
                        Tentar($"tf:{f.Numero}:{t.ElementoId}", t.Texto, Loc(f.Numero, "", t.ElementoId, t.PosicaoMm, descricao: InventarioFolhas.ResumirTexto(t.Texto, 40)));
                if (f.Vistas.FoiLido)
                    foreach (var v in f.Vistas.Itens)
                    {
                        if (v.Textos.FoiLido)
                            foreach (var t in v.Textos.Itens)
                                Tentar($"tv:{f.Numero}:{v.VistaId}:{t.ElementoId}", t.Texto, Loc(f.Numero, v.Nome, t.ElementoId, t.PosicaoMm, v.VistaId, InventarioFolhas.ResumirTexto(t.Texto, 40)));
                        if (v.Anotacoes.FoiLido)
                            foreach (var t in v.Anotacoes.Itens)
                                Tentar($"av:{f.Numero}:{v.VistaId}:{t.ElementoId}", t.Texto, Loc(f.Numero, v.Nome, t.ElementoId, t.PosicaoMm, v.VistaId, InventarioFolhas.ResumirTexto(t.Texto, 40)));
                    }
            }

            return achados;
        }

        private static bool ValoresQuadroInteiroOuTracoIguais(string atual, string esperado)
        {
            static string Norm(string s)
            {
                var t = (s ?? "").Trim();
                if (t == "-" || t == "—") return "—";
                if (int.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n))
                    return n.ToString(CultureInfo.InvariantCulture);
                return t;
            }
            return string.Equals(Norm(atual), Norm(esperado), StringComparison.Ordinal);
        }

        // D. Quadro: unidades e vagas (QUA-2 M, QUA-3 N, QUA-4 só se reforma/a regularizar/a demolir)
        private static List<AchadoProjetoLegal> AvaliarQuaUnidadesEVagas(RegraProjetoLegal regra, List<FolhaLida> folhas, DadosProjetoLegal dados, ConfigProjetoLegal config)
        {
            var ehMulti = dados.TipoProjeto == TipoProjetoLegal.Multifamiliar;
            var ehCom = dados.TipoProjeto == TipoProjetoLegal.Comercial;
            var reformaAchados = DetectarIndicacoesReforma(folhas, dados, config);
            var temReforma = reformaAchados.Count > 0;

            if (!ehMulti && !ehCom && !temReforma)
                return new List<AchadoProjetoLegal>();

            var regraCartao = new RegraProjetoLegal
            {
                Id = regra.Id,
                Titulo = "Quadro: unidades e vagas",
                Prioridade = regra.Prioridade,
                Tipos = regra.Tipos,
                Modo = "P",
                Artigo = ""
            };

            var locaisReforma = reformaAchados.Select(r => r.Local).Where(l => l != null).ToList();
            var baseAssinatura = new List<string> { $"tipo:{dados.TipoProjeto}", $"reforma:{temReforma}" };
            foreach (var r in reformaAchados) baseAssinatura.Add("ref:" + r.Chave);

            var exigencias = new List<string>();
            if (ehMulti) exigencias.Add("unidades privativas, unidades PcD e vagas (QUA-2)");
            if (ehCom) exigencias.Add("número de unidades comerciais, área privativa de cada uma e vagas (QUA-3)");
            if (temReforma) exigencias.Add("existente com Habite-se, a regularizar, a demolir, a construir e total coerentes (QUA-4)");

            if (dados.Quadro == null || !dados.Quadro.FoiLido || !dados.Quadro.Presente)
                return Lista(CriarAchado(regraCartao, SituacaoAchado.ConferirAMao,
                    $"Quadro de áreas do plugin não encontrado ou não lido. Conferir no quadro: {string.Join("; ", exigencias)}.",
                    "sem quadro", locaisReforma, baseAssinatura: baseAssinatura));

            if (dados.Quadro.QuadroForaDasFolhas)
                return Lista(CriarAchado(regraCartao, SituacaoAchado.ConferirAMao,
                    $"Quadro de áreas desenhado pelo plugin está fora das folhas PL-. Conferir no quadro: {string.Join("; ", exigencias)}.",
                    "quadro fora das folhas PL-", locaisReforma, baseAssinatura: baseAssinatura));

            var cfgQ = config.QuadroUnidades ?? new ConfigQuadroUnidadesProjetoLegal();
            var linhas = dados.Quadro.Linhas ?? new List<LinhaQuadroLida>();
            var textosLinhas = linhas.Select(l => $"{l.Chave} {l.Nome} {l.Valor}").ToList();
            foreach (var l in linhas)
                baseAssinatura.Add($"linha:{l.Chave}|{l.Nome}|{l.Valor}");

            bool QuadroContem(List<string> termos, params string[] padrao)
            {
                var listaTermos = termos?.Count > 0 ? termos : padrao.ToList();
                return textosLinhas.Any(t => ContemTermoPalavraInteira(t, listaTermos, config));
            }

            var textosOutrosPl = new List<(string Folha, string Vista, string VistaId, TextoLido Item)>();
            foreach (var f in (folhas ?? Enumerable.Empty<FolhaLida>()).Where(x => !x.Placeholder && !EhCapa(x)))
            {
                if (f.TextosNaFolha.FoiLido)
                    foreach (var t in f.TextosNaFolha.Itens)
                        if (!string.IsNullOrWhiteSpace(t.Texto)) textosOutrosPl.Add((f.Numero, "", "", t));
                if (f.Vistas.FoiLido)
                    foreach (var v in f.Vistas.Itens)
                    {
                        if (v.Textos.FoiLido)
                            foreach (var t in v.Textos.Itens)
                                if (!string.IsNullOrWhiteSpace(t.Texto)) textosOutrosPl.Add((f.Numero, v.Nome, v.VistaId, t));
                        if (v.Anotacoes.FoiLido)
                            foreach (var t in v.Anotacoes.Itens)
                                if (!string.IsNullOrWhiteSpace(t.Texto)) textosOutrosPl.Add((f.Numero, v.Nome, v.VistaId, t));
                    }
            }

            // Multifamiliar com quadro do plugin: conferência estruturada (QUA-2), sem citar artigo nem comparar unidades com o desenho
            if (ehMulti)
            {
                var resultadosMulti = new List<AchadoProjetoLegal>();
                var pctPcd = cfgQ.PercentualUnidadesPcdMin > 0 ? cfgQ.PercentualUnidadesPcdMin : 3;
                var fontePcd = !string.IsNullOrWhiteSpace(cfgQ.FonteUnidadesPcdMin) ? cfgQ.FonteUnidadesPcdMin : "critério do escritório";
                var vagPlantas = ColetarVagasPlantas(folhas, config, config?.Tolerancias, incluirCotasProximas: false);

                var baseQua2 = new List<string>
                {
                    $"tipo:{dados.TipoProjeto}",
                    $"salvo:u={dados.UnidadesPrivativas}|upcd={dados.UnidadesPcd}|v={dados.Vagas}|vpcd={dados.VagasPcd}|pct={pctPcd}",
                    $"vag1:txt={vagPlantas.TotalVagasTexto}|fam={vagPlantas.TotalFamiliasVaga}|nl={vagPlantas.NaoLidos.Count > 0}"
                };
                foreach (var l in linhas)
                    baseQua2.Add($"linha:{l.Chave}|{l.Nome}|{l.Valor}");

                string LerValorChave(string chave) =>
                    linhas.FirstOrDefault(l => string.Equals(l.Chave, chave, StringComparison.OrdinalIgnoreCase))?.Valor?.Trim();

                var regraQua2 = new RegraProjetoLegal
                {
                    Id = regra.Id,
                    Titulo = "Quadro: unidades e vagas",
                    Prioridade = regra.Prioridade,
                    Tipos = regra.Tipos,
                    Modo = "A",
                    Artigo = ""
                };

                if (!dados.UnidadesPrivativas.HasValue && !dados.Vagas.HasValue)
                {
                    var locaisOutros = new List<LocalAchado>();
                    var possOutro = new List<string>();
                    var termosUnidPrivM = cfgQ.TermosUnidadesPrivativas?.Count > 0 ? cfgQ.TermosUnidadesPrivativas : new List<string> { "unidade privativa", "unidades privativas", "apartamento", "economia", "uh" };
                    var termosUnidPcdM = cfgQ.TermosUnidadesPcd?.Count > 0 ? cfgQ.TermosUnidadesPcd : new List<string> { "unidade pcd", "unidades pcd", "apartamento pcd", "uh pcd" };
                    var termosVagasM = cfgQ.TermosVagasQuadro?.Count > 0 ? cfgQ.TermosVagasQuadro : new List<string> { "vaga", "estacionamento", "box" };

                    void ProcurarOutro(string rotulo, Func<string, bool> casou)
                    {
                        var ach = textosOutrosPl.Where(x => casou(x.Item.Texto)).ToList();
                        if (ach.Count == 0) return;
                        possOutro.Add($"{rotulo} ({ach.Count} texto(s))");
                        foreach (var x in ach)
                        {
                            locaisOutros.Add(Loc(x.Folha, x.Vista, x.Item.ElementoId, x.Item.PosicaoMm, x.VistaId, InventarioFolhas.ResumirTexto(x.Item.Texto, 40)));
                            baseQua2.Add($"outro:{rotulo}|{x.Folha}|{x.VistaId}|{x.Item.ElementoId}|{InventarioFolhas.ResumirTexto(x.Item.Texto, 0)}");
                        }
                    }

                    ProcurarOutro("unidades privativas", t => ContemTermoPalavraInteira(t, termosUnidPrivM, config));
                    ProcurarOutro("unidades PcD", t => ContemTermoPalavraInteira(t, termosUnidPcdM, config));
                    ProcurarOutro("vagas", t => TextoIndicaVaga(t, termosVagasM, config));

                    var blocoPoss = possOutro.Count > 0 ? $" Possível, em outro texto: {string.Join("; ", possOutro)}." : "";
                    var msgVazio = $"Campos de unidades e vagas não preenchidos. Preencha na janela do Projeto legal e rode \"Atualizar quadro\" para incluir no quadro de áreas.{blocoPoss}";
                    baseQua2.Add("estado:sem_campos");
                    resultadosMulti.Add(CriarAchado(regraQua2, SituacaoAchado.ConferirAMao, msgVazio, "campos não preenchidos", locaisOutros, baseAssinatura: baseQua2));
                }
                else
                {
                    var divergencias = new List<string>();
                    var pcdManuais = new List<string>();
                    var unidadesPcdManualNoQuadro = false;

                    void ConferirLinha(string rotulo, string chave, string esperado)
                    {
                        var atual = LerValorChave(chave);
                        if (atual == null)
                            divergencias.Add($"{rotulo}: salvo {esperado}, ausente no quadro");
                        else if (!ValoresQuadroInteiroOuTracoIguais(atual, esperado))
                            divergencias.Add($"{rotulo}: salvo {esperado}, no quadro {atual}");
                    }

                    void ConferirLinhaPcd(string rotulo, string chave, int? valorSalvo, Action aoManual = null)
                    {
                        var esperado = valorSalvo.HasValue ? valorSalvo.Value.ToString(CultureInfo.InvariantCulture) : "—";
                        var atual = LerValorChave(chave);
                        if (atual == null)
                        {
                            divergencias.Add($"{rotulo}: salvo {esperado}, ausente no quadro");
                            return;
                        }
                        if (ValoresQuadroInteiroOuTracoIguais(atual, esperado))
                            return;

                        // Se o campo está vazio na janela e foi digitado à mão no quadro, "Atualizar quadro" manteria o valor manual: orientar a preencher na janela e salvar.
                        if (!valorSalvo.HasValue && !string.IsNullOrWhiteSpace(atual) && atual != "—" && atual != "-")
                        {
                            pcdManuais.Add($"{rotulo} foi escrito à mão no quadro ({atual}), mas está vazio na janela. Preencha o campo na janela e salve.");
                            aoManual?.Invoke();
                            return;
                        }

                        divergencias.Add($"{rotulo}: salvo {esperado}, no quadro {atual}");
                    }

                    if (dados.UnidadesPrivativas.HasValue)
                    {
                        var pcdMin = QuadroAreas.CalcularUnidadesPcdMinimo(dados.UnidadesPrivativas.Value, pctPcd);
                        ConferirLinha("Unidades privativas", "unidades.privativas", dados.UnidadesPrivativas.Value.ToString(CultureInfo.InvariantCulture));
                        ConferirLinha("Unidades PcD mínimo", "unidades.pcd.min", pcdMin.ToString(CultureInfo.InvariantCulture));
                        ConferirLinhaPcd("Unidades PcD", "unidades.pcd.exist", dados.UnidadesPcd, () => unidadesPcdManualNoQuadro = true);
                    }

                    if (dados.Vagas.HasValue)
                    {
                        ConferirLinha("Vagas", "vagas.total", dados.Vagas.Value.ToString(CultureInfo.InvariantCulture));
                        ConferirLinhaPcd("Vagas PcD", "vagas.pcd", dados.VagasPcd);
                    }

                    if (divergencias.Count > 0)
                    {
                        baseQua2.AddRange(divergencias.Select(d => "div:" + d));
                        var msgCorr = $"Quadro de áreas diferente dos dados salvos: {string.Join("; ", divergencias)}. Rode \"Atualizar quadro\" para atualizar o quadro.";
                        resultadosMulti.Add(CriarAchado(regraQua2, SituacaoAchado.Corrigir, msgCorr, string.Join("; ", divergencias), baseAssinatura: baseQua2));
                    }
                    else
                    {
                        var pendencias = new List<string>();
                        pendencias.AddRange(pcdManuais);

                        if (!dados.UnidadesPrivativas.HasValue)
                            pendencias.Add("Preencha \"Unidades privativas\" e \"Unidades PcD\" na janela do Projeto legal e rode \"Atualizar quadro\".");
                        else
                        {
                            var pcdMin = QuadroAreas.CalcularUnidadesPcdMinimo(dados.UnidadesPrivativas.Value, pctPcd);
                            if (!dados.UnidadesPcd.HasValue)
                            {
                                if (!unidadesPcdManualNoQuadro)
                                    pendencias.Add($"\"Unidades PcD\" não preenchido (mínimo de {pcdMin} para {dados.UnidadesPrivativas.Value} privativas — {pctPcd} % arredondado para cima, {fontePcd}; confirme a regra com a prefeitura e atualize o quadro).");
                            }
                            else if (dados.UnidadesPcd.Value < pcdMin)
                                pendencias.Add($"Unidades PcD abaixo do mínimo: {dados.UnidadesPcd.Value} existente(s) para {dados.UnidadesPrivativas.Value} privativas (mínimo de {pcdMin}, correspondente a {pctPcd} % arredondado para cima — {fontePcd}; confirme a regra com a prefeitura).");
                        }

                        if (!dados.Vagas.HasValue)
                            pendencias.Add("Preencha \"Vagas\" (e \"Vagas PcD\", se houver) na janela do Projeto legal e rode \"Atualizar quadro\".");
                        else
                        {
                            if (vagPlantas.TotalVagasTexto > 0 && vagPlantas.TotalVagasTexto != dados.Vagas.Value)
                                pendencias.Add($"Vagas no quadro ({dados.Vagas.Value}) diferem das contadas nas plantas pelo VAG-1 ({vagPlantas.TotalVagasTexto} em textos).");
                            if (vagPlantas.TotalFamiliasVaga > 0 && vagPlantas.TotalFamiliasVaga != dados.Vagas.Value)
                                pendencias.Add($"Vagas no quadro ({dados.Vagas.Value}) diferem das contadas nas plantas pelo VAG-1 ({vagPlantas.TotalFamiliasVaga} família(s) de vaga).");
                        }

                        var partesValores = new List<string>();
                        if (dados.UnidadesPrivativas.HasValue)
                        {
                            var pcdMin = QuadroAreas.CalcularUnidadesPcdMinimo(dados.UnidadesPrivativas.Value, pctPcd);
                            var pcdExistTxt = dados.UnidadesPcd.HasValue ? dados.UnidadesPcd.Value.ToString(CultureInfo.InvariantCulture) : "—";
                            partesValores.Add($"{dados.UnidadesPrivativas.Value} unidades privativas (PcD mínimo {pcdMin}, existente {pcdExistTxt})");
                        }
                        if (dados.Vagas.HasValue)
                        {
                            var vagPcdTxt = dados.VagasPcd.HasValue ? dados.VagasPcd.Value.ToString(CultureInfo.InvariantCulture) : "—";
                            partesValores.Add($"{dados.Vagas.Value} vagas (PcD: {vagPcdTxt})");
                        }
                        var resumoVal = string.Join("; ", partesValores);

                        if (pendencias.Count > 0)
                        {
                            baseQua2.AddRange(pendencias.Select(p => "pend:" + p));
                            var msgPend = string.Join(" ", pendencias);
                            resultadosMulti.Add(CriarAchado(regraQua2, SituacaoAchado.ConferirAMao, msgPend, resumoVal, baseAssinatura: baseQua2));
                        }
                        else
                        {
                            baseQua2.Add("ok:" + resumoVal);
                            var notaVag = (vagPlantas.TotalVagasTexto > 0 || vagPlantas.TotalFamiliasVaga > 0)
                                ? $" Contagem de vagas nas plantas (VAG-1) coerente ({dados.Vagas.Value})."
                                : "";
                            var msgOk = $"Quadro coerente com os dados salvos: {resumoVal}.{notaVag}";
                            resultadosMulti.Add(CriarAchado(regraQua2, SituacaoAchado.Ok, msgOk, resumoVal, baseAssinatura: baseQua2));
                        }
                    }
                }

                if (temReforma)
                {
                    var regraQua4 = new RegraProjetoLegal
                    {
                        Id = "QUA-4",
                        Titulo = "Quadro: reforma",
                        Prioridade = regra.Prioridade,
                        Tipos = regra.Tipos,
                        Modo = "P",
                        Artigo = "parecer"
                    };
                    var itensRef = new (string Rotulo, List<string> Termos, string[] Padrao)[]
                    {
                        ("existente com Habite-se", cfgQ.TermosHabitese, new[] { "existente", "habite-se", "habite se" }),
                        ("a regularizar", cfgQ.TermosRegularizar, new[] { "a regularizar", "regularizar" }),
                        ("a demolir", cfgQ.TermosDemolir, new[] { "a demolir", "demolir" }),
                        ("a construir", cfgQ.TermosConstruir, new[] { "a construir", "construir", "ampliacao" })
                    };
                    var refAchados = new List<string>();
                    var refFaltam = new List<string>();
                    foreach (var it in itensRef)
                    {
                        if (QuadroContem(it.Termos, it.Padrao)) refAchados.Add(it.Rotulo);
                        else refFaltam.Add(it.Rotulo);
                    }
                    var encRef = new List<string> { "indicação de reforma/regularização/demolição no projeto (QUA-4)" };
                    if (refAchados.Count > 0) encRef.Add($"no quadro: {string.Join(", ", refAchados)} (QUA-4)");
                    var faltaRef = refFaltam.Count > 0
                        ? $" Falta: conferir no quadro de reforma: {string.Join(", ", refFaltam)} e total coerente (QUA-4)."
                        : " Conferir à mão os totais de reforma no quadro.";
                    var baseRef = new List<string>(baseAssinatura);
                    baseRef.AddRange(encRef.Select(x => "enc:" + x));
                    baseRef.AddRange(refFaltam.Select(x => "falta:" + x));
                    resultadosMulti.Add(CriarAchado(regraQua4, SituacaoAchado.ConferirAMao,
                        $"Encontrado: {string.Join("; ", encRef)}.{faltaRef}",
                        string.Join(", ", encRef.Take(2)),
                        locaisReforma,
                        baseAssinatura: baseRef));
                }

                return resultadosMulti;
            }

            // Comercial (QUA-3) e Casa com reforma (QUA-4) continuam como estão
            var locais = new List<LocalAchado>(locaisReforma);
            var encontrados = new List<string>();
            var possiveisOutroTexto = new List<string>();
            var faltam = new List<string>();
            var faltouAlgoUnidadesOuVagasNoQuadro = false;

            var termosUnidCom = cfgQ.TermosUnidadesComerciais?.Count > 0 ? cfgQ.TermosUnidadesComerciais : new List<string> { "unidade comercial", "unidades comerciais", "sala comercial", "loja", "area privativa" };
            var termosVagasQ = cfgQ.TermosVagasQuadro?.Count > 0 ? cfgQ.TermosVagasQuadro : new List<string> { "vaga", "estacionamento", "box" };

            bool ProcurarEmOutrosTextos(string rotulo, Func<string, bool> casou)
            {
                var achadosTxt = textosOutrosPl.Where(x => casou(x.Item.Texto)).ToList();
                if (achadosTxt.Count == 0) return false;
                possiveisOutroTexto.Add($"{rotulo} ({achadosTxt.Count} texto(s))");
                foreach (var x in achadosTxt)
                {
                    locais.Add(Loc(x.Folha, x.Vista, x.Item.ElementoId, x.Item.PosicaoMm, x.VistaId, InventarioFolhas.ResumirTexto(x.Item.Texto, 40)));
                    baseAssinatura.Add($"outro:{rotulo}|{x.Folha}|{x.VistaId}|{x.Item.ElementoId}|{InventarioFolhas.ResumirTexto(x.Item.Texto, 0)}");
                }
                return true;
            }

            if (ehCom)
            {
                if (QuadroContem(cfgQ.TermosUnidadesComerciais, "unidade comercial", "unidades comerciais", "sala comercial", "loja", "area privativa"))
                    encontrados.Add("unidades comerciais/área privativa no quadro (QUA-3)");
                else
                {
                    faltouAlgoUnidadesOuVagasNoQuadro = true;
                    ProcurarEmOutrosTextos("unidades comerciais/área privativa", t => ContemTermoPalavraInteira(t, termosUnidCom, config));
                    faltam.Add("número de unidades comerciais e área privativa de cada uma no quadro (QUA-3)");
                }

                if (QuadroContem(cfgQ.TermosVagasQuadro, "vaga", "estacionamento", "box"))
                    encontrados.Add("vagas no quadro (QUA-3)");
                else
                {
                    faltouAlgoUnidadesOuVagasNoQuadro = true;
                    ProcurarEmOutrosTextos("vagas", t => TextoIndicaVaga(t, termosVagasQ, config));
                    faltam.Add("vagas no quadro (QUA-3)");
                }
            }

            if (temReforma)
            {
                encontrados.Add("indicação de reforma/regularização/demolição no projeto (QUA-4)");
                var itensRef = new (string Rotulo, List<string> Termos, string[] Padrao)[]
                {
                    ("existente com Habite-se", cfgQ.TermosHabitese, new[] { "existente", "habite-se", "habite se" }),
                    ("a regularizar", cfgQ.TermosRegularizar, new[] { "a regularizar", "regularizar" }),
                    ("a demolir", cfgQ.TermosDemolir, new[] { "a demolir", "demolir" }),
                    ("a construir", cfgQ.TermosConstruir, new[] { "a construir", "construir", "ampliacao" })
                };
                var refAchados = new List<string>();
                var refFaltam = new List<string>();
                foreach (var it in itensRef)
                {
                    if (QuadroContem(it.Termos, it.Padrao)) refAchados.Add(it.Rotulo);
                    else refFaltam.Add(it.Rotulo);
                }
                if (refAchados.Count > 0) encontrados.Add($"no quadro: {string.Join(", ", refAchados)} (QUA-4)");
                if (refFaltam.Count > 0) faltam.Add($"conferir no quadro de reforma: {string.Join(", ", refFaltam)} e total coerente (QUA-4)");
            }

            baseAssinatura.AddRange(encontrados.Select(x => "enc:" + x));
            baseAssinatura.AddRange(possiveisOutroTexto.Select(x => "poss_outro:" + x));
            baseAssinatura.AddRange(faltam.Select(x => "falta:" + x));

            var notaQuadroPlugin = faltouAlgoUnidadesOuVagasNoQuadro
                ? " O quadro de áreas atual do plugin ainda não tem linhas de unidades e vagas."
                : "";
            var blocoPossOutro = possiveisOutroTexto.Count > 0
                ? $" Possível, em outro texto: {string.Join("; ", possiveisOutroTexto)}."
                : "";
            var txtEnc = encontrados.Count > 0 ? string.Join("; ", encontrados) : "nenhum item localizado no quadro";
            var blocoFalta = faltam.Count > 0 ? $" Falta: {string.Join("; ", faltam)}." : " Conferir à mão os totais no quadro.";
            var msg = $"Encontrado: {txtEnc}.{notaQuadroPlugin}{blocoPossOutro}{blocoFalta}";
            var resumo = encontrados.Count > 0 ? string.Join(", ", encontrados.Take(3)) : "conferir quadro";

            return Lista(CriarAchado(regraCartao, SituacaoAchado.ConferirAMao, msg, resumo, locais, baseAssinatura: baseAssinatura));
        }

        // E. Acessibilidade (ACE-1, ACE-2, ACE-3, ACE-4 e SAN-1 em Comercial): sempre ConferirAMao
        private static AchadoProjetoLegal AvaliarAcessibilidade(RegraProjetoLegal regra, List<FolhaLida> folhas, DadosProjetoLegal dados, ConfigProjetoLegal config)
        {
            var vistas = folhas.Where(f => !f.Placeholder && !EhCapa(f) && f.Vistas.FoiLido)
                .SelectMany(f => f.Vistas.Itens
                    .Where(v => v.Tipo == TipoVistaLegal.Planta || v.Tipo == TipoVistaLegal.Situacao || v.Tipo == TipoVistaLegal.Localizacao)
                    .Select(v => (f.Numero, Vista: v)))
                .ToList();

            var naoLidos = new List<string>();
            if (folhas.Where(f => !f.Placeholder && !EhCapa(f)).Any(f => !f.Vistas.FoiLido))
                naoLidos.Add("vistas");

            var locais = new List<LocalAchado>();
            var baseAssinatura = new List<string> { $"tipo:{dados.TipoProjeto}" };
            var termosAcesso = new List<string> { "acesso acessivel", "rota acessivel", "rampa acessivel", "rampa de acesso", "acessibilidade" };
            var termosWcPcd = new List<string> { "wc pcd", "bwc pcd", "sanitario pcd", "banheiro pcd" };
            var termosCirc = new List<string> { "corredor", "circulacao", "hall", "elevador" };
            var termosUnidPcd = new List<string> { "unidade pcd", "apartamento pcd", "apto pcd", "uh pcd" };
            var termosSanitario = new List<string> { "sanitario", "banheiro", "bwc", "lavabo", "wc" };

            var temAcesso = false;
            var temWcPcd = false;
            var temCirc = false;
            var temUnidPcd = false;
            var sanitariosComercialIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var (folha, vista) in vistas)
            {
                if (vista.Tipo == TipoVistaLegal.Planta)
                {
                    if (!vista.Ambientes.FoiLido) naoLidos.Add($"ambientes ({folha}/{vista.Nome})");
                    if (!vista.Textos.FoiLido) naoLidos.Add($"textos ({folha}/{vista.Nome})");
                    if (!vista.Anotacoes.FoiLido) naoLidos.Add($"anotações ({folha}/{vista.Nome})");
                }

                void VerificarItem(string origem, string texto, string elemId, PontoMm pos, string desc, bool ehAmbiente)
                {
                    if (string.IsNullOrWhiteSpace(texto)) return;
                    var achou = false;
                    if (ContemTermoPalavraInteira(texto, termosAcesso, config)) { temAcesso = true; achou = true; }
                    if (vista.Tipo == TipoVistaLegal.Planta && ContemTermoPalavraInteira(texto, termosWcPcd, config)) { temWcPcd = true; achou = true; }
                    if (vista.Tipo == TipoVistaLegal.Planta && ContemTermoPalavraInteira(texto, termosCirc, config)) { temCirc = true; achou = true; }
                    if (vista.Tipo == TipoVistaLegal.Planta && dados.TipoProjeto == TipoProjetoLegal.Multifamiliar && ContemTermoPalavraInteira(texto, termosUnidPcd, config))
                    {
                        temUnidPcd = true;
                        achou = true;
                    }
                    if (vista.Tipo == TipoVistaLegal.Planta && dados.TipoProjeto == TipoProjetoLegal.Comercial && ContemTermoPalavraInteira(texto, termosSanitario, config))
                    {
                        var chaveSan = !string.IsNullOrWhiteSpace(elemId) ? elemId : $"{folha}|{vista.VistaId}|{origem}|{texto}";
                        if (ehAmbiente || sanitariosComercialIds.Count == 0 || !string.IsNullOrWhiteSpace(elemId))
                            sanitariosComercialIds.Add(chaveSan);
                        achou = true;
                    }
                    if (achou)
                    {
                        locais.Add(Loc(folha, vista.Nome, elemId, pos, vista.VistaId, desc));
                        baseAssinatura.Add($"{origem}:{folha}|{vista.VistaId}|{elemId}|{InventarioFolhas.ResumirTexto(texto, 0)}");
                    }
                }

                if (vista.Ambientes.FoiLido)
                    foreach (var a in vista.Ambientes.Itens)
                        VerificarItem("amb", a.Nome, a.ElementoId, a.PosicaoMm, a.Nome, ehAmbiente: true);
                if (vista.Textos.FoiLido)
                    foreach (var t in vista.Textos.Itens)
                        VerificarItem("txt", t.Texto, t.ElementoId, t.PosicaoMm, InventarioFolhas.ResumirTexto(t.Texto, 30), ehAmbiente: false);
                if (vista.Anotacoes.FoiLido)
                    foreach (var t in vista.Anotacoes.Itens)
                        VerificarItem("anot", t.Texto, t.ElementoId, t.PosicaoMm, InventarioFolhas.ResumirTexto(t.Texto, 30), ehAmbiente: false);
            }

            var encontrados = new List<string>();
            var faltam = new List<string>();

            if (temAcesso) encontrados.Add("acesso/rota acessível (ACE-1)");
            else faltam.Add("acesso acessível até as áreas comuns ou de atendimento (NBR 9050; ACE-1)");

            if (temWcPcd) encontrados.Add("WC/sanitário PcD (ACE-2)");
            else faltam.Add("WC PcD com giro de 1,50 m sem louças dentro (ACE-2)");

            if (temCirc) encontrados.Add("corredor/circulação/elevador (ACE-3)");
            else faltam.Add("corredor de uso comum com mínimo de 1,20 m e 1,50 m em frente ao elevador (ACE-3)");

            if (dados.TipoProjeto == TipoProjetoLegal.Multifamiliar)
            {
                if (temUnidPcd) encontrados.Add("unidade(s) PcD (ACE-4)");
                else faltam.Add("unidades PcD identificadas e com mobiliário (ACE-4)");
            }

            if (dados.TipoProjeto == TipoProjetoLegal.Comercial)
            {
                if (sanitariosComercialIds.Count > 0)
                    encontrados.Add($"{sanitariosComercialIds.Count} sanitário(s) localizado(s) — conferir número mínimo pelo uso e área (CO 223; SAN-1)");
                else
                    faltam.Add("número de sanitários conforme o uso e área (CO 223; SAN-1)");
            }

            var naoLidosOrd = naoLidos.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
            if (naoLidosOrd.Count > 0)
            {
                faltam.Add($"grupos não lidos ({string.Join(", ", naoLidosOrd.Take(4))})");
                baseAssinatura.AddRange(naoLidosOrd.Select(x => "nl:" + x));
            }

            var lembretes = new List<string>
            {
                "acesso acessível até áreas comuns/atendimento (ACE-1)",
                "WC PcD com giro de 1,50 m sem louças dentro (ACE-2)",
                "corredor de uso comum com mínimo de 1,20 m e 1,50 m em frente ao elevador (ACE-3)"
            };
            if (dados.TipoProjeto == TipoProjetoLegal.Multifamiliar)
                lembretes.Add("unidades PcD identificadas e com mobiliário (ACE-4)");
            if (dados.TipoProjeto == TipoProjetoLegal.Comercial)
                lembretes.Add("número de sanitários conforme CO 223 (SAN-1)");

            baseAssinatura.AddRange(encontrados.Select(x => "enc:" + x));
            baseAssinatura.AddRange(faltam.Select(x => "falta:" + x));

            var txtEnc = encontrados.Count > 0 ? string.Join("; ", encontrados) : "nenhum item localizado";
            var blocoFalta = faltam.Count > 0 ? $" Falta: {string.Join("; ", faltam)}." : "";
            var msg = $"Encontrado: {txtEnc}.{blocoFalta} Conferir à mão: {string.Join("; ", lembretes)}.";

            var regraCartao = new RegraProjetoLegal
            {
                Id = regra.Id,
                Titulo = "Acessibilidade",
                Prioridade = regra.Prioridade,
                Tipos = regra.Tipos,
                Modo = "P",
                Artigo = "NBR 9050; CO 223; parecer",
                ConferidoNaLei = false
            };

            return CriarAchado(regraCartao, SituacaoAchado.ConferirAMao,
                msg,
                naoLidosOrd.Count > 0 && locais.Count == 0 ? "não lido" : $"{locais.Count} referência(s) encontrada(s)",
                locais, baseAssinatura: baseAssinatura);
        }

        // F. Lembretes finais (FOT-1 e ESQ-2): sempre ConferirAMao (sem calcular nem citar fração em ESQ-2)
        private static AchadoProjetoLegal AvaliarLembretesFinais(RegraProjetoLegal regra, List<FolhaLida> folhas, DadosProjetoLegal dados, ConfigProjetoLegal config)
        {
            var cfgLf = config.LembretesFinais ?? new ConfigLembretesFinaisProjetoLegal();
            var termosFoto = cfgLf.TermosLevantamentoFotografico?.Count > 0
                ? cfgLf.TermosLevantamentoFotografico
                : new List<string> { "levantamento fotografico", "registro fotografico", "fotos do entorno", "fotos do imovel", "fotografia", "foto" };

            var ativas = folhas.Where(f => !f.Placeholder).ToList();
            var naoLidos = new List<string>();
            var locais = new List<LocalAchado>();
            var baseAssinatura = new List<string> { $"tipo:{dados.TipoProjeto}" };
            var qtdImagens = 0;
            var qtdTextosFoto = 0;

            foreach (var f in ativas)
            {
                if (!f.VinculosNaFolha.FoiLido) naoLidos.Add($"vínculos/imagens ({f.Numero})");
                else
                {
                    foreach (var img in f.VinculosNaFolha.Itens.Where(v => string.Equals(v.Tipo, "Imagem", StringComparison.OrdinalIgnoreCase)))
                    {
                        qtdImagens++;
                        locais.Add(Loc(f.Numero, "", img.ElementoId, img.PosicaoMm, descricao: $"Imagem: {img.Nome}"));
                        baseAssinatura.Add($"img_f:{f.Numero}|{img.ElementoId}|{img.Nome}");
                    }
                }

                if (!f.TextosNaFolha.FoiLido) naoLidos.Add($"textos ({f.Numero})");
                else
                {
                    foreach (var t in f.TextosNaFolha.Itens.Where(t => ContemTermoPalavraInteira(t.Texto, termosFoto, config)))
                    {
                        qtdTextosFoto++;
                        locais.Add(Loc(f.Numero, "", t.ElementoId, t.PosicaoMm, descricao: InventarioFolhas.ResumirTexto(t.Texto, 40)));
                        baseAssinatura.Add($"txt_f:{f.Numero}|{t.ElementoId}|{InventarioFolhas.ResumirTexto(t.Texto, 0)}");
                    }
                }

                if (!f.Vistas.FoiLido) naoLidos.Add($"vistas ({f.Numero})");
                else
                {
                    foreach (var v in f.Vistas.Itens)
                    {
                        if (v.Vinculos.FoiLido)
                        {
                            foreach (var img in v.Vinculos.Itens.Where(vl => string.Equals(vl.Tipo, "Imagem", StringComparison.OrdinalIgnoreCase)))
                            {
                                qtdImagens++;
                                locais.Add(Loc(f.Numero, v.Nome, img.ElementoId, img.PosicaoMm, v.VistaId, $"Imagem: {img.Nome}"));
                                baseAssinatura.Add($"img_v:{f.Numero}|{v.VistaId}|{img.ElementoId}|{img.Nome}");
                            }
                        }
                        if (v.Textos.FoiLido)
                        {
                            foreach (var t in v.Textos.Itens.Where(t => ContemTermoPalavraInteira(t.Texto, termosFoto, config)))
                            {
                                qtdTextosFoto++;
                                locais.Add(Loc(f.Numero, v.Nome, t.ElementoId, t.PosicaoMm, v.VistaId, InventarioFolhas.ResumirTexto(t.Texto, 40)));
                                baseAssinatura.Add($"txt_v:{f.Numero}|{v.VistaId}|{t.ElementoId}|{InventarioFolhas.ResumirTexto(t.Texto, 0)}");
                            }
                        }
                        if (v.Anotacoes.FoiLido)
                        {
                            foreach (var t in v.Anotacoes.Itens.Where(t => ContemTermoPalavraInteira(t.Texto, termosFoto, config)))
                            {
                                qtdTextosFoto++;
                                locais.Add(Loc(f.Numero, v.Nome, t.ElementoId, t.PosicaoMm, v.VistaId, InventarioFolhas.ResumirTexto(t.Texto, 40)));
                                baseAssinatura.Add($"anot_v:{f.Numero}|{v.VistaId}|{t.ElementoId}|{InventarioFolhas.ResumirTexto(t.Texto, 0)}");
                            }
                        }
                    }
                }
            }

            var encontrados = new List<string>();
            var faltam = new List<string>();
            if (qtdImagens > 0) encontrados.Add($"{qtdImagens} imagem(ns) nas folhas PL- (FOT-1)");
            if (qtdTextosFoto > 0) encontrados.Add($"{qtdTextosFoto} texto(s) de levantamento fotográfico (FOT-1)");
            if (qtdImagens == 0 && qtdTextosFoto == 0)
                faltam.Add("levantamento fotográfico do imóvel e do entorno na folha ou como anexo (FOT-1)");

            var naoLidosOrd = naoLidos.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
            if (naoLidosOrd.Count > 0)
            {
                faltam.Add($"grupos não lidos ({string.Join(", ", naoLidosOrd.Take(4))})");
                baseAssinatura.AddRange(naoLidosOrd.Select(x => "nl:" + x));
            }

            var recCasa = dados.TipoProjeto == TipoProjetoLegal.Casa ? " (recomendação para casa unifamiliar, CO 102)" : "";
            var lembreteEsq2 = $"Conferir iluminação e ventilação mínimas por ambiente conforme o Código de Obras (ESQ-2){recCasa}.";

            baseAssinatura.AddRange(encontrados.Select(x => "enc:" + x));
            baseAssinatura.AddRange(faltam.Select(x => "falta:" + x));

            var txtEnc = encontrados.Count > 0 ? string.Join("; ", encontrados) : "nenhum item fotográfico localizado";
            var blocoFalta = faltam.Count > 0 ? $" Falta: {string.Join("; ", faltam)}." : "";
            var msg = $"Encontrado: {txtEnc}.{blocoFalta} {lembreteEsq2}";
            var resumo = naoLidosOrd.Count > 0 && encontrados.Count == 0
                ? "não lido"
                : (encontrados.Count > 0 ? string.Join(", ", encontrados) : "sem levantamento fotográfico");

            var regraCartao = new RegraProjetoLegal
            {
                Id = regra.Id,
                Titulo = "Lembretes finais",
                Prioridade = regra.Prioridade,
                Tipos = regra.Tipos,
                Modo = "P",
                Artigo = regra.Artigo
            };
            return CriarAchado(regraCartao, SituacaoAchado.ConferirAMao, msg, resumo, locais, baseAssinatura: baseAssinatura);
        }

        // G. FOL-3: comparar título/conteúdo do selo com os tipos de vista da folha (ignora capa; sem diferença = NaoSeAplica; campo não encontrado dito 1 vez)
        private static AchadoProjetoLegal AvaliarFol3(RegraProjetoLegal regra, List<FolhaLida> folhas, ConfigProjetoLegal config)
        {
            var ativas = folhas.Where(f => !f.Placeholder && !EhCapa(f)).ToList();
            if (ativas.Count == 0)
                return CriarAchado(regra, SituacaoAchado.NaoSeAplica, "Nenhuma folha PL- (além da capa) para conferir conteúdo do selo.", "0 folhas");

            var cfgCs = config.ConteudoSelo ?? new ConfigConteudoSeloProjetoLegal();
            var nomesParam = cfgCs.NomesParametroConteudo?.Count > 0
                ? cfgCs.NomesParametroConteudo
                : new List<string> { "conteudo", "titulo", "assunto", "nome da folha", "sheet name", "descricao", "desenho" };
            var termosPorTipo = new (TipoVistaLegal Tipo, string Rotulo, List<string> Termos)[]
            {
                (TipoVistaLegal.Situacao, "situação", cfgCs.TermosSituacao?.Count > 0 ? cfgCs.TermosSituacao : new List<string> { "situacao" }),
                (TipoVistaLegal.Localizacao, "localização", cfgCs.TermosLocalizacao?.Count > 0 ? cfgCs.TermosLocalizacao : new List<string> { "localizacao", "implantacao" }),
                (TipoVistaLegal.Planta, "planta", cfgCs.TermosPlanta?.Count > 0 ? cfgCs.TermosPlanta : new List<string> { "planta", "terreo", "pavimento", "pav." }),
                (TipoVistaLegal.Cobertura, "cobertura", cfgCs.TermosCobertura?.Count > 0 ? cfgCs.TermosCobertura : new List<string> { "cobertura", "telhado" }),
                (TipoVistaLegal.Corte, "corte", cfgCs.TermosCorte?.Count > 0 ? cfgCs.TermosCorte : new List<string> { "corte", "secao" }),
                (TipoVistaLegal.Fachada, "fachada", cfgCs.TermosFachada?.Count > 0 ? cfgCs.TermosFachada : new List<string> { "fachada", "elevacao" })
            };
            var tiposConsiderados = new HashSet<TipoVistaLegal>(termosPorTipo.Select(x => x.Tipo));

            static bool EhNomeFolhaGenerico(string s)
            {
                var n = NormalizarTexto(s).Trim();
                return n.Length == 0 || n == "sem nome" || n == "unnamed" || n == "folha" || n == "sheet" || n == "prancha";
            }

            bool EhParametroConteudo(string nomeParam)
            {
                var n = NormalizarTexto(nomeParam);
                if (n.Length == 0) return false;
                if (n.Contains("numero") || n.Contains("escala") || n.Contains("status") || n.Contains("endereco")
                    || n.Contains("proprietario") || n.Contains("data") || n.Contains("revisao") || n.Contains("projeto")
                    || n.Contains("cliente") || n.Contains("autor") || n.Contains("responsavel"))
                    return false;
                return nomesParam.Any(p => n.Contains(NormalizarTexto(p)));
            }

            var diferencas = new List<string>();
            var locaisDif = new List<LocalAchado>();
            var naoLidas = new List<string>();
            var algumCampoAusente = false;
            var baseAssinatura = new List<string>();

            foreach (var f in ativas)
            {
                if (!f.Vistas.FoiLido || !f.Selos.FoiLido)
                {
                    naoLidas.Add(f.Numero);
                    baseAssinatura.Add($"nl:{f.Numero}");
                    continue;
                }

                var tiposNaFolha = f.Vistas.Itens
                    .Where(v => tiposConsiderados.Contains(v.Tipo))
                    .Select(v => v.Tipo)
                    .Distinct()
                    .ToHashSet();

                if (tiposNaFolha.Count == 0)
                    continue;

                var textosConteudo = new List<string>();
                foreach (var s in f.Selos.Itens)
                    foreach (var p in s.Parametros.Where(p => !p.Vazio && EhParametroConteudo(p.Nome)))
                        textosConteudo.Add(p.Valor);
                foreach (var p in f.ParametrosFolha.Where(p => !p.Vazio && EhParametroConteudo(p.Nome)))
                    textosConteudo.Add(p.Valor);
                if (!EhNomeFolhaGenerico(f.Nome))
                    textosConteudo.Add(f.Nome);

                if (textosConteudo.Count == 0)
                {
                    algumCampoAusente = true;
                    baseAssinatura.Add($"sem_campo:{f.Numero}");
                    continue;
                }

                var conteudoTexto = string.Join(" ", textosConteudo);
                var conteudoParaPlanta = Regex.Replace(
                    NormalizarTexto(conteudoTexto),
                    @"(?<![\p{L}\p{N}])plantas?\s+(?:de\s+)?(?:situacao|localizacao|cobertura)(?![\p{L}\p{N}])",
                    " ");

                var tiposNoSelo = new HashSet<TipoVistaLegal>();
                foreach (var (tipo, _, termos) in termosPorTipo)
                {
                    var textoBusca = tipo == TipoVistaLegal.Planta ? conteudoParaPlanta : conteudoTexto;
                    if (ContemTermoPalavraInteira(textoBusca, termos, config))
                        tiposNoSelo.Add(tipo);
                }

                var faltamNoSelo = termosPorTipo.Where(x => tiposNaFolha.Contains(x.Tipo) && !tiposNoSelo.Contains(x.Tipo)).Select(x => x.Rotulo).ToList();
                var extrasNoSelo = termosPorTipo.Where(x => tiposNoSelo.Contains(x.Tipo) && !tiposNaFolha.Contains(x.Tipo)).Select(x => x.Rotulo).ToList();

                baseAssinatura.Add($"folha:{f.Numero}|{InventarioFolhas.ResumirTexto(conteudoTexto, 0)}|{string.Join(",", tiposNaFolha.OrderBy(t => t))}");

                if (faltamNoSelo.Count > 0 || extrasNoSelo.Count > 0)
                {
                    var partes = new List<string>();
                    if (faltamNoSelo.Count > 0) partes.Add($"vista(s) sem menção no selo: {string.Join(", ", faltamNoSelo)}");
                    if (extrasNoSelo.Count > 0) partes.Add($"citado no selo sem vista: {string.Join(", ", extrasNoSelo)}");
                    diferencas.Add($"{f.Numero} ({string.Join("; ", partes)})");
                    locaisDif.Add(Loc(f.Numero, descricao: InventarioFolhas.ResumirTexto(conteudoTexto, 40)));
                }
            }

            if (diferencas.Count == 0 && naoLidas.Count == 0 && !algumCampoAusente)
                return CriarAchado(regra, SituacaoAchado.NaoSeAplica,
                    "Sem diferença entre o título/conteúdo do selo e os tipos de vista das folhas.",
                    "sem diferença", baseAssinatura: baseAssinatura);

            var blocos = new List<string>();
            if (diferencas.Count > 0)
                blocos.Add($"Diferenças entre conteúdo do selo e vistas: {string.Join("; ", diferencas)}.");
            if (algumCampoAusente)
                blocos.Add("Campo de título/conteúdo do selo não encontrado.");
            if (naoLidas.Count > 0)
                blocos.Add($"Vistas ou selo não puderam ser lidos em: {string.Join(", ", naoLidas.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))}.");

            var resumo = diferencas.Count > 0
                ? $"{diferencas.Count} folha(s) com diferença"
                : (naoLidas.Count > 0 ? "não lido" : "campo de conteúdo não encontrado");

            return CriarAchado(regra, SituacaoAchado.ConferirAMao, string.Join(" ", blocos), resumo, locaisDif, baseAssinatura: baseAssinatura);
        }

        // --- Helpers ---

        public static List<GrupoLocalVista> AgruparLocaisPorVista(IEnumerable<LocalAchado> locais)
        {
            var ordem = new List<string>();
            var grupos = new Dictionary<string, GrupoLocalVista>(StringComparer.OrdinalIgnoreCase);
            if (locais == null) return new List<GrupoLocalVista>();

            foreach (var l in locais)
            {
                if (l == null) continue;
                var folha = l.Folha ?? "";
                var vista = l.Vista ?? "";
                var vistaId = l.VistaId ?? "";
                var chave = $"{folha}|{vista}|{vistaId}";
                if (!grupos.TryGetValue(chave, out var g))
                {
                    g = new GrupoLocalVista { Folha = folha, Vista = vista, VistaId = vistaId, Quantidade = 0 };
                    grupos[chave] = g;
                    ordem.Add(chave);
                }
                g.Quantidade++;
            }

            return ordem.Select(k => grupos[k]).ToList();
        }

        public static int PontuacaoVistaParaElemento(VistaLida vista, bool mesmoNivelElemento)
        {
            if (vista == null) return 0;
            var pts = 0;
            if (vista.Tipo != TipoVistaLegal.Cobertura) pts += 100;
            if (mesmoNivelElemento) pts += 10;
            if (vista.Tipo == TipoVistaLegal.Planta) pts += 2;
            return pts;
        }

        public static T EscolherMelhorVistaParaElemento<T>(IEnumerable<T> ocorrencias, Func<T, VistaLida> obterVista, Func<T, bool> obterMesmoNivel) =>
            ocorrencias.OrderByDescending(o => PontuacaoVistaParaElemento(obterVista(o), obterMesmoNivel(o))).First();

        private static List<T> DeduplicarMelhorPorElementoId<T>(
            IEnumerable<T> itens,
            Func<T, string> obterId,
            Func<T, VistaLida> obterVista,
            Func<T, bool> obterMesmoNivel)
        {
            var res = new List<T>();
            var porId = new Dictionary<string, List<T>>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in itens)
            {
                var id = obterId(item);
                if (string.IsNullOrWhiteSpace(id))
                {
                    res.Add(item);
                    continue;
                }
                var k = id.Trim();
                if (!porId.TryGetValue(k, out var lista))
                {
                    lista = new List<T>();
                    porId[k] = lista;
                }
                lista.Add(item);
            }
            foreach (var grupo in porId.Values)
                res.Add(EscolherMelhorVistaParaElemento(grupo, obterVista, obterMesmoNivel));
            return res;
        }

        private static string DescreverEsquadriaCurta(EsquadriaLida e)
        {
            var cod = string.IsNullOrWhiteSpace(e.Codigo) ? (e.EhPorta ? "Porta" : "Janela") : e.Codigo;
            if (e.LarguraM.HasValue && e.AlturaM.HasValue)
                return string.Format(Br, "{0} ({1:0.00}×{2:0.00})", cod, e.LarguraM.Value, e.AlturaM.Value);
            return cod;
        }

        private static (List<(string Origem, string Valor)> Textos, List<(string Origem, string Valor)> Parametros) ColetarFontesCpfCnpj(
            FolhaLida f,
            DadosProjetoLegal dados)
        {
            var textos = new List<(string Origem, string Valor)>();
            var parametros = new List<(string Origem, string Valor)>();

            bool IgnorarParam(string nome)
            {
                var n = NormalizarTexto(nome);
                return n == "id" || n.Contains("elemento") || n.Contains("guid")
                    || n.Contains("caminho") || n.Contains("path") || n.Contains("arquivo") || n.Contains("file")
                    || n.Contains("data") || n.Contains("date") || n.Contains("emissao") || n.Contains("revisao");
            }

            if (f.Selos.FoiLido)
            {
                foreach (var s in f.Selos.Itens)
                {
                    foreach (var t in s.TextosFixos)
                        if (!string.IsNullOrWhiteSpace(t)) textos.Add(("texto fixo do selo", t));
                    foreach (var p in s.Parametros.Where(x => !x.Vazio && !IgnorarParam(x.Nome)))
                        parametros.Add(($"parâmetro \"{p.Nome}\"", p.Valor));
                }
            }
            if (f.TextosNaFolha.FoiLido)
            {
                foreach (var t in f.TextosNaFolha.Itens)
                    if (!string.IsNullOrWhiteSpace(t.Texto)) textos.Add(("texto da folha", t.Texto));
            }
            foreach (var p in f.ParametrosFolha.Where(x => !x.Vazio && !IgnorarParam(x.Nome)))
                parametros.Add(($"parâmetro \"{p.Nome}\"", p.Valor));
            foreach (var p in dados.ParametrosProjeto.Where(x => !x.Vazio && !IgnorarParam(x.Nome)))
                parametros.Add(($"parâmetro \"{p.Nome}\"", p.Valor));

            return (textos, parametros);
        }

        private static readonly Regex RegexCpfCnpjValido = new Regex(
            @"(?:\b\d{3}\.\d{3}\.\d{3}-\d{2}\b|\b\d{2}\.\d{3}\.\d{3}/\d{4}-\d{2}\b|\b\d{11}\b|\b\d{14}\b)",
            RegexOptions.Compiled);

        private static string ProcurarOutroDocumentoProprietario(FolhaLida f, DadosProjetoLegal dados, string digInf)
        {
            bool EhCampoProprietario(string nomeParam)
            {
                var n = NormalizarTexto(nomeParam);
                if (n.Contains("responsavel") || n.Contains("autor") || n.Contains("crea") || n.Contains("cau") || n.Contains("empresa") || n.Contains("escritorio"))
                    return false;
                return n.Contains("proprietario") || n.Contains("owner") || n.Contains("cliente") || n.Contains("cpf") || n.Contains("cnpj") || n.Contains("documento");
            }

            var candidatos = new List<string>();
            if (f.Selos.FoiLido)
            {
                foreach (var s in f.Selos.Itens)
                {
                    candidatos.AddRange(s.Parametros.Where(p => !p.Vazio && EhCampoProprietario(p.Nome)).Select(p => p.Valor));
                    foreach (var t in s.TextosFixos)
                    {
                        var tn = NormalizarTexto(t);
                        if ((tn.Contains("proprietario") || tn.Contains("cliente")) && !tn.Contains("responsavel"))
                            candidatos.Add(t);
                    }
                }
            }
            candidatos.AddRange(f.ParametrosFolha.Where(p => !p.Vazio && EhCampoProprietario(p.Nome)).Select(p => p.Valor));
            candidatos.AddRange(dados.ParametrosProjeto.Where(p => !p.Vazio && EhCampoProprietario(p.Nome)).Select(p => p.Valor));

            foreach (var c in candidatos)
            {
                foreach (Match m in RegexCpfCnpjValido.Matches(c ?? ""))
                {
                    var dig = SomenteDigitos(m.Value);
                    if ((dig.Length == 11 || dig.Length == 14) && dig != digInf)
                        return dig;
                }
            }
            return null;
        }

        private static string UltimosDoisDigitos(string dig) =>
            !string.IsNullOrEmpty(dig) && dig.Length >= 2 ? dig.Substring(dig.Length - 2) : "";

        private static int? ExtrairNumeroFolha(string numeroFolha)
        {
            if (string.IsNullOrWhiteSpace(numeroFolha)) return null;
            var compacto = Compactar(numeroFolha);
            if (!compacto.StartsWith("PL-", StringComparison.OrdinalIgnoreCase)) return null;
            var resto = compacto.Substring(3);
            var digitos = new string(resto.TakeWhile(char.IsDigit).ToArray());
            return int.TryParse(digitos, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : (int?)null;
        }

        private static int? ExtrairTotalFolhasSelo(FolhaLida f)
        {
            var fontes = new List<(string NomeParam, string Valor)>();
            if (f.Selos.FoiLido)
            {
                foreach (var s in f.Selos.Itens)
                {
                    fontes.AddRange(s.Parametros.Where(p => !p.Vazio).Select(p => (p.Nome ?? "", p.Valor ?? "")));
                    fontes.AddRange(s.TextosFixos.Select(t => ("", t ?? "")));
                }
            }
            fontes.AddRange(f.ParametrosFolha.Where(p => !p.Vazio).Select(p => (p.Nome ?? "", p.Valor ?? "")));

            foreach (var (nomeParam, valor) in fontes)
            {
                var nomeNorm = NormalizarTexto(nomeParam);
                if (nomeNorm.Contains("total") && (nomeNorm.Contains("folha") || nomeNorm.Contains("prancha")))
                {
                    if (int.TryParse(valor.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var totParam) && totParam > 0 && totParam < 200)
                        return totParam;
                }

                if (TentarLerDataPtBr(valor, out _) || EhDataPadraoAmericano(valor)) continue;
                var m = RegexTotalFolhasInteiro.Match(valor);
                if (m.Success
                    && int.TryParse(m.Groups[1].Value, out var atual)
                    && int.TryParse(m.Groups[2].Value, out var total)
                    && atual >= 1 && total >= atual && total < 200)
                {
                    return total;
                }
            }
            return null;
        }

        private static List<int> ExtrairEscalas(string texto)
        {
            var lista = new List<int>();
            if (string.IsNullOrWhiteSpace(texto)) return lista;
            foreach (Match m in RegexEscalaNumero.Matches(texto))
            {
                if (int.TryParse(m.Groups[1].Value, out var esc) && esc > 0)
                    lista.Add(esc);
            }
            return lista;
        }

        private static string ObterRevisaoEfetiva(FolhaLida f)
        {
            if (!string.IsNullOrWhiteSpace(f.RevisaoAtual)) return f.RevisaoAtual.Trim();
            var ult = f.Revisoes?.OrderBy(r => r.Sequencia).LastOrDefault();
            return ult?.Numero?.Trim() ?? "";
        }

        private static List<string> ColetarTextosSelo(FolhaLida f, DadosProjetoLegal dados, bool ehEndereco)
        {
            var lista = new List<string>();
            bool NomeParamCompativel(string nome)
            {
                var n = NormalizarTexto(nome);
                if (ehEndereco)
                    return n.Contains("endereco") || n.Contains("logradouro") || n.Contains("address") || n.Contains("rua") || n.Contains("avenida") || n.Contains("local") || n.Contains("obra");
                return n.Contains("proprietario") || n.Contains("owner") || n.Contains("cliente") || n.Contains("cpf") || n.Contains("cnpj") || n.Contains("documento");
            }

            if (f.Selos.FoiLido)
            {
                foreach (var s in f.Selos.Itens)
                {
                    lista.AddRange(s.Parametros.Where(p => !p.Vazio && NomeParamCompativel(p.Nome)).Select(p => p.Valor));
                    lista.AddRange(s.TextosFixos.Where(t => !string.IsNullOrWhiteSpace(t)));
                }
            }
            lista.AddRange(f.ParametrosFolha.Where(p => !p.Vazio && NomeParamCompativel(p.Nome)).Select(p => p.Valor));
            lista.AddRange(dados.ParametrosProjeto.Where(p => !p.Vazio && NomeParamCompativel(p.Nome)).Select(p => p.Valor));
            return lista;
        }

        private static bool TentarLerDataPtBr(string texto, out DateTime data)
        {
            data = default;
            if (string.IsNullOrWhiteSpace(texto)) return false;
            var s = texto.Trim();
            string[] formatos = { "dd/MM/yyyy", "d/M/yyyy", "dd/MM/yy", "d/M/yy", "yyyy-MM-dd", "dd-MM-yyyy" };
            return DateTime.TryParseExact(s, formatos, Br, DateTimeStyles.None, out data);
        }

        private static bool EhDataPadraoAmericano(string texto)
        {
            if (string.IsNullOrWhiteSpace(texto)) return false;
            var m = RegexDataUs.Match(texto);
            if (!m.Success) return false;
            if (!int.TryParse(m.Groups[1].Value, out var mes) || !int.TryParse(m.Groups[2].Value, out var dia))
                return false;
            return mes >= 1 && mes <= 12 && dia >= 13 && dia <= 31;
        }

        public static double? ExtrairPrimeiroNumeroBr(string texto)
        {
            if (string.IsNullOrWhiteSpace(texto)) return null;
            var m = RegexNumeroBr.Match(texto);
            if (!m.Success) return null;
            return double.TryParse(m.Value, NumberStyles.Number, Br, out var v) ? v : (double?)null;
        }

        private static (double? Percentual, double? AreaM2) ExtrairPercentualEArea(string texto)
        {
            if (string.IsNullOrWhiteSpace(texto)) return (null, null);
            var matches = RegexNumeroBr.Matches(texto);
            if (matches.Count == 0) return (null, null);
            double? pct = null;
            double? area = null;
            if (texto.Contains("%") && matches.Count >= 1 && double.TryParse(matches[0].Value, NumberStyles.Number, Br, out var p))
                pct = p;
            if ((texto.Contains("m²", StringComparison.OrdinalIgnoreCase) || texto.Contains("m2", StringComparison.OrdinalIgnoreCase)) && matches.Count >= 2
                && double.TryParse(matches[1].Value, NumberStyles.Number, Br, out var a))
                area = a;
            return (pct, area);
        }

        private static string Compactar(string s) =>
            string.IsNullOrEmpty(s) ? "" : new string(s.Where(c => !char.IsWhiteSpace(c)).ToArray());

        private static string SomenteDigitos(string s) =>
            string.IsNullOrEmpty(s) ? "" : new string(s.Where(char.IsDigit).ToArray());

        private static string TerminacaoDocumento(string doc)
        {
            var dig = SomenteDigitos(doc);
            return dig.Length >= 2 ? $"terminado em {dig.Substring(dig.Length - 2)}" : "";
        }

        private static string MascararDocumento(string doc)
        {
            var term = TerminacaoDocumento(doc);
            return string.IsNullOrEmpty(term) ? "CPF/CNPJ" : $"CPF/CNPJ {term}";
        }

        public static string NormalizarTexto(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "";
            var norm = s.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(norm.Length);
            foreach (var c in norm)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                    sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString().Normalize(NormalizationForm.FormC);
        }

        public static TipoVistaLegal ClassificarVista(string tituloNaFolha, string nomeVista, string viewTypeNome)
        {
            var texto = NormalizarTexto($"{tituloNaFolha} {nomeVista}");
            if (texto.Contains("situacao")) return TipoVistaLegal.Situacao;
            if (texto.Contains("localizacao")) return TipoVistaLegal.Localizacao;
            if (texto.Contains("cobertura")) return TipoVistaLegal.Cobertura;

            var vt = (viewTypeNome ?? "").Trim();
            if (string.Equals(vt, "FloorPlan", StringComparison.OrdinalIgnoreCase)
                || string.Equals(vt, "AreaPlan", StringComparison.OrdinalIgnoreCase)
                || string.Equals(vt, "CeilingPlan", StringComparison.OrdinalIgnoreCase)
                || string.Equals(vt, "EngineeringPlan", StringComparison.OrdinalIgnoreCase))
                return TipoVistaLegal.Planta;
            if (string.Equals(vt, "Section", StringComparison.OrdinalIgnoreCase)) return TipoVistaLegal.Corte;
            if (string.Equals(vt, "Elevation", StringComparison.OrdinalIgnoreCase)) return TipoVistaLegal.Fachada;
            if (string.Equals(vt, "Legend", StringComparison.OrdinalIgnoreCase)) return TipoVistaLegal.Legenda;
            return TipoVistaLegal.Outro;
        }

        private static readonly Regex RegexDimEsquadria = new Regex(
            @"(?<l>\d+(?:[.,]\d+)?)\s*[xX×]\s*(?<h>\d+(?:[.,]\d+)?)(?:\s*/\s*(?<p>\d+(?:[.,]\d+)?))?",
            RegexOptions.Compiled);

        private static readonly Regex RegexCodigoEsquadria = new Regex(
            @"(?<cod>[PJpj]\s*\d+[A-Za-z]?)",
            RegexOptions.Compiled);

        public static (bool TemDimensoes, double? LarguraM, double? AlturaM, double? PeitorilM, string Codigo) InterpretarTextoIdentificadorEsquadria(string texto)
        {
            if (string.IsNullOrWhiteSpace(texto))
                return (false, null, null, null, "");

            var mCod = RegexCodigoEsquadria.Match(texto);
            var codigo = mCod.Success ? Compactar(mCod.Groups["cod"].Value).ToUpperInvariant() : "";

            var mDim = RegexDimEsquadria.Match(texto);
            if (!mDim.Success)
                return (false, null, null, null, codigo);

            var larg = ExtrairPrimeiroNumeroBr(mDim.Groups["l"].Value);
            var alt = ExtrairPrimeiroNumeroBr(mDim.Groups["h"].Value);
            var peit = mDim.Groups["p"].Success ? ExtrairPrimeiroNumeroBr(mDim.Groups["p"].Value) : null;

            // Converte cm para m quando >= 10 (ex.: "80,00x210,00" -> 0,80 x 2,10; peitoril "0,90" já está em m, "90" -> 0,90)
            double? ParaMetros(double? v, bool peitoril = false)
            {
                if (!v.HasValue) return null;
                if (peitoril) return v.Value >= 20 ? v.Value / 100.0 : v.Value;
                return v.Value >= 10 ? v.Value / 100.0 : v.Value;
            }

            return (larg.HasValue && alt.HasValue, ParaMetros(larg), ParaMetros(alt), ParaMetros(peit, peitoril: true), codigo);
        }

        public static double? CalcularTotalCadeia(IEnumerable<double> segmentosM)
        {
            if (segmentosM == null) return null;
            var lista = segmentosM.Where(v => v > 0).ToList();
            return lista.Count > 0 ? lista.Sum() : (double?)null;
        }

        public static (bool EhPermeavel, bool NaoComputavel) ClassificarAmbientePermeavel(string nomeAmbiente, ConfigProjetoLegal config)
        {
            if (string.IsNullOrWhiteSpace(nomeAmbiente)) return (false, false);
            var norm = NormalizarTexto(nomeAmbiente);
            var naoComp = norm.Contains("nao computavel") || norm.Contains("nao-computavel");
            var termos = new List<string> { "permeavel" };
            if (config?.Sinonimos != null && config.Sinonimos.TryGetValue("permeavel", out var sin))
                termos.AddRange(sin);
            var ehPerm = termos.Any(t => !string.IsNullOrWhiteSpace(t) && norm.Contains(NormalizarTexto(t)));
            return (ehPerm, naoComp);
        }

        private static readonly string[] TermosQuadroAntigo =
        {
            "taxa de ocupacao",
            "indices urbanisticos",
            "indice de aproveitamento",
            "quadro de areas"
        };

        public static bool EhQuadroAntigoPorTextos(IEnumerable<string> textos)
        {
            if (textos == null) return false;
            var encontrados = new HashSet<string>(StringComparer.Ordinal);
            foreach (var raw in textos)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                var norm = NormalizarTexto(raw);
                foreach (var termo in TermosQuadroAntigo)
                {
                    if (norm.Contains(termo))
                    {
                        if (termo == "quadro de areas") return true;
                        encontrados.Add(termo);
                    }
                }
            }
            return encontrados.Count >= 2;
        }
    }
}
