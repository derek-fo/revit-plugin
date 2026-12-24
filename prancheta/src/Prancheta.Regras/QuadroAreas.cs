using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Prancheta.Regras
{
    public class LinhaQuadro
    {
        public string Chave { get; set; } = "";
        public string Item { get; set; } = "";
        public string Limite { get; set; } = "";
        public string Projeto { get; set; } = "";
        public bool Excesso { get; set; }
        public bool EhTotal { get; set; }
        public bool NaoMedido { get; set; }
    }

    public class GrupoQuadro
    {
        public string Nome { get; set; } = "";
        public List<LinhaQuadro> Linhas { get; set; } = new List<LinhaQuadro>();
    }

    public class TabelaQuadro
    {
        public string Titulo { get; set; } = "QUADRO DE ÁREAS — ESTUDO DE VIABILIDADE";
        public List<GrupoQuadro> Grupos { get; set; } = new List<GrupoQuadro>();
        public List<LinhaQuadro> TodasLinhas => Grupos.SelectMany(g => g.Linhas).ToList();
    }

    /// <summary>Monta o conteúdo estruturado do quadro de áreas a partir do estudo gravado e da medição do modelo.</summary>
    public static class QuadroAreas
    {
        private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

        public static TabelaQuadro Montar(
            ResultadoMedicao medicao,
            Entrada entrada = null,
            Limites limites = null,
            List<Ponto> loteMundo = null,
            IDictionary<string, string> nomesPersonalizados = null,
            IDictionary<string, string> valoresManuais = null)
        {
            if (medicao == null) throw new ArgumentNullException(nameof(medicao));
            var tabela = new TabelaQuadro();

            string NomeOuPadrao(string chave, string padrao) =>
                nomesPersonalizados != null
                && nomesPersonalizados.TryGetValue(chave, out var custom)
                && !string.IsNullOrWhiteSpace(custom)
                    ? custom
                    : padrao;

            void AplicarManual(LinhaQuadro linha)
            {
                if (linha.Projeto == "—")
                {
                    linha.NaoMedido = true;
                    if (valoresManuais != null
                        && valoresManuais.TryGetValue(linha.Chave, out var manual)
                        && !string.IsNullOrWhiteSpace(manual))
                    {
                        linha.Projeto = manual;
                    }
                }
            }

            // 1. Terreno
            var grupoTerreno = new GrupoQuadro { Nome = "Terreno" };
            var textoTerreno = "—";
            if (entrada?.AreaTerrenoRI != null && entrada.AreaTerrenoRI.Value > 1e-4)
                textoTerreno = FmtArea(entrada.AreaTerrenoRI.Value);
            else if (medicao.AreaTerrenoReferencia.HasValue)
                textoTerreno = $"{FmtArea(medicao.AreaTerrenoReferencia.Value)} (lote marcado)";

            grupoTerreno.Linhas.Add(new LinhaQuadro
            {
                Chave = "terreno.area",
                Item = NomeOuPadrao("terreno.area", "Área do terreno (R.I.)"),
                Limite = "",
                Projeto = textoTerreno
            });

            var testada = ObterTestada(entrada, loteMundo);
            grupoTerreno.Linhas.Add(new LinhaQuadro
            {
                Chave = "terreno.testada",
                Item = NomeOuPadrao("terreno.testada", "Testada"),
                Limite = "",
                Projeto = testada.HasValue ? FmtMetros(testada.Value) : "—"
            });

            grupoTerreno.Linhas.Add(new LinhaQuadro
            {
                Chave = "terreno.microrregiao",
                Item = NomeOuPadrao("terreno.microrregiao", "Microrregião"),
                Limite = "",
                Projeto = !string.IsNullOrWhiteSpace(entrada?.Microrregiao) ? entrada.Microrregiao : "—"
            });

            var zonaLimite = "—";
            if (limites != null && !string.IsNullOrWhiteSpace(limites.RegimeNome))
            {
                zonaLimite = string.IsNullOrWhiteSpace(limites.RegimeArtigo)
                    ? limites.RegimeNome
                    : $"{limites.RegimeNome}, {limites.RegimeArtigo}";
            }
            grupoTerreno.Linhas.Add(new LinhaQuadro
            {
                Chave = "terreno.zona",
                Item = NomeOuPadrao("terreno.zona", "Zona e regime"),
                Limite = zonaLimite,
                Projeto = ""
            });

            grupoTerreno.Linhas.Add(new LinhaQuadro
            {
                Chave = "terreno.uso",
                Item = NomeOuPadrao("terreno.uso", "Uso do solo"),
                Limite = "",
                Projeto = entrada != null ? Entrada.NomeUso(entrada.Uso) : "—"
            });
            tabela.Grupos.Add(grupoTerreno);

            // 2. Áreas
            var grupoAreas = new GrupoQuadro { Nome = "Áreas" };
            foreach (var pav in medicao.PavimentosAgrupados)
            {
                var chave = !string.IsNullOrWhiteSpace(pav.ChaveGrupo)
                    ? pav.ChaveGrupo
                    : $"areas.pav.{MedicaoProjeto.NormalizarTexto(pav.Nome)}";
                grupoAreas.Linhas.Add(new LinhaQuadro
                {
                    Chave = chave,
                    Item = NomeOuPadrao(chave, pav.Nome),
                    Limite = "",
                    Projeto = FmtArea(pav.Area)
                });
            }
            grupoAreas.Linhas.Add(new LinhaQuadro
            {
                Chave = "areas.total",
                Item = NomeOuPadrao("areas.total", "Área construída total"),
                Limite = "",
                Projeto = FmtArea(medicao.AreaConstruidaTotal),
                EhTotal = true
            });
            tabela.Grupos.Add(grupoAreas);

            // 3. Índices
            var grupoIndices = new GrupoQuadro { Nome = "Índices" };
            var limTo = limites != null
                ? FmtPct(MedicaoProjeto.ParaPercentual(limites.TaxaOcupacaoMaxima))
                : "—";
            var projTo = medicao.TaxaOcupacao.HasValue
                ? $"{FmtArea(medicao.AreaProjecao ?? 0)} ({FmtPct(medicao.TaxaOcupacao.Value)})"
                : "—";
            grupoIndices.Linhas.Add(new LinhaQuadro
            {
                Chave = "indices.to",
                Item = NomeOuPadrao("indices.to", "Taxa de ocupação"),
                Limite = limTo,
                Projeto = projTo,
                Excesso = medicao.TaxaOcupacaoPassou
            });

            var limIa = limites == null
                ? "—"
                : (limites.IndiceMaximo.HasValue ? FmtNum(limites.IndiceMaximo.Value) : "— (sem máximo)");
            var projIa = medicao.IndiceAproveitamento.HasValue ? FmtNum(medicao.IndiceAproveitamento.Value) : "—";
            grupoIndices.Linhas.Add(new LinhaQuadro
            {
                Chave = "indices.ia",
                Item = NomeOuPadrao("indices.ia", "Índice de aproveitamento"),
                Limite = limIa,
                Projeto = projIa
            });

            var limPerm = limites?.PermeabilidadeMinima != null
                ? FmtPct(MedicaoProjeto.ParaPercentual(limites.PermeabilidadeMinima.Value))
                : "—";
            var projPerm = medicao.AreaPermeavel.HasValue ? medicao.TextoPermeavel : "—";
            grupoIndices.Linhas.Add(new LinhaQuadro
            {
                Chave = "indices.perm",
                Item = NomeOuPadrao("indices.perm", "Permeabilidade"),
                Limite = limPerm,
                Projeto = projPerm,
                Excesso = medicao.PermeabilidadeAbaixoMinimo
            });
            tabela.Grupos.Add(grupoIndices);

            // 4. Altura
            var grupoAltura = new GrupoQuadro { Nome = "Altura" };
            var limAlt = limites?.Altura != null ? FormatarLimiteAltura(limites.Altura) : "—";
            var projAlt = medicao.AlturaProjeto.HasValue ? FormatarProjetoAltura(medicao) : "—";
            grupoAltura.Linhas.Add(new LinhaQuadro
            {
                Chave = "altura.edificacao",
                Item = NomeOuPadrao("altura.edificacao", "Altura da edificação"),
                Limite = limAlt,
                Projeto = projAlt,
                Excesso = medicao.AlturaPassouLimite
            });
            tabela.Grupos.Add(grupoAltura);

            // 5. Recuos
            var grupoRecuos = new GrupoQuadro { Nome = "Recuos" };
            var limFrontal = "—";
            if (limites != null)
            {
                limFrontal = limites.RecuoFrente <= 1e-4 ? "isento" : FmtMetros(limites.RecuoFrente);
                if (!string.IsNullOrWhiteSpace(limites.RecuoFrenteArtigo))
                    limFrontal += $" ({limites.RecuoFrenteArtigo})";
            }
            grupoRecuos.Linhas.Add(new LinhaQuadro
            {
                Chave = "recuos.frontal",
                Item = NomeOuPadrao("recuos.frontal", "Frontal"),
                Limite = limFrontal,
                Projeto = "—"
            });

            if (limites == null)
            {
                grupoRecuos.Linhas.Add(new LinhaQuadro
                {
                    Chave = "recuos.laterais",
                    Item = NomeOuPadrao("recuos.laterais", "Laterais e fundos"),
                    Limite = "—",
                    Projeto = "—"
                });
            }
            else if (Math.Abs(limites.RecuoLateral - limites.RecuoFundos) <= 1e-4
                && !string.IsNullOrWhiteSpace(limites.RecuoLateralFundosConta))
            {
                var limLat = limites.RecuoLateralFundosConta.Contains("=")
                    ? limites.RecuoLateralFundosConta
                    : $"{limites.RecuoLateralFundosConta} = {FmtMetros(limites.RecuoLateral)}";
                if (!string.IsNullOrWhiteSpace(limites.RecuoLateralFundosArtigo))
                    limLat += $" ({limites.RecuoLateralFundosArtigo})";

                grupoRecuos.Linhas.Add(new LinhaQuadro
                {
                    Chave = "recuos.laterais",
                    Item = NomeOuPadrao("recuos.laterais", "Laterais e fundos"),
                    Limite = limLat,
                    Projeto = "—"
                });
            }
            else
            {
                var art = !string.IsNullOrWhiteSpace(limites.RecuoLateralFundosArtigo)
                    ? $" ({limites.RecuoLateralFundosArtigo})"
                    : "";
                grupoRecuos.Linhas.Add(new LinhaQuadro
                {
                    Chave = "recuos.laterais",
                    Item = NomeOuPadrao("recuos.laterais", "Laterais"),
                    Limite = (limites.RecuoLateral <= 1e-4 ? "isento" : FmtMetros(limites.RecuoLateral)) + art,
                    Projeto = "—"
                });
                grupoRecuos.Linhas.Add(new LinhaQuadro
                {
                    Chave = "recuos.fundos",
                    Item = NomeOuPadrao("recuos.fundos", "Fundos"),
                    Limite = (limites.RecuoFundos <= 1e-4 ? "isento" : FmtMetros(limites.RecuoFundos)) + art,
                    Projeto = "—"
                });
            }

            var limBal = "—";
            if (limites?.Balanco != null)
            {
                limBal = !string.IsNullOrWhiteSpace(limites.Balanco.Conta)
                    ? (limites.Balanco.Conta.Contains("=") ? limites.Balanco.Conta : $"{limites.Balanco.Conta} = {FmtMetros(limites.Balanco.Valor)}")
                    : FmtMetros(limites.Balanco.Valor);
                if (!string.IsNullOrWhiteSpace(limites.Balanco.Artigo))
                    limBal += $" ({limites.Balanco.Artigo})";
            }
            grupoRecuos.Linhas.Add(new LinhaQuadro
            {
                Chave = "recuos.balanco",
                Item = NomeOuPadrao("recuos.balanco", "Balanço máximo"),
                Limite = limBal,
                Projeto = ""
            });
            tabela.Grupos.Add(grupoRecuos);

            foreach (var g in tabela.Grupos)
                foreach (var l in g.Linhas)
                    AplicarManual(l);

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

        private static string FormatarLimiteAltura(LimiteAltura h)
        {
            var baseTexto = !string.IsNullOrWhiteSpace(h.Conta)
                ? (h.Conta.Contains("=") ? h.Conta : $"{h.Conta} = {FmtMetros(h.Maxima)}")
                : FmtMetros(h.Maxima);
            return string.IsNullOrWhiteSpace(h.Artigos) ? baseTexto : $"{baseTexto} ({h.Artigos})";
        }

        private static string FormatarProjetoAltura(ResultadoMedicao r)
        {
            var baseRef = r.AlturaBaseNaCalcada ? "calçada" : "térreo";
            var topoRef = r.AlturaMedidaNasParedes ? "topo das paredes" : "platibanda";
            var texto = $"{FmtMetros(r.AlturaProjeto!.Value)} ({baseRef} até {topoRef})";
            if (r.AlturaPassouLimite && r.AlturaExcesso.HasValue)
                texto += $" — passou {FmtMetros(r.AlturaExcesso.Value)}";
            return texto;
        }

        private static string FmtArea(double v) => v.ToString("N2", PtBr) + " m²";
        private static string FmtMetros(double v) => v.ToString("N2", PtBr) + " m";
        private static string FmtPct(double v) => v.ToString("N2", PtBr) + " %";
        private static string FmtNum(double v) => v.ToString("N2", PtBr);
    }
}
