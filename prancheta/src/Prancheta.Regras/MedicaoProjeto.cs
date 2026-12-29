using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Clipper2Lib;

namespace Prancheta.Regras
{
    public class PavimentoMedido
    {
        public string Id { get; set; } = "";
        public string Nome { get; set; } = "";
        public double Elevacao { get; set; }
        public double Area { get; set; }
        public bool EhSubsolo { get; set; }
        public List<List<Ponto>> Contornos { get; set; } = new List<List<Ponto>>();
    }

    public class ParcelaPermeavel
    {
        public string Nome { get; set; } = "";
        public List<List<Ponto>> Poligonos { get; set; } = new List<List<Ponto>>();
        public List<List<List<Ponto>>> Elementos { get; set; } = new List<List<List<Ponto>>>();
    }

    public class AreaMedidaInput
    {
        public string Id { get; set; } = "";
        public double Area { get; set; }
        public Ponto Ponto { get; set; }
        public List<List<Ponto>> Contornos { get; set; } = new List<List<Ponto>>();
    }

    public class ResultadoRedundancia
    {
        public List<AreaMedidaInput> AreasValidas { get; set; } = new List<AreaMedidaInput>();
        public List<List<string>> GruposRedundantes { get; set; } = new List<List<string>>();
    }

    public class EntradaMedicao
    {
        public List<PavimentoMedido> Pavimentos { get; set; } = new List<PavimentoMedido>();
        public List<string> PavimentosSeparados { get; set; } = new List<string>();
        public List<List<List<Ponto>>> LajesAcimaTerreo { get; set; } = new List<List<List<Ponto>>>();
        public List<List<List<Ponto>>> Telhados { get; set; } = new List<List<List<Ponto>>>();
        public List<ParcelaPermeavel> ParcelasPermeaveis { get; set; } = new List<ParcelaPermeavel>();
        public List<Ponto> LoteMundo { get; set; } = new List<Ponto>();
        public double? AreaTerrenoRI { get; set; }
        public double? CotaTerreo { get; set; }
        public double? CotaCalcada { get; set; }
        public double? CotaPlatibanda { get; set; }
        public double? TopoMaximoParedes { get; set; }
        public double? RecuoFrente { get; set; }
        public double? AlturaLimite { get; set; }
        public double? TaxaOcupacaoMaxima { get; set; }
        public double? IndiceMaximo { get; set; }
        public double? PermeabilidadeMinima { get; set; }
    }

    public class LinhaPavimento
    {
        public string ChaveGrupo { get; set; } = "";
        public string Nome { get; set; } = "";
        public double Area { get; set; }
        public int Quantidade { get; set; }
        public bool EhSubsolo { get; set; }
        public double ElevacaoMinima { get; set; }
    }

    public class ParcelaPermeavelCalculada
    {
        public string Nome { get; set; } = "";
        public double Area { get; set; }
    }

    public class ResultadoMedicao
    {
        public List<LinhaPavimento> PavimentosAgrupados { get; set; } = new List<LinhaPavimento>();
        public double AreaConstruidaTotal { get; set; }
        public double? AreaTerrenoReferencia { get; set; }
        public bool UsouAreaLoteMedida { get; set; }
        public double? TaxaOcupacao { get; set; }
        public bool TaxaOcupacaoPassou { get; set; }
        public double? IndiceAproveitamento { get; set; }
        public double? AreaProjecao { get; set; }
        public bool ProjecaoExcedeLote { get; set; }
        public double? AreaExcedenteLote { get; set; }
        public double? AreaPermeavel { get; set; }
        public double? PermeabilidadePercentual { get; set; }
        public bool PermeabilidadeAbaixoMinimo { get; set; }
        public bool PermeavelMaiorQueTerreno { get; set; }
        public List<ParcelaPermeavelCalculada> ParcelasPermeaveis { get; set; } = new List<ParcelaPermeavelCalculada>();
        public string TextoPermeavel { get; set; } = "não medido";
        public double? AlturaProjeto { get; set; }
        public double? AlturaTopo { get; set; }
        public double? AlturaBase { get; set; }
        public bool AlturaMedidaNasParedes { get; set; }
        public bool AlturaBaseNaCalcada { get; set; }
        public double? AlturaLimite { get; set; }
        public bool AlturaPassouLimite { get; set; }
        public double? AlturaExcesso { get; set; }
        public List<string> Avisos { get; set; } = new List<string>();
    }

    /// <summary>
    /// Contas do quadro de áreas medido no modelo: agrupamento de pavimentos tipo,
    /// projeção por união booleana, permeabilidade recortada pelo lote e altura do projeto.
    /// </summary>
    public static class MedicaoProjeto
    {
        private const int PrecisaoClipper = 4;
        private const double ToleranciaTipo = 0.01;
        private const double ToleranciaAgrupamentoArea = 0.10;
        private const double AreaMinima = 1e-4;
        private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

        public static ResultadoMedicao Calcular(EntradaMedicao entrada)
        {
            if (entrada == null) throw new ArgumentNullException(nameof(entrada));

            var res = new ResultadoMedicao();
            var pavimentosOrdenados = (entrada.Pavimentos ?? new List<PavimentoMedido>())
                .OrderBy(p => p.Elevacao)
                .ThenBy(p => p.Nome, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var marcados = pavimentosOrdenados
                .Select(p => new PavimentoClassificado
                {
                    Origem = p,
                    EhSubsolo = EhSubsolo(p, entrada.CotaTerreo)
                })
                .ToList();

            res.PavimentosAgrupados = AgruparPavimentos(marcados, entrada.PavimentosSeparados);
            res.AreaConstruidaTotal = pavimentosOrdenados.Sum(p => p.Area);

            var loteValido = entrada.LoteMundo != null && entrada.LoteMundo.Count >= 3;
            var areaLote = loteValido ? Math.Abs(Poligonos.Area(entrada.LoteMundo!)) : 0.0;
            if (entrada.AreaTerrenoRI.HasValue && entrada.AreaTerrenoRI.Value > AreaMinima)
            {
                res.AreaTerrenoReferencia = entrada.AreaTerrenoRI.Value;
            }
            else if (loteValido && areaLote > AreaMinima)
            {
                res.AreaTerrenoReferencia = areaLote;
                res.UsouAreaLoteMedida = true;
                res.Avisos.Add("Área do terreno do R.I. não informada; índices calculados pela área do lote marcado.");
            }
            else
            {
                res.Avisos.Add("Área do terreno não informada; taxa de ocupação, índice e permeabilidade não medidos.");
            }

            if (res.AreaTerrenoReferencia.HasValue)
            {
                res.IndiceAproveitamento = res.AreaConstruidaTotal / res.AreaTerrenoReferencia.Value;
            }

            CalcularProjecao(entrada, marcados, loteValido, res);
            CalcularPermeavel(entrada, loteValido, res);
            CalcularAltura(entrada, res);

            return res;
        }

        public static List<LinhaPavimento> AgruparPavimentos(
            IList<PavimentoMedido> pavimentos,
            double? cotaTerreo = null,
            IEnumerable<string> pavimentosSeparados = null)
        {
            var ordenados = pavimentos
                .OrderBy(p => p.Elevacao)
                .ThenBy(p => p.Nome, StringComparer.OrdinalIgnoreCase)
                .Select(p => new PavimentoClassificado { Origem = p, EhSubsolo = EhSubsolo(p, cotaTerreo) })
                .ToList();
            return AgruparPavimentos(ordenados, pavimentosSeparados);
        }

        private static List<LinhaPavimento> AgruparPavimentos(
            List<PavimentoClassificado> ordenados,
            IEnumerable<string> pavimentosSeparados = null)
        {
            var separados = new HashSet<string>(
                pavimentosSeparados ?? Enumerable.Empty<string>(),
                StringComparer.Ordinal);
            var linhas = new List<LinhaPavimento>();
            var paraAgrupar = new List<PavimentoClassificado>();

            foreach (var p in ordenados)
            {
                if (!string.IsNullOrEmpty(p.Origem.Id) && separados.Contains(p.Origem.Id))
                {
                    linhas.Add(new LinhaPavimento
                    {
                        ChaveGrupo = "areas.pav." + p.Origem.Id,
                        Nome = LimparNomePavimento(p.Origem.Nome),
                        Area = p.Origem.Area,
                        Quantidade = 1,
                        EhSubsolo = p.EhSubsolo,
                        ElevacaoMinima = p.Origem.Elevacao
                    });
                }
                else
                {
                    paraAgrupar.Add(p);
                }
            }

            var i = 0;
            while (i < paraAgrupar.Count)
            {
                var atual = paraAgrupar[i];
                var j = i + 1;
                while (j < paraAgrupar.Count
                    && paraAgrupar[j].EhSubsolo == atual.EhSubsolo
                    && Math.Abs(paraAgrupar[j].Origem.Area - atual.Origem.Area) <= ToleranciaAgrupamentoArea)
                {
                    j++;
                }

                var qtd = j - i;
                var soma = 0.0;
                var nomes = new List<string>(qtd);
                var ids = new List<string>(qtd);
                for (var k = i; k < j; k++)
                {
                    soma += paraAgrupar[k].Origem.Area;
                    nomes.Add(paraAgrupar[k].Origem.Nome);
                    ids.Add(!string.IsNullOrWhiteSpace(paraAgrupar[k].Origem.Id)
                        ? paraAgrupar[k].Origem.Id
                        : NormalizarTexto(paraAgrupar[k].Origem.Nome));
                }

                linhas.Add(new LinhaPavimento
                {
                    ChaveGrupo = "areas.pav." + string.Join("|", ids),
                    Nome = FormatarNomeGrupo(nomes),
                    Area = soma,
                    Quantidade = qtd,
                    EhSubsolo = atual.EhSubsolo,
                    ElevacaoMinima = atual.Origem.Elevacao
                });

                i = j;
            }
            return linhas.OrderBy(l => l.ElevacaoMinima).ToList();
        }

        private static void CalcularProjecao(
            EntradaMedicao entrada,
            List<PavimentoClassificado> pavimentos,
            bool loteValido,
            ResultadoMedicao res)
        {
            var formas = new PathsD();

            foreach (var p in pavimentos)
            {
                if (p.EhSubsolo || p.Origem.Contornos == null || p.Origem.Contornos.Count == 0) continue;
                formas.AddRange(NormalizarContornos(p.Origem.Contornos));
            }

            if (entrada.LajesAcimaTerreo != null)
            {
                foreach (var laje in entrada.LajesAcimaTerreo)
                {
                    if (laje == null || laje.Count == 0) continue;
                    formas.AddRange(NormalizarContornos(laje));
                }
            }

            if (entrada.Telhados != null)
            {
                foreach (var telhado in entrada.Telhados)
                {
                    if (telhado == null || telhado.Count == 0) continue;
                    formas.AddRange(NormalizarContornos(telhado));
                }
            }

            if (formas.Count == 0) return;

            var uniao = Unir(formas);
            if (uniao.Count == 0) return;

            if (loteValido)
            {
                var lotePath = ParaPathsD(entrada.LoteMundo!);
                var fora = Diferenca(uniao, lotePath);
                var areaFora = AreaTotal(fora);
                if (areaFora > ToleranciaTipo)
                {
                    res.ProjecaoExcedeLote = true;
                    res.AreaExcedenteLote = areaFora;
                    res.Avisos.Add($"Projeção ultrapassa os limites do lote marcado em {areaFora.ToString("0.00", PtBr)} m².");
                }

                var dentro = Intersecao(uniao, lotePath);
                res.AreaProjecao = AreaTotal(dentro);
            }
            else
            {
                res.AreaProjecao = AreaTotal(uniao);
            }

            if (res.AreaTerrenoReferencia.HasValue && res.AreaProjecao.HasValue)
            {
                res.TaxaOcupacao = (res.AreaProjecao.Value / res.AreaTerrenoReferencia.Value) * 100.0;
                if (entrada.TaxaOcupacaoMaxima.HasValue)
                {
                    var maxPct = ParaPercentual(entrada.TaxaOcupacaoMaxima.Value);
                    if (res.TaxaOcupacao.Value > maxPct + 0.01)
                    {
                        res.TaxaOcupacaoPassou = true;
                        res.Avisos.Add($"Taxa de ocupação ({res.TaxaOcupacao.Value.ToString("0.00", PtBr)} %) ultrapassou o máximo ({maxPct.ToString("0.00", PtBr)} %).");
                    }
                }
            }
        }

        private static void CalcularPermeavel(EntradaMedicao entrada, bool loteValido, ResultadoMedicao res)
        {
            var parcelas = entrada.ParcelasPermeaveis ?? new List<ParcelaPermeavel>();
            if (parcelas.Count == 0)
            {
                res.TextoPermeavel = "não medido";
                return;
            }

            var lotePath = loteValido ? ParaPathsD(entrada.LoteMundo!) : null;
            var acumulado = new PathsD();
            var temPoligono = false;

            foreach (var parcela in parcelas)
            {
                var temElementos = parcela.Elementos != null && parcela.Elementos.Count > 0;
                var temPoligonos = parcela.Poligonos != null && parcela.Poligonos.Count > 0;
                if (!temElementos && !temPoligonos) continue;

                var pths = new PathsD();
                if (temElementos)
                {
                    foreach (var elem in parcela.Elementos!)
                    {
                        if (elem == null || elem.Count == 0) continue;
                        var norm = NormalizarContornos(elem);
                        if (norm.Count > 0) pths.AddRange(UnirEvenOdd(norm));
                    }
                }
                if (temPoligonos)
                {
                    foreach (var poly in parcela.Poligonos!)
                    {
                        if (poly == null || poly.Count < 3) continue;
                        pths.AddRange(ParaPathsD(poly));
                    }
                }
                if (pths.Count == 0) continue;

                temPoligono = true;
                var unida = Unir(pths);
                if (lotePath != null) unida = Intersecao(unida, lotePath);

                // Desconta o que já foi contado em parcelas anteriores para que sobreposições não dobrem a área.
                var nova = acumulado.Count > 0 ? Diferenca(unida, acumulado) : unida;
                var areaParcela = AreaTotal(nova);
                if (areaParcela > AreaMinima)
                {
                    res.ParcelasPermeaveis.Add(new ParcelaPermeavelCalculada
                    {
                        Nome = string.IsNullOrWhiteSpace(parcela.Nome) ? "Permeável" : parcela.Nome,
                        Area = areaParcela
                    });
                    acumulado.AddRange(nova);
                    acumulado = Unir(acumulado);
                }
            }

            if (!temPoligono)
            {
                res.TextoPermeavel = "não medido";
                return;
            }

            if (!loteValido)
            {
                res.Avisos.Add("Lote não marcado na viabilidade; área permeável não foi recortada pelo terreno.");
            }

            var total = AreaTotal(acumulado);
            res.AreaPermeavel = total;
            if (res.AreaTerrenoReferencia.HasValue)
            {
                if (total > res.AreaTerrenoReferencia.Value + 0.01)
                {
                    res.PermeavelMaiorQueTerreno = true;
                    res.Avisos.Add($"Área permeável ({total.ToString("0.00", PtBr)} m²) é maior que a área do terreno ({res.AreaTerrenoReferencia.Value.ToString("0.00", PtBr)} m²); confira os pisos e regiões.");
                }
                res.PermeabilidadePercentual = (total / res.AreaTerrenoReferencia.Value) * 100.0;
                if (entrada.PermeabilidadeMinima.HasValue)
                {
                    var minPct = ParaPercentual(entrada.PermeabilidadeMinima.Value);
                    if (res.PermeabilidadePercentual.Value < minPct - 0.01)
                    {
                        res.PermeabilidadeAbaixoMinimo = true;
                        res.Avisos.Add($"Permeabilidade ({res.PermeabilidadePercentual.Value.ToString("0.00", PtBr)} %) ficou abaixo do mínimo ({minPct.ToString("0.00", PtBr)} %).");
                    }
                }
            }

            res.TextoPermeavel = FormatarTextoPermeavel(res.ParcelasPermeaveis, total, res.PermeabilidadePercentual);
        }

        private static void CalcularAltura(EntradaMedicao entrada, ResultadoMedicao res)
        {
            double? topo = null;
            if (entrada.CotaPlatibanda.HasValue)
            {
                topo = entrada.CotaPlatibanda.Value;
            }
            else if (entrada.TopoMaximoParedes.HasValue)
            {
                topo = entrada.TopoMaximoParedes.Value;
                res.AlturaMedidaNasParedes = true;
                res.Avisos.Add("Altura medida no topo das paredes; pode incluir a caixa d'água. Crie um nível 'Platibanda' no topo da platibanda e atualize.");
            }

            var noAlinhamento = entrada.RecuoFrente.HasValue && entrada.RecuoFrente.Value <= ToleranciaTipo;
            double? baseAltura = null;
            if (noAlinhamento)
            {
                if (entrada.CotaCalcada.HasValue)
                {
                    baseAltura = entrada.CotaCalcada.Value;
                    res.AlturaBaseNaCalcada = true;
                }
                else if (entrada.CotaTerreo.HasValue)
                {
                    baseAltura = entrada.CotaTerreo.Value;
                    res.Avisos.Add("Nível da calçada não informado para prédio no alinhamento; altura medida a partir do térreo.");
                }
            }
            else
            {
                if (entrada.CotaTerreo.HasValue)
                {
                    baseAltura = entrada.CotaTerreo.Value;
                }
                else if (entrada.CotaCalcada.HasValue)
                {
                    baseAltura = entrada.CotaCalcada.Value;
                    res.AlturaBaseNaCalcada = true;
                    res.Avisos.Add("Nível do térreo não informado; altura medida a partir da calçada.");
                }
            }

            res.AlturaTopo = topo;
            res.AlturaBase = baseAltura;
            res.AlturaLimite = entrada.AlturaLimite;

            if (topo.HasValue && baseAltura.HasValue)
            {
                var altura = topo.Value - baseAltura.Value;
                res.AlturaProjeto = altura;
                if (entrada.AlturaLimite.HasValue && altura > entrada.AlturaLimite.Value + AreaMinima)
                {
                    res.AlturaPassouLimite = true;
                    res.AlturaExcesso = altura - entrada.AlturaLimite.Value;
                    res.Avisos.Add($"Altura do projeto ({altura.ToString("0.00", PtBr)} m) ultrapassou o limite ({entrada.AlturaLimite.Value.ToString("0.00", PtBr)} m) em {res.AlturaExcesso.Value.ToString("0.00", PtBr)} m.");
                }
            }
        }

        public static double ParaPercentual(double valor) => valor <= 1.0 ? valor * 100.0 : valor;

        private static string FormatarNomeGrupo(List<string> nomes)
        {
            var limpos = nomes.Select(LimparNomePavimento).ToList();
            if (limpos.Count == 1) return limpos[0];
            if (limpos.All(n => string.Equals(n, limpos[0], StringComparison.OrdinalIgnoreCase)))
                return $"{limpos[0]} (x{limpos.Count})";

            var prefixo = ComumSemNumeroFinal(limpos);
            if (!string.IsNullOrWhiteSpace(prefixo))
                return $"{prefixo} (x{limpos.Count})";

            if (limpos.All(ContemOrdinal))
                return $"Pavimento tipo (x{limpos.Count})";

            return $"{limpos[0]} (x{limpos.Count})";
        }

        private static readonly Regex RegexPrefixoInterno = new Regex(
            @"^\s*N\d+\s*(?:[-_ ]+\s*(?:ES|AC))?\s*[-_ ]+\s*(.+)$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex RegexOrdinal = new Regex(
            @"\b(?:\d+[ºª°]|primeir[oa]|segund[oa]|terceir[oa]|quart[oa]|quint[oa]|sext[oa]|setim[oa]|oitav[oa]|non[oa]|decim[oa])\b",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static bool ContemOrdinal(string nome)
        {
            var norm = NormalizarTexto(nome);
            return RegexOrdinal.IsMatch(norm);
        }

        private static readonly Regex RegexTokenEsAc = new Regex(
            @"(?:^|[\s\-_])(ES|AC)(?=[\s\-_]|$)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>Remove prefixo interno (ex.: N1-AC-TÉRREO -> Térreo) mantendo nomes fora desse padrão.</summary>
        public static string LimparNomePavimento(string nome)
        {
            if (string.IsNullOrWhiteSpace(nome)) return nome ?? "";
            var m = RegexPrefixoInterno.Match(nome);
            if (!m.Success) return nome;

            var resto = m.Groups[1].Value.Trim();
            if (resto.Length == 0) return nome;
            return char.ToUpper(resto[0], PtBr) + resto.Substring(1).ToLower(PtBr);
        }

        public static (bool EhES, bool EhAC, string ChavePar) AnalisarNivel(string nome)
        {
            if (string.IsNullOrWhiteSpace(nome)) return (false, false, "");
            var m = RegexTokenEsAc.Match(nome);
            if (!m.Success) return (false, false, NormalizarTexto(nome));

            var tag = m.Groups[1].Value.ToUpperInvariant();
            var semTag = (nome.Substring(0, m.Index) + " " + nome.Substring(m.Index + m.Length)).Trim();
            var chave = Regex.Replace(NormalizarTexto(semTag), @"[\s\-_]+", "-").Trim('-');
            return (tag == "ES", tag == "AC", chave);
        }

        /// <summary>
        /// Verifica se um ponto está dentro de algum elemento 2D (contorno externo com furos).
        /// </summary>
        public static bool PontoEmElementos2D(Ponto pt, IEnumerable<List<List<Ponto>>> elementos)
        {
            if (pt == null || elementos == null) return false;
            foreach (var elem in elementos)
            {
                var validos = (elem ?? new List<List<Ponto>>()).Where(c => c != null && c.Count >= 3).ToList();
                if (validos.Count == 0) continue;

                var idxExt = 0;
                var maior = Math.Abs(Poligonos.Area(validos[0]));
                for (var k = 1; k < validos.Count; k++)
                {
                    var a = Math.Abs(Poligonos.Area(validos[k]));
                    if (a > maior) { maior = a; idxExt = k; }
                }

                if (!PontoNoPoligono(pt, validos[idxExt])) continue;
                var emFuro = false;
                for (var k = 0; k < validos.Count; k++)
                {
                    if (k != idxExt && PontoNoPoligono(pt, validos[k])) { emFuro = true; break; }
                }
                if (!emFuro) return true;
            }
            return false;
        }

        public static double? AcharCotaTerreo(IEnumerable<(string Nome, double Cota)> niveis)
        {
            var candidatos = (niveis ?? Enumerable.Empty<(string Nome, double Cota)>())
                .Where(n => NormalizarTexto(n.Nome).Contains("terreo"))
                .ToList();
            if (candidatos.Count == 0) return null;

            var acs = candidatos.Where(n => AnalisarNivel(n.Nome).EhAC).OrderBy(n => n.Cota).ToList();
            if (acs.Count > 0) return acs[0].Cota;

            return candidatos.OrderBy(n => n.Cota).First().Cota;
        }

        private static readonly string[] DesmarcadosPorPadrao =
        {
            "calcada", "passeio", "terreno", "platibanda", "cobertura", "reservatorio", "barrilete",
            "forro", "localizacao", "topografico", "topografia", "res. superior", "res. inferior", "caixa d'agua",
            "fundacao", "casa de maquinas"
        };

        public static bool EhNivelDesmarcadoPorPadrao(string nomeNivel)
        {
            var normNivel = NormalizarTexto(nomeNivel);
            return DesmarcadosPorPadrao.Any(p => normNivel.Contains(p))
                || Regex.IsMatch(normNivel, @"\brua\b");
        }

        /// <summary>
        /// Filtra níveis de pavimento (exclui os desmarcados por padrão e subsolo, e mantém só o AC quando houver par ES/AC),
        /// retornando suas cotas ordenadas de baixo para cima.
        /// </summary>
        public static List<double> NiveisPavimentoFiltrados(IEnumerable<(string Nome, double Cota)> niveis) =>
            FiltrarNiveisPavimento(niveis).Select(n => n.Cota).ToList();

        private static List<(string Nome, double Cota)> FiltrarNiveisPavimento(IEnumerable<(string Nome, double Cota)> niveis)
        {
            var lista = (niveis ?? Enumerable.Empty<(string Nome, double Cota)>()).ToList();
            var paresEsAc = NiveisDuplicadosEsAc(lista.Select(n => n.Nome));
            var chavesComParAC = new HashSet<string>(
                paresEsAc.Select(p => AnalisarNivel(p.NomeAC).ChavePar),
                StringComparer.Ordinal);

            return lista
                .Where(n =>
                {
                    if (EhNivelDesmarcadoPorPadrao(n.Nome) || NormalizarTexto(n.Nome).Contains("subsolo")) return false;
                    var (ehES, _, chavePar) = AnalisarNivel(n.Nome);
                    return !(ehES && chavesComParAC.Contains(chavePar));
                })
                .OrderBy(n => n.Cota)
                .ToList();
        }

        private static List<(string Nome, double Cota)> AgruparNiveisProximos(List<(string Nome, double Cota)> ordenados)
        {
            var res = new List<(string Nome, double Cota)>();
            var i = 0;
            while (i < ordenados.Count)
            {
                var grupo = new List<(string Nome, double Cota)> { ordenados[i] };
                var j = i + 1;
                while (j < ordenados.Count && ordenados[j].Cota - grupo[grupo.Count - 1].Cota < 1.50 - 1e-4)
                {
                    grupo.Add(ordenados[j]);
                    j++;
                }

                var escolhido = grupo
                    .OrderByDescending(n => AnalisarNivel(n.Nome).EhAC ? 1 : 0)
                    .ThenByDescending(n => TemPalavraPavimento(n.Nome) ? 1 : 0)
                    .ThenByDescending(n => n.Cota)
                    .First();
                res.Add(escolhido);
                i = j;
            }
            return res;
        }

        private static bool TemPalavraPavimento(string nome)
        {
            var norm = NormalizarTexto(nome);
            return norm.Contains("pavimento") || norm.Contains("pav") || norm.Contains("tipo") || norm.Contains("terreo");
        }

        /// <summary>
        /// Calcula as alturas piso a piso acima de cotaTerreo a partir de níveis filtrados,
        /// usando o primeiro nível de cobertura acima do último pavimento (AC se houver par ES/AC) para fechar a altura dele.
        /// </summary>
        public static List<double> AlturasEntreNiveis(IEnumerable<(string Nome, double Cota)> niveis, double cotaTerreo) =>
            AlturasEntreNiveisDetalhe(niveis, cotaTerreo).Select(x => x.Altura).ToList();

        public static List<(string NomeNivel, double Altura)> AlturasEntreNiveisDetalhe(
            IEnumerable<(string Nome, double Cota)> niveis,
            double cotaTerreo)
        {
            var lista = (niveis ?? Enumerable.Empty<(string Nome, double Cota)>()).ToList();
            var filtrados = FiltrarNiveisPavimento(lista);
            var nivelTerreo = filtrados
                .Where(n => Math.Abs(n.Cota - cotaTerreo) <= 0.50)
                .OrderByDescending(n => AnalisarNivel(n.Nome).EhAC ? 1 : 0)
                .ThenBy(n => Math.Abs(n.Cota - cotaTerreo))
                .FirstOrDefault();
            var nomeTerreo = string.IsNullOrWhiteSpace(nivelTerreo.Nome) ? "Térreo" : LimparNomePavimento(nivelTerreo.Nome);

            var acimaBruto = filtrados.Where(n => n.Cota > cotaTerreo + 0.01).ToList();
            var acima = AgruparNiveisProximos(acimaBruto);

            var saida = new List<(string NomeNivel, double Altura)>(acima.Count + 1);
            var anterior = cotaTerreo;
            var nomeAtual = nomeTerreo;
            foreach (var n in acima)
            {
                var h = n.Cota - anterior;
                if (h >= 0.50)
                {
                    saida.Add((nomeAtual, Math.Round(h, 4)));
                    anterior = n.Cota;
                    nomeAtual = LimparNomePavimento(n.Nome);
                }
            }

            // Primeiro nível de cobertura acima do último pavimento só fecha a altura dele (não vira pavimento).
            var coberturas = lista
                .Where(n => NormalizarTexto(n.Nome).Contains("cobertura"))
                .ToList();
            var paresCob = NiveisDuplicadosEsAc(coberturas.Select(n => n.Nome));
            var chavesCobAC = new HashSet<string>(
                paresCob.Select(p => AnalisarNivel(p.NomeAC).ChavePar),
                StringComparer.Ordinal);

            var primeiraCobertura = coberturas
                .Where(n =>
                {
                    var (ehES, _, chavePar) = AnalisarNivel(n.Nome);
                    return !(ehES && chavesCobAC.Contains(chavePar));
                })
                .Select(n => n.Cota)
                .Where(c => c > anterior + 0.01)
                .OrderBy(c => c)
                .FirstOrDefault();

            if (primeiraCobertura > anterior + 0.50 - 1e-4)
            {
                saida.Add((nomeAtual, Math.Round(primeiraCobertura - anterior, 4)));
            }

            return saida;
        }

        /// <summary>Altura entre o primeiro nível de cobertura (AC se houver par ES/AC) e o primeiro de platibanda acima dele.</summary>
        public static double? AlturaPlatibandaDosNiveis(IEnumerable<(string Nome, double Cota)> niveis)
        {
            var lista = (niveis ?? Enumerable.Empty<(string Nome, double Cota)>()).ToList();

            double? PrimeiroNivelCom(string palavra, double? acimaDe)
            {
                var cand = lista.Where(n => NormalizarTexto(n.Nome).Contains(palavra)).ToList();
                var pares = NiveisDuplicadosEsAc(cand.Select(n => n.Nome));
                var chavesAC = new HashSet<string>(pares.Select(p => AnalisarNivel(p.NomeAC).ChavePar), StringComparer.Ordinal);
                return cand
                    .Where(n => !(AnalisarNivel(n.Nome).EhES && chavesAC.Contains(AnalisarNivel(n.Nome).ChavePar)))
                    .Select(n => n.Cota)
                    .Where(c => !acimaDe.HasValue || c > acimaDe.Value + 0.01)
                    .OrderBy(c => c)
                    .Cast<double?>()
                    .FirstOrDefault();
            }

            var cob = PrimeiroNivelCom("cobertura", null);
            if (!cob.HasValue) return null;
            var plat = PrimeiroNivelCom("platibanda", cob.Value);
            if (!plat.HasValue) return null;
            return Math.Round(plat.Value - cob.Value, 4);
        }

        public static List<(string NomeES, string NomeAC)> NiveisDuplicadosEsAc(IEnumerable<string> nomesNiveis)
        {
            var porChave = new Dictionary<string, (string ES, string AC)>(StringComparer.Ordinal);
            foreach (var nome in nomesNiveis ?? Enumerable.Empty<string>())
            {
                var (ehES, ehAC, chave) = AnalisarNivel(nome);
                if (!ehES && !ehAC) continue;
                porChave.TryGetValue(chave, out var atual);
                if (ehES && string.IsNullOrEmpty(atual.ES)) atual.ES = nome;
                if (ehAC && string.IsNullOrEmpty(atual.AC)) atual.AC = nome;
                porChave[chave] = atual;
            }

            return porChave.Values
                .Where(v => !string.IsNullOrEmpty(v.ES) && !string.IsNullOrEmpty(v.AC))
                .Select(v => (v.ES, v.AC))
                .ToList();
        }

        private static string ComumSemNumeroFinal(List<string> nomes)
        {
            var primeiro = nomes[0];
            var minLen = nomes.Min(n => n.Length);
            var comum = 0;
            while (comum < minLen)
            {
                var ch = char.ToLowerInvariant(primeiro[comum]);
                if (nomes.Any(n => char.ToLowerInvariant(n[comum]) != ch)) break;
                comum++;
            }

            var corte = primeiro.Substring(0, comum).TrimEnd(' ', '-', '_', '.', '0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
            return corte.Length >= 3 ? corte : "";
        }

        private static string FormatarTextoPermeavel(List<ParcelaPermeavelCalculada> parcelas, double total, double? percentual)
        {
            var pct = percentual.HasValue ? $" ({percentual.Value.ToString("0.00", PtBr)} %)" : "";
            if (parcelas.Count <= 1)
                return $"{total.ToString("0.00", PtBr)} m²{pct}";

            var somaPartes = string.Join(" + ", parcelas.Select(p => p.Area.ToString("0.00", PtBr)));
            return $"{somaPartes} m² = {total.ToString("0.00", PtBr)} m²{pct}";
        }

        private static bool EhSubsolo(PavimentoMedido p, double? cotaTerreo)
        {
            if (p.EhSubsolo) return true;
            var norm = NormalizarTexto(p.Nome);
            if (norm.Contains("subsolo")) return true;
            if (cotaTerreo.HasValue && p.Elevacao < cotaTerreo.Value - ToleranciaTipo) return true;
            return false;
        }

        public static ResultadoRedundancia DetectarAreasRedundantes(IList<AreaMedidaInput> areas)
        {
            var res = new ResultadoRedundancia();
            if (areas == null || areas.Count == 0) return res;

            var externos = new List<List<Ponto>>(areas.Count);
            var furosLista = new List<List<List<Ponto>>>(areas.Count);

            foreach (var area in areas)
            {
                var validos = (area.Contornos ?? new List<List<Ponto>>()).Where(c => c != null && c.Count >= 3).ToList();
                if (validos.Count == 0)
                {
                    externos.Add(null);
                    furosLista.Add(new List<List<Ponto>>());
                    continue;
                }

                var idxExterno = 0;
                var maiorArea = Math.Abs(Poligonos.Area(validos[0]));
                for (var k = 1; k < validos.Count; k++)
                {
                    var a = Math.Abs(Poligonos.Area(validos[k]));
                    if (a > maiorArea)
                    {
                        maiorArea = a;
                        idxExterno = k;
                    }
                }

                externos.Add(validos[idxExterno]);
                var furos = new List<List<Ponto>>();
                for (var k = 0; k < validos.Count; k++)
                {
                    if (k != idxExterno) furos.Add(validos[k]);
                }
                furosLista.Add(furos);
            }

            var jaAgrupado = new bool[areas.Count];
            for (var i = 0; i < areas.Count; i++)
            {
                if (jaAgrupado[i]) continue;
                jaAgrupado[i] = true;
                res.AreasValidas.Add(areas[i]);

                var grupo = new List<string> { areas[i].Id };
                for (var j = i + 1; j < areas.Count; j++)
                {
                    if (jaAgrupado[j]) continue;

                    var mesmoEspaco = PontoNoEspaco(areas[j].Ponto, externos[i], furosLista[i])
                        || PontoNoEspaco(areas[i].Ponto, externos[j], furosLista[j]);

                    if (mesmoEspaco)
                    {
                        jaAgrupado[j] = true;
                        grupo.Add(areas[j].Id);
                    }
                }

                if (grupo.Count > 1) res.GruposRedundantes.Add(grupo);
            }

            return res;
        }

        public static bool PontoNoPoligono(Ponto pt, IList<Ponto> poly)
        {
            if (pt == null || poly == null || poly.Count < 3) return false;
            var dentro = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                if (((poly[i].Y > pt.Y) != (poly[j].Y > pt.Y)) &&
                    (pt.X < (poly[j].X - poly[i].X) * (pt.Y - poly[i].Y) / (poly[j].Y - poly[i].Y) + poly[i].X))
                {
                    dentro = !dentro;
                }
            }
            return dentro;
        }

        private static bool PontoNoEspaco(Ponto pt, List<Ponto> externo, List<List<Ponto>> furos)
        {
            if (pt == null || externo == null) return false;
            if (!PontoNoPoligono(pt, externo)) return false;
            return !furos.Any(f => PontoNoPoligono(pt, f));
        }

        public static string NormalizarTexto(string texto)
        {
            if (string.IsNullOrEmpty(texto)) return "";
            var n = texto.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(n.Length);
            foreach (var c in n)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                    sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString().Normalize(NormalizationForm.FormC);
        }

        private static PathsD NormalizarContornos(List<List<Ponto>> contornos)
        {
            var validos = contornos.Where(c => c != null && c.Count >= 3).ToList();
            if (validos.Count == 0) return new PathsD();

            if (validos.Count == 1) return ParaPathsD(validos[0]);

            // Em um elemento com contorno externo + furos, o maior laço em área é o contorno externo (anti-horário).
            var maior = validos.Max(c => Math.Abs(Poligonos.Area(c)));
            var indiceMaior = validos.FindIndex(c => Math.Abs(Poligonos.Area(c)) >= maior - 1e-9);
            var inverterTodos = Poligonos.Area(validos[indiceMaior]) < 0;

            var paths = new PathsD();
            foreach (var c in validos)
            {
                var pts = inverterTodos ? c.AsEnumerable().Reverse().ToList() : c;
                paths.Add(ParaPathD(pts));
            }
            return paths;
        }

        private static PathsD ParaPathsD(IList<Ponto> pts)
        {
            var orientada = Poligonos.Orientar(pts);
            return new PathsD { ParaPathD(orientada) };
        }

        private static PathD ParaPathD(IList<Ponto> pts)
        {
            var path = new PathD(pts.Count);
            foreach (var p in pts) path.Add(new PointD(p.X, p.Y));
            return path;
        }

        private static PathsD UnirEvenOdd(PathsD paths)
        {
            var c = new ClipperD(PrecisaoClipper);
            c.AddSubject(paths);
            var res = new PathsD();
            c.Execute(ClipType.Union, FillRule.EvenOdd, res);
            return res;
        }

        private static PathsD Unir(PathsD paths)
        {
            var c = new ClipperD(PrecisaoClipper);
            c.AddSubject(paths);
            var res = new PathsD();
            c.Execute(ClipType.Union, FillRule.NonZero, res);
            return res;
        }

        private static PathsD Intersecao(PathsD sujeito, PathsD recorte)
        {
            var c = new ClipperD(PrecisaoClipper);
            c.AddSubject(sujeito);
            c.AddClip(recorte);
            var res = new PathsD();
            c.Execute(ClipType.Intersection, FillRule.NonZero, res);
            return res;
        }

        private static PathsD Diferenca(PathsD sujeito, PathsD recorte)
        {
            var c = new ClipperD(PrecisaoClipper);
            c.AddSubject(sujeito);
            c.AddClip(recorte);
            var res = new PathsD();
            c.Execute(ClipType.Difference, FillRule.NonZero, res);
            return res;
        }

        private static double AreaTotal(PathsD paths)
        {
            var s = 0.0;
            foreach (var p in paths) s += Clipper.Area(p);
            return Math.Max(0.0, s);
        }

        public const string NomeEsquemaNovo = Identidade.Nome + " - Área construída";
        public const string NomeEsquemaAntigo = Identidade.NomeAntigo + " - Área construída";

        public static (string Nome, string Aviso) EscolherEsquemaArea(IEnumerable<(string Nome, bool TemPlanos)> esquemas)
        {
            var lista = esquemas?.ToList() ?? new List<(string Nome, bool TemPlanos)>();
            var novo = lista.FirstOrDefault(e => string.Equals(e.Nome, NomeEsquemaNovo, StringComparison.OrdinalIgnoreCase));
            var antigo = lista.FirstOrDefault(e => string.Equals(e.Nome, NomeEsquemaAntigo, StringComparison.OrdinalIgnoreCase));

            var temNovo = !string.IsNullOrEmpty(novo.Nome);
            var temAntigo = !string.IsNullOrEmpty(antigo.Nome);

            if (temNovo && temAntigo)
            {
                if (!novo.TemPlanos && antigo.TemPlanos)
                    return (antigo.Nome, null);
                if (novo.TemPlanos && antigo.TemPlanos)
                    return (novo.Nome, $"Existem os esquemas \"{novo.Nome}\" e \"{antigo.Nome}\" com planos de área; usando \"{novo.Nome}\".");
                return (novo.Nome, null);
            }
            if (temNovo) return (novo.Nome, null);
            if (temAntigo) return (antigo.Nome, null);
            return (null, null);
        }

        private class PavimentoClassificado
        {
            public PavimentoMedido Origem { get; set; } = null!;
            public bool EhSubsolo { get; set; }
        }
    }
}
