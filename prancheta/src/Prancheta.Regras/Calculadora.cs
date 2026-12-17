using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Prancheta.Regras
{
    /// <summary>Monta os cenários de um lote, retangular ou irregular, com as regras de uma cidade.</summary>
    public static class Calculadora
    {
        private const double Eps = 1e-6;
        /// <summary>Desnível máximo aceito entre a calçada e o piso do térreo. Acima disso, provavelmente é erro de digitação.</summary>
        private const double CotaTerreoMaxima = 3;
        /// <summary>Inclinação máxima de rampa acessível (NBR 9050).</summary>
        private const double RampaAcessivel = 0.0833;
        private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

        private static string M(double v) => v.ToString("#,0.##", Br) + " m";
        private static string M2(double v) => v.ToString("#,0", Br) + " m²";
        private static string N(double v) => v.ToString("#,0.##", Br);

        public static Estudo Calcular(Cidade cidade, Entrada e)
        {
            var estudo = new Estudo { Cidade = cidade.Nome };
            var zona = cidade.Zonas.FirstOrDefault(z => z.Id == e.Zona);
            Validar(e, zona, estudo.Erros);
            if (estudo.Erros.Count > 0) return estudo;

            if (e.Poligono != null) e = PrepararIrregular(cidade, zona, e, estudo);
            zona = AplicarFaixa(cidade, zona, e, estudo);
            estudo.ZonaAplicada = zona.Nome;
            estudo.Testada = e.Testadas.Sum();
            estudo.AreaTerreno = e.Testadas.Sum() * e.Profundidade;

            if (e.Testadas.Count == 1)
            {
                CalcularArranjo(cidade, zona, e, "unico", estudo);
            }
            else
            {
                CalcularArranjo(cidade, zona, e, "unificado", estudo);
                CalcularArranjo(cidade, zona, e, "separados", estudo);
            }

            if (zona.Outorga && e.Testadas.Sum() >= 18 - Eps)
                estudo.Avisos.Add(Obs("confirmar", "A testada permite estudar altura maior com outorga onerosa. Este plugin ainda não calcula a outorga.", "Plano Diretor, arts. 130 a 135"));

            estudo.Cenarios = estudo.Cenarios.OrderByDescending(c => c.AreaConstruida).ToList();
            return estudo;
        }

        private static void Validar(Entrada e, Zona zona, List<string> erros)
        {
            bool Positivo(double v) => v > 0 && !double.IsNaN(v) && !double.IsInfinity(v);
            if (zona == null) erros.Add("Escolha a zona de altura do lote.");
            if (e.Poligono != null) ValidarIrregular(e, erros);
            else if (e.Testadas == null || e.Testadas.Count == 0 || e.Testadas.Any(t => !Positivo(t))) erros.Add("Informe a testada de cada lote, em metros.");
            if (e.Poligono == null && !Positivo(e.Profundidade)) erros.Add("Informe a profundidade do lote, em metros.");
            if (!Positivo(e.LarguraVia)) erros.Add("Informe a largura da rua, de muro a muro.");
            if (e.DistanciaEixo < 0) erros.Add("A distância até o eixo da avenida não pode ser negativa.");
            if (double.IsNaN(e.CotaTerreo) || Math.Abs(e.CotaTerreo) > CotaTerreoMaxima + Eps)
                erros.Add($"O piso acabado do térreo deve ficar entre {M(-CotaTerreoMaxima)} e {M(CotaTerreoMaxima)} da calçada.");
            if (!new[] { "unifamiliar", "multifamiliar", "misto", "comercial" }.Contains(e.Uso)) erros.Add("Escolha o uso do prédio.");
        }

        private static readonly string[] TiposDeLado = { "frente", "lateral", "fundos", "esquina", "ruaFundos" };

        private static void ValidarIrregular(Entrada e, List<string> erros)
        {
            var p = e.Poligono;
            if (p.Count < 3) { erros.Add("Marque o terreno no Revit, começando pela frente."); return; }
            if (p.Any(q => double.IsNaN(q.X + q.Y) || double.IsInfinity(q.X + q.Y))) { erros.Add("O contorno do terreno tem pontos inválidos. Marque de novo."); return; }
            if (Enumerable.Range(0, p.Count).Any(i => Poligonos.Lado(p, i) < 0.01)) { erros.Add("Há dois cantos no mesmo lugar. Marque o terreno de novo."); return; }
            if (Poligonos.SeCruza(p)) { erros.Add("Os lados do terreno se cruzam. Marque os cantos na ordem, contornando o lote."); return; }
            if (Poligonos.Area(p) <= 0) { erros.Add("O contorno do terreno está invertido. Marque de novo."); return; }
            if (e.Lados == null || e.Lados.Count != p.Count || e.Lados.Any(t => !TiposDeLado.Contains(t))) erros.Add("Informe o tipo de cada lado do terreno.");
            else if (!e.Lados.Contains("frente")) erros.Add("Indique qual lado do terreno é a frente.");
        }

        /// <summary>Tira do polígono os dados que as regras usam: testada, esquina e saída para outra rua.</summary>
        private static Entrada PrepararIrregular(Cidade cidade, Zona zona, Entrada e, Estudo estudo)
        {
            var p = e.Poligono;
            var frentes = Enumerable.Range(0, p.Count).Where(i => e.Lados[i] == "frente").ToList();
            var testada = frentes.Sum(i => Poligonos.Lado(p, i));
            if (frentes.Count > 1)
            {
                // Frente quebrada: usa a menor medida possível, em linha reta entre as pontas.
                var pontas = frentes.SelectMany(i => new[] { p[i], p[(i + 1) % p.Count] }).ToList();
                var reta = pontas.Max(a => pontas.Max(b => Poligonos.Distancia(a, b)));
                estudo.Avisos.Add(Obs("confirmar", $"A frente tem {frentes.Count} trechos: {M(testada)} somados ou {M(reta)} em linha reta. Foi usada a menor medida como testada.", ""));
                testada = Math.Min(testada, reta);
            }
            foreach (var r in zona.Regimes.Select(id => cidade.Regimes.First(x => x.Id == id)).Where(r => r.TestadaMinima.HasValue && Math.Abs(testada - r.TestadaMinima.Value) <= 0.30))
                estudo.Avisos.Add(Obs("confirmar", $"A testada marcada é de {M(testada)}, muito perto do mínimo de {M(r.TestadaMinima.Value)} do regime de {r.Nome}. Confira na matrícula.", r.Artigo));
            if (!e.Lados.Contains("fundos") && !e.Lados.Contains("ruaFundos"))
                estudo.Avisos.Add(Obs("confirmar", "Nenhum lado foi marcado como fundos, então não há recuo de fundos neste estudo. Confirme na prefeitura.", ""));
            estudo.Avisos.Add(Obs("confirmar", "O terreno marcado foi tratado como um lote só. Se tiver mais de uma matrícula, depende de unificação. Compare a área marcada com a da matrícula.", ""));
            return new Entrada
            {
                Cidade = e.Cidade, Zona = e.Zona, LarguraVia = e.LarguraVia, DistanciaEixo = e.DistanciaEixo, Uso = e.Uso,
                Aeroporto = e.Aeroporto, Patrimonio = e.Patrimonio, Poligono = p, Lados = e.Lados,
                Testadas = new List<double> { testada }, Profundidade = Poligonos.Area(p) / testada, // profundidade média
                Esquina = e.Lados.Contains("esquina"), AtravessaQuarteirao = e.Lados.Contains("ruaFundos")
            };
        }

        private static Zona AplicarFaixa(Cidade cidade, Zona zona, Entrada e, Estudo estudo)
        {
            if (!zona.FaixaEixo.HasValue) return zona;
            var faixa = zona.FaixaEixo.Value;
            if (!e.DistanciaEixo.HasValue)
            {
                estudo.Avisos.Add(Obs("confirmar", $"Esta zona só vale até {M(faixa)} do eixo da avenida ou um quarteirão, o que vier primeiro. Informe a distância para conferir.", "Plano Diretor, arts. 125-A e 126"));
                return zona;
            }
            var d = e.DistanciaEixo.Value;
            if (Math.Abs(d - faixa) <= e.Profundidade / 2)
                estudo.Avisos.Add(Obs("confirmar", $"Caso-limite: o lote está a {M(d)} do eixo, perto do limite de {M(faixa)}. Meça a partir do canto mais próximo da avenida.", "Plano Diretor, arts. 125-A e 126"));
            if (d <= faixa + Eps)
            {
                estudo.Avisos.Add(Obs("confirmar", "Confira também se o lote está no primeiro quarteirão da avenida.", "Plano Diretor, arts. 125-A e 126"));
                return zona;
            }
            var fora = cidade.Zonas.First(z => z.Id == zona.ZonaForaDaFaixa);
            estudo.Avisos.Add(Obs("lei", $"O lote está a {M(d)} do eixo, fora da faixa de {M(faixa)}. Foi aplicada a zona \"{fora.Nome}\".", "Plano Diretor, arts. 125-A e 126"));
            return fora;
        }

        private static void CalcularArranjo(Cidade cidade, Zona zona, Entrada e, string arranjo, Estudo estudo)
        {
            var lotes = arranjo == "separados" ? e.Testadas : new List<double> { e.Testadas.Sum() };
            foreach (var id in zona.Regimes)
            {
                var regime = cidade.Regimes.First(r => r.Id == id);
                var nome = regime.Nome + Sufixo(arranjo);
                var motivo = NaoAtende(regime, lotes, e, arranjo);
                if (motivo != null)
                {
                    estudo.Descartados.Add(new Descartado { Nome = nome, Motivo = motivo, Artigo = regime.Artigo });
                    continue;
                }

                var basico = Montar(cidade, zona, regime, e, arranjo, lotes, false);
                if (basico == null)
                {
                    estudo.Descartados.Add(new Descartado { Nome = nome, Motivo = "Os recuos ocupam o lote inteiro.", Artigo = regime.Artigo });
                }
                else estudo.Cenarios.Add(basico);

                if (!zona.FachadaAtiva || regime.FachadaAtiva == "proibida" || regime.RecuoFrente <= 0) continue;
                if (cidade.ViaFachadaAtiva == null || e.LarguraVia < cidade.ViaFachadaAtiva.Valor - Eps) continue;
                if (e.Uso == "unifamiliar" || e.Uso == "multifamiliar")
                {
                    estudo.Descartados.Add(new Descartado { Nome = nome + ", fachada ativa", Motivo = "Exige uso não residencial no térreo. Troque o uso para misto ou comercial.", Artigo = cidade.ViaFachadaAtiva.Artigo });
                    continue;
                }
                var ativa = Montar(cidade, zona, regime, e, arranjo, lotes, true);
                if (ativa == null) continue;
                if (basico != null && ativa.AreaConstruida <= basico.AreaConstruida + 0.5)
                    estudo.Descartados.Add(new Descartado { Nome = ativa.Nome, Motivo = "Permitida, mas não aumenta a área: a taxa de ocupação já é o limite.", Artigo = cidade.ViaFachadaAtiva.Artigo });
                else estudo.Cenarios.Add(ativa);
            }
        }

        private static string Sufixo(string arranjo) =>
            arranjo == "separados" ? ", lotes separados" : arranjo == "unificado" ? ", lotes unificados" : "";

        private static string NaoAtende(Regime r, List<double> lotes, Entrada e, string arranjo)
        {
            var motivos = new List<string>();
            var menor = lotes.Min();
            if (r.TestadaMinima.HasValue && menor < r.TestadaMinima.Value - Eps)
                motivos.Add($"exige testada de {M(r.TestadaMinima.Value)}; {(arranjo == "separados" ? "o menor lote" : "o lote")} tem {M(menor)}");
            if (r.ViaMinima.HasValue && e.LarguraVia < r.ViaMinima.Value - Eps)
                motivos.Add($"exige rua de {M(r.ViaMinima.Value)}; esta tem {M(e.LarguraVia)}");
            if (motivos.Count == 0) return null;
            var texto = string.Join(" e ", motivos);
            return char.ToUpper(texto[0], Br) + texto.Substring(1) + ".";
        }

        private static Cenario Montar(Cidade cidade, Zona zona, Regime r, Entrada e, string arranjo, List<double> lotes, bool ativa)
        {
            var R = r.FatorRecuo.HasValue ? r.FatorRecuo.Value * r.Altura / 2 : 0;
            var temR = r.FatorRecuo.HasValue;
            var frente = ativa ? 0 : r.RecuoFrente;
            // Lote que atravessa o quarteirão tem recuo de frente nas duas ruas.
            var fundos = e.AtravessaQuarteirao ? r.RecuoFrente : temR ? R : r.RecuoFundos;
            var lateral = temR ? R : 0;
            var secundario = temR ? R : r.RecuoSecundario;

            var c = new Cenario
            {
                Id = $"{r.Id}-{arranjo}{(ativa ? "-ativa" : "")}",
                Nome = r.Nome + Sufixo(arranjo) + (ativa ? ", fachada ativa" : ""),
                Regime = r.Id,
                Arranjo = arranjo,
                FachadaAtiva = ativa,
                Altura = r.Altura,
                AlturaFisicaMaxima = r.Altura * (1 + (cidade.FolgaSoleira?.Valor ?? 0) + (cidade.FolgaTerreo?.Valor ?? 0)),
                AlturaTipo = cidade.AlturaPavimento,
                AlturaTerreo = e.Uso == "misto" || e.Uso == "comercial" ? cidade.AlturaTerreoComercial : cidade.AlturaPavimento,
                AreaTerreno = lotes.Sum() * e.Profundidade,
                Recuos = new Recuos { Frente = frente, Fundos = fundos, Esquerda = lateral, Direita = e.Esquina ? secundario : lateral }
            };

            var (util, tolerancia) = AlturaUtil(cidade, r, e, frente);
            var contas = new List<string>();
            var projecoes = new List<double>();
            var dividido = false;
            if (e.Poligono != null)
            {
                var fundosPorLado = temR ? R : r.RecuoFundos;
                c.RecuosPorLado = e.Lados.Select(t => t == "frente" ? frente : t == "fundos" ? fundosPorLado : t == "esquina" ? secundario : t == "ruaFundos" ? r.RecuoFrente : lateral).ToList();
                var partes = Poligonos.Recuar(e.Poligono, c.RecuosPorLado);
                if (partes.Count == 0) return null;
                dividido = partes.Count > 1;
                c.ProjecaoPelosRecuos = Poligonos.Area(partes[0]);
                c.Projecao = Math.Min(c.ProjecaoPelosRecuos, c.AreaTerreno * r.TaxaOcupacao);
                projecoes.Add(c.Projecao);
                contas.Add("medida no formato do lote");
                c.Volumes.Add(Caixa(partes[0], e.CotaTerreo, util));
            }
            else
            {
                var profundidadeUtil = e.Profundidade - frente - fundos;
                if (profundidadeUtil <= Eps) return null;

                var x = 0.0;
                for (var i = 0; i < lotes.Count; i++)
                {
                    var direita = e.Esquina && i == lotes.Count - 1 ? secundario : lateral;
                    var largura = lotes[i] - lateral - direita;
                    if (largura <= Eps) return null;
                    var bruta = largura * profundidadeUtil;
                    c.ProjecaoPelosRecuos += bruta;
                    projecoes.Add(Math.Min(bruta, lotes[i] * e.Profundidade * r.TaxaOcupacao));
                    c.Projecao += projecoes[i];
                    c.Volumes.Add(Caixa(new List<Ponto> { new Ponto(x + lateral, frente), new Ponto(x + lateral + largura, frente), new Ponto(x + lateral + largura, frente + profundidadeUtil), new Ponto(x + lateral, frente + profundidadeUtil) }, e.CotaTerreo, util));
                    contas.Add($"{N(largura)} × {N(profundidadeUtil)}");
                    x += lotes[i];
                }
            }
            c.LimitadoPelaTaxa = c.Projecao < c.ProjecaoPelosRecuos - 0.01;
            c.TaxaOcupacao = c.Projecao / c.AreaTerreno;
            c.Pavimentos = ContarPavimentos(util, c.AlturaTerreo, c.AlturaTipo, (cidade.FolgaTerreo?.Valor ?? 0) * r.Altura);
            if (c.Pavimentos == 0) return null;
            c.AreaConstruida = c.Projecao * c.Pavimentos;
            var limitadoPeloIndice = false;
            if (r.IndiceMaximo.HasValue)
            {
                // Com mais de um lote, cada um respeita o próprio índice.
                var soma = 0.0;
                for (var i = 0; i < lotes.Count; i++)
                    soma += Math.Min(projecoes[i] * c.Pavimentos, lotes[i] * e.Profundidade * r.IndiceMaximo.Value);
                limitadoPeloIndice = soma < c.AreaConstruida - 0.01;
                c.AreaConstruida = soma;
            }
            c.Indice = c.AreaConstruida / c.AreaTerreno;

            // Quando a conta não vem direto do texto da lei, o cenário inteiro fica "a confirmar".
            c.Certeza = ativa && r.FachadaAtiva == "confirmar" ? "confirmar" : "lei";

            EscreverPassos(cidade, r, e, c, contas, R, limitadoPeloIndice, util, tolerancia);
            EscreverObservacoes(cidade, zona, r, e, c, util);
            if (dividido) c.Observacoes.Insert(0, Obs("confirmar", "Os recuos dividem o lote em mais de uma área. Só a maior foi considerada.", r.Artigo));
            return c;
        }

        private static Volume Caixa(List<Ponto> p, double baseVolume, double altura)
        {
            double x = p.Min(q => q.X), y = p.Min(q => q.Y);
            return new Volume { X = x, Y = y, Largura = p.Max(q => q.X) - x, Profundidade = p.Max(q => q.Y) - y, Base = baseVolume, Altura = altura, Pontos = p };
        }

        /// <summary>
        /// Altura disponível a partir do piso acabado do térreo (Código de Obras, art. 17).
        /// Prédio recuado: a altura é medida da soleira, então vale inteira.
        /// Prédio no alinhamento: a altura é medida do passeio. O desnível da soleira até a tolerância não conta; o que passar dela sai da altura.
        /// Térreo abaixo da calçada não ganha altura.
        /// </summary>
        private static (double util, double tolerancia) AlturaUtil(Cidade cidade, Regime r, Entrada e, double recuoFrente)
        {
            var tolerancia = (cidade.FolgaSoleira?.Valor ?? 0) * r.Altura;
            var excesso = recuoFrente > Eps ? 0 : Math.Max(0, e.CotaTerreo - tolerancia);
            return (r.Altura - excesso, tolerancia);
        }

        /// <summary>O acréscimo do térreo em relação ao pavimento tipo não conta, até a folga prevista na lei.</summary>
        public static int ContarPavimentos(double altura, double terreo, double tipo, double folga)
        {
            var contaTerreo = terreo - Math.Min(Math.Max(0, terreo - tipo), folga);
            if (contaTerreo > altura + Eps) return 0;
            return 1 + (int)Math.Floor((altura - contaTerreo) / tipo + Eps);
        }

        private static void EscreverPassos(Cidade cidade, Regime r, Entrada e, Cenario c, List<string> contas, double R, bool limitadoPeloIndice, double util, double tolerancia)
        {
            void P(string rotulo, string conta, string resultado, string artigo) =>
                c.Passos.Add(new Passo { Rotulo = rotulo, Conta = conta, Resultado = resultado, Artigo = artigo });

            var semFundos = e.Poligono != null && !e.Lados.Contains("fundos");
            if (e.Poligono != null) P("Testada", "medida nos pontos marcados", M(e.Testadas[0]), "");
            P("Altura máxima", "", M(r.Altura), r.Artigo);
            if (Math.Abs(e.CotaTerreo) > Eps)
            {
                var artigo = cidade.FolgaSoleira?.Artigo ?? "";
                var conta = c.Recuos.Frente > Eps ? "prédio recuado: a altura é medida da soleira"
                    : e.CotaTerreo < 0 ? "abaixo da calçada: a altura continua medida do passeio"
                    : util < r.Altura - Eps ? $"no alinhamento: passa da tolerância de {M(tolerancia)} da soleira"
                    : $"no alinhamento: dentro da tolerância de {M(tolerancia)} da soleira";
                P("Piso acabado do térreo", conta, Cota(e.CotaTerreo) + " da calçada", artigo);
                if (util < r.Altura - Eps) P("Altura a partir do térreo", $"{N(r.Altura)} − {N(r.Altura - util)}", M(util), artigo);
            }
            P("Recuo de frente", c.FachadaAtiva ? "dispensado pela fachada ativa" : "", M(c.Recuos.Frente), c.FachadaAtiva ? cidade.ViaFachadaAtiva.Artigo : r.Artigo);
            if (r.FatorRecuo.HasValue)
                P(e.AtravessaQuarteirao || semFundos ? "Recuos laterais" : "Recuos laterais e de fundos", $"{N(r.FatorRecuo.Value)} × {N(r.Altura)} / 2", M(R), r.Artigo);
            else
            {
                P("Recuos laterais", "", "isentos", r.Artigo);
                if (!e.AtravessaQuarteirao && !semFundos) P("Recuo de fundos", "", M(c.Recuos.Fundos), r.Artigo);
            }
            if (e.AtravessaQuarteirao) P("Recuo na segunda rua", "", M(c.Recuos.Fundos), r.Artigo);
            if (e.Esquina) P("Recuo secundário da esquina", "", M(r.FatorRecuo.HasValue ? R : r.RecuoSecundario), r.Artigo);
            P("Projeção pelos recuos", string.Join(" + ", contas), M2(c.ProjecaoPelosRecuos), "");
            P($"Limite da taxa de ocupação ({r.TaxaOcupacao * 100:0}%)", $"{N(r.TaxaOcupacao)} × {N(c.AreaTerreno)}", M2(r.TaxaOcupacao * c.AreaTerreno), r.Artigo);
            P("Projeção adotada", c.LimitadoPelaTaxa ? "limitada pela taxa de ocupação" : "limitada pelos recuos", M2(c.Projecao), "");
            P("Pavimentos", c.AlturaTerreo > c.AlturaTipo ? $"térreo de {M(c.AlturaTerreo)} e tipo de {M(c.AlturaTipo)}" : $"{M(c.AlturaTipo)} de piso a piso", c.Pavimentos.ToString(Br), "");
            P("Área construída estimada", limitadoPeloIndice ? $"limitada pelo índice de {N(r.IndiceMaximo.Value)}" : $"{N(c.Projecao)} × {c.Pavimentos}", M2(c.AreaConstruida), "");
            P("Índice resultante", $"{N(c.AreaConstruida)} / {N(c.AreaTerreno)}", c.Indice.ToString("0.00", Br), "");
        }

        private static void EscreverObservacoes(Cidade cidade, Zona zona, Regime r, Entrada e, Cenario c, double util)
        {
            var o = c.Observacoes;
            var artigoSoleira = cidade.FolgaSoleira?.Artigo ?? "";
            if (e.CotaTerreo > Eps)
            {
                var rampa = e.CotaTerreo / RampaAcessivel;
                o.Add(Obs("lei", $"O desnível de {M(e.CotaTerreo)} até a calçada deve ser vencido dentro do lote: degraus e rampas não podem avançar sobre o passeio. Uma rampa acessível ({RampaAcessivel * 100:0.##}%) precisa de cerca de {M(rampa)} de comprimento.", "Código de Obras, arts. 90 e 91; NBR 9050"));
                if (c.Recuos.Frente > Eps && rampa > c.Recuos.Frente + Eps)
                    o.Add(Obs("confirmar", $"A rampa não cabe em linha reta no recuo de frente de {M(c.Recuos.Frente)}. Será preciso dobrá-la ou entrar com ela no prédio.", ""));
                if (c.Recuos.Frente > Eps)
                    o.Add(Obs("confirmar", $"Como o prédio é recuado, a altura foi medida da soleira, a {M(e.CotaTerreo)} da calçada. O topo fica a {M(e.CotaTerreo + util)} da calçada. Confirme com a prefeitura.", artigoSoleira + ", §1º"));
                else if (util < r.Altura - Eps)
                    o.Add(Obs("lei", $"No alinhamento, a altura é medida do passeio. O térreo passa {M(r.Altura - util)} da tolerância da soleira, e essa diferença sai da altura do prédio.", artigoSoleira));
            }
            else if (e.CotaTerreo < -Eps)
                o.Add(Obs("confirmar", $"O térreo fica {M(-e.CotaTerreo)} abaixo da calçada. A altura não foi aumentada por isso. Confira se o pavimento conta como semienterrado ou subsolo.", "Código de Obras, arts. 19 e 20"));
            if (c.Arranjo == "unificado")
                o.Add(Obs("confirmar", "Depende da unificação dos lotes na matrícula (remembramento).", r.Artigo));
            if (c.FachadaAtiva && r.FachadaAtiva == "confirmar")
                o.Add(Obs("confirmar", $"A lei não diz se a dispensa do recuo de frente vale também no regime de {r.Nome}.", cidade.ViaFachadaAtiva.Artigo));
            if (c.FachadaAtiva && e.Esquina)
                o.Add(Obs("confirmar", "O recuo secundário da esquina foi mantido. Confirme se a fachada ativa também o dispensa.", cidade.ViaFachadaAtiva.Artigo));
            if (c.FachadaAtiva && e.AtravessaQuarteirao)
                o.Add(Obs("confirmar", "A fachada ativa foi aplicada só na rua principal. O recuo na segunda rua foi mantido.", cidade.ViaFachadaAtiva.Artigo));
            if (e.Esquina)
                o.Add(Obs("lei", "Na esquina, você pode escolher qual das faces leva o recuo principal. Aqui ele está na rua principal.", "Plano Diretor, art. 123"));
            if (e.AtravessaQuarteirao && r.FatorRecuo.HasValue)
                o.Add(Obs("confirmar", $"O recuo de {M(r.RecuoFrente)} nas duas ruas foi estendido ao regime de {r.Nome}.", "Plano Diretor, art. 123, §2º"));
            if (cidade.Permeabilidade != null)
                o.Add(Obs("lei", $"Manter {M2(c.AreaTerreno * cidade.Permeabilidade.Valor)} de solo permeável e com vegetação ({cidade.Permeabilidade.Valor * 100:0}% do terreno). Sobram {M2(c.AreaTerreno - c.Projecao)} fora da projeção.", cidade.Permeabilidade.Artigo));

            if (cidade.Elevador != null && e.Uso != "unifamiliar")
            {
                var desnivel = c.Pavimentos < 2 ? 0 : c.AlturaTerreo + (c.Pavimentos - 2) * c.AlturaTipo;
                var habitacao = e.Uso == "multifamiliar" || e.Uso == "misto";
                c.Elevador = (habitacao && c.Pavimentos > cidade.Elevador.PavimentosHabitacao)
                          || (e.Uso != "multifamiliar" && desnivel > cidade.Elevador.DesnivelOutrosUsos + Eps);
                o.Add(Obs("lei", c.Elevador ? "Elevador obrigatório." : "Elevador não é obrigatório nesta configuração.", cidade.Elevador.Artigo));
            }
            if (cidade.FolgaSoleira != null && cidade.FolgaTerreo != null)
                o.Add(Obs("confirmar", $"A altura física pode chegar a {M(c.AlturaFisicaMaxima)} somando as folgas de soleira e de térreo. Isso não cria pavimento extra.", $"{cidade.FolgaSoleira.Artigo}; {cidade.FolgaTerreo.Artigo}"));

            foreach (var x in cidade.Exigencias)
            {
                if (x.Zonas != null && !x.Zonas.Contains(zona.Id)) continue;
                if (x.Regimes != null && !x.Regimes.Contains(r.Id)) continue;
                var vale = x.Quando == "sempre"
                        || (x.Quando == "recuoFrente" && c.Recuos.Frente > 0)
                        || (x.Quando == "fachadaAtiva" && c.FachadaAtiva)
                        || (x.Quando == "aeroporto" && e.Aeroporto)
                        || (x.Quando == "patrimonio" && e.Patrimonio);
                if (vale) o.Add(Obs(x.Tipo, x.Texto, x.Artigo));
            }
        }

        private static string Cota(double v) => (v > 0 ? "+" : v < 0 ? "−" : "") + M(Math.Abs(v));

        private static Observacao Obs(string tipo, string texto, string artigo) =>
            new Observacao { Tipo = tipo, Texto = texto, Artigo = artigo };
    }
}
