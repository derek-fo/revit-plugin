using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Prancheta.Regras
{
    public class ResultadoOutorga
    {
        public bool Aplica { get; set; }
        public string Motivo { get; set; } = "";
        public bool Comporta { get; set; } = true;
        public string ZonaNome { get; set; } = "";
        public double? TetoAltura { get; set; }
        public int Pavimentos { get; set; }
        public int PavimentosMinimo { get; set; }
        public int PavimentosMaximo { get; set; }
        public double Altura { get; set; }
        public double RecuoLateralFundos { get; set; }
        public double Projecao { get; set; }
        public double AreaConstruida { get; set; }
        public double CaBasico { get; set; }
        public double CaMaximo { get; set; }
        public double Indice { get; set; }
        public double AreaExcedente { get; set; }
        public double? Contrapartida { get; set; }
        public bool EivObrigatorio { get; set; }
        public List<Passo> Passos { get; set; } = new List<Passo>();
        public List<Observacao> Observacoes { get; set; } = new List<Observacao>();
    }

    /// <summary>Cálculo da outorga onerosa do direito de construir (Plano Diretor de Pelotas, arts. 130 a 135).</summary>
    public static class Outorga
    {
        private const double Eps = 1e-6;
        private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

        private static string M(double v) => v.ToString("#,0.##", Br) + " m";
        private static string M2(double v) => v.ToString("#,0.##", Br) + " m²";
        private static string N(double v) => v.ToString("#,0.##", Br);
        private static string N4(double v) => v.ToString("0.####", Br);
        private static string Rs(double v) => "R$ " + v.ToString("#,0.00", Br);

        public static ResultadoOutorga Calcular(Cidade cidade, Entrada entrada, Estudo estudo, int pavimentos, double? vt = null)
        {
            if (estudo == null || estudo.Erros.Count > 0)
                return NaoAplica("Outorga: não se aplica (complete os dados do lote)");

            var e = Calculadora.NormalizarIrregular(entrada);
            var zona = Calculadora.ResolverZonaAplicada(cidade, e);
            if (zona == null)
                return NaoAplica("Outorga: não se aplica (escolha a zona)");

            var regra = cidade.Outorga;
            if (regra == null || !zona.Outorga)
                return NaoAplica("Outorga: não se aplica (zona sem outorga)");

            var testada = e.Testadas.Sum();
            if (testada < regra.TestadaMinima.Valor - Eps)
                return NaoAplica($"Outorga: não se aplica (testada menor que {M(regra.TestadaMinima.Valor)})");

            var regimeId = zona.Regimes.LastOrDefault();
            var regime = cidade.Regimes.FirstOrDefault(r => r.Id == regimeId);
            var cenarioBase = estudo.Cenarios.FirstOrDefault(c => c.Regime == regimeId && !c.FachadaAtiva && c.Arranjo != "separados")
                           ?? estudo.Cenarios.FirstOrDefault(c => c.Regime == regimeId);
            if (regime == null || cenarioBase == null)
                return NaoAplica("Outorga: não se aplica (lote não atende ao regime da zona)");

            var pavMin = cenarioBase.Pavimentos;
            var altTerreo = cenarioBase.AlturaTerreo;
            var altTipo = cenarioBase.AlturaTipo;
            var alturasBase = (e.AlturasPavimentos != null && e.AlturasPavimentos.Count > 0)
                ? e.AlturasPavimentos
                : cenarioBase.AlturasUsadas;

            var pavMax = zona.TetoOutorga.HasValue
                ? Math.Max(pavMin, Calculadora.CalcularPavimentos(zona.TetoOutorga.Value, altTerreo, altTipo, (cidade.FolgaTerreo?.Valor ?? 0) * zona.TetoOutorga.Value, alturasBase).Count)
                : 30;

            var pav = Math.Max(pavMin, Math.Min(pavMax, pavimentos <= 0 ? pavMin : pavimentos));
            var altura = 0.0;
            for (var i = 0; i < pav; i++)
                altura += (alturasBase != null && i < alturasBase.Count) ? alturasBase[i] : (i == 0 ? altTerreo : altTipo);
            var alturaRecuos = Math.Max(regime.Altura, altura);

            var (projecao, recuoLatFundos, comporta) = Calculadora.CalcularProjecaoParaAltura(regime, e, alturaRecuos);
            if (!comporta || projecao <= Eps)
            {
                return new ResultadoOutorga
                {
                    Aplica = true,
                    Comporta = false,
                    ZonaNome = zona.Nome,
                    TetoAltura = zona.TetoOutorga,
                    Pavimentos = pav,
                    PavimentosMinimo = pavMin,
                    PavimentosMaximo = pavMax,
                    Altura = altura,
                    RecuoLateralFundos = recuoLatFundos,
                    Observacoes = new List<Observacao>
                    {
                        new Observacao { Tipo = "confirmar", Texto = "O lote não comporta essa altura: os recuos ocupam o terreno inteiro.", Artigo = regime.Artigo }
                    }
                };
            }

            var areaTerreno = testada * e.Profundidade;
            var (projBasica, _, comportaBasica) = Calculadora.CalcularProjecaoParaAltura(regime, e, regra.AlturaBasica.Valor);
            var (projMaxima, _, comportaMaxima) = Calculadora.CalcularProjecaoParaAltura(regime, e, regra.AlturaMaxima.Valor);

            var caBasico = comportaBasica ? (projBasica * regra.PavimentosBasicos) / areaTerreno : 0;
            var caMaximo = comportaMaxima ? (projMaxima * regra.PavimentosMaximos) / areaTerreno : caBasico;
            var indice = 1 + (caMaximo - caBasico);
            var areaConstruida = projecao * pav;
            var areaExcedente = Math.Max(0, areaConstruida - caBasico * areaTerreno);
            var contrapartida = vt.HasValue && vt.Value > 0 ? areaExcedente * vt.Value * indice : (double?)null;
            var eiv = altura > regra.LimiteEiv.Valor + Eps;

            var res = new ResultadoOutorga
            {
                Aplica = true,
                Comporta = true,
                ZonaNome = zona.Nome,
                TetoAltura = zona.TetoOutorga,
                Pavimentos = pav,
                PavimentosMinimo = pavMin,
                PavimentosMaximo = pavMax,
                Altura = altura,
                RecuoLateralFundos = recuoLatFundos,
                Projecao = projecao,
                AreaConstruida = areaConstruida,
                CaBasico = caBasico,
                CaMaximo = caMaximo,
                Indice = indice,
                AreaExcedente = areaExcedente,
                Contrapartida = contrapartida,
                EivObrigatorio = eiv
            };

            void Passo(string rotulo, string conta, string resultado, string artigo) =>
                res.Passos.Add(new Passo { Rotulo = rotulo, Conta = conta, Resultado = resultado, Artigo = artigo });

            Passo("Pavimentos", altTerreo > altTipo ? $"térreo de {M(altTerreo)} e tipo de {M(altTipo)}" : $"{M(altTipo)} de piso a piso", pav.ToString(Br), "");
            Passo("Altura computada", "", M(altura), "");
            if (regime.FatorRecuo.HasValue)
                Passo("Recuos laterais e de fundos", $"{N(regime.FatorRecuo.Value)} × {N(alturaRecuos)} / 2", M(recuoLatFundos), regime.Artigo);
            Passo("Projeção do pavimento", "", M2(projecao), "");
            Passo("Área construída", $"{N(projecao)} × {pav}", M2(areaConstruida), "");
            Passo("CA básico (20 m, 6 pav.)", $"{N(projBasica)} × {regra.PavimentosBasicos} / {N(areaTerreno)}", N4(caBasico), regra.AlturaBasica.Artigo);
            Passo("CA máximo (25 m, 8 pav.)", $"{N(projMaxima)} × {regra.PavimentosMaximos} / {N(areaTerreno)}", N4(caMaximo), regra.AlturaMaxima.Artigo);
            Passo("Índice (I)", $"1 + ({N4(caMaximo)} − {N4(caBasico)})", N4(indice), regra.ArtigoFormula);
            Passo("Área excedente", $"{N(areaConstruida)} − {N4(caBasico)} × {N(areaTerreno)}", M2(areaExcedente), regra.ArtigoFormula);
            if (contrapartida.HasValue)
                Passo("Contrapartida estimada", $"{N(areaExcedente)} × {N(vt.Value)} × {N4(indice)}", Rs(contrapartida.Value), regra.ArtigoFormula);

            void Obs(string tipo, string texto, string artigo) =>
                res.Observacoes.Add(new Observacao { Tipo = tipo, Texto = texto, Artigo = artigo });

            if (eiv)
                Obs("eiv", $"EIV obrigatório: a altura de {M(altura)} ultrapassa {M(regra.LimiteEiv.Valor)}.", regra.LimiteEiv.Artigo);

            if (e.Testadas.Count > 1)
                Obs("confirmar", "Lotes vizinhos estreitos só somam a testada depois de unificados na matrícula.", regra.TestadaMinima.Artigo);

            Obs("confirmar", "Altura básica do CA básico adotada como 20 m (6 pavimentos): o art. 132 ainda diz 19 m, mas o art. 125 passou para 20 m.", regra.AlturaBasica.Artigo);
            Obs("confirmar", "Recuos acima do regime calculados com o mesmo fator k da zona (R = k × H / 2).", regime.Artigo);

            if (zona.Id == "art125a")
                Obs("confirmar", "Confirmar se a outorga vale nas vias do art. 125-A: os arts. 130 a 135 citam só os arts. 125 e 126.", regra.ArtigoFormula);

            Obs("confirmar", "Pavimentos de garagem de uso exclusivo não entram na área excedente, mas contam na altura.", regra.ArtigoFormula);
            Obs("confirmar", "Confirmar com a prefeitura a partir de qual altura a outorga é cobrada (CA básico ou altura do regime).", regra.ArtigoFormula);

            if (contrapartida.HasValue)
                Obs("confirmar", "Contrapartida calculada como área excedente × Vt × I. Confirmar com a prefeitura.", regra.ArtigoFormula);

            if (e.Aeroporto)
                Obs("confirmar", "Atenção ao cone do aeroporto: altura sujeita ao DECEA/COMAER.", "Plano Diretor, art. 123, §4º");

            if (cidade.Elevador != null && e.Uso != "unifamiliar")
            {
                var desnivel = pav < 2 ? 0 : altTerreo + (pav - 2) * altTipo;
                var soHabitacao = e.Uso == "multifamiliar" || e.Uso == "residencial";
                var habitacao = soHabitacao || e.Uso == "misto" || e.Uso == "misto_geral";
                var exigeElevador = (habitacao && pav > cidade.Elevador.PavimentosHabitacao)
                                 || (!soHabitacao && desnivel > cidade.Elevador.DesnivelOutrosUsos + Eps);
                if (exigeElevador)
                    Obs("lei", "Elevador obrigatório nesta configuração.", cidade.Elevador.Artigo);
            }

            return res;
        }

        private static ResultadoOutorga NaoAplica(string motivo) =>
            new ResultadoOutorga { Aplica = false, Motivo = motivo };
    }
}
