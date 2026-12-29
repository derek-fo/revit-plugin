using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Prancheta.Regras
{
    /// <summary>Motor puro do Passo 1A: analisa folhas lidas contra regras em JSON, sem depender do Revit.</summary>
    public static class AnaliseProjetoLegal
    {
        private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
        private static readonly Regex RegexNumeroBr = new Regex(@"-?(?:\d{1,3}(?:\.\d{3})+|\d+)(?:,\d+)?", RegexOptions.Compiled);
        private static readonly Regex RegexNomeInternoVista = new Regex(@"^(?:PL\s*[-_]\s*)?N\d+\s*[-_]", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex RegexTotalFolhas = new Regex(@"\b\d+\s*/\s*(\d+)\b", RegexOptions.Compiled);

        private static readonly string[] RegrasPasso1A =
        {
            "FOL-1", "FOL-2", "FOL-4", "FOL-5", "FOL-7", "FOL-8", "FOL-9", "FOL-10", "FOL-11", "FOL-12",
            "SEL-1", "SEL-2", "SIT-5", "QUA-1", "QUA-5", "PER-2", "ESQ-1", "ESQ-3", "ESC-1", "ALT-2"
        };

        public static ResultadoProjetoLegal Executar(
            IList<FolhaLida> folhas,
            DadosProjetoLegal dados,
            Cidade cidade,
            ConfigProjetoLegal config = null)
        {
            folhas ??= new List<FolhaLida>();
            dados ??= new DadosProjetoLegal();
            config ??= new ConfigProjetoLegal();

            var ordenadas = folhas.OrderBy(f => ExtrairNumeroFolha(f.Numero) ?? int.MaxValue).ThenBy(f => f.Numero ?? "", StringComparer.OrdinalIgnoreCase).ToList();
            var resultado = new ResultadoProjetoLegal();
            var tipoCodigo = dados.TipoProjeto switch
            {
                TipoProjetoLegal.Casa => "C",
                TipoProjetoLegal.Multifamiliar => "M",
                TipoProjetoLegal.Comercial => "N",
                _ => "C"
            };

            foreach (var id in RegrasPasso1A)
            {
                var regra = config.Regras?.FirstOrDefault(r => string.Equals(r.Id, id, StringComparison.OrdinalIgnoreCase))
                    ?? new RegraProjetoLegal { Id = id, Titulo = id, Prioridade = "Normal", Tipos = new List<string> { "T" }, Modo = "A" };

                if (regra.Tipos != null && regra.Tipos.Count > 0
                    && !regra.Tipos.Contains("T", StringComparer.OrdinalIgnoreCase)
                    && !regra.Tipos.Contains(tipoCodigo, StringComparer.OrdinalIgnoreCase))
                {
                    continue;
                }

                var achados = AvaliarRegra(id, regra, ordenadas, dados, cidade, config);
                resultado.Achados.AddRange(achados);
            }

            resultado.Achados = resultado.Achados
                .OrderBy(a => a.Prioridade)
                .ThenBy(a => a.Situacao == SituacaoAchado.Corrigir ? 0 : (a.Situacao == SituacaoAchado.ConferirAMao ? 1 : 2))
                .ThenBy(a => a.RegraId, StringComparer.Ordinal)
                .ToList();

            return resultado;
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
                "FOL-2" => Lista(AvaliarFol2(regra, folhas)),
                "FOL-4" => AvaliarFol4(regra, folhas),
                "FOL-5" => Lista(AvaliarFol5(regra, folhas)),
                "FOL-7" => Lista(AvaliarFol7(regra, folhas)),
                "FOL-8" => Lista(AvaliarFol8(regra, folhas)),
                "FOL-9" => Lista(AvaliarFol9(regra, folhas)),
                "FOL-10" => Lista(AvaliarFol10(regra, folhas, dados)),
                "FOL-11" => Lista(AvaliarFol11(regra, folhas, dados, config)),
                "FOL-12" => Lista(AvaliarFol12(regra, folhas)),
                "SEL-1" => Lista(AvaliarSel1(regra, folhas, dados)),
                "SEL-2" => Lista(AvaliarSel2(regra, folhas, dados)),
                "SIT-5" => Lista(AvaliarSit5(regra, folhas, config.Tolerancias)),
                "QUA-1" => Lista(AvaliarQua1(regra, dados, config.Tolerancias)),
                "QUA-5" => Lista(AvaliarQua5(regra, dados, config.Tolerancias)),
                "PER-2" => Lista(AvaliarPer2(regra, folhas, dados, cidade, config)),
                "ESQ-1" => Lista(AvaliarEsq1(regra, folhas)),
                "ESQ-3" => Lista(AvaliarEsq3(regra, folhas, config.Tolerancias)),
                "ESC-1" => Lista(AvaliarEsc1(regra, folhas, dados, config.Tolerancias)),
                "ALT-2" => Lista(AvaliarAlt2(regra, folhas, dados, config.Tolerancias)),
                _ => new List<AchadoProjetoLegal>()
            };
        }

        private static AchadoProjetoLegal CriarAchado(
            RegraProjetoLegal regra,
            SituacaoAchado situacao,
            string mensagem,
            string encontrado,
            IEnumerable<string> folhas = null,
            string vista = "",
            string elementoId = "",
            PontoMm posicaoMm = null)
        {
            var prio = regra.Prioridade?.ToLowerInvariant() switch
            {
                "alta" => PrioridadeRegra.Alta,
                "media" or "média" => PrioridadeRegra.Media,
                _ => PrioridadeRegra.Normal
            };
            return new AchadoProjetoLegal
            {
                RegraId = regra.Id,
                Titulo = regra.Titulo,
                Prioridade = prio,
                Situacao = situacao,
                Folhas = folhas?.Where(f => !string.IsNullOrWhiteSpace(f)).Distinct(StringComparer.OrdinalIgnoreCase).ToList() ?? new List<string>(),
                Vista = vista ?? "",
                ElementoId = elementoId ?? "",
                PosicaoMm = posicaoMm,
                Mensagem = mensagem,
                Encontrado = encontrado ?? "",
                Artigo = regra.Artigo ?? ""
            };
        }

        private static List<AchadoProjetoLegal> Lista(AchadoProjetoLegal a) => new List<AchadoProjetoLegal> { a };

        // FOL-1: Numeração sem falha ou repetição e total correto, se o selo tiver total
        private static AchadoProjetoLegal AvaliarFol1(RegraProjetoLegal regra, List<FolhaLida> folhas)
        {
            if (folhas.Count == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma folha PL- informada.", "0 folhas");

            var numeros = new List<(string Folha, int? Num)>();
            foreach (var f in folhas)
                numeros.Add((f.Numero, ExtrairNumeroFolha(f.Numero)));

            if (numeros.Any(x => !x.Num.HasValue))
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nem todas as folhas têm número sequencial legível após PL-.", string.Join(", ", folhas.Select(f => f.Numero)), folhas.Select(f => f.Numero));

            var duplicados = numeros.GroupBy(x => x.Num.Value).Where(g => g.Count() > 1).Select(g => $"{g.Key} ({string.Join(", ", g.Select(x => x.Folha))})").ToList();
            if (duplicados.Count > 0)
                return CriarAchado(regra, SituacaoAchado.Corrigir, $"Numeração repetida nas folhas PL-: {string.Join("; ", duplicados)}.", string.Join(", ", folhas.Select(f => f.Numero)), folhas.Select(f => f.Numero));

            var ordenados = numeros.Select(x => x.Num.Value).OrderBy(n => n).ToList();
            var falhas = new List<int>();
            for (var esperado = 1; esperado <= ordenados.Max(); esperado++)
            {
                if (!ordenados.Contains(esperado)) falhas.Add(esperado);
            }
            if (falhas.Count > 0)
                return CriarAchado(regra, SituacaoAchado.Corrigir, $"Falta(m) folha(s) na sequência: {string.Join(", ", falhas.Select(n => $"PL-{n:000}"))}.", string.Join(", ", folhas.Select(f => f.Numero)), folhas.Select(f => f.Numero));

            // Verificar total no selo/parâmetros da folha (ex.: "1/5" ou parâmetro "Total de folhas")
            var totaisErrados = new List<string>();
            foreach (var f in folhas)
            {
                var tot = ExtrairTotalFolhasSelo(f);
                if (tot.HasValue && tot.Value != folhas.Count)
                    totaisErrados.Add($"{f.Numero} (informa {tot.Value}, existem {folhas.Count})");
            }
            if (totaisErrados.Count > 0)
                return CriarAchado(regra, SituacaoAchado.Corrigir, $"Total de folhas divergente no selo: {string.Join("; ", totaisErrados)}.", $"{folhas.Count} folha(s)", folhas.Select(f => f.Numero));

            return CriarAchado(regra, SituacaoAchado.Ok, "Numeração sequencial sem falhas nem repetições.", $"{folhas.Count} folha(s): {string.Join(", ", folhas.Select(f => f.Numero))}", folhas.Select(f => f.Numero));
        }

        // FOL-2: Data e revisão iguais em todas as folhas PL-
        private static AchadoProjetoLegal AvaliarFol2(RegraProjetoLegal regra, List<FolhaLida> folhas)
        {
            if (folhas.Count == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma folha PL- informada.", "0 folhas");

            var datas = folhas.Select(f => (f.Numero, Val: (f.DataEmissao ?? "").Trim())).ToList();
            var revs = folhas.Select(f => (f.Numero, Val: ObterRevisaoEfetiva(f))).ToList();

            if (datas.All(d => string.IsNullOrEmpty(d.Val)) && revs.All(r => string.IsNullOrEmpty(r.Val)))
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Data de emissão e revisão não preenchidas nas folhas.", "vazio", folhas.Select(f => f.Numero));

            var datasDistintas = datas.Select(d => d.Val).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var revsDistintas = revs.Select(r => r.Val).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

            var erros = new List<string>();
            var folhasDif = new List<string>();
            if (datasDistintas.Count > 1)
            {
                erros.Add($"datas diferentes ({string.Join(" / ", datas.Select(d => $"{d.Numero}: {(string.IsNullOrEmpty(d.Val) ? "vazio" : d.Val)}"))})");
                folhasDif.AddRange(datas.Select(d => d.Numero));
            }
            if (revsDistintas.Count > 1)
            {
                erros.Add($"revisões diferentes ({string.Join(" / ", revs.Select(r => $"{r.Numero}: {(string.IsNullOrEmpty(r.Val) ? "vazio" : r.Val)}"))})");
                folhasDif.AddRange(revs.Select(r => r.Numero));
            }

            if (erros.Count > 0)
                return CriarAchado(regra, SituacaoAchado.Corrigir, $"Divergência entre folhas: {string.Join("; ", erros)}.", string.Join("; ", erros), folhasDif);

            if (datas.All(d => string.IsNullOrEmpty(d.Val)))
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Data de emissão não preenchida nas folhas.", $"Revisão: {revs[0].Val}", folhas.Select(f => f.Numero));

            return CriarAchado(regra, SituacaoAchado.Ok, "Data e revisão iguais em todas as folhas PL-.", $"Data: {datas[0].Val} | Revisão: {(string.IsNullOrEmpty(revs[0].Val) ? "—" : revs[0].Val)}", folhas.Select(f => f.Numero));
        }

        // FOL-4: Escala escrita igual à da vista. Várias escalas: "indicada"
        private static List<AchadoProjetoLegal> AvaliarFol4(RegraProjetoLegal regra, List<FolhaLida> folhas)
        {
            var ativas = folhas.Where(f => !f.Placeholder).ToList();
            if (ativas.Count == 0)
                return Lista(CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma folha não-placeholder para conferir escala.", "0 folhas"));

            var semDados = new List<string>();
            var erradas = new List<(string Folha, string Motivo)>();
            var ok = new List<string>();

            foreach (var f in ativas)
            {
                if (!f.Vistas.FoiLido) { semDados.Add($"{f.Numero} (vistas não lidas)"); continue; }
                if (string.IsNullOrWhiteSpace(f.EscalaFolha)) { semDados.Add($"{f.Numero} (escala da folha vazia)"); continue; }
                var escalas = f.Vistas.Itens.Where(v => v.Escala > 0).Select(v => v.Escala).Distinct().ToList();
                if (escalas.Count == 0) { semDados.Add($"{f.Numero} (sem vistas com escala)"); continue; }

                var escNorm = NormalizarTexto(f.EscalaFolha);
                if (escalas.Count == 1)
                {
                    var esperada = $"1:{escalas[0]}";
                    var esperadaBarra = $"1/{escalas[0]}";
                    if (escNorm.Contains("indicada") || (!f.EscalaFolha.Contains(esperada, StringComparison.OrdinalIgnoreCase) && !f.EscalaFolha.Contains(esperadaBarra, StringComparison.OrdinalIgnoreCase)))
                        erradas.Add((f.Numero, $"{f.Numero}: escrito \"{f.EscalaFolha}\", vista em {esperada}"));
                    else
                        ok.Add(f.Numero);
                }
                else
                {
                    if (!escNorm.Contains("indicada"))
                        erradas.Add((f.Numero, $"{f.Numero}: vistas em {string.Join(", ", escalas.Select(e => $"1:{e}"))}, escrito \"{f.EscalaFolha}\" (deve indicar 'indicada')"));
                    else
                        ok.Add(f.Numero);
                }
            }

            var res = new List<AchadoProjetoLegal>();
            if (erradas.Count > 0)
                res.Add(CriarAchado(regra, SituacaoAchado.Corrigir, $"Escala da folha não corresponde às vistas: {string.Join("; ", erradas.Select(e => e.Motivo))}.", string.Join("; ", erradas.Select(e => e.Motivo)), erradas.Select(e => e.Folha)));
            if (semDados.Count > 0)
                res.Add(CriarAchado(regra, SituacaoAchado.ConferirAMao, $"Não foi possível conferir a escala em: {string.Join("; ", semDados)}.", string.Join("; ", semDados), ativas.Select(f => f.Numero)));
            if (res.Count == 0 && ok.Count > 0)
                res.Add(CriarAchado(regra, SituacaoAchado.Ok, "Escala escrita compatível com as vistas em todas as folhas.", $"{ok.Count} folha(s)", ok));
            return res;
        }

        // FOL-5: Marcas de corte apontam para uma folha que existe e contém o corte
        private static AchadoProjetoLegal AvaliarFol5(RegraProjetoLegal regra, List<FolhaLida> folhas)
        {
            var vistasNaoLidas = new List<string>();
            var marcas = new List<(string FolhaOrigem, string VistaOrigem, MarcaVistaLida Marca)>();

            foreach (var f in folhas.Where(x => !x.Placeholder && x.Vistas.FoiLido))
            {
                foreach (var v in f.Vistas.Itens)
                {
                    if (!v.MarcasVista.FoiLido) { vistasNaoLidas.Add($"{f.Numero}/{v.Nome}"); continue; }
                    foreach (var m in v.MarcasVista.Itens)
                        marcas.Add((f.Numero, v.Nome, m));
                }
            }

            if (vistasNaoLidas.Count > 0 && marcas.Count == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, $"Marcas de corte não lidas em: {string.Join(", ", vistasNaoLidas)}.", "não lido");

            if (marcas.Count == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma marca de corte/elevação encontrada nas vistas.", "0 marcas");

            var erros = new List<string>();
            var folhasErro = new List<string>();

            foreach (var (folhaOrig, vistaOrig, m) in marcas)
            {
                if (string.IsNullOrWhiteSpace(m.FolhaDestino))
                {
                    erros.Add($"{m.Nome} em {folhaOrig} ({vistaOrig}) sem folha de destino");
                    folhasErro.Add(folhaOrig);
                    continue;
                }
                var destino = folhas.FirstOrDefault(f => Compactar(f.Numero) == Compactar(m.FolhaDestino));
                if (destino == null)
                {
                    erros.Add($"{m.Nome} em {folhaOrig} aponta para folha inexistente \"{m.FolhaDestino}\"");
                    folhasErro.Add(folhaOrig);
                    continue;
                }
                if (!destino.Vistas.FoiLido)
                    return CriarAchado(regra, SituacaoAchado.ConferirAMao, $"Folha de destino {destino.Numero} não teve suas vistas lidas.", destino.Numero, new[] { folhaOrig, destino.Numero });

                var temCorteNaDestino = destino.Vistas.Itens.Any(v =>
                    v.Tipo == TipoVistaLegal.Corte || v.Tipo == TipoVistaLegal.Fachada || v.Tipo == TipoVistaLegal.Outro
                    && (string.Equals(v.Nome, m.Nome, StringComparison.OrdinalIgnoreCase) || string.Equals(v.TituloNaFolha, m.Nome, StringComparison.OrdinalIgnoreCase)));

                if (!temCorteNaDestino)
                {
                    erros.Add($"{m.Nome} aponta para {destino.Numero}, mas não há corte/vista correspondente nela");
                    folhasErro.Add(folhaOrig);
                }
            }

            if (erros.Count > 0)
                return CriarAchado(regra, SituacaoAchado.Corrigir, string.Join("; ", erros) + ".", $"{erros.Count} marca(s) inválida(s)", folhasErro);

            if (vistasNaoLidas.Count > 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, $"Marcas lidas estão corretas, mas não foi possível ler: {string.Join(", ", vistasNaoLidas)}.", $"{marcas.Count} marca(s)");

            return CriarAchado(regra, SituacaoAchado.Ok, "Todas as marcas de corte apontam para folhas existentes com o corte.", $"{marcas.Count} marca(s) conferida(s)", marcas.Select(m => m.FolhaOrigem));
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

            if (plantas.Any(p => !p.Vista.Ambientes.FoiLido))
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Ambientes não puderam ser lidos em todas as plantas.", "não lido", plantas.Where(p => !p.Vista.Ambientes.FoiLido).Select(p => p.Folha));

            var todosAmb = plantas.SelectMany(p => p.Vista.Ambientes.Itens.Select(a => (p.Folha, p.Vista.Nome, Amb: a))).ToList();
            if (todosAmb.Count == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhum ambiente encontrado nas plantas.", "0 ambientes", plantas.Select(p => p.Folha));

            var invalidos = todosAmb.Where(x =>
                string.IsNullOrWhiteSpace(x.Amb.Nome)
                || string.Equals(x.Amb.Nome.Trim(), "Ambiente", StringComparison.OrdinalIgnoreCase)
                || string.Equals(x.Amb.Nome.Trim(), "Room", StringComparison.OrdinalIgnoreCase)
                || x.Amb.AreaM2 <= 0).ToList();

            if (invalidos.Count > 0)
                return CriarAchado(regra, SituacaoAchado.Corrigir,
                    $"{invalidos.Count} ambiente(s) sem nome válido ou sem área > 0.",
                    string.Join("; ", invalidos.Take(5).Select(i => $"{i.Folha}/{i.Nome}: \"{i.Amb.Nome}\" ({i.Amb.AreaM2:0.00} m²)")),
                    invalidos.Select(i => i.Folha));

            return CriarAchado(regra, SituacaoAchado.Ok, "Todos os ambientes nas plantas possuem nome e área.", $"{todosAmb.Count} ambiente(s)", plantas.Select(p => p.Folha));
        }

        // FOL-8: Cota com valor digitado por cima ou texto vazio
        private static AchadoProjetoLegal AvaliarFol8(RegraProjetoLegal regra, List<FolhaLida> folhas)
        {
            var naoLidas = new List<string>();
            var cotas = new List<(string Folha, CotaLida Cota)>();

            foreach (var f in folhas.Where(x => !x.Placeholder))
            {
                if (!f.CotasNaFolha.FoiLido) naoLidas.Add(f.Numero);
                else cotas.AddRange(f.CotasNaFolha.Itens.Select(c => (f.Numero, c)));

                if (f.Vistas.FoiLido)
                {
                    foreach (var v in f.Vistas.Itens)
                    {
                        if (!v.Cotas.FoiLido) naoLidas.Add($"{f.Numero}/{v.Nome}");
                        else cotas.AddRange(v.Cotas.Itens.Select(c => (f.Numero, c)));
                    }
                }
            }

            if (naoLidas.Count > 0 && cotas.Count == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, $"Cotas não puderam ser lidas em: {string.Join(", ", naoLidas)}.", "não lido");

            if (cotas.Count == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma cota encontrada nas folhas e vistas.", "0 cotas");

            var alteradas = cotas.Where(x => x.Cota.ComTextoSubstituido > 0 || x.Cota.ComTextoVazio > 0).ToList();
            if (alteradas.Count > 0)
            {
                var sub = alteradas.Sum(x => x.Cota.ComTextoSubstituido);
                var vaz = alteradas.Sum(x => x.Cota.ComTextoVazio);
                return CriarAchado(regra, SituacaoAchado.Corrigir,
                    $"Há cotas com texto substituído ({sub}) ou vazio ({vaz}).",
                    string.Join("; ", alteradas.Take(5).Select(a => $"{a.Folha}: {a.Cota.Exemplo}")),
                    alteradas.Select(a => a.Folha));
            }

            if (naoLidas.Count > 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, $"Cotas lidas estão sem alteração, mas não foi possível ler: {string.Join(", ", naoLidas)}.", $"{cotas.Count} cota(s)");

            return CriarAchado(regra, SituacaoAchado.Ok, "Nenhuma cota com texto digitado por cima ou vazio.", $"{cotas.Count} cota(s) conferida(s)", cotas.Select(c => c.Folha));
        }

        // FOL-9: Título de vista com nome interno do Revit (ex.: começa com "PL - N3 -")
        private static AchadoProjetoLegal AvaliarFol9(RegraProjetoLegal regra, List<FolhaLida> folhas)
        {
            var vistas = new List<(string Folha, VistaLida Vista)>();
            foreach (var f in folhas.Where(x => !x.Placeholder && x.Vistas.FoiLido))
                foreach (var v in f.Vistas.Itens)
                    vistas.Add((f.Numero, v));

            if (vistas.Count == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma vista encontrada para conferir títulos.", "0 vistas");

            var internas = vistas.Where(x => !string.IsNullOrWhiteSpace(x.Vista.TituloNaFolha) && RegexNomeInternoVista.IsMatch(x.Vista.TituloNaFolha.Trim())).ToList();
            if (internas.Count > 0)
                return CriarAchado(regra, SituacaoAchado.Corrigir,
                    "Título na folha com padrão de nome interno do Revit.",
                    string.Join("; ", internas.Select(i => $"{i.Folha}: \"{i.Vista.TituloNaFolha}\"")),
                    internas.Select(i => i.Folha));

            var vazios = vistas.Where(x => string.IsNullOrWhiteSpace(x.Vista.TituloNaFolha)).ToList();
            if (vazios.Count > 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao,
                    "Há vista(s) sem título na folha preenchido.",
                    string.Join("; ", vazios.Select(v => $"{v.Folha}: {v.Vista.Nome}")),
                    vazios.Select(v => v.Folha));

            return CriarAchado(regra, SituacaoAchado.Ok, "Todos os títulos de vista estão fora do padrão interno do Revit.", $"{vistas.Count} vista(s)", vistas.Select(v => v.Folha));
        }

        // FOL-10: Data de revisão ou de emissão no futuro, ou anterior à da revisão que ela sucede
        private static AchadoProjetoLegal AvaliarFol10(RegraProjetoLegal regra, List<FolhaLida> folhas, DadosProjetoLegal dados)
        {
            var hoje = dados.DataHoje.Date;
            var erros = new List<string>();
            var folhasErro = new List<string>();
            var invalidas = new List<string>();
            var qtdDatasValidas = 0;

            foreach (var f in folhas)
            {
                if (!string.IsNullOrWhiteSpace(f.DataEmissao))
                {
                    if (TentarLerData(f.DataEmissao, out var dtEmissao))
                    {
                        qtdDatasValidas++;
                        if (dtEmissao > hoje)
                        {
                            erros.Add($"{f.Numero}: data de emissão ({f.DataEmissao}) no futuro (hoje {hoje:dd/MM/yyyy})");
                            folhasErro.Add(f.Numero);
                        }
                    }
                    else
                    {
                        invalidas.Add($"{f.Numero}: \"{f.DataEmissao}\"");
                    }
                }

                DateTime? anterior = null;
                foreach (var r in f.Revisoes.OrderBy(x => x.Sequencia))
                {
                    if (string.IsNullOrWhiteSpace(r.Data)) continue;
                    if (!TentarLerData(r.Data, out var dtRev))
                    {
                        invalidas.Add($"{f.Numero} rev.{r.Numero}: \"{r.Data}\"");
                        continue;
                    }
                    qtdDatasValidas++;
                    if (dtRev > hoje)
                    {
                        erros.Add($"{f.Numero}: revisão {r.Numero} ({r.Data}) no futuro");
                        folhasErro.Add(f.Numero);
                    }
                    if (anterior.HasValue && dtRev < anterior.Value)
                    {
                        erros.Add($"{f.Numero}: revisão {r.Numero} ({r.Data}) anterior à revisão precedente ({anterior.Value:dd/MM/yyyy})");
                        folhasErro.Add(f.Numero);
                    }
                    anterior = dtRev;
                }
            }

            if (erros.Count > 0)
                return CriarAchado(regra, SituacaoAchado.Corrigir, string.Join("; ", erros) + ".", string.Join("; ", erros), folhasErro);

            if (invalidas.Count > 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, $"Formato de data não reconhecido: {string.Join("; ", invalidas)}.", string.Join("; ", invalidas));

            if (qtdDatasValidas == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma data de emissão ou revisão encontrada para conferir.", "0 datas");

            return CriarAchado(regra, SituacaoAchado.Ok, "Datas de emissão e revisão consistentes e não futuras.", $"{qtdDatasValidas} data(s) conferida(s)", folhas.Select(f => f.Numero));
        }

        // FOL-11: Campo com o valor padrão do modelo: data de emissão muito anterior à do projeto, ou texto como "insira aqui"
        private static AchadoProjetoLegal AvaliarFol11(RegraProjetoLegal regra, List<FolhaLida> folhas, DadosProjetoLegal dados, ConfigProjetoLegal config)
        {
            var termos = (config.TermosModeloPadrao != null && config.TermosModeloPadrao.Count > 0)
                ? config.TermosModeloPadrao
                : new List<string> { "insira aqui", "digite aqui", "texto de exemplo", "lorem ipsum", "xx/xx/xxxx", "00/00/0000" };

            var achadosPadrao = new List<string>();
            var folhasErro = new List<string>();
            var teveConteudo = false;

            void VerificarTexto(string folhaNum, string origem, string valor)
            {
                if (string.IsNullOrWhiteSpace(valor)) return;
                teveConteudo = true;
                var norm = NormalizarTexto(valor);
                foreach (var t in termos)
                {
                    if (norm.Contains(NormalizarTexto(t)))
                    {
                        achadosPadrao.Add($"{folhaNum} ({origem}): \"{InventarioFolhas.ResumirTexto(valor, 60)}\"");
                        if (!string.IsNullOrWhiteSpace(folhaNum)) folhasErro.Add(folhaNum);
                        break;
                    }
                }
            }

            foreach (var p in dados.ParametrosProjeto)
                VerificarTexto("Projeto", p.Nome, p.Valor);

            foreach (var f in folhas)
            {
                foreach (var p in f.ParametrosFolha)
                    VerificarTexto(f.Numero, p.Nome, p.Valor);

                if (!string.IsNullOrWhiteSpace(f.DataEmissao) && TentarLerData(f.DataEmissao, out var dtEmissao))
                {
                    teveConteudo = true;
                    if (dados.DataProjeto.HasValue && dtEmissao < dados.DataProjeto.Value.Date.AddDays(-30))
                    {
                        achadosPadrao.Add($"{f.Numero}: data de emissão ({f.DataEmissao}) muito anterior à do projeto ({dados.DataProjeto.Value:dd/MM/yyyy})");
                        folhasErro.Add(f.Numero);
                    }
                }

                if (f.Selos.FoiLido)
                {
                    foreach (var s in f.Selos.Itens)
                    {
                        foreach (var p in s.Parametros) VerificarTexto(f.Numero, $"Selo.{p.Nome}", p.Valor);
                        foreach (var t in s.TextosFixos) VerificarTexto(f.Numero, "Selo.TextoFixo", t);
                    }
                }
                if (f.TextosNaFolha.FoiLido)
                    foreach (var t in f.TextosNaFolha.Itens) VerificarTexto(f.Numero, "TextoNaFolha", t.Texto);

                if (f.Vistas.FoiLido)
                {
                    foreach (var v in f.Vistas.Itens)
                    {
                        if (v.Textos.FoiLido)
                            foreach (var t in v.Textos.Itens) VerificarTexto(f.Numero, v.Nome, t.Texto);
                    }
                }
            }

            if (achadosPadrao.Count > 0)
                return CriarAchado(regra, SituacaoAchado.Corrigir, "Encontrados indícios de valor padrão do modelo.", string.Join("; ", achadosPadrao), folhasErro);

            if (!teveConteudo)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Sem campos ou textos lidos para verificar valores padrão do modelo.", "vazio");

            return CriarAchado(regra, SituacaoAchado.Ok, "Nenhum campo com texto padrão de modelo ou data antiga detectado.", "conferido", folhas.Select(f => f.Numero));
        }

        // FOL-12: Vínculo DWG, imagem ou PDF não encontrado em vista da folha
        private static AchadoProjetoLegal AvaliarFol12(RegraProjetoLegal regra, List<FolhaLida> folhas)
        {
            var naoLidos = new List<string>();
            var vinculos = new List<(string Folha, VinculoLido V)>();

            foreach (var f in folhas.Where(x => !x.Placeholder))
            {
                if (!f.VinculosNaFolha.FoiLido) naoLidos.Add(f.Numero);
                else vinculos.AddRange(f.VinculosNaFolha.Itens.Select(v => (f.Numero, v)));

                if (f.Vistas.FoiLido)
                {
                    foreach (var v in f.Vistas.Itens)
                    {
                        if (!v.Vinculos.FoiLido) naoLidos.Add($"{f.Numero}/{v.Nome}");
                        else vinculos.AddRange(v.Vinculos.Itens.Select(vl => (f.Numero, vl)));
                    }
                }
            }

            if (naoLidos.Count > 0 && vinculos.Count == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, $"Vínculos não puderam ser lidos em: {string.Join(", ", naoLidos)}.", "não lido");

            if (vinculos.Count == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhum vínculo DWG, imagem ou PDF encontrado para conferir.", "0 vínculos");

            var faltando = vinculos.Where(x => x.V.NaoEncontrado).ToList();
            if (faltando.Count > 0)
                return CriarAchado(regra, SituacaoAchado.Corrigir,
                    "Vínculo(s) não encontrado(s) — a base pode sair em branco na impressão.",
                    string.Join("; ", faltando.Select(x => $"{x.Folha}: {x.V.Tipo} \"{x.V.Nome}\"")),
                    faltando.Select(x => x.Folha));

            if (naoLidos.Count > 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, $"Vínculos lidos estão carregados, mas não foi possível ler: {string.Join(", ", naoLidos)}.", $"{vinculos.Count} vínculo(s)");

            return CriarAchado(regra, SituacaoAchado.Ok, "Todos os vínculos DWG, imagens e PDFs estão carregados.", $"{vinculos.Count} vínculo(s)", vinculos.Select(v => v.Folha));
        }

        // SEL-1: Selo de todas as pranchas com nome e CPF ou CNPJ de todos os proprietários
        private static AchadoProjetoLegal AvaliarSel1(RegraProjetoLegal regra, List<FolhaLida> folhas, DadosProjetoLegal dados)
        {
            var ativas = folhas.Where(f => !f.Placeholder).ToList();
            if (ativas.Count == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma folha para conferir selo.", "0 folhas");

            var propsInf = dados.Proprietarios?.Where(p => !string.IsNullOrWhiteSpace(p)).ToList() ?? new List<string>();
            var docsInf = dados.DocumentosProprietarios?.Where(d => !string.IsNullOrWhiteSpace(d)).ToList() ?? new List<string>();
            if (propsInf.Count == 0 && docsInf.Count == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Proprietários e CPF/CNPJ não informados para conferir o selo.", "sem dados informados");

            var erros = new List<string>();
            var folhasErro = new List<string>();
            foreach (var f in ativas)
            {
                if (!f.Selos.FoiLido)
                    return CriarAchado(regra, SituacaoAchado.ConferirAMao, $"Selo não lido na folha {f.Numero}.", "não lido", new[] { f.Numero });
                if (f.Selos.EstaVazio)
                {
                    erros.Add($"{f.Numero}: folha sem selo");
                    folhasErro.Add(f.Numero);
                    continue;
                }

                var textosSelo = ColetarValoresParametros(f, dados);
                var faltandoNome = propsInf.Where(p => !textosSelo.Any(t => NormalizarTexto(t).Contains(NormalizarTexto(p)))).ToList();
                var faltandoDoc = docsInf.Where(d => !textosSelo.Any(t => SomenteDigitos(t).Contains(SomenteDigitos(d)))).ToList();

                if (faltandoNome.Count > 0 || faltandoDoc.Count > 0)
                {
                    var partes = new List<string>();
                    if (faltandoNome.Count > 0) partes.Add($"proprietário(s): {string.Join(", ", faltandoNome)}");
                    if (faltandoDoc.Count > 0) partes.Add($"CPF/CNPJ: {string.Join(", ", faltandoDoc)}");
                    erros.Add($"{f.Numero}: vazio ou diferente para {string.Join(" e ", partes)}");
                    folhasErro.Add(f.Numero);
                }
            }

            if (erros.Count > 0)
                return CriarAchado(regra, SituacaoAchado.Corrigir, $"Divergência nos dados dos proprietários no selo: {string.Join("; ", erros)}.", string.Join("; ", erros), folhasErro);

            return CriarAchado(regra, SituacaoAchado.Ok,
                "Proprietários e CPF/CNPJ preenchidos e iguais aos informados (confirme se aparece no selo).",
                $"{string.Join(", ", propsInf)} | {string.Join(", ", docsInf)}",
                ativas.Select(f => f.Numero));
        }

        // SEL-2: Endereço e número iguais aos informados e iguais entre pranchas
        private static AchadoProjetoLegal AvaliarSel2(RegraProjetoLegal regra, List<FolhaLida> folhas, DadosProjetoLegal dados)
        {
            var ativas = folhas.Where(f => !f.Placeholder).ToList();
            if (ativas.Count == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma folha para conferir endereço.", "0 folhas");

            if (string.IsNullOrWhiteSpace(dados.Endereco))
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Endereço não informado para conferir o selo.", "sem endereço informado");

            var erros = new List<string>();
            var folhasErro = new List<string>();
            var enderecosPorFolha = new List<string>();

            foreach (var f in ativas)
            {
                if (!f.Selos.FoiLido)
                    return CriarAchado(regra, SituacaoAchado.ConferirAMao, $"Selo não lido na folha {f.Numero}.", "não lido", new[] { f.Numero });
                if (f.Selos.EstaVazio)
                {
                    erros.Add($"{f.Numero}: folha sem selo");
                    folhasErro.Add(f.Numero);
                    continue;
                }

                var textosSelo = ColetarValoresParametros(f, dados);
                var temEnd = textosSelo.Any(t => NormalizarTexto(t).Contains(NormalizarTexto(dados.Endereco)));
                var temNum = string.IsNullOrWhiteSpace(dados.NumeroEndereco)
                    || textosSelo.Any(t => NormalizarTexto(t).Contains(NormalizarTexto(dados.NumeroEndereco)));

                if (!temEnd || !temNum)
                {
                    erros.Add($"{f.Numero}: endereço/número vazio ou diferente do informado");
                    folhasErro.Add(f.Numero);
                }
                else
                {
                    enderecosPorFolha.Add($"{dados.Endereco} {dados.NumeroEndereco}".Trim());
                }
            }

            if (erros.Count > 0)
                return CriarAchado(regra, SituacaoAchado.Corrigir, $"Divergência no endereço do selo: {string.Join("; ", erros)}.", string.Join("; ", erros), folhasErro);

            return CriarAchado(regra, SituacaoAchado.Ok,
                "Endereço e número preenchidos e iguais aos informados em todas as pranchas (confirme se aparece no selo).",
                $"{dados.Endereco} {dados.NumeroEndereco}".Trim(),
                ativas.Select(f => f.Numero));
        }

        // SIT-5: Cotas do terreno na situação iguais às da localização e das plantas
        private static AchadoProjetoLegal AvaliarSit5(RegraProjetoLegal regra, List<FolhaLida> folhas, ToleranciasProjetoLegal tol)
        {
            var vistasAlvo = new List<(string Folha, VistaLida Vista, List<double> Cotas)>();
            foreach (var f in folhas.Where(x => !x.Placeholder && x.Vistas.FoiLido))
            {
                foreach (var v in f.Vistas.Itens.Where(v => v.Tipo == TipoVistaLegal.Situacao || v.Tipo == TipoVistaLegal.Localizacao || v.Tipo == TipoVistaLegal.Planta))
                {
                    if (!v.Cotas.FoiLido)
                        return CriarAchado(regra, SituacaoAchado.ConferirAMao, $"Cotas não lidas em {f.Numero}/{v.Nome}.", "não lido", new[] { f.Numero });
                    var vals = v.Cotas.Itens.Where(c => c.EhCotaTerreno && c.ValorM.HasValue).Select(c => c.ValorM.Value).OrderBy(x => x).ToList();
                    if (vals.Count > 0) vistasAlvo.Add((f.Numero, v, vals));
                }
            }

            if (vistasAlvo.Count < 2)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Faltam cotas do terreno em pelo menos duas vistas (situação, localização ou planta) para comparar.", $"{vistasAlvo.Count} vista(s) com cotas do terreno");

            var refCotas = vistasAlvo[0].Cotas;
            var divergencias = new List<string>();
            var folhasDif = new List<string>();
            foreach (var item in vistasAlvo.Skip(1))
            {
                var igual = item.Cotas.Count == refCotas.Count
                    && Enumerable.Range(0, refCotas.Count).All(i => Math.Abs(item.Cotas[i] - refCotas[i]) <= tol.DistanciaM + 1e-9);
                if (!igual)
                {
                    divergencias.Add($"{item.Folha}/{item.Vista.Nome}: [{string.Join("; ", item.Cotas.Select(c => c.ToString("0.00", Br)))}]");
                    folhasDif.Add(item.Folha);
                }
            }

            if (divergencias.Count > 0)
            {
                folhasDif.Insert(0, vistasAlvo[0].Folha);
                return CriarAchado(regra, SituacaoAchado.Corrigir,
                    "Cotas do terreno diferem entre situação, localização e/ou plantas.",
                    $"Ref. {vistasAlvo[0].Vista.Nome}: [{string.Join("; ", refCotas.Select(c => c.ToString("0.00", Br)))}] vs {string.Join("; ", divergencias)}",
                    folhasDif);
            }

            return CriarAchado(regra, SituacaoAchado.Ok, "Cotas do terreno idênticas entre situação, localização e plantas.", $"{vistasAlvo.Count} vistas comparadas", vistasAlvo.Select(v => v.Folha));
        }

        // QUA-1: Quadro de áreas presente; somas, taxa de ocupação e índices fecham
        private static AchadoProjetoLegal AvaliarQua1(RegraProjetoLegal regra, DadosProjetoLegal dados, ToleranciasProjetoLegal tol)
        {
            if (dados.Quadro == null || !dados.Quadro.FoiLido || !dados.Quadro.Presente)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Quadro de áreas do plugin não encontrado ou não lido.", "sem quadro");

            if (dados.Quadro.QuadroAntigoTextosSoltos || !dados.Quadro.EhDoPlugin)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Quadro antigo em textos soltos: conferir à mão ou desenhar pelo plugin.", "quadro antigo");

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
            var erros = new List<string>();
            if (Math.Abs(somaPavs - total.Value) > tol.AreaM2 + 1e-9)
                erros.Add($"soma dos pavimentos ({somaPavs:0.00} m²) difere do total ({total.Value:0.00} m²)");

            var toExist = dados.Quadro.ObterValor("indices.to.exist");
            if (projecao.HasValue && !string.IsNullOrWhiteSpace(toExist) && toExist != "—")
            {
                var (pctTo, areaTo) = ExtrairPercentualEArea(toExist);
                var pctEsperado = projecao.Value / terreno.Value * 100.0;
                if (pctTo.HasValue && Math.Abs(pctTo.Value - pctEsperado) > tol.Percentual + 1e-9)
                    erros.Add($"TO escrita ({pctTo.Value:0.00} %) difere da calculada ({pctEsperado:0.00} %)");
                if (areaTo.HasValue && Math.Abs(areaTo.Value - projecao.Value) > tol.AreaM2 + 1e-9)
                    erros.Add($"área da TO ({areaTo.Value:0.00} m²) difere da projeção ({projecao.Value:0.00} m²)");
            }

            var ia = ExtrairPrimeiroNumeroBr(dados.Quadro.ObterValor("indices.ia"));
            if (ia.HasValue)
            {
                var iaEsperado = total.Value / terreno.Value;
                if (Math.Abs(ia.Value - iaEsperado) > 0.01 + 1e-9)
                    erros.Add($"índice escrito ({ia.Value:0.00}) difere do calculado ({iaEsperado:0.00})");
            }

            if (erros.Count > 0)
                return CriarAchado(regra, SituacaoAchado.Corrigir, string.Join("; ", erros) + ".", string.Join("; ", erros));

            return CriarAchado(regra, SituacaoAchado.Ok, "Somas, taxa de ocupação e índice de aproveitamento do quadro fecham.", $"Total {total.Value:0.00} m² | Terreno {terreno.Value:0.00} m²");
        }

        // QUA-5: Limites do quadro coerentes: o valor em m² corresponde ao percentual sobre o terreno
        private static AchadoProjetoLegal AvaliarQua5(RegraProjetoLegal regra, DadosProjetoLegal dados, ToleranciasProjetoLegal tol)
        {
            if (dados.Quadro == null || !dados.Quadro.FoiLido || !dados.Quadro.Presente)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Quadro de áreas não encontrado ou não lido.", "sem quadro");

            if (dados.Quadro.QuadroAntigoTextosSoltos || !dados.Quadro.EhDoPlugin)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Quadro antigo em textos soltos: conferir à mão ou desenhar pelo plugin.", "quadro antigo");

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
                    erros.Add($"{rotulo}: {pct.Value:0.00} % de {terreno.Value:0.00} m² é {esperado:0.00} m², mas consta {m2.Value:0.00} m²");
            }

            if (conferidos == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Sem limites em % e m² no quadro para conferir.", "sem limites");

            if (erros.Count > 0)
                return CriarAchado(regra, SituacaoAchado.Corrigir, string.Join("; ", erros) + ".", string.Join("; ", erros));

            return CriarAchado(regra, SituacaoAchado.Ok, "Limites em % e m² no quadro estão coerentes com a área do terreno.", $"{conferidos} limite(s) conferido(s)");
        }

        // PER-2: Soma das áreas permeáveis das plantas igual à do quadro e, no mínimo, 20 % do terreno
        private static AchadoProjetoLegal AvaliarPer2(RegraProjetoLegal regra, List<FolhaLida> folhas, DadosProjetoLegal dados, Cidade cidade, ConfigProjetoLegal config)
        {
            if (dados.Quadro == null || !dados.Quadro.FoiLido || !dados.Quadro.Presente)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Quadro de áreas não encontrado ou não lido.", "sem quadro");

            if (dados.Quadro.QuadroAntigoTextosSoltos || !dados.Quadro.EhDoPlugin)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Quadro antigo em textos soltos: conferir à mão ou desenhar pelo plugin.", "quadro antigo");

            var terreno = ExtrairPrimeiroNumeroBr(dados.Quadro.ObterValor("terreno.area"));
            var (_, permQuadro) = ExtrairPercentualEArea(dados.Quadro.ObterValor("indices.perm.exist"));
            if (!permQuadro.HasValue) permQuadro = ExtrairPrimeiroNumeroBr(dados.Quadro.ObterValor("indices.perm.exist"));

            if (!terreno.HasValue || terreno.Value <= 0 || !permQuadro.HasValue)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Terreno ou área permeável ausente no quadro.", "dados incompletos no quadro");

            var plantas = folhas.Where(f => !f.Placeholder && f.Vistas.FoiLido)
                .SelectMany(f => f.Vistas.Itens.Where(v => v.Tipo == TipoVistaLegal.Planta).Select(v => (f.Numero, Vista: v)))
                .ToList();

            if (plantas.Count == 0 || plantas.Any(p => !p.Vista.Ambientes.FoiLido))
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Plantas ou ambientes não lidos para somar área permeável.", "não lido");

            var somaAmbientes = plantas.SelectMany(p => p.Vista.Ambientes.Itens)
                .Where(a => a.EhPermeavel && !a.NaoComputavel)
                .Sum(a => a.AreaM2);
            var somaRegioes = plantas.Sum(p => p.Vista.AreaPermeavelRegioesM2 ?? 0);
            var somaPlantas = somaAmbientes + somaRegioes;

            if (somaPlantas <= 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma área permeável computável encontrada nas plantas.", "0,00 m²");

            var minFrac = cidade?.Permeabilidade?.Valor ?? 0.20;
            var minPct = minFrac <= 1.0 ? minFrac * 100.0 : minFrac;
            var pctPlantas = somaPlantas / terreno.Value * 100.0;
            var tol = config.Tolerancias;

            var erros = new List<string>();
            if (Math.Abs(somaPlantas - permQuadro.Value) > tol.AreaM2 + 1e-9)
                erros.Add($"soma nas plantas ({somaPlantas:0.00} m²) difere do quadro ({permQuadro.Value:0.00} m²)");
            if (pctPlantas + tol.Percentual < minPct)
                erros.Add($"permeabilidade ({pctPlantas:0.00} %) abaixo do mínimo ({minPct:0.00} %)");

            if (erros.Count > 0)
                return CriarAchado(regra, SituacaoAchado.Corrigir, string.Join("; ", erros) + ".", $"Plantas {somaPlantas:0.00} m² ({pctPlantas:0.00} %) | Quadro {permQuadro.Value:0.00} m²");

            return CriarAchado(regra, SituacaoAchado.Ok, "Área permeável das plantas igual à do quadro e dentro do mínimo.", $"{somaPlantas:0.00} m² ({pctPlantas:0.00} %)");
        }

        // ESQ-1: Todas as portas e janelas com dimensões na planta
        private static AchadoProjetoLegal AvaliarEsq1(RegraProjetoLegal regra, List<FolhaLida> folhas)
        {
            var plantas = folhas.Where(f => !f.Placeholder && f.Vistas.FoiLido)
                .SelectMany(f => f.Vistas.Itens.Where(v => v.Tipo == TipoVistaLegal.Planta).Select(v => (f.Numero, Vista: v)))
                .ToList();

            if (plantas.Count == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma planta encontrada para conferir esquadrias.", "0 plantas");

            if (plantas.Any(p => !p.Vista.Portas.FoiLido || !p.Vista.Janelas.FoiLido))
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Portas ou janelas não puderam ser lidas em todas as plantas.", "não lido");

            var esquadrias = plantas.SelectMany(p =>
                p.Vista.Portas.Itens.Concat(p.Vista.Janelas.Itens).Select(e => (p.Numero, p.Vista.Nome, Esq: e))).ToList();

            if (esquadrias.Count == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma porta ou janela encontrada nas plantas.", "0 esquadrias");

            var semDim = esquadrias.Where(x => !x.Esq.TemDimensoes && (!x.Esq.LarguraM.HasValue || !x.Esq.AlturaM.HasValue)).ToList();
            if (semDim.Count > 0)
                return CriarAchado(regra, SituacaoAchado.Corrigir,
                    $"{semDim.Count} esquadria(s) sem dimensões na planta.",
                    string.Join("; ", semDim.Take(5).Select(s => $"{s.Numero}: {(string.IsNullOrWhiteSpace(s.Esq.Codigo) ? s.Esq.ElementoId : s.Esq.Codigo)}")),
                    semDim.Select(s => s.Numero));

            return CriarAchado(regra, SituacaoAchado.Ok, "Todas as portas e janelas possuem dimensões na planta.", $"{esquadrias.Count} esquadria(s)", plantas.Select(p => p.Numero));
        }

        // ESQ-3: O mesmo código (ex.: P01) não pode identificar esquadrias de medidas diferentes
        private static AchadoProjetoLegal AvaliarEsq3(RegraProjetoLegal regra, List<FolhaLida> folhas, ToleranciasProjetoLegal tol)
        {
            var plantas = folhas.Where(f => !f.Placeholder && f.Vistas.FoiLido)
                .SelectMany(f => f.Vistas.Itens.Where(v => v.Tipo == TipoVistaLegal.Planta).Select(v => (f.Numero, Vista: v)))
                .ToList();

            if (plantas.Count == 0 || plantas.Any(p => !p.Vista.Portas.FoiLido || !p.Vista.Janelas.FoiLido))
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Esquadrias não lidas para comparar códigos.", "não lido");

            var comCodigo = plantas.SelectMany(p =>
                p.Vista.Portas.Itens.Concat(p.Vista.Janelas.Itens)
                    .Where(e => !string.IsNullOrWhiteSpace(e.Codigo) && e.LarguraM.HasValue && e.AlturaM.HasValue)
                    .Select(e => (p.Numero, Esq: e))).ToList();

            if (comCodigo.Count < 2)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Códigos de esquadria insuficientes para comparar.", $"{comCodigo.Count} com código");

            var conflitos = new List<string>();
            var folhasConflito = new List<string>();

            foreach (var grupo in comCodigo.GroupBy(x => x.Esq.Codigo.Trim(), StringComparer.OrdinalIgnoreCase))
            {
                var itens = grupo.ToList();
                var baseItem = itens[0].Esq;
                var diferente = itens.Any(x =>
                    Math.Abs(x.Esq.LarguraM.Value - baseItem.LarguraM.Value) > tol.DistanciaM + 1e-9
                    || Math.Abs(x.Esq.AlturaM.Value - baseItem.AlturaM.Value) > tol.DistanciaM + 1e-9
                    || Math.Abs((x.Esq.PeitorilM ?? 0) - (baseItem.PeitorilM ?? 0)) > tol.DistanciaM + 1e-9);

                if (diferente)
                {
                    var medidas = itens.Select(x => $"{x.Esq.LarguraM:0.00}x{x.Esq.AlturaM:0.00}" + (x.Esq.PeitorilM.HasValue ? $"/{x.Esq.PeitorilM:0.00}" : ""))
                        .Distinct().ToList();
                    conflitos.Add($"{grupo.Key} ({string.Join(" vs ", medidas)})");
                    folhasConflito.AddRange(itens.Select(x => x.Numero));
                }
            }

            if (conflitos.Count > 0)
                return CriarAchado(regra, SituacaoAchado.Corrigir,
                    $"Mesmo código usado para esquadrias com medidas diferentes: {string.Join("; ", conflitos)}.",
                    string.Join("; ", conflitos),
                    folhasConflito);

            return CriarAchado(regra, SituacaoAchado.Ok, "Cada código de esquadria corresponde a uma única medida.", $"{comCodigo.Select(c => c.Esq.Codigo).Distinct(StringComparer.OrdinalIgnoreCase).Count()} código(s)", comCodigo.Select(c => c.Numero));
        }

        // ESC-1: Escada cotada; degraus × altura = desnível entre pisos
        private static AchadoProjetoLegal AvaliarEsc1(RegraProjetoLegal regra, List<FolhaLida> folhas, DadosProjetoLegal dados, ToleranciasProjetoLegal tol)
        {
            var vistas = folhas.Where(f => !f.Placeholder && f.Vistas.FoiLido)
                .SelectMany(f => f.Vistas.Itens.Select(v => (f.Numero, Vista: v)))
                .ToList();

            if (vistas.Count == 0 || vistas.Any(v => !v.Vista.Escadas.FoiLido))
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Escadas não lidas em todas as vistas.", "não lido");

            var escadas = vistas.SelectMany(v => v.Vista.Escadas.Itens.Select(e => (v.Numero, v.Vista.Nome, Escada: e))).ToList();
            if (escadas.Count == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma escada encontrada nas vistas.", "0 escadas");

            var erros = new List<string>();
            var folhasErro = new List<string>();
            var incompletas = new List<string>();

            foreach (var (folhaNum, vistaNome, esc) in escadas)
            {
                if (esc.NumeroDegraus <= 0 || esc.AlturaDegrauM <= 0 || esc.DesnivelM <= 0)
                {
                    incompletas.Add($"{folhaNum}/{vistaNome}");
                    continue;
                }

                var calc = esc.NumeroDegraus * esc.AlturaDegrauM;
                var tolTotal = esc.NumeroDegraus * tol.EscadaPorDegrauM;
                if (Math.Abs(calc - esc.DesnivelM) > tolTotal + 1e-9)
                {
                    erros.Add($"{folhaNum}: {esc.NumeroDegraus} × {esc.AlturaDegrauM:0.000} m = {calc:0.00} m (desnível {esc.DesnivelM:0.00} m)");
                    folhasErro.Add(folhaNum);
                    continue;
                }

                // Casa unifamiliar: CO 102 — nunca dá "Corrigir" pelas medidas do degrau (só pela conta dos degraus).
                if (dados.TipoProjeto != TipoProjetoLegal.Casa)
                {
                    if (esc.AlturaDegrauM > 0.18 + 1e-4)
                    {
                        erros.Add($"{folhaNum}: espelho de {esc.AlturaDegrauM:0.000} m excede 0,18 m");
                        folhasErro.Add(folhaNum);
                    }
                    else if (esc.PisoM > 0 && esc.PisoM < 0.25 - 1e-4)
                    {
                        erros.Add($"{folhaNum}: piso de {esc.PisoM:0.00} m menor que 0,25 m");
                        folhasErro.Add(folhaNum);
                    }
                }
            }

            if (erros.Count > 0)
                return CriarAchado(regra, SituacaoAchado.Corrigir, string.Join("; ", erros) + ".", string.Join("; ", erros), folhasErro);

            if (incompletas.Count > 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, $"Escada sem dados completos de degraus ou desnível em: {string.Join(", ", incompletas)}.", "dados incompletos");

            return CriarAchado(regra, SituacaoAchado.Ok, "Escada(s) com conta degraus × altura compatível com o desnível.", $"{escadas.Count} escada(s)", escadas.Select(e => e.Numero));
        }

        // ALT-2: Altura do quadro igual à cotada nos cortes
        private static AchadoProjetoLegal AvaliarAlt2(RegraProjetoLegal regra, List<FolhaLida> folhas, DadosProjetoLegal dados, ToleranciasProjetoLegal tol)
        {
            if (dados.Quadro == null || !dados.Quadro.FoiLido || !dados.Quadro.Presente)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Quadro de áreas não encontrado ou não lido.", "sem quadro");

            if (dados.Quadro.QuadroAntigoTextosSoltos || !dados.Quadro.EhDoPlugin)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Quadro antigo em textos soltos: conferir à mão ou desenhar pelo plugin.", "quadro antigo");

            var altQuadro = ExtrairPrimeiroNumeroBr(dados.Quadro.ObterValor("altura.exist"));
            if (!altQuadro.HasValue)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Altura da edificação não preenchida no quadro.", "sem altura no quadro");

            var cortes = folhas.Where(f => !f.Placeholder && f.Vistas.FoiLido)
                .SelectMany(f => f.Vistas.Itens.Where(v => v.Tipo == TipoVistaLegal.Corte).Select(v => (f.Numero, Vista: v)))
                .ToList();

            if (cortes.Count == 0 || cortes.Any(c => !c.Vista.Cotas.FoiLido))
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Cortes ou cotas de altura não lidos.", "não lido");

            var cotasAltura = cortes.SelectMany(c => c.Vista.Cotas.Itens.Where(ct => ct.EhCotaAltura && ct.ValorM.HasValue).Select(ct => (c.Numero, c.Vista.Nome, Val: ct.ValorM.Value))).ToList();
            if (cotasAltura.Count == 0)
                return CriarAchado(regra, SituacaoAchado.ConferirAMao, "Nenhuma cota de altura identificada nos cortes.", "sem cota de altura");

            var maxCorte = cotasAltura.Max(c => c.Val);
            if (Math.Abs(maxCorte - altQuadro.Value) > tol.DistanciaM + 1e-9)
                return CriarAchado(regra, SituacaoAchado.Corrigir,
                    $"Altura no quadro ({altQuadro.Value:0.00} m) difere da cotada no corte ({maxCorte:0.00} m); lembre que o telhado pode não contar.",
                    $"Quadro {altQuadro.Value:0.00} m | Corte {maxCorte:0.00} m",
                    cotasAltura.Select(c => c.Numero));

            return CriarAchado(regra, SituacaoAchado.Ok, "Altura do quadro igual à cotada nos cortes.", $"{altQuadro.Value:0.00} m", cotasAltura.Select(c => c.Numero));
        }

        // --- Helpers ---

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
            var fontes = new List<string>();
            if (f.Selos.FoiLido)
            {
                foreach (var s in f.Selos.Itens)
                {
                    fontes.AddRange(s.Parametros.Where(p => !p.Vazio).Select(p => p.Valor));
                    fontes.AddRange(s.TextosFixos);
                }
            }
            fontes.AddRange(f.ParametrosFolha.Where(p => !p.Vazio).Select(p => p.Valor));

            foreach (var s in fontes)
            {
                var m = RegexTotalFolhas.Match(s ?? "");
                if (m.Success && int.TryParse(m.Groups[1].Value, out var total) && total > 0 && total < 200)
                    return total;
            }
            return null;
        }

        private static string ObterRevisaoEfetiva(FolhaLida f)
        {
            if (!string.IsNullOrWhiteSpace(f.RevisaoAtual)) return f.RevisaoAtual.Trim();
            var ult = f.Revisoes?.OrderBy(r => r.Sequencia).LastOrDefault();
            return ult?.Numero?.Trim() ?? "";
        }

        private static List<string> ColetarValoresParametros(FolhaLida f, DadosProjetoLegal dados)
        {
            var lista = new List<string>();
            if (f.Selos.FoiLido)
            {
                foreach (var s in f.Selos.Itens)
                    lista.AddRange(s.Parametros.Where(p => !p.Vazio).Select(p => p.Valor));
            }
            lista.AddRange(f.ParametrosFolha.Where(p => !p.Vazio).Select(p => p.Valor));
            lista.AddRange(dados.ParametrosProjeto.Where(p => !p.Vazio).Select(p => p.Valor));
            return lista;
        }

        private static bool TentarLerData(string texto, out DateTime data)
        {
            data = default;
            if (string.IsNullOrWhiteSpace(texto)) return false;
            var s = texto.Trim();
            string[] formatos = { "dd/MM/yyyy", "d/M/yyyy", "dd/MM/yy", "d/M/yy", "yyyy-MM-dd", "dd-MM-yyyy" };
            return DateTime.TryParseExact(s, formatos, Br, DateTimeStyles.None, out data);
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

        private static string NormalizarTexto(string s)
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
    }
}
