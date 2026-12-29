using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Prancheta.Regras;

var falhas = 0; var total = 0;
void Igual(string nome, double esperado, double obtido, double tol = 0.5)
{
    total++;
    var ok = Math.Abs(esperado - obtido) <= tol;
    if (!ok) falhas++;
    Console.WriteLine($"{(ok ? "ok   " : "FALHA")} {nome}: esperado {esperado}, obtido {Math.Round(obtido, 3)}");
}
void Certo(string nome, bool ok) { total++; if (!ok) falhas++; Console.WriteLine($"{(ok ? "ok   " : "FALHA")} {nome}"); }

var pelotas = Cidade.LerPasta(Path.Combine(AppContext.BaseDirectory, "cidades")).First(c => c.Id == "pelotas");
Entrada E(double[] t, double p, double via, string zona = "geral", string uso = "misto") =>
    new Entrada { Testadas = t.ToList(), Profundidade = p, LarguraVia = via, Zona = zona, Uso = uso };
Estudo C(Entrada e) => Calculadora.Calcular(pelotas, e);
Cenario Ce(Estudo s, string id) => s.Cenarios.FirstOrDefault(c => c.Id == id) ?? throw new Exception($"cenário {id} não existe. Há: {string.Join(", ", s.Cenarios.Select(c => c.Id))}");

Console.WriteLine("\nR. Paul Cézanne, 3 lotes de 10 × 30 m, rua de 22 m (validado pelo arquiteto)");
var pc = C(E(new double[] { 10, 10, 10 }, 30, 22));
var a = Ce(pc, "h10-unificado");
Igual("10 m, projeção pelos recuos", 690, a.ProjecaoPelosRecuos); Igual("10 m, projeção com TO", 630, a.Projecao);
Igual("10 m, pavimentos", 3, a.Pavimentos, 0); Igual("10 m, área", 1890, a.AreaConstruida); Igual("10 m, índice", 2.1, a.Indice, 0.01);
Igual("10 m sem unificar, área", 1890, Ce(pc, "h10-separados").AreaConstruida);
var b = Ce(pc, "h13-unificado");
Igual("13 m, R", 2.6, b.Recuos.Esquerda, 0.001); Igual("13 m, projeção", 580, b.Projecao); Igual("13 m, pavimentos", 4, b.Pavimentos, 0);
Igual("13 m, área", 2321, b.AreaConstruida, 1); Igual("13 m, índice", 2.6, b.Indice, 0.03); Certo("13 m sem elevador obrigatório", !b.Elevador);
var f = Ce(pc, "h13-unificado-ativa");
Igual("13 m fachada ativa, projeção pelos recuos", 680, f.ProjecaoPelosRecuos); Igual("13 m fachada ativa, área", 2520, f.AreaConstruida);
Igual("13 m fachada ativa, índice", 2.8, f.Indice, 0.01); Certo("13 m fachada ativa fica a confirmar", f.Certeza == "confirmar");
Certo("13 m com lotes separados é descartado", pc.Descartados.Any(d => d.Nome.StartsWith("13 m, lotes separados")));
Igual("13 m, altura física", 14.95, b.AlturaFisicaMaxima, 0.001);

Console.WriteLine("\nLotes de comparação da skill");
var s15 = C(E(new double[] { 15 }, 24, 16));
Igual("15 × 24, 10 m", 756, Ce(s15, "h10-unico").AreaConstruida); Igual("15 × 24, 13 m", 682, Ce(s15, "h13-unico").AreaConstruida);
var s30 = C(E(new double[] { 30 }, 24, 16));
Igual("30 × 24, 10 m", 1512, Ce(s30, "h10-unico").AreaConstruida); Igual("30 × 24, 13 m", 1726, Ce(s30, "h13-unico").AreaConstruida);
var t = C(E(new double[] { 15 }, 40, 14, "art125", "multifamiliar"));
Igual("15 × 40 no art. 125, R", 3.5, Ce(t, "h20p-unico").Recuos.Fundos, 0.001); Igual("15 × 40, 20 m", 1560, Ce(t, "h20p-unico").AreaConstruida);
Igual("15 × 40, 20 m, pavimentos", 6, Ce(t, "h20p-unico").Pavimentos, 0); Igual("15 × 40, 10 m", 1260, Ce(t, "h10-unico").AreaConstruida);
Certo("20 m exige elevador", Ce(t, "h20p-unico").Elevador); Certo("13 m descartado em rua de 14 m", t.Descartados.Any(d => d.Nome == "13 m"));

Console.WriteLine("\nLimites e casos especiais");
Certo("testada de 12 m alcança 13 m", C(E(new double[] { 12 }, 30, 16)).Cenarios.Any(c => c.Regime == "h13"));
Certo("testada de 11,99 m não alcança 13 m", C(E(new double[] { 11.99 }, 30, 16)).Cenarios.All(c => c.Regime != "h13"));
Certo("rua de 15,99 m não alcança 13 m", C(E(new double[] { 12 }, 30, 15.99)).Cenarios.All(c => c.Regime != "h13"));
Certo("rua de 19,99 m não tem fachada ativa", C(E(new double[] { 30 }, 30, 19.99)).Cenarios.All(c => !c.FachadaAtiva));
Certo("residencial não tem fachada ativa", C(E(new double[] { 30 }, 30, 22, "geral", "multifamiliar")).Cenarios.All(c => !c.FachadaAtiva));
var av = E(new double[] { 18 }, 30, 30, "art126"); av.DistanciaEixo = 60;
var avs = C(av); Igual("art. 126, R", 3.75, Ce(avs, "h25-unico").Recuos.Esquerda, 0.001); Igual("art. 126, pavimentos", 8, Ce(avs, "h25-unico").Pavimentos, 0);
Certo("25 m não admite fachada ativa", avs.Cenarios.All(c => !(c.Regime == "h25" && c.FachadaAtiva)));
av.DistanciaEixo = 130; Certo("a 130 m do eixo cai na regra geral", C(av).Cenarios.All(c => c.Regime != "h25"));
av.DistanciaEixo = 100; Certo("a 100 m exatos continua na faixa", C(av).Cenarios.Any(c => c.Regime == "h25"));
av.DistanciaEixo = 105; Certo("a 105 m avisa caso-limite", C(av).Avisos.Any(o => o.Texto.StartsWith("Caso-limite")));
var esq = E(new double[] { 15 }, 30, 12); esq.Esquina = true;
Igual("esquina no regime de 10 m, recuo secundário", 2.5, Ce(C(esq), "h10-unico").Recuos.Direita, 0.001);
var atr = E(new double[] { 15 }, 40, 12); atr.AtravessaQuarteirao = true;
Igual("atravessa o quarteirão, segunda rua", 4, Ce(C(atr), "h10-unico").Recuos.Fundos, 0.001);
var lar = C(E(new double[] { 12 }, 30, 25, "laranjal")); Igual("Laranjal, pavimentos", 2, lar.Cenarios.Single().Pavimentos, 0);
Certo("lote raso demais é descartado, sem erro", C(E(new double[] { 10 }, 6, 10)).Cenarios.Count == 0);
Certo("dados vazios geram aviso, sem erro", C(new Entrada()).Erros.Count == 3);

Console.WriteLine("\nLotes irregulares");
List<Ponto> Pol(params double[] v) => Enumerable.Range(0, v.Length / 2).Select(i => new Ponto(v[2 * i], v[2 * i + 1])).ToList();
Entrada I(List<Ponto> p, double via = 16, string zona = "geral", params string[] lados) => new Entrada { Poligono = p, Lados = lados.Length > 0 ? lados.ToList() : Poligonos.SugerirLados(p), LarguraVia = via, Zona = zona, Uso = "misto" };
// O mesmo retângulo, digitado ou marcado, tem que dar o mesmo resultado.
foreach (var (w, p, via, zona) in new[] { (30.0, 30.0, 22.0, "geral"), (15, 24, 16, "geral"), (15, 40, 14, "art125"), (18, 33.7, 30, "art126"), (12, 30, 25, "laranjal"), (11.37, 28.4, 12, "zppc") })
{
    var ret = C(E(new[] { w }, p, via, zona)); var irr = C(I(Pol(0, 0, w, 0, w, p, 0, p), via, zona));
    Certo($"{w} × {p} ({zona}): marcado = digitado", ret.Cenarios.Count == irr.Cenarios.Count && ret.Cenarios.All(c => Math.Abs(c.AreaConstruida - Ce(irr, c.Id).AreaConstruida) < 0.01));
}
var esqI = C(I(Pol(0, 0, 15, 0, 15, 30, 0, 30), 12, "geral", "frente", "esquina", "fundos", "lateral"));
Igual("esquina marcada = digitada", Ce(C(esq), "h10-unico").ProjecaoPelosRecuos, Ce(esqI, "h10-unico").ProjecaoPelosRecuos, 0.001);
var atrI = C(I(Pol(0, 0, 15, 0, 15, 40, 0, 40), 12, "geral", "frente", "lateral", "ruaFundos", "lateral"));
Igual("duas ruas marcado = digitado", Ce(C(atr), "h10-unico").ProjecaoPelosRecuos, Ce(atrI, "h10-unico").ProjecaoPelosRecuos, 0.001);
// Conta à mão: trapézio de frente 20, profundidade 30 e fundos 14, regime de 10 m (frente 4, fundos 3, sem laterais).
var trap = Ce(C(I(Pol(0, 0, 20, 0, 17, 30, 3, 30), 12)), "h10-unico");
Igual("trapézio, área do terreno", 510, trap.AreaTerreno, 0.001);
Igual("trapézio, projeção", ((20 - 0.2 * 4) + (20 - 0.2 * 27)) / 2 * 23, trap.ProjecaoPelosRecuos, 0.001);
var horario = Poligonos.Orientar(Pol(20, 0, 0, 0, 3, 30, 17, 30));
Certo("marcação no sentido contrário mantém a frente", Poligonos.Area(horario) > 0 && horario[0].X == 0 && horario[1].X == 20);
Certo("sugestão de lados em lote de 4 lados", string.Join(",", Poligonos.SugerirLados(Pol(0, 0, 20, 0, 17, 30, 3, 30))) == "frente,lateral,fundos,lateral");
Certo("sugestão em lote de 5 lados", string.Join(",", Poligonos.SugerirLados(Pol(0, 0, 20, 0, 20, 25, 10, 30, 0, 25))) == "frente,lateral,fundos,fundos,lateral");
Certo("lados cruzados são recusados", C(I(Pol(0, 0, 20, 0, 0, 30, 20, 30), 16, "geral", "frente", "lateral", "fundos", "lateral")).Erros.Count == 1);
Certo("triângulo avisa que não há fundos", C(I(Pol(0, 0, 20, 0, 10, 30))).Avisos.Any(o => o.Texto.StartsWith("Nenhum lado")));
Certo("testada de 11,90 m avisa que está perto de 12", C(I(Pol(0, 0, 11.9, 0, 11.9, 30, 0, 30))).Avisos.Any(o => o.Texto.Contains("muito perto")));
Igual("frente quebrada usa a linha reta", 20, C(I(Pol(0, 0, 10, -2, 20, 0, 20, 30, 0, 30), 16, "geral", "frente", "frente", "lateral", "fundos", "lateral")).Testada, 0.001);

// Conferência independente: conta, numa malha fina, os pontos que respeitam todos os recuos.
double DistSeg(Ponto q, Ponto a, Ponto b2) { var dx = b2.X - a.X; var dy = b2.Y - a.Y; var k = Math.Max(0, Math.Min(1, ((q.X - a.X) * dx + (q.Y - a.Y) * dy) / (dx * dx + dy * dy))); return Poligonos.Distancia(q, new Ponto(a.X + k * dx, a.Y + k * dy)); }
bool Dentro(Ponto q, List<Ponto> p) { var d = false; for (int i = 0, j = p.Count - 1; i < p.Count; j = i++) if ((p[i].Y > q.Y) != (p[j].Y > q.Y) && q.X < (p[j].X - p[i].X) * (q.Y - p[i].Y) / (p[j].Y - p[i].Y) + p[i].X) d = !d; return d; }
var sorte = new Random(7); int convexos = 0, concavos = 0; double piorConvexo = 0; var violou = 0; double piorPerda = 0;
for (var caso = 0; caso < 400; caso++)
{
    var n = sorte.Next(4, 9); var p = new List<Ponto>();
    for (var i = 0; i < n; i++) { var ang = 2 * Math.PI * (i + sorte.NextDouble() * 0.7) / n; var raio = (caso % 2 == 0 ? 12 : 5) + sorte.NextDouble() * (caso % 2 == 0 ? 10 : 17); p.Add(new Ponto(raio * Math.Cos(ang), raio * Math.Sin(ang))); }
    if (Poligonos.SeCruza(p)) continue;
    var rec = p.Select(_ => sorte.Next(3) == 0 ? 0 : sorte.NextDouble() * 4).ToList();
    var partes = Poligonos.Recuar(p, rec); var area = partes.Sum(Poligonos.Area);
    double Giro(int i) { Ponto a = p[i], b2 = p[(i + 1) % n], c2 = p[(i + 2) % n]; return (b2.X - a.X) * (c2.Y - b2.Y) - (b2.Y - a.Y) * (c2.X - b2.X); }
    var convexo = Enumerable.Range(0, n).All(i => Giro(i) > 0);
    const double passo = 0.1; double livre = 0;
    for (var x = -22.0; x < 22; x += passo) for (var y = -22.0; y < 22; y += passo)
    {
        var q = new Ponto(x + 0.013, y + 0.017);
        var noLote = Dentro(q, p); var emParte = partes.Any(k => Dentro(q, k));
        var respeita = noLote && Enumerable.Range(0, n).All(i => DistSeg(q, p[i], p[(i + 1) % n]) >= rec[i]);
        if (respeita) livre += passo * passo;
        if (emParte && (!noLote || Enumerable.Range(0, n).Any(i => DistSeg(q, p[i], p[(i + 1) % n]) < rec[i] - 0.005))) violou++;
    }
    if (Math.Abs(livre - area) > 12) Console.WriteLine($"DBG conv={convexo} livre={livre:0.0} area={area:0.0} partes={partes.Count} viol={violou} P={string.Join(" ", p.Select(q => $"{q.X:0.0};{q.Y:0.0}"))} R={string.Join(" ", rec.Select(v => v.ToString("0.0")))}");
    if (convexo) { convexos++; piorConvexo = Math.Max(piorConvexo, Math.Abs(livre - area)); } else { concavos++; piorPerda = Math.Max(piorPerda, livre - area); }
}
Console.WriteLine($"     {convexos} lotes convexos e {concavos} com canto reentrante; maior diferença {piorConvexo:0.0} e {piorPerda:0.0} m²");
Certo("nenhum ponto da envoltória invade um recuo", violou == 0);
Certo("sorteio cobriu os dois tipos de lote", convexos > 20 && concavos > 100);

Console.WriteLine("\nPiso acabado do térreo acima da calçada (Código de Obras, art. 17)");
Entrada Cota(Entrada e, double cota) { e.CotaTerreo = cota; return e; }
var rec0 = Ce(C(E(new double[] { 15 }, 30, 16, "geral", "multifamiliar")), "h10-unico");
var rec5 = Ce(C(Cota(E(new double[] { 15 }, 30, 16, "geral", "multifamiliar"), 0.5)), "h10-unico");
Igual("recuado, base do volume no piso do térreo", 0.5, rec5.Volumes[0].Base, 0.001);
Igual("recuado, altura medida da soleira", 10, rec5.Volumes[0].Altura, 0.001);
Igual("recuado, mesmos pavimentos", rec0.Pavimentos, rec5.Pavimentos, 0);
Certo("recuado, interpretação fica a confirmar", rec5.Observacoes.Any(o => o.Tipo == "confirmar" && o.Texto.Contains("medida da soleira")));
Certo("rampa de 0,50 m não cabe em 4 m de recuo", rec5.Observacoes.Any(o => o.Texto.StartsWith("A rampa não cabe")));
Certo("sem cota, nada muda", rec0.Volumes[0].Base == 0 && rec0.Passos.All(p => p.Rotulo != "Piso acabado do térreo"));
Cenario Zppc(double cota) => Ce(C(Cota(E(new double[] { 12 }, 30, 12, "zppc", "multifamiliar"), cota)), "h10z-unico");
Igual("alinhamento, 0,50 m está na tolerância de 5%", 10, Zppc(0.5).Volumes[0].Altura, 0.001);
Igual("alinhamento, 0,80 m perde 0,30 m", 9.7, Zppc(0.8).Volumes[0].Altura, 0.001);
Igual("alinhamento, 0,80 m mantém 3 pavimentos", 3, Zppc(0.8).Pavimentos, 0);
Igual("alinhamento, 1,60 m cai para 2 pavimentos", 2, Zppc(1.6).Pavimentos, 0);
Igual("abaixo da calçada não ganha altura", 10, Zppc(-0.5).Volumes[0].Altura, 0.001);
Igual("abaixo da calçada, base negativa", -0.5, Zppc(-0.5).Volumes[0].Base, 0.001);
Certo("cota de 5 m é recusada", C(Cota(E(new double[] { 15 }, 30, 16), 5)).Erros.Any(x => x.Contains("piso acabado")));

Console.WriteLine("\nOutra cidade, só trocando o arquivo (regras fictícias)");
var json = @"{""id"":""teste"",""nome"":""Cidade de teste"",""zonas"":[{""id"":""z"",""nome"":""Z"",""regimes"":[""r""]}],""regimes"":[{""id"":""r"",""nome"":""12 m"",""artigo"":""art. X"",""altura"":12,""taxaOcupacao"":0.5,""indiceMaximo"":1.5,""recuoFrente"":4,""recuoFundos"":3}]}";
var outra = Calculadora.Calcular(Cidade.Ler(json), E(new double[] { 20 }, 30, 14, "z"));
Igual("índice máximo limita a área", 900, outra.Cenarios.Single().AreaConstruida);
Certo("cidade sem regra de balanço deixa balanço nulo", outra.Cenarios.Single().Limites.Balanco == null && outra.Cenarios.Single().Passos.All(p => p.Rotulo != "Balanço máximo"));
Certo("cidade nova entra como rascunho", Cidade.Ler(json).Situacao == "rascunho");
var recusou = false; try { Cidade.Ler(json.Replace("art. X", "")); } catch (InvalidDataException) { recusou = true; }
Certo("arquivo sem artigo é recusado", recusou);

Console.WriteLine("\nLimites do quadro de áreas — lote de referência (800,00 m², h13, logradouro 18 m)");
var loteRef = Ce(C(E(new double[] { 20 }, 40, 18, "geral", "multifamiliar")), "h13-unico");
var lim = loteRef.Limites;
Igual("área do terreno do lote de referência", 800.0, loteRef.AreaTerreno, 0.01);
Igual("altura do regime", 13.0, lim.Altura.Regime, 0.001);
Igual("folga de térreo (10%)", 1.30, lim.Altura.Folgas[0].Valor, 0.001);
Igual("folga de soleira (5%)", 0.65, lim.Altura.Folgas[1].Valor, 0.001);
Igual("altura física máxima", 14.95, lim.Altura.Maxima, 0.001);
Igual("altura física máxima bate com Cenario.AlturaFisicaMaxima", loteRef.AlturaFisicaMaxima, lim.Altura.Maxima, 0.001);
Certo("conta da altura formatada", lim.Altura.Conta == "13,00 + 1,30 + 0,65 = 14,95 m");
Certo("artigos das folgas presentes", lim.Altura.Folgas[0].Artigo.Contains("18") && lim.Altura.Folgas[1].Artigo.Contains("17"));
Igual("TO máxima", 0.70, lim.TaxaOcupacaoMaxima, 0.001);
Igual("permeabilidade mínima", 0.20, lim.PermeabilidadeMinima ?? 0, 0.001);
Certo("índice máximo não existe em Pelotas", lim.IndiceMaximo == null);
Igual("recuo frontal", 4.0, lim.RecuoFrente, 0.001);
Igual("recuo lateral", 2.60, lim.RecuoLateral, 0.001);
Igual("recuo de fundos", 2.60, lim.RecuoFundos, 0.001);
var passoRecuo = loteRef.Passos.FirstOrDefault(p => p.Rotulo == "Recuos laterais e de fundos");
Certo("conta do recuo igual no passo e em Limites", passoRecuo != null && lim.RecuoLateralFundosConta == "0,4 × 13 / 2" && passoRecuo.Conta == lim.RecuoLateralFundosConta);
Igual("balanço máximo (18 / 20)", 0.90, lim.Balanco.Valor, 0.001);
Certo("artigo do balanço", lim.Balanco.Artigo == "Código de Obras, art. 132");
var passoBalanco = loteRef.Passos.FirstOrDefault(p => p.Rotulo == "Balanço máximo");
Certo("passo do balanço presente com conta e artigo", passoBalanco != null && passoBalanco.Conta == "18 / 20" && passoBalanco.Resultado == "0,9 m" && passoBalanco.Artigo == "Código de Obras, art. 132");
Certo("zona e regime preenchidos em Limites", lim.Zona.Contains("Regra geral") && lim.RegimeId == "h13" && lim.RegimeArtigo == "Plano Diretor, art. 124");

Console.WriteLine("\nPasso 2: área R.I., microrregião e uso");
var eRiOk = E(new double[] { 20 }, 40, 18, "geral", "residencial"); eRiOk.AreaTerrenoRI = 800; eRiOk.Microrregiao = "XX.0.0";
var estRiOk = C(eRiOk);
Certo("área R.I. igual não gera aviso", estRiOk.Avisos.All(x => !x.Texto.Contains("matrícula")));
Certo("uso residencial funciona igual multifamiliar", Ce(estRiOk, "h13-unico").Limites.Uso == "Residencial" && estRiOk.Cenarios.All(c => !c.FachadaAtiva));
var eRiDif = E(new double[] { 20 }, 40, 18, "geral", "residencial"); eRiDif.AreaTerrenoRI = 830;
var estRiDif = C(eRiDif);
Certo("área R.I. > 1% diferente avisa sem bloquear", estRiDif.Erros.Count == 0 && estRiDif.Cenarios.Count > 0 && estRiDif.Avisos.Any(x => x.Texto.Contains("matrícula")));
var eRiZero = E(new double[] { 20 }, 40, 18, "geral", "residencial"); eRiZero.AreaTerrenoRI = -5;
Certo("área R.I. negativa gera erro", C(eRiZero).Erros.Any(x => x.Contains("R.I.")));
Certo("NomeUso padroniza os nomes", Entrada.NomeUso("unifamiliar") == "Residencial" && Entrada.NomeUso("multifamiliar") == "Residencial" && Entrada.NomeUso("residencial") == "Residencial" && Entrada.NomeUso("misto") == "Misto" && Entrada.NomeUso("misto_geral") == "Misto" && Entrada.NomeUso("comercial") == "Comercial");

Console.WriteLine("\nCorreções Passo 1: TO ultrapassada, permeável, elevador, rampa e misto_geral");
var toExcesso = Ce(C(E(new double[] { 15 }, 30, 16, "geral", "residencial")), "h10-unico");
Certo("15 × 30 em h10 gera mensagem exata de TO ultrapassada", toExcesso.AvisoTaxaOcupacao == "Taxa de ocupação ultrapassada: 76,7 % (máximo 70 %). Reduza 30 m² da projeção.");
var toOk = Ce(C(E(new double[] { 15 }, 30, 16, "geral", "residencial")), "h13-unico");
Certo("15 × 30 em h13 respeita a TO e não gera mensagem", toOk.AvisoTaxaOcupacao == null);
var toSep = Ce(C(E(new double[] { 10, 20 }, 30, 12, "geral", "residencial")), "h10-separados");
Certo("lotes separados indicam apenas os lotes que passaram da TO", toSep.AvisoTaxaOcupacao != null && toSep.AvisoTaxaOcupacao.Contains("Lote 1:") && toSep.AvisoTaxaOcupacao.Contains("Lote 2:"));

var passoPerm = loteRef.Passos.FirstOrDefault(p => p.Rotulo == "Área permeável mínima");
Certo("passo da área permeável com 2 casas", passoPerm != null && passoPerm.Conta == "0,2 × 800" && passoPerm.Resultado == "160,00 m²");
var passoElev = loteRef.Passos.FirstOrDefault(p => p.Rotulo == "Elevador");
Certo("passo do elevador presente", passoElev != null && passoElev.Resultado == "não obrigatório");
var comRampa = Ce(C(Cota(E(new double[] { 15 }, 30, 16, "geral", "residencial"), 0.5)), "h10-unico");
var passoRampa = comRampa.Passos.FirstOrDefault(p => p.Rotulo == "Rampa acessível até o térreo");
Certo("passo da rampa presente quando térreo > 0", passoRampa != null && passoRampa.Resultado == "6 m");
Certo("sem rampa quando térreo = 0", toExcesso.Passos.All(p => p.Rotulo != "Rampa acessível até o térreo"));

var mistoGeral = C(E(new double[] { 30 }, 30, 22, "geral", "misto_geral"));
var cMistoGeral = Ce(mistoGeral, "h13-unico");
Igual("misto_geral tem térreo de 3,00 m", 3.0, cMistoGeral.AlturaTerreo, 0.001);
Certo("misto_geral não tem fachada ativa", mistoGeral.Cenarios.All(c => !c.FachadaAtiva));
Certo("misto_geral com 4 pavimentos não exige elevador (como misto)", !cMistoGeral.Elevador);
var mistoGeral5 = Ce(C(E(new double[] { 15 }, 40, 14, "art125", "misto_geral")), "h20p-unico");
Certo("misto_geral com > 4 pavimentos exige elevador", mistoGeral5.Elevador);

Console.WriteLine("\nCorreções Passo 3: blocos por pavimento e altura máxima");
var bRes = Ce(C(E(new double[] { 15 }, 30, 16, "geral", "residencial")), "h13-unico");
Certo("h13 residencial gera 4 blocos nomeados", bRes.Blocos.Count == 4 && bRes.Blocos[0].Nome == "Térreo" && bRes.Blocos[1].Nome == "2º pavimento" && bRes.Blocos[3].Nome == "4º pavimento");
Certo("h13 residencial: todos com 3 m e bases 0, 3, 6, 9", bRes.Blocos.All(b => Math.Abs(b.Altura - 3) < 0.001) && Math.Abs(bRes.Blocos[3].Base - 9) < 0.001);
Igual("h13 residencial: contorno de altura máxima em 13 m (sobra 1 m)", 13.0, bRes.AlturaContornoMaximo ?? 0, 0.001);

var bMisto = Ce(C(E(new double[] { 15 }, 30, 16, "geral", "misto")), "h13-unico");
Certo("h13 misto: térreo de 3,80 m e 2º pavimento começa em 3,80 m", Math.Abs(bMisto.Blocos[0].Altura - 3.8) < 0.001 && Math.Abs(bMisto.Blocos[1].Base - 3.8) < 0.001 && Math.Abs(bMisto.Blocos[3].Base - 9.8) < 0.001);
Igual("h13 misto: contorno de altura máxima em 13 m (sobra 0,20 m)", 13.0, bMisto.AlturaContornoMaximo ?? 0, 0.001);

var bCota = Ce(C(Cota(E(new double[] { 15 }, 30, 16, "geral", "residencial"), 0.5)), "h13-unico");
Certo("térreo +0,50 m: bases 0,5 / 3,5 / 6,5 / 9,5", Math.Abs(bCota.Blocos[0].Base - 0.5) < 0.001 && Math.Abs(bCota.Blocos[3].Base - 9.5) < 0.001);
Igual("térreo +0,50 m recuado: altura máxima em 13,50 m", 13.5, bCota.AlturaContornoMaximo ?? 0, 0.001);

var bSep = Ce(C(E(new double[] { 10, 10 }, 30, 12, "geral", "residencial")), "h10-separados");
Certo("lotes separados: 6 blocos com nome do lote", bSep.Blocos.Count == 6 && bSep.Blocos[0].Nome == "Lote 1 - Térreo" && bSep.Blocos[3].Nome == "Lote 2 - Térreo" && bSep.Blocos[5].Nome == "Lote 2 - 3º pavimento");

var jsonFolga = @"{""id"":""t"",""nome"":""T"",""alturaPavimento"":3,""alturaTerreoComercial"":4.3,""folgaTerreo"":{""valor"":0.1,""artigo"":""a""},""zonas"":[{""id"":""z"",""nome"":""Z"",""regimes"":[""r""]}],""regimes"":[{""id"":""r"",""nome"":""13 m"",""artigo"":""a"",""altura"":13,""taxaOcupacao"":0.7,""recuoFrente"":4,""recuoFundos"":3}]}";
var bPassa = Calculadora.Calcular(Cidade.Ler(jsonFolga), E(new double[] { 15 }, 30, 16, "z", "misto")).Cenarios.Single();
Certo("quando passa da altura do regime na folga do térreo, não corta nem desenha contorno", bPassa.Pavimentos == 4 && bPassa.AlturaContornoMaximo == null && Math.Abs(bPassa.Blocos[0].Altura - 4.3) < 0.001);

Console.WriteLine("\nCorreções Passo 5: localização por coordenada e mapa local");
var mapas = Mapa.LerPasta(Path.Combine(AppContext.BaseDirectory, "cidades"));
var mapaPelotas = mapas.First(m => m.Cidade == "pelotas");

var locCentro = mapaPelotas.Localizar(pelotas, -31.7710, -52.3425);
Certo("centro (-31.7710, -52.3425) -> zppc, CE.3.3, sem Aeroporto=true", locCentro.Ok && locCentro.Zona == "zppc" && locCentro.Microrregiao == "CE.3.3" && locCentro.Patrimonio && !locCentro.Aeroporto);

var locTransicao = mapaPelotas.Localizar(pelotas, -31.7054, -52.3104);
Certo("ponto na transição gera Aeroporto=true e aviso DECEA/COMAER", locTransicao.Ok && locTransicao.Aeroporto && locTransicao.Avisos.Any(a => a.Contains("DECEA/COMAER")));

var locLaranjal = mapaPelotas.Localizar(pelotas, -31.7690, -52.2300);
Certo("Laranjal (-31.7690, -52.2300) -> laranjal, LA.3.4, sem aeroporto nem nota", locLaranjal.Ok && locLaranjal.Zona == "laranjal" && locLaranjal.Microrregiao == "LA.3.4" && !locLaranjal.Aeroporto && string.IsNullOrEmpty(locLaranjal.NotaAeroporto) && locLaranjal.ZonaTexto.Contains("Laranjal") && locLaranjal.ZonaTexto.Contains("2020"));

var locTv = mapaPelotas.Localizar(pelotas, -31.7300, -52.3420);
Certo("Três Vendas (-31.7300, -52.3420) -> TV.7.1, eixo art126 e aviso de limite", locTv.Ok && locTv.Microrregiao == "TV.7.1" && locTv.Zona == "art126" && locTv.DistanciaEixo.HasValue && locTv.DistanciaEixo.Value < 100 && locTv.Avisos.Any(a => a.Contains("15 m")));

var locFora = mapaPelotas.Localizar(pelotas, -30.0346, -51.2177);
Certo("ponto fora da cidade retorna erro claro", !locFora.Ok && locFora.Erro.Contains("fora"));

var p1 = Mapa.ParsearCoordenada("-31.7710, -52.3425");
Certo("parse de coordenada simples", p1.ok && Math.Abs(p1.lat - (-31.7710)) < 1e-6 && Math.Abs(p1.lon - (-52.3425)) < 1e-6);
var p2 = Mapa.ParsearCoordenada("https://www.google.com/maps/place/Pelotas/@-31.7690,-52.2300,17z/data=!3m1!4b1");
Certo("parse de link Google Maps com @", p2.ok && Math.Abs(p2.lat - (-31.7690)) < 1e-6 && Math.Abs(p2.lon - (-52.2300)) < 1e-6);
var p3 = Mapa.ParsearCoordenada("https://www.google.com/maps/place/X/@-31.70,-52.30,15z/data=!3d-31.7300!4d-52.3420");
Certo("parse de link Google Maps prioriza !3d!4d", p3.ok && Math.Abs(p3.lat - (-31.7300)) < 1e-6 && Math.Abs(p3.lon - (-52.3420)) < 1e-6);
var pCurto = Mapa.ParsearCoordenada("https://maps.app.goo.gl/abc123");
Certo("link curto é recusado com explicação", !pCurto.ok && pCurto.erro.Contains("Link curto"));
var pInv = Mapa.ParsearCoordenada("-52.3425, -31.7710");
Certo("coordenada invertida é recusada com explicação", !pInv.ok && pInv.erro.Contains("invertidos"));

var msgsSemMapa = new Mensagens(new List<Cidade> { Cidade.Ler(json) }, mapas);
var iniciarSemMapa = msgsSemMapa.Responder(new Pedido { Id = 1, Tipo = "iniciar" }, false);
Certo("cidade sem mapa informa temMapa:false", iniciarSemMapa.Contains("\"temMapa\":false"));

Console.WriteLine("\nOutorga Passo 1: cálculo no motor (20 × 40 m, 800 m², art. 126)");
var eOut = E(new double[] { 20 }, 40, 22, "art126", "residencial");
var estOut = C(eOut);
Certo("aviso principal remete para seção Outorga", estOut.Avisos.Any(x => x.Texto.Contains("Veja a seção Outorga")));

var out8 = Outorga.Calcular(pelotas, eOut, estOut, 0);
var h25Estudo = Ce(estOut, "h25-unico");
Certo("8 pavimentos aplica na art. 126 (mínimo do regime h25)", out8.Aplica && out8.Comporta && out8.Pavimentos == 8 && out8.PavimentosMinimo == 8);
Igual("art. 126 ponto de partida (pavimentos=0): mesma projeção de h25", h25Estudo.Projecao, out8.Projecao, 0.001);
Igual("art. 126 ponto de partida (pavimentos=0): mesma área construída de h25", h25Estudo.AreaConstruida, out8.AreaConstruida, 0.001);
Certo("art. 126 ponto de partida: recuo usa altura do regime (25 m -> 3,75 m)", Math.Abs(out8.RecuoLateralFundos - 3.75) < 0.001 && out8.Passos.Any(p => p.Rotulo == "Recuos laterais e de fundos" && p.Conta == "0,3 × 25 / 2"));
Igual("CA básico (H=20 m, 462 × 6 / 800)", 3.465, out8.CaBasico, 0.0001);
Igual("CA máximo (H=25 m, 403,125 × 8 / 800)", 4.03125, out8.CaMaximo, 0.0001);
Igual("Índice I", 1.56625, out8.Indice, 0.0001);

var out9 = Outorga.Calcular(pelotas, eOut, estOut, 9, 1000);
Igual("9 pavimentos: altura 27 m", 27.0, out9.Altura, 0.001);
Certo("9 pavimentos acima de 25 m exige EIV", out9.EivObrigatorio && out9.Observacoes.Any(x => x.Tipo == "eiv"));
Igual("9 pavimentos com Vt=1000: contrapartida = excedente × 1000 × 1,56625", out9.AreaExcedente * 1000 * 1.56625, out9.Contrapartida ?? 0, 0.01);

var eOut15 = E(new double[] { 15 }, 40, 22, "art126", "residencial");
var out15 = Outorga.Calcular(pelotas, eOut15, C(eOut15), 8);
Certo("testada 15 m não aplica com título exato", !out15.Aplica && out15.Motivo == "Outorga: não se aplica (testada menor que 18 m)");

var eOutGeral = E(new double[] { 20 }, 40, 22, "geral", "residencial");
var outGeral = Outorga.Calcular(pelotas, eOutGeral, C(eOutGeral), 6);
Certo("zona geral não aplica com título exato", !outGeral.Aplica && outGeral.Motivo == "Outorga: não se aplica (zona sem outorga)");

var eOut125 = E(new double[] { 20 }, 40, 22, "art125", "residencial");
var estOut125 = C(eOut125);
var h20pEstudo = Ce(estOut125, "h20p-unico");
var out125Ini = Outorga.Calcular(pelotas, eOut125, estOut125, 0);
Igual("art. 125 ponto de partida (pavimentos=0): mesma projeção de h20p", h20pEstudo.Projecao, out125Ini.Projecao, 0.001);
Igual("art. 125 ponto de partida (pavimentos=0): mesma área construída de h20p", h20pEstudo.AreaConstruida, out125Ini.AreaConstruida, 0.001);
var out125 = Outorga.Calcular(pelotas, eOut125, estOut125, 12);
Certo("art. 125 limita em 8 pavimentos (25 m)", out125.Aplica && out125.PavimentosMaximo == 8 && out125.Pavimentos == 8 && !out125.EivObrigatorio);

var eOut125a = E(new double[] { 20 }, 40, 22, "art125a", "residencial");
var out125a = Outorga.Calcular(pelotas, eOut125a, C(eOut125a), 8);
Certo("art. 125-A inclui observação de confirmar na lei", out125a.Aplica && out125a.Observacoes.Any(x => x.Texto.Contains("125-A")));

var eOutIrr = I(Pol(0, 0, 20, 0, 20, 40, 0, 40), 22, "art126"); eOutIrr.Uso = "residencial";
var outIrr = Outorga.Calcular(pelotas, eOutIrr, C(eOutIrr), 9, 1000);
Igual("lote irregular 20 × 40 dá mesma área construída na outorga", out9.AreaConstruida, outIrr.AreaConstruida, 0.01);

Console.WriteLine("\nProjeto Legal — Passo 0: inventário das folhas PL- (dados fictícios)");
Certo("PL-001 reconhecida como folha PL-", InventarioFolhas.EhFolhaProjetoLegal("PL-001"));
Certo("pl-02 minúscula reconhecida", InventarioFolhas.EhFolhaProjetoLegal("pl-02"));
Certo("PL - 003 com espaços reconhecida", InventarioFolhas.EhFolhaProjetoLegal("  PL - 003  "));
Certo("PL001 sem hífen não é folha PL-", !InventarioFolhas.EhFolhaProjetoLegal("PL001"));
Certo("ARQ-01 não é folha PL-", !InventarioFolhas.EhFolhaProjetoLegal("ARQ-01"));
Certo("EXEC-PL-01 não começa com PL-", !InventarioFolhas.EhFolhaProjetoLegal("EXEC-PL-01"));
Certo("vazio/nulo não é folha PL-", !InventarioFolhas.EhFolhaProjetoLegal("") && !InventarioFolhas.EhFolhaProjetoLegal("   ") && !InventarioFolhas.EhFolhaProjetoLegal(null));

var folhasDesordenadas = new List<FolhaInventario>
{
    new FolhaInventario { Numero = "PL-10" },
    new FolhaInventario { Numero = "PL-2" },
    new FolhaInventario { Numero = "PL-03" },
    new FolhaInventario { Numero = "PL-1" }
};
var ordem = string.Join(",", InventarioFolhas.OrdenarFolhas(folhasDesordenadas).Select(x => x.Numero));
Certo("ordenação natural das folhas PL-", ordem == "PL-1,PL-2,PL-03,PL-10");

Certo("resumo de texto normaliza quebras e espaços", InventarioFolhas.ResumirTexto("Linha 1\r\n  Linha   2\nLinha 3", 80) == "Linha 1 ↵ Linha 2 ↵ Linha 3");
Certo("resumo de texto trunca com reticências", InventarioFolhas.ResumirTexto("1234567890", 6) == "12345…");
Certo("nome de arquivo sugerido limpa caracteres inválidos", InventarioFolhas.NomeArquivoSugerido("Casa Exemplo: Rev 01 / Teste") == "inventario-pl-Casa-Exemplo-Rev-01-Teste.md");
Certo("nome de arquivo sugerido usa padrão quando vazio", InventarioFolhas.NomeArquivoSugerido("   ", ".json") == "inventario-pl-projeto.json");

var relFicticio = new RelatorioInventario
{
    TituloProjeto = "Projeto Fictício 01",
    VersaoRevit = "Autodesk Revit 2026 (2026 / 26.5.0)",
    GeradoEm = "01/01/2026 10:00:00",
    TotalFolhasNoProjeto = 5,
    TotalFolhasPL = 2,
    TemEstudoViabilidadeGravado = true,
    ParametrosProjeto = new List<ParametroInventario>
    {
        new ParametroInventario { Nome = "Endereço do projeto", Origem = "BuiltIn (PROJECT_ADDRESS)", TipoArmazenamento = "String", Valor = "Rua Fictícia | 100", Vazio = false }
    },
    Folhas = new List<FolhaInventario>
    {
        new FolhaInventario
        {
            Id = "1002",
            Numero = "PL-002",
            Nome = "Cortes e Fachadas (Placeholder)",
            Placeholder = true,
            Avisos = new List<string> { "Folha de marcador de posição (placeholder)." }
        },
        new FolhaInventario
        {
            Id = "1001",
            Numero = "PL-001",
            Nome = "Situação, Localização e Plantas",
            EscalaFolha = "Como indicada",
            DataEmissao = "01/01/2026",
            RevisaoAtual = "R00",
            ParametrosFolha = new List<ParametroInventario>
            {
                new ParametroInventario { Nome = "Proprietário", Origem = "Compartilhado (00000000-0000-0000-0000-000000000001)", TipoArmazenamento = "String", Valor = "Fulano Exemplo", Vazio = false }
            },
            Selos = new List<SeloInventario>
            {
                new SeloInventario
                {
                    Id = "2001",
                    Familia = "Selo_Padrao_Ficticio",
                    Tipo = "A1",
                    LimitesMm = new CaixaMm { MinX = 0, MinY = 0, MaxX = 841, MaxY = 594 },
                    ParametrosInstancia = new List<ParametroInventario>
                    {
                        new ParametroInventario { Nome = "Conteúdo", Origem = "Projeto/Família", TipoArmazenamento = "String", Valor = "Plantas e Quadro", Vazio = false },
                        new ParametroInventario { Nome = "Campo Vazio", Origem = "Projeto/Família", TipoArmazenamento = "String", Valor = "", Vazio = true }
                    },
                    TextosFixosFamilia = new List<string>
                    {
                        "PROJETO LEGAL FICTÍCIO — CONFERÊNCIA",
                        "RESPONSÁVEL TÉCNICO: " + new string('A', 210) + " FIM"
                    }
                }
            },
            Revisoes = new List<RevisaoInventario>
            {
                new RevisaoInventario { Sequencia = 1, Numero = "R00", Data = "01/01/2026", Descricao = "Emissão inicial", Emitida = false }
            },
            Tabelas = new List<TabelaInventario>
            {
                new TabelaInventario
                {
                    Id = "3001",
                    Nome = "Quadro de Áreas Fictício",
                    PosicaoMm = new PontoMm { X = 600, Y = 400 },
                    LinhasCabecalho = 1, ColunasCabecalho = 2,
                    LinhasCorpo = 2, ColunasCorpo = 2,
                    AmostraCabecalho = new List<List<string>> { new List<string> { "Item", "Área" } },
                    AmostraCorpo = new List<List<string>> { new List<string> { "Térreo", "100,00 m²" } }
                }
            },
            Vistas = new List<VistaInventario>
            {
                new VistaInventario
                {
                    ViewportId = "4001",
                    VistaId = "4002",
                    Tipo = "FloorPlan",
                    Nome = "PL - Térreo",
                    TituloNaFolha = "Planta Baixa Térreo",
                    Escala = 50,
                    Nivel = "Térreo",
                    CotaNivelM = 0.2,
                    CentroMm = new PontoMm { X = 300, Y = 300 },
                    LimitesMm = new CaixaMm { MinX = 100, MinY = 100, MaxX = 500, MaxY = 500 },
                    Rotacao = "None",
                    RecorteAtivo = true,
                    TipoViewport = "Título com linha",
                    Conteudo = new ConteudoElementosInventario
                    {
                        Textos = new GrupoContagemInventario
                        {
                            Total = 18,
                            Exemplos = Enumerable.Range(1, 16)
                                .Select(i => $"[2.5mm] Nota fictícia {i:00}")
                                .Concat(new[] { "[2.5mm] Texto longo completo: " + new string('X', 220) + " MARCA_FINAL" })
                                .ToList()
                        },
                        Identificadores = new GrupoContagemInventario { Total = 3, Exemplos = new List<string> { "[Portas] 80x210" } },
                        Cotas = new CotasInventario
                        {
                            TotalLinearesOuAngulares = 4, TotalSegmentos = 6, ComTextoSubstituido = 1, ComTextoVazio = 0, TotalCotasPonto = 2,
                            Exemplos = new List<string> { "[Cota 2mm] 3,00" },
                            ExemplosCotasPonto = new List<string> { "[Nível] elev=+0,20" }
                        },
                        Portas = new GrupoContagemInventario
                        {
                            Total = 2,
                            PorTipo = new List<ContagemTipoInventario> { new ContagemTipoInventario { Nome = "Porta Fictícia: 80x210", Quantidade = 2 } },
                            Exemplos = new List<string> { "[Porta Fictícia: 80x210] L=0,80 m | H=2,10 m | peitoril=0,00 m" }
                        },
                        Janelas = new GrupoContagemInventario
                        {
                            Total = 1,
                            PorTipo = new List<ContagemTipoInventario> { new ContagemTipoInventario { Nome = "Janela Fictícia: 180x140", Quantidade = 1 } },
                            Exemplos = new List<string> { "[Janela Fictícia: 180x140] L=1,80 m | H=1,40 m | peitoril=0,90 m" }
                        },
                        Escadas = new GrupoContagemInventario
                        {
                            Total = 1,
                            PorTipo = new List<ContagemTipoInventario> { new ContagemTipoInventario { Nome = "Escada Fictícia: Padrão", Quantidade = 1 } },
                            Exemplos = new List<string> { "[Escada Fictícia: Padrão] espelhos=16 | h=0,175 m | piso=0,28 m | largura=1,20 m" }
                        },
                        Ambientes = new GrupoContagemInventario { Total = 2, Exemplos = new List<string> { "01 — Sala | A= 18,50 m² | Nível: Térreo" } },
                        Niveis = new GrupoContagemInventario { Total = 1, Exemplos = new List<string> { "Térreo (0,2 m)" } },
                        ImagensEPdfs = new GrupoContagemInventario { Total = 1, Exemplos = new List<string> { "[PDF (Link)] planta-exemplo.pdf | pág. 1" } },
                        VinculosDwg = new GrupoContagemInventario { Total = 1, Exemplos = new List<string> { "[Vínculo DWG/CAD] levantamento-ficticio.dwg" } },
                        VinculosRvt = new GrupoContagemInventario
                        {
                            Total = 2,
                            PorTipo = new List<ContagemTipoInventario>
                            {
                                new ContagemTipoInventario { Nome = "Carregado", Quantidade = 1 },
                                new ContagemTipoInventario { Nome = "Não carregado (Unloaded)", Quantidade = 1 }
                            },
                            Exemplos = new List<string>
                            {
                                "modelo-estrutura-ficticio.rvt | carregado: Sim (Loaded)",
                                "modelo-terreno-ficticio.rvt | carregado: Não (Unloaded)"
                            }
                        }
                    }
                }
            }
        }
    }
};

var md = InventarioFolhas.FormatarMarkdown(relFicticio);
Certo("Markdown contém cabeçalho, folhas ordenadas e escape de pipe", md.Contains("# Inventário das folhas PL-") && md.IndexOf("## PL-001", StringComparison.Ordinal) < md.IndexOf("## PL-002", StringComparison.Ordinal) && md.Contains("Rua Fictícia \\| 100"));
Certo("Markdown contém selo, vista, tabela e grupos de elementos", md.Contains("Selo_Padrao_Ficticio") && md.Contains("841 × 594 mm") && md.Contains("Quadro de Áreas Fictício") && md.Contains("[FloorPlan] PL - Térreo") && md.Contains("1:50") && md.Contains("planta-exemplo.pdf") && md.Contains("levantamento-ficticio.dwg"));
Certo("Textos (TextNote) não cortam tamanho nem limitam a 15 no Markdown", md.Contains("Nota fictícia 16") && md.Contains("MARCA_FINAL") && md.Contains("17 distinto(s), completos"));
Certo("Portas, janelas e escadas aparecem com dimensões no Markdown", md.Contains("L=0,80 m | H=2,10 m | peitoril=0,00 m") && md.Contains("L=1,80 m | H=1,40 m | peitoril=0,90 m") && md.Contains("espelhos=16 | h=0,175 m | piso=0,28 m | largura=1,20 m"));
Certo("Vínculos RVT aparecem com nome e status de carregamento", md.Contains("modelo-estrutura-ficticio.rvt | carregado: Sim (Loaded)") && md.Contains("modelo-terreno-ficticio.rvt | carregado: Não (Unloaded)"));
Certo("Textos fixos do selo aparecem completos sem corte", md.Contains("PROJETO LEGAL FICTÍCIO — CONFERÊNCIA") && md.Contains(new string('A', 210) + " FIM"));
var relAvisoSelo = new RelatorioInventario
{
    TituloProjeto = "Aviso Selo",
    TotalFolhasPL = 1,
    Folhas = new List<FolhaInventario>
    {
        new FolhaInventario
        {
            Numero = "PL-001",
            Nome = "Teste",
            Selos = new List<SeloInventario> { new SeloInventario { Familia = "Selo", Tipo = "A1", AvisoTextosFixos = "Projeto aberto somente para leitura." } }
        }
    }
};
Certo("Aviso de textos fixos do selo aparece quando não é possível ler a família", InventarioFolhas.FormatarMarkdown(relAvisoSelo).Contains("_Aviso: Projeto aberto somente para leitura._"));
Certo("Markdown trata projeto sem folhas PL- sem erro", InventarioFolhas.FormatarMarkdown(new RelatorioInventario { TituloProjeto = "Vazio" }).Contains("Nenhuma folha"));

var jsonInv = InventarioFolhas.FormatarJson(relFicticio);
var lido = System.Text.Json.JsonSerializer.Deserialize<RelatorioInventario>(jsonInv, Json.Opcoes);
Certo("JSON do inventário serializa e desserializa corretamente", lido != null && lido.TituloProjeto == "Projeto Fictício 01" && lido.Folhas.Count == 2 && lido.Folhas.Any(x => x.Numero == "PL-001" && x.Vistas.Count == 1 && x.Vistas[0].Conteudo.Portas.Total == 2 && x.Vistas[0].Conteudo.Escadas.Total == 1 && x.Vistas[0].Conteudo.VinculosRvt.Total == 2 && x.Selos[0].TextosFixosFamilia.Count == 2));

Console.WriteLine($"\n{total - falhas} de {total} testes passaram.");
return falhas == 0 ? 0 : 1;
