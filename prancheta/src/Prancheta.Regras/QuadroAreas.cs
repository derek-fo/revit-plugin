using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Prancheta.Regras
{
    public class OpcoesQuadro
    {
        public bool IncluirTaxaOcupacao { get; set; } = true;
        public bool IncluirIndiceAproveitamento { get; set; } = true;
        public bool IncluirAltura { get; set; } = true;
        public bool IncluirTestada { get; set; } = false;
        public bool IncluirZonaRegime { get; set; } = false;
        public bool IncluirBalancoMaximo { get; set; } = false;
    }

    public class DadosProgramaQuadro
    {
        public bool EhMultifamiliar { get; set; }
        public int? UnidadesPrivativas { get; set; }
        public int? UnidadesPcd { get; set; }
        public int? Vagas { get; set; }
        public int? VagasPcd { get; set; }
        public int PercentualUnidadesPcdMin { get; set; } = 3;
    }

    public class LinhaQuadro
    {
        public string Chave { get; set; } = "";
        public string Linha { get; set; } = "";
        public string Valor { get; set; } = "";
        public bool Excesso { get; set; }
        public bool NegritoLinha { get; set; }
        public bool NegritoValor { get; set; }
        public bool NaoMedido { get; set; }
    }

    public class GrupoQuadro
    {
        public string Chave { get; set; } = "";
        public string Nome { get; set; } = "";
        /// <summary>Verdadeiro quando o grupo não tem subitens e ocupa as duas primeiras colunas.</summary>
        public bool GrupoUnido { get; set; }
        public List<LinhaQuadro> Linhas { get; set; } = new List<LinhaQuadro>();
    }

    public class TabelaQuadro
    {
        public string Titulo { get; set; } = "QUADRO DE ÁREAS";
        public List<GrupoQuadro> Grupos { get; set; } = new List<GrupoQuadro>();
        public List<LinhaQuadro> TodasLinhas => Grupos.SelectMany(g => g.Linhas).ToList();
    }

    /// <summary>Monta o conteúdo estruturado do quadro de áreas no padrão de 3 colunas (Grupo | Linha | Valor), sem artigos da lei.</summary>
    public static class QuadroAreas
    {
        private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

        /// <summary>Calcula o mínimo de unidades PcD (percentual arredondado para cima, sem erro de ponto flutuante).</summary>
        public static int CalcularUnidadesPcdMinimo(int unidadesPrivativas, int percentual = 3)
        {
            if (unidadesPrivativas <= 0 || percentual <= 0) return 0;
            return (int)(((long)unidadesPrivativas * percentual + 99L) / 100L);
        }

        public static TabelaQuadro Montar(
            ResultadoMedicao medicao,
            Entrada entrada = null,
            Limites limites = null,
            List<Ponto> loteMundo = null,
            IDictionary<string, string> nomesPersonalizados = null,
            IDictionary<string, string> valoresManuais = null,
            OpcoesQuadro opcoes = null,
            DadosProgramaQuadro programa = null)
        {
            if (medicao == null) throw new ArgumentNullException(nameof(medicao));
            opcoes ??= new OpcoesQuadro();
            var tabela = new TabelaQuadro();

            string NomeOuPadrao(string chave, string padrao) =>
                nomesPersonalizados != null
                && nomesPersonalizados.TryGetValue(chave, out var custom)
                && !string.IsNullOrWhiteSpace(custom)
                    ? custom
                    : padrao;

            void AplicarManual(LinhaQuadro linha)
            {
                if (linha.Valor == "—")
                {
                    linha.NaoMedido = true;
                    if (valoresManuais != null
                        && valoresManuais.TryGetValue(linha.Chave, out var manual)
                        && !string.IsNullOrWhiteSpace(manual))
                    {
                        linha.Valor = manual;
                    }
                }
            }

            GrupoQuadro GrupoSimples(string chaveGrupo, string nomeGrupo, string chaveLinha, string valor, bool negritoValor = false, bool excesso = false)
            {
                var l = new LinhaQuadro
                {
                    Chave = chaveLinha,
                    Linha = "",
                    Valor = valor,
                    NegritoValor = negritoValor,
                    Excesso = excesso
                };
                AplicarManual(l);
                return new GrupoQuadro
                {
                    Chave = chaveGrupo,
                    Nome = NomeOuPadrao(chaveGrupo, nomeGrupo),
                    GrupoUnido = true,
                    Linhas = new List<LinhaQuadro> { l }
                };
            }

            // 1. Área do terreno (R.I.)
            var textoTerreno = "—";
            if (entrada?.AreaTerrenoRI != null && entrada.AreaTerrenoRI.Value > 1e-4)
                textoTerreno = FmtArea(entrada.AreaTerrenoRI.Value);
            else if (medicao.AreaTerrenoReferencia.HasValue)
                textoTerreno = $"{FmtArea(medicao.AreaTerrenoReferencia.Value)} (lote marcado)";
            tabela.Grupos.Add(GrupoSimples("grupo.terreno", "Área do terreno", "terreno.area", textoTerreno, negritoValor: true));

            // (Opcional) Testada
            if (opcoes.IncluirTestada)
            {
                var testada = ObterTestada(entrada, loteMundo);
                tabela.Grupos.Add(GrupoSimples(
                    "grupo.testada",
                    "Testada",
                    "terreno.testada",
                    testada.HasValue ? FmtMetros(testada.Value) : "—"));
            }

            // (Opcional) Zona e regime (sem artigo)
            if (opcoes.IncluirZonaRegime)
            {
                var zona = limites != null && !string.IsNullOrWhiteSpace(limites.RegimeNome)
                    ? limites.RegimeNome
                    : "—";
                tabela.Grupos.Add(GrupoSimples("grupo.zona", "Zona e regime", "terreno.zona", zona));
            }

            // 2. Área de projeção
            var textoProj = medicao.AreaProjecao.HasValue ? FmtArea(medicao.AreaProjecao.Value) : "—";
            tabela.Grupos.Add(GrupoSimples("grupo.projecao", "Área de projeção", "projecao.area", textoProj, negritoValor: true));

            // 3. Área construída
            var grupoAreas = new GrupoQuadro
            {
                Chave = "grupo.areas",
                Nome = NomeOuPadrao("grupo.areas", "Área construída"),
                GrupoUnido = false
            };
            foreach (var pav in medicao.PavimentosAgrupados)
            {
                var chave = !string.IsNullOrWhiteSpace(pav.ChaveGrupo)
                    ? pav.ChaveGrupo
                    : $"areas.pav.{MedicaoProjeto.NormalizarTexto(pav.Nome)}";
                grupoAreas.Linhas.Add(new LinhaQuadro
                {
                    Chave = chave,
                    Linha = NomeOuPadrao(chave, pav.Nome),
                    Valor = FmtArea(pav.Area)
                });
            }
            grupoAreas.Linhas.Add(new LinhaQuadro
            {
                Chave = "areas.total",
                Linha = NomeOuPadrao("areas.total", "Total"),
                Valor = FmtArea(medicao.AreaConstruidaTotal),
                NegritoLinha = true,
                NegritoValor = true
            });
            tabela.Grupos.Add(grupoAreas);

            var areaTerreno = medicao.AreaTerrenoReferencia;

            // 4. (Opcional) Taxa de ocupação
            if (opcoes.IncluirTaxaOcupacao)
            {
                var grupoTo = new GrupoQuadro
                {
                    Chave = "grupo.to",
                    Nome = NomeOuPadrao("grupo.to", "Taxa de ocupação"),
                    GrupoUnido = false
                };
                var maxToTexto = "—";
                if (limites != null)
                {
                    var maxPct = MedicaoProjeto.ParaPercentual(limites.TaxaOcupacaoMaxima);
                    maxToTexto = areaTerreno.HasValue
                        ? $"{FmtPct(maxPct)} ({FmtArea(maxPct / 100.0 * areaTerreno.Value)})"
                        : FmtPct(maxPct);
                }
                var existToTexto = medicao.TaxaOcupacao.HasValue
                    ? $"{FmtPct(medicao.TaxaOcupacao.Value)} ({FmtArea(medicao.AreaProjecao ?? 0)})"
                    : "—";

                var lMax = new LinhaQuadro { Chave = "indices.to.max", Linha = NomeOuPadrao("indices.to.max", "Máxima"), Valor = maxToTexto };
                var lExist = new LinhaQuadro
                {
                    Chave = "indices.to.exist",
                    Linha = NomeOuPadrao("indices.to.exist", "Existente"),
                    Valor = existToTexto,
                    NegritoLinha = true,
                    NegritoValor = true,
                    Excesso = medicao.TaxaOcupacaoPassou
                };
                AplicarManual(lMax);
                AplicarManual(lExist);
                grupoTo.Linhas.Add(lMax);
                grupoTo.Linhas.Add(lExist);
                tabela.Grupos.Add(grupoTo);
            }

            // 5. (Opcional) Índice de aproveitamento
            if (opcoes.IncluirIndiceAproveitamento)
            {
                var iaTexto = medicao.IndiceAproveitamento.HasValue ? FmtNum(medicao.IndiceAproveitamento.Value) : "—";
                tabela.Grupos.Add(GrupoSimples("grupo.ia", "Índice de aproveitamento", "indices.ia", iaTexto));
            }

            // 6. Coeficiente de permeabilidade
            var grupoPerm = new GrupoQuadro
            {
                Chave = "grupo.perm",
                Nome = NomeOuPadrao("grupo.perm", "Coeficiente de permeabilidade"),
                GrupoUnido = false
            };
            var minPermTexto = "—";
            if (limites?.PermeabilidadeMinima != null)
            {
                var minPct = MedicaoProjeto.ParaPercentual(limites.PermeabilidadeMinima.Value);
                minPermTexto = areaTerreno.HasValue
                    ? $"{FmtPct(minPct)} ({FmtArea(minPct / 100.0 * areaTerreno.Value)})"
                    : FmtPct(minPct);
            }
            var existPermTexto = "—";
            if (medicao.PermeabilidadePercentual.HasValue)
                existPermTexto = $"{FmtPct(medicao.PermeabilidadePercentual.Value)} ({FmtArea(medicao.AreaPermeavel ?? 0)})";
            else if (medicao.AreaPermeavel.HasValue)
                existPermTexto = FmtArea(medicao.AreaPermeavel.Value);

            var lPermMin = new LinhaQuadro { Chave = "indices.perm.min", Linha = NomeOuPadrao("indices.perm.min", "Mínimo"), Valor = minPermTexto };
            var lPermExist = new LinhaQuadro
            {
                Chave = "indices.perm.exist",
                Linha = NomeOuPadrao("indices.perm.exist", "Existente"),
                Valor = existPermTexto,
                NegritoLinha = true,
                NegritoValor = true,
                Excesso = medicao.PermeabilidadeAbaixoMinimo || medicao.PermeavelMaiorQueTerreno
            };
            AplicarManual(lPermMin);
            AplicarManual(lPermExist);
            grupoPerm.Linhas.Add(lPermMin);
            grupoPerm.Linhas.Add(lPermExist);
            tabela.Grupos.Add(grupoPerm);

            // 7. (Opcional) Altura
            if (opcoes.IncluirAltura)
            {
                var grupoAlt = new GrupoQuadro
                {
                    Chave = "grupo.altura",
                    Nome = NomeOuPadrao("grupo.altura", "Altura"),
                    GrupoUnido = false
                };
                var maxAltTexto = limites?.Altura != null ? FormatarLimiteAlturaSemArtigo(limites.Altura) : "—";
                var existAltTexto = medicao.AlturaProjeto.HasValue ? FmtMetros(medicao.AlturaProjeto.Value) : "—";

                var lAltMax = new LinhaQuadro { Chave = "altura.max", Linha = NomeOuPadrao("altura.max", "Máxima"), Valor = maxAltTexto };
                var lAltExist = new LinhaQuadro
                {
                    Chave = "altura.exist",
                    Linha = NomeOuPadrao("altura.exist", "Existente"),
                    Valor = existAltTexto,
                    NegritoLinha = true,
                    NegritoValor = true,
                    Excesso = medicao.AlturaPassouLimite
                };
                AplicarManual(lAltMax);
                AplicarManual(lAltExist);
                grupoAlt.Linhas.Add(lAltMax);
                grupoAlt.Linhas.Add(lAltExist);
                tabela.Grupos.Add(grupoAlt);
            }

            // 8. Recuos (somente o exigido, sem artigos)
            var grupoRecuos = new GrupoQuadro
            {
                Chave = "grupo.recuos",
                Nome = NomeOuPadrao("grupo.recuos", "Recuos"),
                GrupoUnido = false
            };
            var frontalTexto = limites != null
                ? (limites.RecuoFrente <= 1e-4 ? "isento" : FmtMetros(limites.RecuoFrente))
                : "—";
            var lFront = new LinhaQuadro { Chave = "recuos.frontal", Linha = NomeOuPadrao("recuos.frontal", "Frontal"), Valor = frontalTexto };
            AplicarManual(lFront);
            grupoRecuos.Linhas.Add(lFront);

            if (limites == null)
            {
                var lLat = new LinhaQuadro { Chave = "recuos.laterais", Linha = NomeOuPadrao("recuos.laterais", "Lateral e fundos"), Valor = "—" };
                AplicarManual(lLat);
                grupoRecuos.Linhas.Add(lLat);
            }
            else if (Math.Abs(limites.RecuoLateral - limites.RecuoFundos) <= 1e-4
                && !string.IsNullOrWhiteSpace(limites.RecuoLateralFundosConta))
            {
                var lLat = new LinhaQuadro
                {
                    Chave = "recuos.laterais",
                    Linha = NomeOuPadrao("recuos.laterais", "Lateral e fundos"),
                    Valor = FormatarContaRecuo(limites)
                };
                AplicarManual(lLat);
                grupoRecuos.Linhas.Add(lLat);
            }
            else
            {
                var lLat = new LinhaQuadro
                {
                    Chave = "recuos.laterais",
                    Linha = NomeOuPadrao("recuos.laterais", "Laterais"),
                    Valor = limites.RecuoLateral <= 1e-4 ? "isento" : FmtMetros(limites.RecuoLateral)
                };
                var lFun = new LinhaQuadro
                {
                    Chave = "recuos.fundos",
                    Linha = NomeOuPadrao("recuos.fundos", "Fundos"),
                    Valor = limites.RecuoFundos <= 1e-4 ? "isento" : FmtMetros(limites.RecuoFundos)
                };
                AplicarManual(lLat);
                AplicarManual(lFun);
                grupoRecuos.Linhas.Add(lLat);
                grupoRecuos.Linhas.Add(lFun);
            }

            if (opcoes.IncluirBalancoMaximo)
            {
                var balTexto = limites?.Balanco != null ? FormatarBalancoSemArtigo(limites.Balanco) : "—";
                var lBal = new LinhaQuadro { Chave = "recuos.balanco", Linha = NomeOuPadrao("recuos.balanco", "Balanço máximo"), Valor = balTexto };
                AplicarManual(lBal);
                grupoRecuos.Linhas.Add(lBal);
            }
            tabela.Grupos.Add(grupoRecuos);

            // 9. Microrregião
            var microTexto = !string.IsNullOrWhiteSpace(entrada?.Microrregiao) ? entrada.Microrregiao : "—";
            tabela.Grupos.Add(GrupoSimples("grupo.microrregiao", "Microrregião", "terreno.microrregiao", microTexto));

            // 10. Uso do solo
            var usoTexto = entrada != null ? Entrada.NomeUso(entrada.Uso) : "—";
            tabela.Grupos.Add(GrupoSimples("grupo.uso", "Uso do solo", "terreno.uso", usoTexto));

            // 11 e 12. Unidades e Vagas (somente Multifamiliar e quando o total do grupo está preenchido)
            if (programa != null && programa.EhMultifamiliar)
            {
                if (programa.UnidadesPrivativas.HasValue)
                {
                    var pctPcd = programa.PercentualUnidadesPcdMin > 0 ? programa.PercentualUnidadesPcdMin : 3;
                    var pcdMin = CalcularUnidadesPcdMinimo(programa.UnidadesPrivativas.Value, pctPcd);
                    var grupoUnidades = new GrupoQuadro
                    {
                        Chave = "grupo.unidades",
                        Nome = NomeOuPadrao("grupo.unidades", "Unidades"),
                        GrupoUnido = false
                    };
                    var lPriv = new LinhaQuadro
                    {
                        Chave = "unidades.privativas",
                        Linha = NomeOuPadrao("unidades.privativas", "Privativas"),
                        Valor = programa.UnidadesPrivativas.Value.ToString(CultureInfo.InvariantCulture)
                    };
                    var lPcdMin = new LinhaQuadro
                    {
                        Chave = "unidades.pcd.min",
                        Linha = NomeOuPadrao("unidades.pcd.min", "PcD mínimo"),
                        Valor = pcdMin.ToString(CultureInfo.InvariantCulture)
                    };
                    var lPcdExist = new LinhaQuadro
                    {
                        Chave = "unidades.pcd.exist",
                        Linha = NomeOuPadrao("unidades.pcd.exist", "PcD existente"),
                        Valor = programa.UnidadesPcd.HasValue
                            ? programa.UnidadesPcd.Value.ToString(CultureInfo.InvariantCulture)
                            : "—"
                    };
                    AplicarManual(lPcdExist);
                    grupoUnidades.Linhas.Add(lPriv);
                    grupoUnidades.Linhas.Add(lPcdMin);
                    grupoUnidades.Linhas.Add(lPcdExist);
                    tabela.Grupos.Add(grupoUnidades);
                }

                if (programa.Vagas.HasValue)
                {
                    var grupoVagas = new GrupoQuadro
                    {
                        Chave = "grupo.vagas",
                        Nome = NomeOuPadrao("grupo.vagas", "Vagas"),
                        GrupoUnido = false
                    };
                    var lVagTot = new LinhaQuadro
                    {
                        Chave = "vagas.total",
                        Linha = NomeOuPadrao("vagas.total", "Total"),
                        Valor = programa.Vagas.Value.ToString(CultureInfo.InvariantCulture)
                    };
                    var lVagPcd = new LinhaQuadro
                    {
                        Chave = "vagas.pcd",
                        Linha = NomeOuPadrao("vagas.pcd", "PcD"),
                        Valor = programa.VagasPcd.HasValue
                            ? programa.VagasPcd.Value.ToString(CultureInfo.InvariantCulture)
                            : "—"
                    };
                    AplicarManual(lVagPcd);
                    grupoVagas.Linhas.Add(lVagTot);
                    grupoVagas.Linhas.Add(lVagPcd);
                    tabela.Grupos.Add(grupoVagas);
                }
            }

            return tabela;
        }

        private static double? ObterTestada(Entrada entrada, List<Ponto> loteMundo)
        {
            if (entrada?.Testadas != null && entrada.Testadas.Count > 0)
            {
                var soma = entrada.Testadas.Sum();
                if (soma > 1e-4) return soma;
            }
            var poly = entrada?.Poligono != null && entrada.Poligono.Count >= 2
                ? entrada.Poligono
                : loteMundo;
            if (poly != null && poly.Count >= 2)
                return Poligonos.Distancia(poly[0], poly[1]);
            return null;
        }

        private static string FormatarLimiteAlturaSemArtigo(LimiteAltura h)
        {
            if (string.IsNullOrWhiteSpace(h.Conta)) return FmtMetros(h.Maxima);
            return h.Conta.Contains("=") ? h.Conta : $"{h.Conta} = {FmtMetros(h.Maxima)}";
        }

        private static string FormatarContaRecuo(Limites limites)
        {
            var conta = limites.RecuoLateralFundosConta.Trim();
            if (conta.Contains("=")) return conta;
            return $"({conta}) = {FmtMetros(limites.RecuoLateral)}";
        }

        private static string FormatarBalancoSemArtigo(LimiteBalanco b)
        {
            if (string.IsNullOrWhiteSpace(b.Conta)) return FmtMetros(b.Valor);
            return b.Conta.Contains("=") ? b.Conta : $"{b.Conta} = {FmtMetros(b.Valor)}";
        }

        private static string FmtArea(double v) => v.ToString("N2", PtBr) + " m²";
        private static string FmtMetros(double v) => v.ToString("N2", PtBr) + " m";
        private static string FmtPct(double v) => v.ToString("N2", PtBr) + " %";
        private static string FmtNum(double v) => v.ToString("N2", PtBr);
    }
}
