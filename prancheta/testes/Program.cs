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

var relFalhaGrupo = new RelatorioInventario
{
    TituloProjeto = "Teste Falha Grupo",
    TotalFolhasPL = 1,
    Folhas = new List<FolhaInventario>
    {
        new FolhaInventario
        {
            Numero = "PL-001",
            Nome = "Planta",
            Tabelas = new List<TabelaInventario>
            {
                new TabelaInventario { Id = "10", Nome = "Revisões do Selo", EhTabelaRevisaoSelo = true },
                new TabelaInventario { Id = "11", Nome = "Tabela com Erro", Aviso = "Erro ao ler conteúdo da tabela: falha simulada" }
            },
            Vistas = new List<VistaInventario>
            {
                new VistaInventario
                {
                    Nome = "Vista Teste",
                    Tipo = "FloorPlan",
                    Conteudo = new ConteudoElementosInventario
                    {
                        Portas = new GrupoContagemInventario { Total = 3, Exemplos = new List<string> { "Porta 80x210" } },
                        SimbolosAnotacao = new GrupoContagemInventario
                        {
                            Total = null,
                            PorTipo = null,
                            Exemplos = null,
                            NaoLido = "não lido: exceção simulada"
                        }
                    }
                }
            }
        }
    }
};
var mdFalha = InventarioFolhas.FormatarMarkdown(relFalhaGrupo);
var jsonFalha = InventarioFolhas.FormatarJson(relFalhaGrupo);
Certo("grupo com falha aparece como não lido no Markdown e os outros mantêm a contagem",
    mdFalha.Contains("**Símbolos de anotação (`AnnotationSymbol`):** não lido: exceção simulada")
    && mdFalha.Contains("**Portas (`OST_Doors`):** 3"));
Certo("grupo com falha aparece como não lido no JSON sem total 0",
    jsonFalha.Contains("\"naoLido\": \"não lido: exceção simulada\"")
    && !jsonFalha.Contains("\"simbolosAnotacao\": {\n      \"total\": 0")
    && InventarioFolhas.ContarGruposNaoLidos(relFalhaGrupo) == 1);
Certo("tabela de revisões 0x0 mostra conteúdo na seção Revisões e aviso de tabela aparece",
    mdFalha.Contains("conteúdo na seção Revisões")
    && mdFalha.Contains("Erro ao ler conteúdo da tabela: falha simulada"));

var relPessoal = new RelatorioInventario
{
    TituloProjeto = "Edifício Exemplo Real",
    TotalFolhasPL = 1,
    ParametrosProjeto = new List<ParametroInventario>
    {
        new ParametroInventario { Nome = "Proprietário", Valor = "Fulano de Tal" },
        new ParametroInventario { Nome = "Autor", Valor = "Arquiteta Modelo" },
        new ParametroInventario { Nome = "Número do projeto", Valor = "2026-099" },
        new ParametroInventario { Nome = "Área de referência", Valor = "A= 12,50 m²" }
    },
    Folhas = new List<FolhaInventario>
    {
        new FolhaInventario
        {
            Numero = "PL-001",
            Nome = "Planta",
            Selos = new List<SeloInventario>
            {
                new SeloInventario
                {
                    Familia = "Selo_Padrao",
                    Tipo = "A1",
                    TextosFixosFamilia = new List<string> { "Responsável: Arquiteta Modelo | CPF 123.456.789-00", "A= 12,50 m²" }
                }
            },
            Tabelas = new List<TabelaInventario>
            {
                new TabelaInventario
                {
                    Nome = "Quadro",
                    AmostraCorpo = new List<List<string>> { new List<string> { "Cliente: Fulano de Tal", "80x210" } }
                }
            },
            Vistas = new List<VistaInventario>
            {
                new VistaInventario
                {
                    Nome = "Planta Baixa",
                    Conteudo = new ConteudoElementosInventario
                    {
                        Textos = new GrupoContagemInventario
                        {
                            Total = 2,
                            Exemplos = new List<string> { "Obra de Fulano de Tal - CPF 123.456.789-00", "A= 12,50 m² | 80x210" }
                        }
                    }
                }
            }
        }
    }
};
var relMascarado = InventarioFolhas.OcultarDadosPessoais(relPessoal);
var mdMascarado = InventarioFolhas.FormatarMarkdown(relMascarado);
Certo("máscara oculta parâmetros pessoais mantendo nomes dos parâmetros",
    relMascarado.ParametrosProjeto.First(p => p.Nome == "Proprietário").Valor == "[OCULTO]"
    && relMascarado.ParametrosProjeto.First(p => p.Nome == "Autor").Valor == "[OCULTO]"
    && relMascarado.ParametrosProjeto.First(p => p.Nome == "Número do projeto").Valor == "[OCULTO]");
Certo("máscara oculta texto repetido e CPF solto sem alterar A= 12,50 m² nem 80x210",
    !mdMascarado.Contains("Fulano de Tal")
    && !mdMascarado.Contains("Arquiteta Modelo")
    && !mdMascarado.Contains("123.456.789-00")
    && mdMascarado.Contains("[OCULTO]")
    && mdMascarado.Contains("A= 12,50 m²")
    && mdMascarado.Contains("80x210"));
Certo("nome sugerido sem título não vaza o título do projeto",
    InventarioFolhas.NomeArquivoSugerido(null, ".md") == "inventario-pl-projeto.md");

Console.WriteLine("\nQuadro Passo 3A: contorno das paredes com Clipper2");
ParedeEixo Pw(double x1, double y1, double x2, double y2, double esp = 0.20) =>
    new ParedeEixo(new Ponto(x1, y1), new Ponto(x2, y2), esp);

// Retângulo 10 x 8 externo (eixos deslocados meia espessura para dentro: 0,1 .. 9,9 e 0,1 .. 7,9)
var ret10x8 = ContornoParedes.Calcular(new[] { Pw(0.1, 0.1, 9.9, 0.1), Pw(9.9, 0.1, 9.9, 7.9), Pw(9.9, 7.9, 0.1, 7.9), Pw(0.1, 7.9, 0.1, 0.1) });
Certo("retângulo 10 × 8 gera 1 contorno de 4 vértices sem avisos", ret10x8.Contornos.Count == 1 && ret10x8.Contornos[0].Pontos.Count == 4 && ret10x8.Avisos.Count == 0);
Igual("retângulo 10 × 8 dá 80,00 m²", 80.0, ret10x8.Contornos[0].Area, 0.01);

// Espessuras diferentes: sul/norte 0,30 (meia=0,15), leste/oeste 0,15 (meia=0,075)
var retEspDif = ContornoParedes.Calcular(new[] { Pw(0.075, 0.15, 9.925, 0.15, 0.30), Pw(9.925, 0.15, 9.925, 7.85, 0.15), Pw(9.925, 7.85, 0.075, 7.85, 0.30), Pw(0.075, 7.85, 0.075, 0.15, 0.15) });
Igual("espessuras diferentes ainda dão 80,00 m²", 80.0, retEspDif.Contornos.Single().Area, 0.01);

// Planta em L: (0,0)-(10,0)-(10,4)-(5,4)-(5,8)-(0,8) -> área = 40 + 20 = 60 m²
var emL = ContornoParedes.Calcular(new[] {
    Pw(0.1, 0.1, 9.9, 0.1), Pw(9.9, 0.1, 9.9, 3.9), Pw(9.9, 3.9, 4.9, 3.9),
    Pw(4.9, 3.9, 4.9, 7.9), Pw(4.9, 7.9, 0.1, 7.9), Pw(0.1, 7.9, 0.1, 0.1)
});
Igual("planta em L dá 60,00 m²", 60.0, emL.Contornos.Single().Area, 0.01);
Certo("ponto interno da planta em L cai dentro do polígono", Dentro(emL.Contornos[0].PontoInterno, emL.Contornos[0].Pontos));

// Paredes internas não mudam a área
var comInternas = ContornoParedes.Calcular(new[] {
    Pw(0.1, 0.1, 9.9, 0.1), Pw(9.9, 0.1, 9.9, 7.9), Pw(9.9, 7.9, 0.1, 7.9), Pw(0.1, 7.9, 0.1, 0.1),
    Pw(5.0, 0.1, 5.0, 7.9, 0.15), Pw(0.1, 4.0, 5.0, 4.0, 0.15)
});
Igual("paredes internas não mudam a área (80,00 m²)", 80.0, comInternas.Contornos.Single().Area, 0.01);

// Parede solta é ignorada (sem área e sem aviso)
var comSolta = ContornoParedes.Calcular(new[] {
    Pw(0.1, 0.1, 9.9, 0.1), Pw(9.9, 0.1, 9.9, 7.9), Pw(9.9, 7.9, 0.1, 7.9), Pw(0.1, 7.9, 0.1, 0.1),
    Pw(15.0, 0.0, 15.0, 5.0)
});
Certo("parede solta é ignorada", comSolta.Contornos.Count == 1 && comSolta.Avisos.Count == 0);

// Dois blocos dão dois contornos
var doisBlocos = ContornoParedes.Calcular(new[] {
    Pw(0.1, 0.1, 4.9, 0.1), Pw(4.9, 0.1, 4.9, 3.9), Pw(4.9, 3.9, 0.1, 3.9), Pw(0.1, 3.9, 0.1, 0.1),
    Pw(10.1, 0.1, 14.9, 0.1), Pw(14.9, 0.1, 14.9, 3.9), Pw(14.9, 3.9, 10.1, 3.9), Pw(10.1, 3.9, 10.1, 0.1)
});
Certo("dois blocos dão dois contornos de 20,00 m² cada", doisBlocos.Contornos.Count == 2 && Math.Abs(doisBlocos.Contornos[0].Area - 20) < 0.05 && Math.Abs(doisBlocos.Contornos[1].Area - 20) < 0.05);

// Lado faltando dá aviso, sem área
var aberto = ContornoParedes.Calcular(new[] { Pw(0.1, 0.1, 9.9, 0.1), Pw(9.9, 0.1, 9.9, 7.9), Pw(9.9, 7.9, 0.1, 7.9) });
Certo("lado faltando dá aviso e nenhuma área", aberto.Contornos.Count == 0 && aberto.Avisos.Count > 0);

// Fresta de 4 cm fecha; fresta de 8 cm dá aviso
var fresta4 = ContornoParedes.Calcular(new[] { Pw(0.1, 0.1, 9.76, 0.1), Pw(9.9, 0.1, 9.9, 7.9), Pw(9.9, 7.9, 0.1, 7.9), Pw(0.1, 7.9, 0.1, 0.1) });
Igual("fresta de 4 cm (<= 5 cm) fecha e dá 80,00 m²", 80.0, fresta4.Contornos.Single().Area, 0.02);
var fresta8 = ContornoParedes.Calcular(new[] { Pw(0.1, 0.1, 9.72, 0.1), Pw(9.9, 0.1, 9.9, 7.9), Pw(9.9, 7.9, 0.1, 7.9), Pw(0.1, 7.9, 0.1, 0.1) });
Certo("fresta de 8 cm (> 5 cm) dá aviso e nenhuma área", fresta8.Contornos.Count == 0 && fresta8.Avisos.Count > 0);

// Planta girada 30° dá a mesma área
double ang30 = 30.0 * Math.PI / 180.0, cos30 = Math.Cos(ang30), sin30 = Math.Sin(ang30);
Ponto Girar(double x, double y) => new Ponto(x * cos30 - y * sin30, x * sin30 + y * cos30);
var girada = ContornoParedes.Calcular(new[] {
    new ParedeEixo(Girar(0.1, 0.1), Girar(9.9, 0.1), 0.2),
    new ParedeEixo(Girar(9.9, 0.1), Girar(9.9, 7.9), 0.2),
    new ParedeEixo(Girar(9.9, 7.9), Girar(0.1, 7.9), 0.2),
    new ParedeEixo(Girar(0.1, 7.9), Girar(0.1, 0.1), 0.2),
});
Igual("planta girada 30° dá 80,00 m²", 80.0, girada.Contornos.Single().Area, 0.01);

// ============================================================
// Quadro de áreas (Passo 4): agrupamento, projeção, permeável e altura
// ============================================================

static List<Ponto> Retangulo(double x0, double y0, double x1, double y1) => new List<Ponto>
{
    new Ponto(x0, y0), new Ponto(x1, y0), new Ponto(x1, y1), new Ponto(x0, y1)
};

// Agrupamento de tipos consecutivos (<= 0,01 m²) e subsolo separado
var agrupados = MedicaoProjeto.AgruparPavimentos(new[]
{
    new PavimentoMedido { Nome = "Subsolo", Elevacao = -3.0, Area = 400.00 },
    new PavimentoMedido { Nome = "Térreo", Elevacao = 0.0, Area = 180.00 },
    new PavimentoMedido { Nome = "1º Pavimento", Elevacao = 3.0, Area = 400.00 },
    new PavimentoMedido { Nome = "Pav. tipo 1", Elevacao = 6.0, Area = 400.005 },
    new PavimentoMedido { Nome = "Pav. tipo 2", Elevacao = 9.0, Area = 400.00 },
    new PavimentoMedido { Nome = "Cobertura", Elevacao = 12.0, Area = 50.00 },
}, cotaTerreo: 0.0);
// Subsolo não agrupa com Térreo nem com 1º Pavimento; 1º Pavimento + Pav. tipo 1 + Pav. tipo 2 (3 pavimentos consecutivos com ~400 m²) agrupam
Certo("agrupamento separa subsolo dos demais pavimentos", agrupados.Count == 4 && agrupados[0].EhSubsolo);
Certo("agrupamento junta consecutivos com diferença <= 0,01 m²", agrupados[2].Quantidade == 3 && agrupados[2].Nome.Contains("(x3)"));
Igual("soma da área do grupo", 1200.005, agrupados[2].Area, 0.001);

// União com sobreposição + beiral + subsolo fora da projeção
var loteMedicao = Retangulo(0, 0, 20, 40); // 800 m²
var med1 = MedicaoProjeto.Calcular(new EntradaMedicao
{
    LoteMundo = loteMedicao,
    AreaTerrenoRI = 800.0,
    CotaTerreo = 0.35,
    CotaCalcada = 0.0,
    CotaPlatibanda = 14.90,
    RecuoFrente = 4.0,
    AlturaLimite = 14.95,
    Pavimentos = new List<PavimentoMedido>
    {
        // Subsolo maior que os tipos (não entra na projeção, mas entra na área construída)
        new PavimentoMedido { Nome = "Subsolo", Elevacao = -2.8, Area = 600.0, Contornos = new List<List<Ponto>> { Retangulo(2, 2, 18, 39.5) } },
        new PavimentoMedido { Nome = "Térreo", Elevacao = 0.35, Area = 200.0, Contornos = new List<List<Ponto>> { Retangulo(4, 6, 14, 26) } },
        new PavimentoMedido { Nome = "Pav. tipo 1", Elevacao = 3.35, Area = 300.0, Contornos = new List<List<Ponto>> { Retangulo(3, 5, 18, 25) } },
        new PavimentoMedido { Nome = "Pav. tipo 2", Elevacao = 6.35, Area = 300.0, Contornos = new List<List<Ponto>> { Retangulo(3, 5, 18, 25) } },
    },
    // Beiral/telhado estende 1 m para a frente (y de 4 a 25) sem alterar área construída
    Telhados = new List<List<List<Ponto>>>
    {
        new List<List<Ponto>> { Retangulo(3, 4, 18, 25) } // 15 x 21 = 315 m² (sobrepõe 300 m² dos tipos)
    }
});
Igual("área construída inclui subsolo e não inclui beiral", 1400.0, med1.AreaConstruidaTotal, 0.01);
Igual("projeção une sobreposições, inclui térreo e beiral e exclui subsolo", 325.0, med1.AreaProjecao ?? -1, 0.01);
Igual("taxa de ocupação usa projeção / terreno", 325.0 / 800.0 * 100.0, med1.TaxaOcupacao ?? -1, 0.01);
Igual("índice de aproveitamento usa área construída / terreno", 1400.0 / 800.0, med1.IndiceAproveitamento ?? -1, 0.001);
Igual("altura com recuo mede a partir do térreo", 14.55, med1.AlturaProjeto ?? -1, 0.001);
Certo("altura abaixo do limite não sinaliza excesso", !med1.AlturaPassouLimite);

// Sem AreaTerrenoRI usa área do LoteMundo com aviso
var semRI = MedicaoProjeto.Calcular(new EntradaMedicao
{
    LoteMundo = Retangulo(0, 0, 20, 40),
    Pavimentos = new List<PavimentoMedido>
    {
        new PavimentoMedido { Nome = "Térreo", Elevacao = 0.0, Area = 200.0, Contornos = new List<List<Ponto>> { Retangulo(2, 5, 12, 25) } }
    }
});
Igual("sem R.I. usa área do lote marcado (800 m²)", 800.0, semRI.AreaTerrenoReferencia ?? -1, 0.01);
Certo("sem R.I. marca UsouAreaLoteMedida e avisa", semRI.UsouAreaLoteMedida && semRI.Avisos.Any(a => a.Contains("R.I.")));
Igual("sem R.I. calcula TO pelo lote marcado", 25.0, semRI.TaxaOcupacao ?? -1, 0.01);

// Sem AreaTerrenoRI e sem LoteMundo deixa índices não medidos
var semTerreno = MedicaoProjeto.Calcular(new EntradaMedicao
{
    Pavimentos = new List<PavimentoMedido>
    {
        new PavimentoMedido { Nome = "Térreo", Elevacao = 0.0, Area = 200.0, Contornos = new List<List<Ponto>> { Retangulo(2, 5, 12, 25) } }
    }
});
Certo("sem terreno nem R.I. deixa índices nulos (não medido)",
    semTerreno.AreaTerrenoReferencia == null
    && semTerreno.TaxaOcupacao == null
    && semTerreno.IndiceAproveitamento == null
    && semTerreno.PermeabilidadePercentual == null);

// Permeável recortado pelo lote e sem duplicar sobreposição entre parcelas
var perm = MedicaoProjeto.Calcular(new EntradaMedicao
{
    LoteMundo = Retangulo(0, 0, 20, 40), // 800 m²
    AreaTerrenoRI = 800.0,
    ParcelasPermeaveis = new List<ParcelaPermeavel>
    {
        // Passa 2 m para fora do lote à esquerda (x de -2 a 8, y de 0 a 10 -> dentro do lote: 8 x 10 = 80 m²)
        new ParcelaPermeavel { Nome = "Grama", Poligonos = new List<List<Ponto>> { Retangulo(-2, 0, 8, 10) } },
        // Sobrepõe 2 m em x com a anterior (x de 6 a 16, y de 0 a 10 -> novo: 8 x 10 = 80 m²)
        new ParcelaPermeavel { Nome = "Piso drenante", Poligonos = new List<List<Ponto>> { Retangulo(6, 0, 16, 10) } }
    }
});
Igual("permeável recorta fora do lote e não duplica sobreposição", 160.0, perm.AreaPermeavel ?? -1, 0.01);
Igual("permeabilidade percentual correta (20%)", 20.0, perm.PermeabilidadePercentual ?? -1, 0.01);

// Altura no alinhamento (recuo frente = 0) mede da calçada; sem platibanda usa topo das paredes
var altAlinhamento = MedicaoProjeto.Calcular(new EntradaMedicao
{
    CotaTerreo = 0.35,
    CotaCalcada = 0.0,
    TopoMaximoParedes = 15.20,
    RecuoFrente = 0.0,
    AlturaLimite = 15.0
});
Igual("altura no alinhamento mede da calçada", 15.20, altAlinhamento.AlturaProjeto ?? -1, 0.001);
Certo("sem platibanda usa topo das paredes e marca base na calçada", altAlinhamento.AlturaMedidaNasParedes && altAlinhamento.AlturaBaseNaCalcada);
Certo("altura acima do limite marca excesso", altAlinhamento.AlturaPassouLimite && Math.Abs((altAlinhamento.AlturaExcesso ?? 0) - 0.20) < 0.001);

// Furo na área permeável (20 x 20 m com furo 10 x 10 m = 300 m²)
var permComFuro = MedicaoProjeto.Calcular(new EntradaMedicao
{
    AreaTerrenoRI = 800.0,
    ParcelasPermeaveis = new List<ParcelaPermeavel>
    {
        new ParcelaPermeavel
        {
            Nome = "Grama",
            Elementos = new List<List<List<Ponto>>>
            {
                new List<List<Ponto>> { Retangulo(0, 0, 20, 20), Retangulo(5, 5, 15, 15) }
            }
        }
    }
});
Igual("permeável 20×20 com furo 10×10 dá 300 m²", 300.0, permComFuro.AreaPermeavel ?? -1, 0.01);

// Dois elementos do mesmo tipo, um deles com furo
var permDoisElem = MedicaoProjeto.Calcular(new EntradaMedicao
{
    AreaTerrenoRI = 800.0,
    ParcelasPermeaveis = new List<ParcelaPermeavel>
    {
        new ParcelaPermeavel
        {
            Nome = "Grama",
            Elementos = new List<List<List<Ponto>>>
            {
                new List<List<Ponto>> { Retangulo(0, 0, 20, 20), Retangulo(5, 5, 15, 15) }, // 300 m²
                new List<List<Ponto>> { Retangulo(20, 0, 25, 10) } // 50 m²
            }
        }
    }
});
Igual("dois elementos permeáveis do mesmo tipo, um com furo, somam 350 m²", 350.0, permDoisElem.AreaPermeavel ?? -1, 0.01);

// Áreas redundantes: conta uma vez, avisa IDs, e bloco dentro de pátio (furo) não é redundante
var anelComPatio = new List<List<Ponto>> { Retangulo(5, 5, 15, 15), Retangulo(0, 0, 20, 20) }; // furo listado primeiro para testar escolha pelo maior contorno
var red = MedicaoProjeto.DetectarAreasRedundantes(new[]
{
    new AreaMedidaInput { Id = "101", Area = 300.0, Ponto = new Ponto(2, 2), Contornos = anelComPatio },
    new AreaMedidaInput { Id = "102", Area = 300.0, Ponto = new Ponto(18, 18), Contornos = anelComPatio }, // mesmo espaço que 101
    new AreaMedidaInput { Id = "103", Area = 100.0, Ponto = new Ponto(10, 10), Contornos = new List<List<Ponto>> { Retangulo(5, 5, 15, 15) } }, // dentro do pátio (furo)
});
Igual("áreas redundantes contam o espaço uma vez (101 + 103 = 2 áreas)", 2, red.AreasValidas.Count, 0);
Igual("área total mantém 300 + 100 = 400 m²", 400.0, red.AreasValidas.Sum(x => x.Area), 0.01);
Certo("grupo redundante registra IDs 101 e 102", red.GruposRedundantes.Count == 1 && red.GruposRedundantes[0].Contains("101") && red.GruposRedundantes[0].Contains("102"));

// Limites em fração (0,70 e 0,20) e avisos de TO > máximo e permeabilidade < mínimo
var foraLimites = MedicaoProjeto.Calcular(new EntradaMedicao
{
    AreaTerrenoRI = 100.0,
    TaxaOcupacaoMaxima = 0.70,
    PermeabilidadeMinima = 0.20,
    TopoMaximoParedes = 10.0,
    CotaTerreo = 0.0,
    Pavimentos = new List<PavimentoMedido>
    {
        new PavimentoMedido { Nome = "Térreo", Elevacao = 0.0, Area = 80.0, Contornos = new List<List<Ponto>> { Retangulo(0, 0, 8, 10) } }
    },
    ParcelasPermeaveis = new List<ParcelaPermeavel>
    {
        new ParcelaPermeavel { Nome = "Grama", Poligonos = new List<List<Ponto>> { Retangulo(8, 0, 10, 5) } } // 10 m² = 10%
    }
});
Certo("TO 80% > 0,70 (70%) sinaliza TaxaOcupacaoPassou e avisa", foraLimites.TaxaOcupacaoPassou && foraLimites.Avisos.Any(a => a.Contains("70,00 %")));
Certo("permeabilidade 10% < 0,20 (20%) sinaliza PermeabilidadeAbaixoMinimo e avisa", foraLimites.PermeabilidadeAbaixoMinimo && foraLimites.Avisos.Any(a => a.Contains("20,00 %")));
Certo("topo nas paredes emite aviso da caixa d'água", foraLimites.Avisos.Any(a => a.Contains("caixa d'água")));

// ============================================================
// Quadro de áreas (Passo 5): padrão 3 colunas com células unidas
// ============================================================

var entQuadro = E(new[] { 20.0 }, 40, 18, "geral", "misto");
entQuadro.AreaTerrenoRI = 800.0;
entQuadro.Microrregiao = "XX.0.0";
var estQuadro = C(entQuadro);
var limQuadro = Ce(estQuadro, "h13-unico").Limites;

// Medição com 2 subsolos, térreo e 7 pavimentos tipo
var medEdificio = MedicaoProjeto.Calcular(new EntradaMedicao
{
    AreaTerrenoRI = 800.0,
    TaxaOcupacaoMaxima = 0.70,
    PermeabilidadeMinima = 0.20,
    CotaTerreo = 0.0,
    CotaPlatibanda = 24.0,
    AlturaLimite = 14.95,
    Pavimentos = new List<PavimentoMedido>
    {
        new PavimentoMedido { Id = "s1", Nome = "Subsolo", Elevacao = -6.0, Area = 600.0 },
        new PavimentoMedido { Id = "s2", Nome = "Subsolo", Elevacao = -3.0, Area = 600.0 },
        new PavimentoMedido { Id = "t1", Nome = "Térreo", Elevacao = 0.0, Area = 300.0, Contornos = new List<List<Ponto>> { Retangulo(0, 0, 15, 20) } },
        new PavimentoMedido { Id = "p1", Nome = "Pavimento tipo", Elevacao = 3.0, Area = 440.0, Contornos = new List<List<Ponto>> { Retangulo(0, 0, 20, 22) } },
        new PavimentoMedido { Id = "p2", Nome = "Pavimento tipo", Elevacao = 6.0, Area = 440.0 },
        new PavimentoMedido { Id = "p3", Nome = "Pavimento tipo", Elevacao = 9.0, Area = 440.0 },
        new PavimentoMedido { Id = "p4", Nome = "Pavimento tipo", Elevacao = 12.0, Area = 440.0 },
        new PavimentoMedido { Id = "p5", Nome = "Pavimento tipo", Elevacao = 15.0, Area = 440.0 },
        new PavimentoMedido { Id = "p6", Nome = "Pavimento tipo", Elevacao = 18.0, Area = 440.0 },
        new PavimentoMedido { Id = "p7", Nome = "Pavimento tipo", Elevacao = 21.0, Area = 440.0 }
    },
    ParcelasPermeaveis = new List<ParcelaPermeavel>
    {
        new ParcelaPermeavel { Nome = "Grama", Poligonos = new List<List<Ponto>> { Retangulo(0, 22, 20, 32) } } // 200 m² = 25%
    }
});

var tabela = QuadroAreas.Montar(
    medEdificio,
    entQuadro,
    limQuadro,
    nomesPersonalizados: new Dictionary<string, string> { ["areas.pav.t1"] = "Térreo (pilotis)" });

var linhasQ = tabela.TodasLinhas.ToDictionary(l => l.Chave, l => l);
Certo("quadro traz os grupos padrão na ordem esperada (opcionais padrão ligados)",
    tabela.Grupos.Select(g => g.Nome).SequenceEqual(new[]
    {
        "Área do terreno",
        "Área de projeção",
        "Área construída",
        "Taxa de ocupação",
        "Índice de aproveitamento",
        "Coeficiente de permeabilidade",
        "Altura",
        "Recuos",
        "Microrregião",
        "Uso do solo"
    }));
Certo("grupos sem subitens ocupam duas colunas (GrupoUnido)",
    tabela.Grupos.First(g => g.Chave == "grupo.terreno").GrupoUnido
    && tabela.Grupos.First(g => g.Chave == "grupo.projecao").GrupoUnido
    && !tabela.Grupos.First(g => g.Chave == "grupo.areas").GrupoUnido);
Certo("subsolo (x2) e pavimento tipo (x7) no formato '(xN)'",
    linhasQ["areas.pav.s1|s2"].Linha == "Subsolo (x2)"
    && linhasQ["areas.pav.p1|p2|p3|p4|p5|p6|p7"].Linha == "Pavimento tipo (x7)");
Certo("preserva nome personalizado do pavimento", linhasQ["areas.pav.t1"].Linha == "Térreo (pilotis)");
Certo("total e negritos corretos",
    linhasQ["areas.total"].Linha == "Total"
    && linhasQ["areas.total"].NegritoLinha && linhasQ["areas.total"].NegritoValor
    && linhasQ["terreno.area"].NegritoValor && linhasQ["projecao.area"].NegritoValor
    && linhasQ["indices.to.exist"].NegritoLinha && linhasQ["indices.to.exist"].NegritoValor);
Certo("TO máxima mostra percentual e m² sem artigo",
    linhasQ["indices.to.max"].Valor == "70,00 % (560,00 m²)"
    && !linhasQ["indices.to.max"].Valor.Contains("art."));
Certo("altura máxima mostra conta sem artigo e existente marca excesso",
    linhasQ["altura.max"].Valor.Contains("14,95 m") && !linhasQ["altura.max"].Valor.Contains("art.")
    && linhasQ["altura.exist"].Excesso);

// Linhas opcionais desligadas/ligadas
var opcoesCustom = new OpcoesQuadro
{
    IncluirTaxaOcupacao = false,
    IncluirIndiceAproveitamento = false,
    IncluirAltura = false,
    IncluirTestada = true,
    IncluirZonaRegime = true,
    IncluirBalancoMaximo = true
};
var tabOpc = QuadroAreas.Montar(medEdificio, entQuadro, limQuadro, opcoes: opcoesCustom);
Certo("linhas opcionais desligadas somem e ligadas aparecem",
    tabOpc.Grupos.All(g => g.Chave != "grupo.to" && g.Chave != "grupo.ia" && g.Chave != "grupo.altura")
    && tabOpc.Grupos.Any(g => g.Chave == "grupo.testada")
    && tabOpc.Grupos.Any(g => g.Chave == "grupo.zona")
    && tabOpc.TodasLinhas.Any(l => l.Chave == "recuos.balanco" && !l.Valor.Contains("art.")));

// Sem estudo gravado: limites viram "—"
var tabelaSemEstudo = QuadroAreas.Montar(semTerreno);
var linhasSem = tabelaSemEstudo.TodasLinhas.ToDictionary(l => l.Chave, l => l);
Certo("sem estudo gravado, limites e itens não medidos viram '—'",
    linhasSem["terreno.area"].Valor == "—"
    && linhasSem["indices.to.max"].Valor == "—"
    && linhasSem["indices.to.exist"].Valor == "—"
    && linhasSem["altura.exist"].Valor == "—");

// Recuos em 10 m (sem FatorRecuo: separa em Laterais "isento" e Fundos "3,00 m") e 13 m (uma linha com conta)
var lim10 = Ce(estQuadro, "h10-unico").Limites;
var tab10 = QuadroAreas.Montar(medEdificio, entQuadro, lim10).TodasLinhas.ToDictionary(l => l.Chave, l => l);
Certo("13 m mantém uma linha 'Lateral e fundos' com a conta e sem artigo",
    linhasQ["recuos.laterais"].Linha == "Lateral e fundos"
    && linhasQ["recuos.laterais"].Valor.Contains("2,60 m")
    && !linhasQ["recuos.laterais"].Valor.Contains("art.")
    && !linhasQ.ContainsKey("recuos.fundos"));
Certo("10 m separa Laterais ('isento') e Fundos ('3,00 m') sem artigo",
    tab10["recuos.laterais"].Linha == "Laterais" && tab10["recuos.laterais"].Valor == "isento"
    && tab10["recuos.fundos"].Linha == "Fundos" && tab10["recuos.fundos"].Valor == "3,00 m");

// Frontal e fundos isentos viram "isento"
var limIsento = new Limites { RecuoFrente = 0, RecuoLateral = 0, RecuoFundos = 0, RecuoLateralFundosArtigo = "art. teste" };
var tabIsento = QuadroAreas.Montar(medEdificio, entQuadro, limIsento).TodasLinhas.ToDictionary(l => l.Chave, l => l);
Certo("frontal 0, laterais 0 e fundos 0 viram 'isento' sem artigo",
    tabIsento["recuos.frontal"].Valor == "isento"
    && tabIsento["recuos.laterais"].Valor == "isento"
    && tabIsento["recuos.fundos"].Valor == "isento");

// Valores manuais: mantido quando item é "—" e substituído quando medido
var entSemMicro = E(new[] { 20.0 }, 40, 18, "geral", "misto");
var tabManual = QuadroAreas.Montar(
    medEdificio,
    entSemMicro,
    limQuadro,
    valoresManuais: new Dictionary<string, string>
    {
        ["terreno.microrregiao"] = "YY.1.2",
        ["areas.total"] = "999,00 m²"
    }).TodasLinhas.ToDictionary(l => l.Chave, l => l);
Certo("valor manual é mantido quando item não é medido ('—')",
    tabManual["terreno.microrregiao"].Valor == "YY.1.2" && tabManual["terreno.microrregiao"].NaoMedido);
Certo("valor medido pelo plugin prevalece sobre valor manual antigo",
    tabManual["areas.total"].Valor != "999,00 m²" && !tabManual["areas.total"].NaoMedido);

// Chave dos pavimentos usa Id (UniqueId) para não misturar nomes repetidos
var medIdsRepetidos = MedicaoProjeto.Calcular(new EntradaMedicao
{
    Pavimentos = new List<PavimentoMedido>
    {
        new PavimentoMedido { Id = "uid-1", Nome = "Pavimento", Elevacao = 3.0, Area = 200.0 },
        new PavimentoMedido { Id = "uid-2", Nome = "Pavimento", Elevacao = 6.0, Area = 250.0 }
    }
});
Certo("chave de grupo usa Id do nível, diferenciando nomes repetidos",
    medIdsRepetidos.PavimentosAgrupados[0].ChaveGrupo == "areas.pav.uid-1"
    && medIdsRepetidos.PavimentosAgrupados[1].ChaveGrupo == "areas.pav.uid-2");

// Prefixo interno e par ES/AC
Certo("LimparNomePavimento tira prefixo N1-AC-TÉRREO -> Térreo",
    MedicaoProjeto.LimparNomePavimento("N1-AC-TÉRREO") == "Térreo"
    && MedicaoProjeto.LimparNomePavimento("N2-ES-PAVIMENTO TIPO") == "Pavimento tipo"
    && MedicaoProjeto.LimparNomePavimento("1º Pavimento") == "1º Pavimento");

var medComPrefixo = MedicaoProjeto.Calcular(new EntradaMedicao
{
    Pavimentos = new List<PavimentoMedido>
    {
        new PavimentoMedido { Id = "u1", Nome = "N1-AC-TÉRREO", Elevacao = 0.0, Area = 250.0 },
        new PavimentoMedido { Id = "u2", Nome = "N2-AC-PAVIMENTO TIPO", Elevacao = 3.0, Area = 400.0 },
        new PavimentoMedido { Id = "u3", Nome = "N3-AC-PAVIMENTO TIPO", Elevacao = 6.0, Area = 400.0 }
    }
});
var tabPrefixo = QuadroAreas.Montar(medComPrefixo).TodasLinhas.ToDictionary(l => l.Chave, l => l);
Certo("quadro mostra nomes limpos preservando a chave por UniqueId",
    tabPrefixo["areas.pav.u1"].Linha == "Térreo"
    && tabPrefixo["areas.pav.u2|u3"].Linha == "Pavimento tipo (x2)");

var paresEsAc = MedicaoProjeto.NiveisDuplicadosEsAc(new[]
{
    "N1-ES-TÉRREO",
    "N1-AC-TÉRREO",
    "N2-ES-COBERTURA" // ES sem par AC
});
Certo("par ES/AC detecta N1-ES-TÉRREO e N1-AC-TÉRREO, ignorando ES sem par",
    paresEsAc.Count == 1
    && paresEsAc[0].NomeES == "N1-ES-TÉRREO"
    && paresEsAc[0].NomeAC == "N1-AC-TÉRREO");

// Sacadas pelas muretas (saliente e recuada), sem duplicar linha em comum
var paredesSacada = new[]
{
    new ParedeEixo(new Ponto(0.1, 0.1), new Ponto(9.9, 0.1), 0.2),
    new ParedeEixo(new Ponto(9.9, 0.1), new Ponto(9.9, 7.9), 0.2),
    new ParedeEixo(new Ponto(9.9, 7.9), new Ponto(0.1, 7.9), 0.2),
    new ParedeEixo(new Ponto(0.1, 7.9), new Ponto(0.1, 0.1), 0.2),
};
var muretasSacada = new[]
{
    new ParedeEixo(new Ponto(2.1, 7.9), new Ponto(2.1, 9.9), 0.2),
    new ParedeEixo(new Ponto(2.1, 9.9), new Ponto(7.9, 9.9), 0.2),
    new ParedeEixo(new Ponto(7.9, 9.9), new Ponto(7.9, 7.9), 0.2),
};
var resSac = ContornoParedes.CalcularComSacadas(paredesSacada, muretasSacada);
Igual("contorno principal com muretas mantém 80,00 m²", 80.0, resSac.Principal.Contornos.Single().Area, 0.01);
Certo("sacada fechada por muretas gera 1 área própria >= 0,50 m²", resSac.Sacadas.Count == 1 && resSac.Sacadas[0].Area > 10.0);
Certo("linha em comum da sacada com o contorno principal é detectada para não duplicar",
    ContornoParedes.SegmentoSobreContornos(new Ponto(2.0, 8.0), new Ponto(8.0, 8.0), resSac.Principal.Contornos));

// Vazio interno >= 1 m² detectado em EspacosInternos; cercado à mão sem área dentro sai da soma
var comVazio = ContornoParedes.Calcular(new[]
{
    new ParedeEixo(new Ponto(0.1, 0.1), new Ponto(9.9, 0.1), 0.2),
    new ParedeEixo(new Ponto(9.9, 0.1), new Ponto(9.9, 7.9), 0.2),
    new ParedeEixo(new Ponto(9.9, 7.9), new Ponto(0.1, 7.9), 0.2),
    new ParedeEixo(new Ponto(0.1, 7.9), new Ponto(0.1, 0.1), 0.2),
    // Shaft interno 2 x 2 m (paredes de 0,20 m -> furo ~1,8 x 1,8 m > 1 m²)
    new ParedeEixo(new Ponto(4.0, 3.0), new Ponto(6.0, 3.0), 0.2),
    new ParedeEixo(new Ponto(6.0, 3.0), new Ponto(6.0, 5.0), 0.2),
    new ParedeEixo(new Ponto(6.0, 5.0), new Ponto(4.0, 5.0), 0.2),
    new ParedeEixo(new Ponto(4.0, 5.0), new Ponto(4.0, 3.0), 0.2),
});
Certo("espaço interno sem laje >= 1 m² é listado em EspacosInternos",
    comVazio.EspacosInternos.Count == 1 && comVazio.EspacosInternos[0].Area >= 1.0);
var medComVazio = MedicaoProjeto.Calcular(new EntradaMedicao
{
    Pavimentos = new List<PavimentoMedido>
    {
        // Área lida do Revit de um pavimento com vazio cercado à mão (sem Area dentro do vazio: 80 - 4 = 76 m²)
        new PavimentoMedido { Id = "v1", Nome = "Tipo", Elevacao = 3.0, Area = 76.0 }
    }
});
Igual("vazio cercado à mão sem área dentro sai da soma (76,00 m²)", 76.0, medComVazio.AreaConstruidaTotal, 0.01);

// Nomes: "N2 - Primeiro Pavimento" e ordinais diferentes viram "Pavimento tipo (x3)"
Certo("N2 - Primeiro Pavimento vira Primeiro pavimento",
    MedicaoProjeto.LimparNomePavimento("N2 - Primeiro Pavimento") == "Primeiro pavimento");
var medOrdinais = MedicaoProjeto.Calcular(new EntradaMedicao
{
    Pavimentos = new List<PavimentoMedido>
    {
        new PavimentoMedido { Id = "o1", Nome = "N2 - Primeiro Pavimento", Elevacao = 3.0, Area = 300.0 },
        new PavimentoMedido { Id = "o2", Nome = "N3 - Segundo Pavimento", Elevacao = 6.0, Area = 300.0 },
        new PavimentoMedido { Id = "o3", Nome = "N4 - Terceiro Pavimento", Elevacao = 9.0, Area = 300.0 }
    }
});
Certo("grupo de pavimentos iguais com ordinais diferentes vira Pavimento tipo (x3)",
    medOrdinais.PavimentosAgrupados.Count == 1 && medOrdinais.PavimentosAgrupados[0].Nome == "Pavimento tipo (x3)");

// Permeável maior que o terreno e sem lote gravado
var permMaior = MedicaoProjeto.Calcular(new EntradaMedicao
{
    AreaTerrenoRI = 100.0,
    ParcelasPermeaveis = new List<ParcelaPermeavel>
    {
        new ParcelaPermeavel { Nome = "Grama", Poligonos = new List<List<Ponto>> { Retangulo(0, 0, 15, 10) } } // 150 m² > 100 m²
    }
});
Certo("permeável maior que o terreno sinaliza PermeavelMaiorQueTerreno e avisa não recortada sem lote",
    permMaior.PermeavelMaiorQueTerreno
    && permMaior.Avisos.Any(a => a.Contains("maior que a área do terreno"))
    && permMaior.Avisos.Any(a => a.Contains("não foi recortada")));

// ============================================================
// Viabilidade: volume e pavimentos pelas alturas dos níveis
// ============================================================

var alturasNiveisTeste = MedicaoProjeto.AlturasEntreNiveis(new[]
{
    ("N0-AC-CALÇADA", 0.0),
    ("N0-ES-FUNDAÇÃO", -1.5),
    ("N1-ES-TÉRREO", 0.30),
    ("N1-AC-TÉRREO", 0.35),
    ("N2-ES-TIPO", 4.50),
    ("N2-AC-TIPO", 4.55),
    ("N3-AC-TIPO", 7.95),
    ("N4-AC-COBERTURA", 11.35),
    ("N5-CASA DE MÁQUINAS", 14.0)
}, cotaTerreo: 0.35);
// Acima de 0,35 m (excluindo N2-ES-TIPO por ter par AC, usando N4-AC-COBERTURA em 11,35 m só para fechar o último pavimento, ignorando Casa de máquinas):
// N2-AC-TIPO: 4,55 - 0,35 = 4,20 m; N3-AC-TIPO: 7,95 - 4,55 = 3,40 m; Cobertura fecha N3: 11,35 - 7,95 = 3,40 m
Certo("AcharCotaTerreo escolhe N1-AC-TÉRREO (0,35) em vez do N1-ES-TÉRREO (0,30)",
    Math.Abs((MedicaoProjeto.AcharCotaTerreo(new[] { ("N1-ES-TÉRREO", 0.30), ("N1-AC-TÉRREO", 0.35) }) ?? -1) - 0.35) < 0.001);
Certo("AlturasEntreNiveis filtra desmarcados, mantém só AC e fecha último pavimento na cobertura",
    alturasNiveisTeste.Count == 3
    && Math.Abs(alturasNiveisTeste[0] - 4.20) < 0.001
    && Math.Abs(alturasNiveisTeste[1] - 3.40) < 0.001
    && Math.Abs(alturasNiveisTeste[2] - 3.40) < 0.001);

// Laje furada em PontoEmElementos2D: ponto na laje = true, ponto no furo = false
var lajeFurada = new[] { new List<List<Ponto>> { Retangulo(0, 0, 20, 20), Retangulo(8, 8, 12, 12) } };
Certo("PontoEmElementos2D distingue laje (true) de furo na laje (false)",
    MedicaoProjeto.PontoEmElementos2D(new Ponto(2, 2), lajeFurada)
    && !MedicaoProjeto.PontoEmElementos2D(new Ponto(10, 10), lajeFurada));

// AlturasUsadas no cenário e na outorga
var entOutNiveis = E(new[] { 20.0 }, 40, 18, "art126", "misto");
entOutNiveis.AlturasPavimentos = new List<double> { 4.20, 3.40 };
var estOutNiveis = C(entOutNiveis);
var cenOutBase = Ce(estOutNiveis, "h25-unico");
Certo("cenário expõe AlturasUsadas com níveis e padrão acima do último",
    cenOutBase.AlturasUsadas.Count == cenOutBase.Pavimentos
    && Math.Abs(cenOutBase.AlturasUsadas[0] - 4.20) < 0.001
    && Math.Abs(cenOutBase.AlturasUsadas[1] - 3.40) < 0.001
    && Math.Abs(cenOutBase.AlturasUsadas[2] - 3.00) < 0.001);
var outComNiveis = Outorga.Calcular(pelotas, entOutNiveis, estOutNiveis, 9);
Igual("outorga usa AlturasPavimentos e padrão acima do último (9 pav = 4,20 + 3,40 + 7×3,00 = 28,60 m)",
    4.20 + 3.40 + 7 * 3.00, outComNiveis.Altura, 0.001);

var entSemNiveis = E(new[] { 20.0 }, 40, 18, "geral", "residencial");
var cenSemNiveis = Ce(C(entSemNiveis), "h13-unico");
Igual("sem níveis, resultado atual intacto (4 pavimentos em h13)", 4, cenSemNiveis.Pavimentos, 0);

// Níveis diferentes: térreo 4,20 m + 3,40 + 3,40 + 3,40 = 14,40 (com folga do térreo: 4,20 - 1,20 = 3,00; 3,00 + 3*3,40 = 13,20 > 13,00 -> 3 pavimentos!)
var entNiveisDif = E(new[] { 20.0 }, 40, 18, "geral", "residencial");
entNiveisDif.AlturasPavimentos = new List<double> { 4.20, 3.40, 3.40, 3.40 };
var cenNiveisDif = Ce(C(entNiveisDif), "h13-unico");
Igual("níveis mais altos reduzem contagem para 3 pavimentos em h13", 3, cenNiveisDif.Pavimentos, 0);
Igual("primeiro bloco usa altura do nível (4,20 m) e segundo 3,40 m", 4.20, cenNiveisDif.Blocos[0].Altura, 0.001);
Igual("segundo bloco usa altura do nível (3,40 m)", 3.40, cenNiveisDif.Blocos[1].Altura, 0.001);
Igual("limites da lei não mudam com níveis diferentes (altura física 14,95 m)", 14.95, cenNiveisDif.Limites.Altura.Maxima, 0.001);

// Níveis só até a metade: 2 níveis informados (4,00 m e 3,20 m), acima do último continua padrão (3,00 m) -> cabe 4,00-1,00 + 3,20 + 3,00 + 3,00 = 12,20 <= 13,00 -> 4 pavimentos
var entMeio = E(new[] { 20.0 }, 40, 18, "geral", "residencial");
entMeio.AlturasPavimentos = new List<double> { 4.00, 3.20 };
var cenMeio = Ce(C(entMeio), "h13-unico");
Igual("níveis só até a metade continuam com altura padrão (4 pavimentos)", 4, cenMeio.Pavimentos, 0);
Igual("terceiro pavimento após último nível usa padrão (3,00 m)", 3.00, cenMeio.Blocos[2].Altura, 0.001);

// Níveis próximos (< 1,50 m): prefere AC; depois palavra pavimento/pav/tipo/térreo; depois o mais alto
var alturasProximos = MedicaoProjeto.AlturasEntreNiveis(new[]
{
    ("N1-AC-TÉRREO", 0.00),
    ("N2-Mezanino", 3.10),
    ("N2-AC-TIPO", 4.10), // 1,00 m do mezanino (< 1,50 m): ganha AC + tipo (4,10 m)
    ("N3-Viga", 7.20),
    ("N3-Pavimento", 8.00) // 0,80 m da viga (< 1,50 m): ganha "Pavimento" (8,00 m)
}, cotaTerreo: 0.00);
Certo("níveis próximos (< 1,50 m) preferem AC e palavra pavimento/tipo",
    alturasProximos.Count == 2
    && Math.Abs(alturasProximos[0] - 4.10) < 0.001
    && Math.Abs(alturasProximos[1] - 3.90) < 0.001);

// Agrupamento com tolerância de 0,10 m² mantendo soma real
var ag010 = MedicaoProjeto.AgruparPavimentos(new[]
{
    new PavimentoMedido { Id = "a1", Nome = "Tipo 1", Elevacao = 3.0, Area = 200.00 },
    new PavimentoMedido { Id = "a2", Nome = "Tipo 2", Elevacao = 6.0, Area = 200.08 },
    new PavimentoMedido { Id = "a3", Nome = "Tipo 3", Elevacao = 9.0, Area = 199.95 }
});
Certo("pavimentos com diferença <= 0,10 m² agrupam e mantêm a soma real (600,03 m²)",
    ag010.Count == 1 && ag010[0].Quantidade == 3 && Math.Abs(ag010[0].Area - 600.03) < 0.001);

// Estudo antigo sem UsarAlturasNiveis (null) assume uso dos níveis
var entAntiga = new Entrada();
Certo("estudo antigo sem UsarAlturasNiveis (null) não desabilita os níveis", entAntiga.UsarAlturasNiveis == null);

// Opção "Usar as folgas na altura toda"
var entFolga280 = E(new[] { 20.0 }, 40, 18, "geral", "residencial");
entFolga280.AlturasPavimentos = new List<double> { 2.80, 2.80, 2.80, 2.80, 2.80 };
entFolga280.Platibanda = 0.75;
entFolga280.UsarFolgasAlturaToda = false;
var cen280Desl = Ce(C(entFolga280), "h13-unico");
entFolga280.UsarFolgasAlturaToda = true;
var cen280Lig = Ce(C(entFolga280), "h13-unico");
Igual("13 m com 5 pav. de 2,80 m e platibanda 0,75 m: desligada dá 4 pav.", 4, cen280Desl.Pavimentos, 0);
Igual("13 m com 5 pav. de 2,80 m e platibanda 0,75 m: ligada dá 5 pav.", 5, cen280Lig.Pavimentos, 0);
Certo("ligada inclui observação confirmar do CO art. 18 §4º",
    cen280Lig.Observacoes.Any(o => o.Tipo == "confirmar" && o.Texto.Contains("CO, art. 18, §4º")));
Igual("recuos e limites do quadro não mudam com folga na altura toda",
    cen280Desl.Limites.RecuoLateral, cen280Lig.Limites.RecuoLateral, 0.001);

var entFolga300 = E(new[] { 20.0 }, 40, 18, "geral", "residencial");
entFolga300.Platibanda = 0.75;
entFolga300.UsarFolgasAlturaToda = false;
var cen300Desl = Ce(C(entFolga300), "h13-unico");
entFolga300.UsarFolgasAlturaToda = true;
var cen300Lig = Ce(C(entFolga300), "h13-unico");
Igual("13 m com pav. de 3,00 m e platibanda 0,75 m: desligada dá 4 pav.", 4, cen300Desl.Pavimentos, 0);
Igual("13 m com pav. de 3,00 m e platibanda 0,75 m: ligada dá 4 pav.", 4, cen300Lig.Pavimentos, 0);

// AlturaPlatibandaDosNiveis
var platDosNiveis = MedicaoProjeto.AlturaPlatibandaDosNiveis(new[]
{
    ("N3-AC-TIPO", 8.00),
    ("N4-ES-COBERTURA", 11.15),
    ("N4-AC-COBERTURA", 11.20),
    ("N5-PLATIBANDA", 12.00)
});
Igual("AlturaPlatibandaDosNiveis calcula entre cobertura AC e platibanda", 0.80, platDosNiveis ?? -1, 0.001);

// Cópia completa da Entrada ao normalizar lote irregular (reflexão em todas as propriedades)
var entOrig = new Entrada
{
    Cidade = "outra",
    Zona = "art126",
    Testadas = new List<double> { 12.0 },
    Profundidade = 30.0,
    LarguraVia = 22.0,
    DistanciaEixo = 45.5,
    Esquina = false,
    AtravessaQuarteirao = false,
    Poligono = new List<Ponto> { new Ponto(0, 0), new Ponto(20, 0), new Ponto(20, 40), new Ponto(10, 45), new Ponto(0, 40) },
    Lados = new List<string> { "frente", "esquina", "ruaFundos", "fundos", "lateral" },
    Marcacao = "marc-1",
    CotaTerreo = 0.45,
    Aeroporto = true,
    Patrimonio = true,
    AreaTerrenoRI = 815.0,
    Microrregiao = "XX.1.2",
    Latitude = -31.75,
    Longitude = -52.34,
    Localizacao = "-31.75, -52.34",
    Uso = "misto",
    AlturasPavimentos = new List<double> { 3.50, 2.80 },
    UsarAlturasNiveis = false,
    UsarFolgasAlturaToda = true,
    Platibanda = 0.85
};
var entCopiada = Calculadora.NormalizarIrregular(entOrig);
var derivadas = new HashSet<string> { "Poligono", "Testadas", "Profundidade", "Esquina", "AtravessaQuarteirao" };
var todasCopiadas = true;
foreach (var prop in typeof(Entrada).GetProperties().Where(p => p.CanRead && p.CanWrite && !derivadas.Contains(p.Name)))
{
    var v1 = prop.GetValue(entOrig);
    var v2 = prop.GetValue(entCopiada);
    if (v1 is System.Collections.IList l1 && v2 is System.Collections.IList l2)
    {
        if (ReferenceEquals(l1, l2) || l1.Count != l2.Count) { todasCopiadas = false; break; }
    }
    else if (!Equals(v1, v2)) { todasCopiadas = false; break; }
}
Certo("CopiarEntradaParaPoligono copia todas as propriedades de Entrada sem compartilhar listas",
    todasCopiadas
    && !ReferenceEquals(entOrig.Poligono, entCopiada.Poligono)
    && !ReferenceEquals(entOrig.Testadas, entCopiada.Testadas));

// Lote irregular de 5 lados: alturas dos níveis, folga ligada (5 pav) e desligada (4), e outorga com níveis
var entIrr5 = new Entrada
{
    Cidade = "pelotas",
    Zona = "geral",
    LarguraVia = 18.0,
    Uso = "residencial",
    Poligono = new List<Ponto> { new Ponto(0, 0), new Ponto(20, 0), new Ponto(20, 40), new Ponto(10, 45), new Ponto(0, 40) },
    Lados = new List<string> { "frente", "lateral", "fundos", "fundos", "lateral" },
    AlturasPavimentos = new List<double> { 2.80, 2.80, 2.80, 2.80, 2.80 },
    Platibanda = 0.75,
    UsarFolgasAlturaToda = false
};
var cenIrr5Desl = Ce(C(entIrr5), "h13-unico");
entIrr5.UsarFolgasAlturaToda = true;
var cenIrr5Lig = Ce(C(entIrr5), "h13-unico");
Igual("lote irregular 5 lados com 2,80 m e folga desligada dá 4 pavimentos", 4, cenIrr5Desl.Pavimentos, 0);
Igual("lote irregular 5 lados com 2,80 m e folga ligada dá 5 pavimentos", 5, cenIrr5Lig.Pavimentos, 0);
Certo("lote irregular 5 lados expõe UsouNiveis = true e AlturasUsadas = 2,80 m",
    cenIrr5Lig.UsouNiveis && cenIrr5Lig.AlturasUsadas.All(h => Math.Abs(h - 2.80) < 0.001));

var entIrr5Out = new Entrada
{
    Cidade = "pelotas",
    Zona = "art126",
    LarguraVia = 18.0,
    DistanciaEixo = 20.0,
    Uso = "misto",
    Poligono = new List<Ponto> { new Ponto(0, 0), new Ponto(20, 0), new Ponto(20, 40), new Ponto(10, 45), new Ponto(0, 40) },
    Lados = new List<string> { "frente", "lateral", "fundos", "fundos", "lateral" },
    AlturasPavimentos = new List<double> { 4.20, 3.40 }
};
var estIrr5Out = C(entIrr5Out);
var outIrr5 = Outorga.Calcular(pelotas, entIrr5Out, estIrr5Out, 9);
Igual("outorga em lote irregular 5 lados usa alturas dos níveis (4,20 + 3,40 + 7×3,00 = 28,60 m)",
    4.20 + 3.40 + 7 * 3.00, outIrr5.Altura, 0.001);

// Separar pavimentos que hoje são agrupados
var pavsSeparacao = new List<PavimentoMedido>
{
    new PavimentoMedido { Id = "ter", Nome = "Térreo", Elevacao = 0.0, Area = 150.00 },
    new PavimentoMedido { Id = "p1", Nome = "Primeiro pavimento", Elevacao = 3.0, Area = 300.00 },
    new PavimentoMedido { Id = "p2", Nome = "Segundo pavimento", Elevacao = 6.0, Area = 300.02 },
    new PavimentoMedido { Id = "p3", Nome = "Terceiro pavimento", Elevacao = 9.0, Area = 300.01 },
    new PavimentoMedido { Id = "p4", Nome = "Quarto pavimento", Elevacao = 12.0, Area = 300.03 }
};

var sepNada = MedicaoProjeto.Calcular(new EntradaMedicao { Pavimentos = pavsSeparacao });
Certo("separar pavimentos: nada marcado dá Térreo + Pavimento tipo (x4)",
    sepNada.PavimentosAgrupados.Count == 2
    && sepNada.PavimentosAgrupados[0].Nome == "Térreo"
    && sepNada.PavimentosAgrupados[1].Nome == "Pavimento tipo (x4)");
Igual("separar pavimentos: nada marcado soma 1.350,06", 1350.06, sepNada.AreaConstruidaTotal, 0.001);

var sepPrimeiro = MedicaoProjeto.Calcular(new EntradaMedicao
{
    Pavimentos = pavsSeparacao,
    PavimentosSeparados = new List<string> { "p1" }
});
Certo("separar pavimentos: primeiro marcado dá Térreo, Primeiro pavimento (300,00) e Pavimento tipo (x3) (900,06)",
    sepPrimeiro.PavimentosAgrupados.Count == 3
    && sepPrimeiro.PavimentosAgrupados[0].Nome == "Térreo"
    && sepPrimeiro.PavimentosAgrupados[1].Nome == "Primeiro pavimento"
    && Math.Abs(sepPrimeiro.PavimentosAgrupados[1].Area - 300.00) < 0.001
    && sepPrimeiro.PavimentosAgrupados[2].Nome == "Pavimento tipo (x3)"
    && Math.Abs(sepPrimeiro.PavimentosAgrupados[2].Area - 900.06) < 0.001);
Igual("separar pavimentos: primeiro marcado soma 1.350,06", 1350.06, sepPrimeiro.AreaConstruidaTotal, 0.001);

var sepPrimETerc = MedicaoProjeto.Calcular(new EntradaMedicao
{
    Pavimentos = pavsSeparacao,
    PavimentosSeparados = new List<string> { "p1", "p3" }
});
Certo("separar pavimentos: primeiro e terceiro marcados mantêm grupo (x2) com 600,05 sem quebrar o grupo",
    sepPrimETerc.PavimentosAgrupados.Count == 4
    && sepPrimETerc.PavimentosAgrupados[0].Nome == "Térreo"
    && sepPrimETerc.PavimentosAgrupados[1].Nome == "Primeiro pavimento"
    && sepPrimETerc.PavimentosAgrupados[2].Nome == "Pavimento tipo (x2)"
    && Math.Abs(sepPrimETerc.PavimentosAgrupados[2].Area - 600.05) < 0.001
    && sepPrimETerc.PavimentosAgrupados[3].Nome == "Terceiro pavimento");
Igual("separar pavimentos: primeiro e terceiro marcados somam 1.350,06", 1350.06, sepPrimETerc.AreaConstruidaTotal, 0.001);

var sepTodos = MedicaoProjeto.Calcular(new EntradaMedicao
{
    Pavimentos = pavsSeparacao,
    PavimentosSeparados = new List<string> { "ter", "p1", "p2", "p3", "p4" }
});
Certo("separar pavimentos: todos marcados dão cinco linhas", sepTodos.PavimentosAgrupados.Count == 5);
Igual("separar pavimentos: todos marcados somam 1.350,06", 1350.06, sepTodos.AreaConstruidaTotal, 0.001);

var sepInexistente = MedicaoProjeto.Calcular(new EntradaMedicao
{
    Pavimentos = pavsSeparacao,
    PavimentosSeparados = new List<string> { "id-inexistente" }
});
Certo("separar pavimentos: id inexistente dá resultado igual a nada marcado",
    sepInexistente.PavimentosAgrupados.Count == 2
    && sepInexistente.PavimentosAgrupados[1].Nome == "Pavimento tipo (x4)");
Igual("separar pavimentos: id inexistente soma 1.350,06", 1350.06, sepInexistente.AreaConstruidaTotal, 0.001);

// Escolha do esquema de área (AIrchitect vs Prancheta em projetos existentes)
var esqSoNovo = MedicaoProjeto.EscolherEsquemaArea(new[] { ("AIrchitect - Área construída", true) });
Certo("esquema: só novo usa AIrchitect sem aviso",
    esqSoNovo.Nome == "AIrchitect - Área construída" && esqSoNovo.Aviso == null);

var esqSoAntigo = MedicaoProjeto.EscolherEsquemaArea(new[] { ("Prancheta - Área construída", true) });
Certo("esquema: só antigo usa Prancheta sem aviso",
    esqSoAntigo.Nome == "Prancheta - Área construída" && esqSoAntigo.Aviso == null);

var esqAmbosSoAntigo = MedicaoProjeto.EscolherEsquemaArea(new[]
{
    ("AIrchitect - Área construída", false),
    ("Prancheta - Área construída", true)
});
Certo("esquema: ambos com planos só no antigo usa Prancheta sem aviso",
    esqAmbosSoAntigo.Nome == "Prancheta - Área construída" && esqAmbosSoAntigo.Aviso == null);

var esqAmbosComPlanos = MedicaoProjeto.EscolherEsquemaArea(new[]
{
    ("AIrchitect - Área construída", true),
    ("Prancheta - Área construída", true)
});
Certo("esquema: ambos com planos usa AIrchitect e avisa",
    esqAmbosComPlanos.Nome == "AIrchitect - Área construída" && !string.IsNullOrWhiteSpace(esqAmbosComPlanos.Aviso));

var esqNenhum = MedicaoProjeto.EscolherEsquemaArea(new[] { ("Outro esquema", true) });
Certo("esquema: nenhum retorna nulo sem aviso",
    esqNenhum.Nome == null && esqNenhum.Aviso == null);

Console.WriteLine("\nProjeto Legal Passo 1A: motor de regras");
var cfgPl = ConfigProjetoLegal.LerPasta(Path.Combine(AppContext.BaseDirectory, "cidades"), "pelotas");
Certo("configuração pelotas.projeto-legal.json carrega as 39 regras (20 do 1A + 19 do 1B/FOL-13)", cfgPl.Regras.Count == 39);
Igual("número brasileiro 1.234,56 m²", 1234.56, AnaliseProjetoLegal.ExtrairPrimeiroNumeroBr("1.234,56 m²") ?? 0, 0.001);

FolhaLida CriarFolhaOk(string num, string escala, VistaLida[] vistas, string rev = "01", string data = "10/12/2026") => new FolhaLida
{
    Numero = num,
    Nome = "Folha " + num,
    EscalaFolha = escala,
    DataEmissao = data,
    RevisaoAtual = rev,
    Revisoes = new List<RevisaoLida> { new RevisaoLida { Sequencia = 1, Numero = rev, Data = data } },
    Selos = GrupoLido<SeloLido>.ComItens(new SeloLido
    {
        Parametros = new List<ParametroInventario>
        {
            new ParametroInventario { Nome = "Proprietário", Valor = "Fulano Fictício" },
            new ParametroInventario { Nome = "CPF", Valor = "111.222.333-44" },
            new ParametroInventario { Nome = "Endereço", Valor = "Rua Modelo, 100" }
        }
    }),
    Vistas = GrupoLido<VistaLida>.ComItens(vistas)
};

var folhasOk = new List<FolhaLida>
{
    CriarFolhaOk("PL-001", "1:100", new[]
    {
        new VistaLida
        {
            Nome = "Situação", TituloNaFolha = "Planta de Situação", Tipo = TipoVistaLegal.Situacao, Escala = 100,
            Cotas = GrupoLido<CotaLida>.ComItens(new CotaLida { EhCotaTerreno = true, ValorM = 15.00 }, new CotaLida { EhCotaTerreno = true, ValorM = 30.00 }),
            Vinculos = GrupoLido<VinculoLido>.ComItens(new VinculoLido { Tipo = "DWG", Nome = "base.dwg", NaoEncontrado = false })
        }
    }),
    CriarFolhaOk("PL-002", "Como indicada", new[]
    {
        new VistaLida
        {
            Nome = "Localização", TituloNaFolha = "Localização", Tipo = TipoVistaLegal.Localizacao, Escala = 200,
            Cotas = GrupoLido<CotaLida>.ComItens(new CotaLida { EhCotaTerreno = true, ValorM = 15.00 }, new CotaLida { EhCotaTerreno = true, ValorM = 30.00 })
        },
        new VistaLida
        {
            Nome = "Térreo", TituloNaFolha = "Planta Baixa Térreo", Tipo = TipoVistaLegal.Planta, Escala = 50,
            Cotas = GrupoLido<CotaLida>.ComItens(new CotaLida { EhCotaTerreno = true, ValorM = 15.00 }, new CotaLida { EhCotaTerreno = true, ValorM = 30.00 }),
            Ambientes = GrupoLido<AmbienteLido>.ComItens(
                new AmbienteLido { Nome = "Sala", AreaM2 = 30.00 },
                new AmbienteLido { Nome = "Jardim permeável", AreaM2 = 95.00, EhPermeavel = true }),
            Portas = GrupoLido<EsquadriaLida>.ComItens(
                new EsquadriaLida { Codigo = "P01", LarguraM = 0.80, AlturaM = 2.10, TemDimensoes = true },
                new EsquadriaLida { Codigo = "P01", LarguraM = 0.80, AlturaM = 2.10, TemDimensoes = true }),
            Janelas = GrupoLido<EsquadriaLida>.ComItens(
                new EsquadriaLida { Codigo = "J01", LarguraM = 1.80, AlturaM = 1.40, PeitorilM = 0.90, TemDimensoes = true }),
            Escadas = GrupoLido<EscadaLida>.ComItens(
                new EscadaLida { NumeroDegraus = 15, AlturaDegrauM = 0.19, PisoM = 0.24, DesnivelM = 2.85 }),
            MarcasVista = GrupoLido<MarcaVistaLida>.ComItens(
                new MarcaVistaLida { Nome = "Corte AA", FolhaDestino = "PL-003" })
        }
    }),
    CriarFolhaOk("PL-003", "1:50", new[]
    {
        new VistaLida
        {
            Nome = "Corte AA", TituloNaFolha = "Corte AA", Tipo = TipoVistaLegal.Corte, Escala = 50,
            Cotas = GrupoLido<CotaLida>.ComItens(new CotaLida { EhCotaAltura = true, ValorM = 6.20 })
        }
    })
};

var dadosOk = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Casa,
    DataImpressaNoSelo = OrigemDataSelo.DaFolha,
    DataHoje = new DateTime(2026, 12, 29),
    Proprietarios = new List<string> { "Fulano Fictício" },
    DocumentosProprietarios = new List<string> { "111.222.333-44" },
    Endereco = "Rua Modelo",
    NumeroEndereco = "100",
    MedidasTerreno = new List<double> { 15.00, 30.00 },
    Quadro = new QuadroLido
    {
        FoiLido = true, Presente = true, EhDoPlugin = true,
        Linhas = new List<LinhaQuadroLida>
        {
            new LinhaQuadroLida { Chave = "terreno.area", Valor = "450,00 m²" },
            new LinhaQuadroLida { Chave = "projecao.area", Valor = "180,00 m²" },
            new LinhaQuadroLida { Chave = "areas.pav.terreo", Valor = "180,00 m²" },
            new LinhaQuadroLida { Chave = "areas.pav.sup", Valor = "120,00 m²" },
            new LinhaQuadroLida { Chave = "areas.total", Valor = "300,00 m²" },
            new LinhaQuadroLida { Chave = "indices.to.max", Valor = "70,00 % (315,00 m²)" },
            new LinhaQuadroLida { Chave = "indices.to.exist", Valor = "40,00 % (180,00 m²)" },
            new LinhaQuadroLida { Chave = "indices.ia", Valor = "0,67" },
            new LinhaQuadroLida { Chave = "indices.perm.min", Valor = "20,00 % (90,00 m²)" },
            new LinhaQuadroLida { Chave = "indices.perm.exist", Valor = "21,11 % (95,00 m²)" },
            new LinhaQuadroLida { Chave = "altura.exist", Valor = "6,20 m" }
        }
    }
};

var resOk = AnaliseProjetoLegal.Executar(folhasOk, dadosOk, pelotas, cfgPl);
var regras1A = new[] { "FOL-1", "FOL-2", "FOL-4", "FOL-5", "FOL-7", "FOL-8", "FOL-9", "FOL-10", "FOL-11", "FOL-12", "SEL-1", "SEL-2", "SIT-5", "QUA-1", "QUA-5", "PER-2", "ESQ-1", "ESQ-3", "ESC-1", "ALT-2" };
Certo("Passo 1A: caso completo dá OK nas 20 regras (ESC-1 casa não reprova medida de degrau, ESQ-3 código repetido igual é OK)",
    regras1A.All(id => resOk.Achados.Any(a => a.RegraId == id && a.Situacao == SituacaoAchado.Ok))
    && !regras1A.Any(id => resOk.Achados.Any(a => a.RegraId == id && a.Situacao != SituacaoAchado.Ok)));
Certo("SEL-1 e SEL-2 OK trazem observação 'confirme se aparece no selo'",
    resOk.Achados.Single(a => a.RegraId == "SEL-1").Mensagem.Contains("confirme se aparece no selo")
    && resOk.Achados.Single(a => a.RegraId == "SEL-2").Mensagem.Contains("confirme se aparece no selo"));

// Sem dados: nenhuma regra pode dar OK
var resSemDados = AnaliseProjetoLegal.Executar(new List<FolhaLida>(), new DadosProjetoLegal { DataHoje = new DateTime(2026, 12, 29) }, pelotas, cfgPl);
Certo("Passo 1A: sem dados nenhuma regra dá OK", resSemDados.TotalOk == 0 && resSemDados.TotalConferir == 31);

// Quadro antigo (textos soltos): um cartão único ConferirAMao citando PER-2, QUA-1, QUA-5 e ALT-2, contando como 1, nunca OK
var dadosQuadroAntigo = new DadosProjetoLegal
{
    DataHoje = new DateTime(2026, 12, 29),
    Quadro = new QuadroLido { FoiLido = true, Presente = true, EhDoPlugin = false, QuadroAntigoTextosSoltos = true }
};
var resQuadroAntigo = AnaliseProjetoLegal.Executar(folhasOk, dadosQuadroAntigo, pelotas, cfgPl);
var cardsQuadroAntigo = resQuadroAntigo.Achados
    .Where(a => a.RegraId.Contains("QUA-1") || a.RegraId.Contains("QUA-5") || a.RegraId.Contains("PER-2") || a.RegraId.Contains("ALT-2"))
    .ToList();
Certo("quadro antigo em textos soltos gera um só cartão ConferirAMao citando PER-2, QUA-1, QUA-5 e ALT-2 (nunca OK)",
    cardsQuadroAntigo.Count == 1
    && cardsQuadroAntigo[0].Situacao == SituacaoAchado.ConferirAMao
    && cardsQuadroAntigo[0].Mensagem.Contains("PER-2")
    && cardsQuadroAntigo[0].Mensagem.Contains("QUA-1")
    && cardsQuadroAntigo[0].Mensagem.Contains("QUA-5")
    && cardsQuadroAntigo[0].Mensagem.Contains("ALT-2"));
Certo("quadro do plugin mantém PER-2, QUA-1, QUA-5 e ALT-2 em 4 cartões separados",
    new[] { "PER-2", "QUA-1", "QUA-5", "ALT-2" }.All(id => resOk.Achados.Count(a => a.RegraId == id) == 1));

// Casos de erro específicos
var dadosErroQuadro = new DadosProjetoLegal
{
    DataHoje = new DateTime(2026, 12, 29),
    Proprietarios = new List<string> { "Outro Dono" },
    DocumentosProprietarios = new List<string> { "999.888.777-66" },
    Endereco = "Rua Diferente",
    NumeroEndereco = "200",
    MedidasTerreno = new List<double> { 15.00, 30.00 },
    Quadro = new QuadroLido
    {
        FoiLido = true, Presente = true, EhDoPlugin = true,
        Linhas = new List<LinhaQuadroLida>
        {
            new LinhaQuadroLida { Chave = "terreno.area", Valor = "450,00 m²" },
            new LinhaQuadroLida { Chave = "projecao.area", Valor = "180,00 m²" },
            new LinhaQuadroLida { Chave = "areas.pav.terreo", Valor = "180,00 m²" },
            new LinhaQuadroLida { Chave = "areas.pav.sup", Valor = "120,00 m²" },
            new LinhaQuadroLida { Chave = "areas.total", Valor = "301,00 m²" }, // algarismos trocados (300 -> 301)
            new LinhaQuadroLida { Chave = "indices.to.max", Valor = "70,00 % (310,00 m²)" }, // 70% de 450 é 315,00
            new LinhaQuadroLida { Chave = "indices.perm.min", Valor = "20,00 % (90,00 m²)" },
            new LinhaQuadroLida { Chave = "indices.perm.exist", Valor = "15,00 % (67,50 m²)" },
            new LinhaQuadroLida { Chave = "altura.exist", Valor = "7,50 m" }
        }
    }
};

var folhasErro = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001", EscalaFolha = "1:50", DataEmissao = "10/01/2027", RevisaoAtual = "01",
        Revisoes = new List<RevisaoLida> { new RevisaoLida { Sequencia = 1, Numero = "01", Data = "10/01/2027" } },
        Selos = GrupoLido<SeloLido>.ComItens(new SeloLido { TextosFixos = new List<string> { "insira aqui" } }),
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            Nome = "Planta", TituloNaFolha = "PL - N3 - Térreo", Tipo = TipoVistaLegal.Planta, Escala = 100,
            Cotas = GrupoLido<CotaLida>.ComItens(new CotaLida { EhCotaTerreno = true, ValorM = 15.00, ComTextoSubstituido = 1, Exemplo = "15,00 (override)" }),
            Ambientes = GrupoLido<AmbienteLido>.ComItens(
                new AmbienteLido { Nome = "", AreaM2 = 0 },
                new AmbienteLido { Nome = "Jardim", AreaM2 = 67.50, EhPermeavel = true }),
            Portas = GrupoLido<EsquadriaLida>.ComItens(
                new EsquadriaLida { Codigo = "P01", LarguraM = 0.80, AlturaM = 2.10, TemDimensoes = true },
                new EsquadriaLida { Codigo = "P01", LarguraM = 0.90, AlturaM = 2.10, TemDimensoes = true },
                new EsquadriaLida { Codigo = "P02", TemDimensoes = false }),
            Escadas = GrupoLido<EscadaLida>.ComItens(new EscadaLida { NumeroDegraus = 15, AlturaDegrauM = 0.18, DesnivelM = 2.90 }),
            Vinculos = GrupoLido<VinculoLido>.ComItens(new VinculoLido { Tipo = "DWG", Nome = "faltando.dwg", NaoEncontrado = true }),
            MarcasVista = GrupoLido<MarcaVistaLida>.ComItens(new MarcaVistaLida { Nome = "Corte BB", FolhaDestino = "PL-099" })
        })
    },
    new FolhaLida
    {
        Numero = "PL-003", EscalaFolha = "1:50", DataEmissao = "01/01/2020", RevisaoAtual = "02", // lacuna (falta PL-002), revisão diferente, data antiga
        Selos = GrupoLido<SeloLido>.ComItens(new SeloLido()),
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            Nome = "Situação", TituloNaFolha = "Situação", Tipo = TipoVistaLegal.Situacao, Escala = 50,
            Cotas = GrupoLido<CotaLida>.ComItens(new CotaLida { EhCotaTerreno = true, ValorM = 16.00 })
        }, new VistaLida
        {
            Nome = "Corte", TituloNaFolha = "Corte", Tipo = TipoVistaLegal.Corte, Escala = 50,
            Cotas = GrupoLido<CotaLida>.ComItens(new CotaLida { EhCotaAltura = true, ValorM = 6.00 })
        })
    }
};

var resErros = AnaliseProjetoLegal.Executar(folhasErro, dadosErroQuadro, pelotas, cfgPl);
Certo("regras de erro detectam Corrigir (e ALT-2 modo P vira ConferirAMao)",
    new[] { "FOL-1", "FOL-2", "FOL-4", "FOL-5", "FOL-7", "FOL-8", "FOL-9", "FOL-10", "FOL-11", "FOL-12", "SEL-1", "SEL-2", "SIT-5", "QUA-1", "QUA-5", "PER-2", "ESQ-1", "ESQ-3", "ESC-1" }
        .All(id => resErros.Achados.Any(a => a.RegraId == id && a.Situacao == SituacaoAchado.Corrigir))
    && resErros.Achados.Single(a => a.RegraId == "ALT-2").Situacao == SituacaoAchado.ConferirAMao
    && resErros.Achados.Single(a => a.RegraId == "ALT-2").Mensagem.Contains("7,50 m"));

var achFol2 = resErros.Achados.Single(a => a.RegraId == "FOL-2");
Certo("FOL-2 gera um só achado com a lista das folhas", achFol2.Folhas.Contains("PL-001") && achFol2.Folhas.Contains("PL-003"));

// Testes separados para cada item da correção do Passo 1A
// 1. FOL-1: data "01/17/19" em parâmetro não vira total de folhas; total "1/2" só quando valor inteiro é n/m
var fFol1 = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Selos = GrupoLido<SeloLido>.ComItens(new SeloLido
        {
            Parametros = new List<ParametroInventario> { new ParametroInventario { Nome = "Data", Valor = "01/17/19" } }
        })
    }
};
Certo("item 1 (FOL-1): data 01/17/19 não é tratada como total de folhas",
    AnaliseProjetoLegal.Executar(fFol1, dadosOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "FOL-1").Situacao == SituacaoAchado.Ok);

// 2. FOL-4: "1 : 50" com espaços é igual a 1:50; "1:500" não bate 1:50; legendas ignoradas; 1 escala com "Como indicada" -> ConferirAMao
var fFol4 = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001", EscalaFolha = "1 : 50",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida { Nome = "Planta", Tipo = TipoVistaLegal.Planta, Escala = 50 },
            new VistaLida { Nome = "Legenda", Tipo = TipoVistaLegal.Legenda, Escala = 10 })
    },
    new FolhaLida
    {
        Numero = "PL-002", EscalaFolha = "1:500",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida { Nome = "Planta 2", Tipo = TipoVistaLegal.Planta, Escala = 50 })
    },
    new FolhaLida
    {
        Numero = "PL-003", EscalaFolha = "Como indicada",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida { Nome = "Planta 3", Tipo = TipoVistaLegal.Planta, Escala = 50 })
    }
};
var resFol4 = AnaliseProjetoLegal.Executar(fFol4, dadosOk, pelotas, cfgPl).Achados.Where(a => a.RegraId == "FOL-4").ToList();
Certo("item 2 (FOL-4): 1:500 falha e 1 escala com Como indicada vira ConferirAMao (legendas ignoradas)",
    resFol4.Any(a => a.Situacao == SituacaoAchado.Corrigir && a.Folhas.Contains("PL-002") && !a.Folhas.Contains("PL-001"))
    && resFol4.Any(a => a.Situacao == SituacaoAchado.ConferirAMao && a.Folhas.Contains("PL-003")));

// 3. SIT-5: medidas da matrícula encontradas por segmento ou total da cadeia; faltou na situação -> Corrigir, faltou na planta -> ConferirAMao
var fSit5 = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida
            {
                Nome = "Situação", Tipo = TipoVistaLegal.Situacao,
                Cotas = GrupoLido<CotaLida>.ComItens(new CotaLida { ValoresSegmentosM = new List<double> { 10.00, 5.00 }, ValorTotalM = 15.00 }, new CotaLida { ValorM = 30.00 })
            },
            new VistaLida
            {
                Nome = "Planta", Tipo = TipoVistaLegal.Planta,
                Cotas = GrupoLido<CotaLida>.ComItens(new CotaLida { ValorM = 15.00 })
            })
    }
};
var resSit5 = AnaliseProjetoLegal.Executar(fSit5, dadosOk, pelotas, cfgPl).Achados.Where(a => a.RegraId == "SIT-5").ToList();
Certo("item 3 (SIT-5): cadeia 10+5=15 bate na situação e medida faltante só na planta dá ConferirAMao (não Corrigir)",
    resSit5.Count == 1 && resSit5[0].Situacao == SituacaoAchado.ConferirAMao && resSit5[0].Encontrado.Contains("30,00 m"));

// 4. QUA-1: tolerância de 0,005 por parcela + 0,005 do total (3 parcelas -> 0,02 m²)
var dQua1Tol = new DadosProjetoLegal
{
    DataHoje = new DateTime(2026, 12, 29),
    Quadro = new QuadroLido
    {
        FoiLido = true, Presente = true, EhDoPlugin = true,
        Linhas = new List<LinhaQuadroLida>
        {
            new LinhaQuadroLida { Chave = "terreno.area", Valor = "450,00 m²" },
            new LinhaQuadroLida { Chave = "areas.pav.1", Valor = "100,00 m²" },
            new LinhaQuadroLida { Chave = "areas.pav.2", Valor = "100,00 m²" },
            new LinhaQuadroLida { Chave = "areas.pav.3", Valor = "100,00 m²" },
            new LinhaQuadroLida { Chave = "areas.total", Valor = "300,02 m²" }
        }
    }
};
Certo("item 4 (QUA-1): variação de 0,02 m² em 3 parcelas fica dentro da tolerância",
    AnaliseProjetoLegal.Executar(folhasOk, dQua1Tol, pelotas, cfgPl).Achados.Single(a => a.RegraId == "QUA-1").Situacao == SituacaoAchado.Ok);

// 5. FOL-11: > 365 dias anterior à data do projeto é erro; 100 dias anterior é OK
var fFol11Ok = new List<FolhaLida> { CriarFolhaOk("PL-001", "1:100", new VistaLida[0], data: "01/09/2026") };
Certo("item 5 (FOL-11): 90 dias antes do projeto não dispara alarme de data antiga",
    AnaliseProjetoLegal.Executar(fFol11Ok, dadosOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "FOL-11").Situacao == SituacaoAchado.Ok);

// 6. ALT-2: se alguma cota dos cortes bater, OK; se nenhuma bater, ConferirAMao (nunca Corrigir)
var fAlt2 = new List<FolhaLida>
{
    CriarFolhaOk("PL-001", "1:50", new[]
    {
        new VistaLida { Nome = "Corte 1", Tipo = TipoVistaLegal.Corte, Escala = 50, Cotas = GrupoLido<CotaLida>.ComItens(new CotaLida { EhCotaAltura = true, ValorM = 7.00 }, new CotaLida { EhCotaAltura = true, ValorM = 6.20 }) }
    })
};
Certo("item 6 (ALT-2): se alguma cota do corte coincidir com o quadro, dá OK",
    AnaliseProjetoLegal.Executar(fAlt2, dadosOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "ALT-2").Situacao == SituacaoAchado.Ok);

// 7. FOL-5: exige nome ou título igual ao da marca, não aceita qualquer corte da folha
var fFol5 = new List<FolhaLida>
{
    CriarFolhaOk("PL-001", "1:100", new[]
    {
        new VistaLida { Nome = "Planta", Tipo = TipoVistaLegal.Planta, Escala = 100, MarcasVista = GrupoLido<MarcaVistaLida>.ComItens(new MarcaVistaLida { Nome = "Corte XX", FolhaDestino = "PL-002", ElementoId = "m1" }) }
    }),
    CriarFolhaOk("PL-002", "1:50", new[]
    {
        new VistaLida { Nome = "Corte AA", TituloNaFolha = "Corte AA", Tipo = TipoVistaLegal.Corte, Escala = 50 }
    })
};
var achFol5 = AnaliseProjetoLegal.Executar(fFol5, dadosOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "FOL-5");
Certo("item 7 (FOL-5): não aceita qualquer corte da folha de destino se nome/título não bater",
    achFol5.Situacao == SituacaoAchado.Corrigir && achFol5.Locais.Any(l => l.ElementoId == "m1"));

// 8. ESQ-1: medida da família sem TemDimensoes no identificador é Corrigir
var fEsq1 = new List<FolhaLida>
{
    CriarFolhaOk("PL-001", "1:50", new[]
    {
        new VistaLida
        {
            Nome = "Planta", Tipo = TipoVistaLegal.Planta, Escala = 50,
            Portas = GrupoLido<EsquadriaLida>.ComItens(new EsquadriaLida { ElementoId = "p1", Codigo = "P01", LarguraM = 0.80, AlturaM = 2.10, TemDimensoes = false }),
            Janelas = new GrupoLido<EsquadriaLida>()
        }
    })
};
Certo("item 8 (ESQ-1): medida da família sem TemDimensoes na vista é Corrigir",
    AnaliseProjetoLegal.Executar(fEsq1, dadosOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "ESQ-1").Situacao == SituacaoAchado.Corrigir);

// 9. SEL-2: número do endereço dentro de outro parâmetro (Largura da folha = 1000) não satisfaz endereço; precisa estar no mesmo campo como palavra inteira
var fSel2 = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Selos = GrupoLido<SeloLido>.ComItens(new SeloLido
        {
            ElementoId = "s1",
            Parametros = new List<ParametroInventario>
            {
                new ParametroInventario { Nome = "Endereço", Valor = "Rua Modelo, 1000" },
                new ParametroInventario { Nome = "Largura da folha", Valor = "100" }
            }
        })
    }
};
Certo("item 9 (SEL-2): número 100 dentro de 1000 ou em outro parâmetro é Corrigir",
    AnaliseProjetoLegal.Executar(fSel2, dadosOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "SEL-2").Situacao == SituacaoAchado.Corrigir);

// 10. FOL-10 e FOL-11: data americana "01/17/19" marca Corrigir no FOL-11; FOL-10 não perde ilegível quando há erro
var fDatasUs = new List<FolhaLida>
{
    new FolhaLida { Numero = "PL-001", DataEmissao = "99/99/2026" },
    new FolhaLida { Numero = "PL-002", DataEmissao = "31/12/2027" },
    new FolhaLida { Numero = "PL-003", DataEmissao = "01/17/19" }
};
var resDatasUs = AnaliseProjetoLegal.Executar(fDatasUs, dadosOk, pelotas, cfgPl);
var fol10Achados = resDatasUs.Achados.Where(a => a.RegraId == "FOL-10").ToList();
Certo("item 10 (FOL-10 e FOL-11): 01/17/19 é Corrigir em FOL-11 e FOL-10 preserva ilegível junto com erro futuro",
    resDatasUs.Achados.Single(a => a.RegraId == "FOL-11").Situacao == SituacaoAchado.Corrigir
    && fol10Achados.Any(a => a.Situacao == SituacaoAchado.Corrigir)
    && fol10Achados.Any(a => a.Situacao == SituacaoAchado.ConferirAMao && a.Encontrado.Contains("99/99/2026")));

// 11. FOL-9: título vazio avalia nome da vista ("Corte AA" OK, "AP - N3 - Cobertura" Corrigir)
var fFol9 = new List<FolhaLida>
{
    CriarFolhaOk("PL-001", "1:50", new[]
    {
        new VistaLida { VistaId = "v1", Nome = "Corte AA", TituloNaFolha = "", Tipo = TipoVistaLegal.Corte, Escala = 50 }
    }),
    CriarFolhaOk("PL-002", "1:50", new[]
    {
        new VistaLida { VistaId = "v2", Nome = "AP - N3 - Cobertura", TituloNaFolha = "", Tipo = TipoVistaLegal.Planta, Escala = 50 }
    })
};
var achFol9 = AnaliseProjetoLegal.Executar(fFol9, dadosOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "FOL-9");
Certo("item 11 (FOL-9): título vazio avalia nome da vista e pega AP - N3 - Cobertura",
    achFol9.Situacao == SituacaoAchado.Corrigir && achFol9.Folhas.Contains("PL-002") && !achFol9.Folhas.Contains("PL-001"));

// 12. Nova situação NaoSeAplica: casa sem escada (ESC-1) e folhas sem vínculos (FOL-12)
var fSemEscVin = new List<FolhaLida>
{
    CriarFolhaOk("PL-001", "1:100", new[] { new VistaLida { Nome = "Planta", Tipo = TipoVistaLegal.Planta, Escala = 100 } })
};
var resNaoAplica = AnaliseProjetoLegal.Executar(fSemEscVin, dadosOk, pelotas, cfgPl);
Certo("item 12: casa sem escada (ESC-1) e folhas sem vínculos (FOL-12) dão NaoSeAplica",
    resNaoAplica.Achados.Single(a => a.RegraId == "ESC-1").Situacao == SituacaoAchado.NaoSeAplica
    && resNaoAplica.Achados.Single(a => a.RegraId == "FOL-12").Situacao == SituacaoAchado.NaoSeAplica);

// 13. Deduplicação por ElementoId e PER-2 não soma ambientes com regiões (diferentes -> ConferirAMao)
var fPer2 = new List<FolhaLida>
{
    CriarFolhaOk("PL-001", "1:50", new[]
    {
        new VistaLida
        {
            Nome = "Planta 1", Tipo = TipoVistaLegal.Planta, Escala = 50,
            PermeavelPisosERegioes = GrupoLido<AreaPermeavelElementoLido>.ComItens(new AreaPermeavelElementoLido { ElementoId = "piso1", AreaM2 = 120.00 }),
            Ambientes = GrupoLido<AmbienteLido>.ComItens(new AmbienteLido { ElementoId = "amb1", Nome = "Jardim", AreaM2 = 95.00, EhPermeavel = true })
        },
        new VistaLida
        {
            Nome = "Planta 2", Tipo = TipoVistaLegal.Planta, Escala = 50,
            Ambientes = GrupoLido<AmbienteLido>.ComItens(new AmbienteLido { ElementoId = "amb1", Nome = "Jardim", AreaM2 = 95.00, EhPermeavel = true })
        }
    })
};
Certo("item 13 (PER-2): ambientes e regiões diferentes dão ConferirAMao e ElementoId repetido conta uma vez",
    AnaliseProjetoLegal.Executar(fPer2, dadosOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "PER-2").Situacao == SituacaoAchado.ConferirAMao);

// 14. ESC-1: multifamiliar acima de 0,18 m com conferidoNaLei=false dá ConferirAMao
var dadosMulti = new DadosProjetoLegal { TipoProjeto = TipoProjetoLegal.Multifamiliar, DataHoje = new DateTime(2026, 12, 29) };
Certo("item 14 (ESC-1): multifamiliar com espelho > 0,18 m e conferidoNaLei=false dá ConferirAMao",
    AnaliseProjetoLegal.Executar(folhasOk, dadosMulti, pelotas, cfgPl).Achados.Single(a => a.RegraId == "ESC-1").Situacao == SituacaoAchado.ConferirAMao);

// 15. Lista de locais preenchida nos achados
Certo("item 15: achado traz lista de Locais com folha, vista e ElementoId",
    achFol5.Locais.Count == 1 && achFol5.Locais[0].Folha == "PL-001" && achFol5.Locais[0].Vista == "Planta" && achFol5.Locais[0].ElementoId == "m1");

// 16. Placeholder ignorado em FOL-2, FOL-10 e FOL-11
var fPlaceholder = new List<FolhaLida>
{
    CriarFolhaOk("PL-001", "1:100", new VistaLida[0]),
    new FolhaLida { Numero = "PL-002", Placeholder = true, DataEmissao = "01/01/2099", RevisaoAtual = "99" }
};
var resPh = AnaliseProjetoLegal.Executar(fPlaceholder, dadosOk, pelotas, cfgPl);
Certo("item 16: folha placeholder ignorada em FOL-2, FOL-10 e FOL-11",
    resPh.Achados.Single(a => a.RegraId == "FOL-2").Situacao == SituacaoAchado.Ok
    && resPh.Achados.Single(a => a.RegraId == "FOL-10").Situacao == SituacaoAchado.Ok
    && resPh.Achados.Single(a => a.RegraId == "FOL-11").Situacao == SituacaoAchado.Ok);

// Helpers puros de leitura (Passo 2)
var idEsq = AnaliseProjetoLegal.InterpretarTextoIdentificadorEsquadria("80,00x210,00/0,90P01");
Certo("leitura de identificador de esquadria 80,00x210,00/0,90P01",
    idEsq.TemDimensoes && Math.Abs((idEsq.LarguraM ?? 0) - 0.80) < 0.001 && Math.Abs((idEsq.AlturaM ?? 0) - 2.10) < 0.001 && Math.Abs((idEsq.PeitorilM ?? 0) - 0.90) < 0.001 && idEsq.Codigo == "P01");
Certo("classificação de vista por título/nome e ViewType",
    AnaliseProjetoLegal.ClassificarVista("Planta de Situação", "Vista 1", "FloorPlan") == TipoVistaLegal.Situacao
    && AnaliseProjetoLegal.ClassificarVista("", "Localização", "DraftingView") == TipoVistaLegal.Localizacao
    && AnaliseProjetoLegal.ClassificarVista("", "Cobertura", "FloorPlan") == TipoVistaLegal.Cobertura
    && AnaliseProjetoLegal.ClassificarVista("", "Térreo", "FloorPlan") == TipoVistaLegal.Planta
    && AnaliseProjetoLegal.ClassificarVista("", "Corte AA", "Section") == TipoVistaLegal.Corte);
Igual("total de cadeia de cotas", 22.50, AnaliseProjetoLegal.CalcularTotalCadeia(new[] { 10.0, 5.0, 7.5 }) ?? 0, 0.001);
var permTeste = AnaliseProjetoLegal.ClassificarAmbientePermeavel("Jardim não computável", cfgPl);
Certo("classificação de ambiente permeável e não computável", permTeste.EhPermeavel && permTeste.NaoComputavel);

var dadosQuadroFora = new DadosProjetoLegal
{
    DataHoje = new DateTime(2026, 12, 29),
    Quadro = new QuadroLido { FoiLido = true, Presente = true, EhDoPlugin = true, QuadroForaDasFolhas = true }
};
Certo("quadro fora das folhas PL- dá ConferirAMao em QUA-1",
    AnaliseProjetoLegal.Executar(folhasOk, dadosQuadroFora, pelotas, cfgPl).Achados.Single(a => a.RegraId == "QUA-1").Situacao == SituacaoAchado.ConferirAMao);

var fFol9Oculto = new List<FolhaLida>
{
    CriarFolhaOk("PL-001", "1:50", new[]
    {
        new VistaLida { VistaId = "v1", Nome = "PL - N1 - Térreo", TituloNaFolha = "", MostrarTituloNaFolha = false, Tipo = TipoVistaLegal.Planta, Escala = 50 },
        new VistaLida { VistaId = "v2", Nome = "Planta", TituloNaFolha = "Planta Baixa", MostrarTituloNaFolha = true, Tipo = TipoVistaLegal.Planta, Escala = 50 }
    })
};
Certo("FOL-9 ignora viewport cujo tipo não mostra título",
    AnaliseProjetoLegal.Executar(fFol9Oculto, dadosOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "FOL-9").Situacao == SituacaoAchado.Ok);

// Correções pós-teste real
// PER-2: mesmo piso em duas plantas conta uma vez; falha dá ConferirAMao
var fPer2Dedup = new List<FolhaLida>
{
    CriarFolhaOk("PL-001", "1:50", new[]
    {
        new VistaLida { Nome = "P1", Tipo = TipoVistaLegal.Planta, Escala = 50, PermeavelPisosERegioes = GrupoLido<AreaPermeavelElementoLido>.ComItens(new AreaPermeavelElementoLido { ElementoId = "pisoPerm1", AreaM2 = 95.00 }) },
        new VistaLida { Nome = "P2", Tipo = TipoVistaLegal.Planta, Escala = 50, PermeavelPisosERegioes = GrupoLido<AreaPermeavelElementoLido>.ComItens(new AreaPermeavelElementoLido { ElementoId = "pisoPerm1", AreaM2 = 95.00 }) }
    })
};
Certo("PER-2: mesmo piso permeável em duas plantas conta uma vez (95 m² = OK)",
    AnaliseProjetoLegal.Executar(fPer2Dedup, dadosOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "PER-2").Situacao == SituacaoAchado.Ok);

var fPer2Falha = new List<FolhaLida>
{
    CriarFolhaOk("PL-001", "1:50", new[]
    {
        new VistaLida { Nome = "P1", Tipo = TipoVistaLegal.Planta, Escala = 50, PermeavelPisosERegioes = GrupoLido<AreaPermeavelElementoLido>.NaoLido("erro ao ler piso") }
    })
};
Certo("PER-2: falha na leitura de pisos/regiões dá ConferirAMao",
    AnaliseProjetoLegal.Executar(fPer2Falha, dadosOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "PER-2").Situacao == SituacaoAchado.ConferirAMao);

// Parede cortina e porta com o mesmo código e medidas diferentes: Corrigir
var fCortina = new List<FolhaLida>
{
    CriarFolhaOk("PL-001", "1:50", new[]
    {
        new VistaLida
        {
            Nome = "Planta", Tipo = TipoVistaLegal.Planta, Escala = 50,
            Portas = GrupoLido<EsquadriaLida>.ComItens(new EsquadriaLida { ElementoId = "pt1", EhPorta = true, Codigo = "P01", LarguraM = 0.80, AlturaM = 2.10, TemDimensoes = true }),
            Janelas = GrupoLido<EsquadriaLida>.ComItens(new EsquadriaLida { ElementoId = "pc1", EhPorta = false, Codigo = "P01", LarguraM = 2.40, AlturaM = 2.10, TemDimensoes = true })
        }
    })
};
Certo("ESQ-3: parede cortina e porta com mesmo código P01 e medidas diferentes dá Corrigir",
    AnaliseProjetoLegal.Executar(fCortina, dadosOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "ESQ-3").Situacao == SituacaoAchado.Corrigir);

// Identificadores não lidos: ConferirAMao, sem achado de 'sem identificador'
var fTagsNaoLidos = new List<FolhaLida>
{
    CriarFolhaOk("PL-001", "1:50", new[]
    {
        new VistaLida
        {
            Nome = "Planta", Tipo = TipoVistaLegal.Planta, Escala = 50,
            Portas = GrupoLido<EsquadriaLida>.NaoLido("Falha ao ler identificadores"),
            Janelas = GrupoLido<EsquadriaLida>.NaoLido("Falha ao ler identificadores")
        }
    })
};
var achEsq1NaoLido = AnaliseProjetoLegal.Executar(fTagsNaoLidos, dadosOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "ESQ-1");
Certo("ESQ-1: identificadores não lidos dá ConferirAMao e não acusa sem identificador",
    achEsq1NaoLido.Situacao == SituacaoAchado.ConferirAMao && !achEsq1NaoLido.Mensagem.Contains("sem dimensões"));

// DWG não encontrado vs descarregado: mensagens diferentes
var fDwgEstados = new List<FolhaLida>
{
    CriarFolhaOk("PL-001", "1:100", new[]
    {
        new VistaLida
        {
            Nome = "Situação", Tipo = TipoVistaLegal.Situacao, Escala = 100,
            Vinculos = GrupoLido<VinculoLido>.ComItens(
                new VinculoLido { ElementoId = "v1", Tipo = "Vínculo DWG", Nome = "a.dwg", Estado = EstadoVinculo.NaoEncontrado },
                new VinculoLido { ElementoId = "v2", Tipo = "Vínculo DWG", Nome = "b.dwg", Estado = EstadoVinculo.Descarregado, DetalheEstado = "descarregado" })
        }
    })
};
var achFol12Est = AnaliseProjetoLegal.Executar(fDwgEstados, dadosOk, pelotas, cfgPl).Achados.Where(a => a.RegraId == "FOL-12").ToList();
Certo("FOL-12: DWG não encontrado e descarregado geram Corrigir com mensagens diferentes",
    achFol12Est.Count == 2
    && achFol12Est[0].Situacao == SituacaoAchado.Corrigir && achFol12Est[1].Situacao == SituacaoAchado.Corrigir
    && achFol12Est[0].Mensagem != achFol12Est[1].Mensagem);

// Quadro antigo reconhecido por dois termos; um termo sozinho não basta
Certo("quadro antigo: dois termos reconhecem e um termo sozinho não basta",
    AnaliseProjetoLegal.EhQuadroAntigoPorTextos(new[] { "Taxa de Ocupação: 40%", "Índice de Aproveitamento: 0,8" })
    && !AnaliseProjetoLegal.EhQuadroAntigoPorTextos(new[] { "Taxa de ocupação máxima de 70%" })
    && AnaliseProjetoLegal.EhQuadroAntigoPorTextos(new[] { "QUADRO DE ÁREAS" }));

// Escada com desnível diferente de degraus × altura: Corrigir
var fEscadaErro = new List<FolhaLida>
{
    CriarFolhaOk("PL-001", "1:50", new[]
    {
        new VistaLida
        {
            Nome = "Planta", Tipo = TipoVistaLegal.Planta, Escala = 50,
            Escadas = GrupoLido<EscadaLida>.ComItens(new EscadaLida { ElementoId = "esc1", NumeroDegraus = 15, AlturaDegrauM = 0.18, DesnivelM = 3.10 })
        }
    })
};
Certo("ESC-1: desnível diferente de degraus × altura dá Corrigir",
    AnaliseProjetoLegal.Executar(fEscadaErro, dadosOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "ESC-1").Situacao == SituacaoAchado.Corrigir);

// Correções após teste real: cotas parciais, ordem, 01/17/19, CPF mascarado
var fCotaParcial = new List<FolhaLida>
{
    CriarFolhaOk("PL-001", "1:100", new[]
    {
        new VistaLida
        {
            Nome = "Situação", Tipo = TipoVistaLegal.Situacao, Escala = 100,
            Cotas = new GrupoLido<CotaLida>
            {
                Estado = EstadoLeitura.Lido,
                QuantidadeComFalha = 1,
                MotivoFalhasParciais = "falha simulada",
                Itens = new List<CotaLida> { new CotaLida { ElementoId = "c1", ValorM = 15.00, ComTextoSubstituido = 1, Exemplo = "15,00 (override)" } }
            }
        }
    })
};
var resCotaParcial = AnaliseProjetoLegal.Executar(fCotaParcial, dadosOk, pelotas, cfgPl);
var fol8Parcial = resCotaParcial.Achados.Where(a => a.RegraId == "FOL-8").ToList();
var sit5Parcial = resCotaParcial.Achados.Where(a => a.RegraId == "SIT-5").ToList();
Certo("cota alterada lida junto com cota com falha: FOL-8 dá Corrigir e também ConferirAMao",
    fol8Parcial.Any(a => a.Situacao == SituacaoAchado.Corrigir)
    && fol8Parcial.Any(a => a.Situacao == SituacaoAchado.ConferirAMao && a.Mensagem.Contains("falha simulada")));
Certo("cota com falha na situação faz SIT-5 dar ConferirAMao (não Corrigir por ausência)",
    sit5Parcial.Any(a => a.Situacao == SituacaoAchado.ConferirAMao && a.Mensagem.Contains("falha simulada"))
    && !sit5Parcial.Any(a => a.Situacao == SituacaoAchado.Corrigir));

var fSitNaoLida = new List<FolhaLida>
{
    CriarFolhaOk("PL-001", "1:100", new[]
    {
        new VistaLida { Nome = "Situação", Tipo = TipoVistaLegal.Situacao, Escala = 100, Cotas = GrupoLido<CotaLida>.NaoLido("erro de cota") }
    })
};
var sit5NaoLida = AnaliseProjetoLegal.Executar(fSitNaoLida, dadosOk, pelotas, cfgPl).Achados.First(a => a.RegraId == "SIT-5");
Certo("situação com cotas não lidas não gera 'Nenhuma planta de situação'",
    sit5NaoLida.Situacao == SituacaoAchado.ConferirAMao && sit5NaoLida.Mensagem.Contains("Planta de situação encontrada, mas as cotas não puderam ser lidas"));

var primeiroConferirIdx = resErros.Achados.FindIndex(a => a.Situacao == SituacaoAchado.ConferirAMao);
var ultimoCorrigirIdx = resErros.Achados.FindLastIndex(a => a.Situacao == SituacaoAchado.Corrigir);
Certo("ordem: todos os Corrigir aparecem antes de qualquer ConferirAMao",
    ultimoCorrigirIdx >= 0 && (primeiroConferirIdx < 0 || ultimoCorrigirIdx < primeiroConferirIdx));

var fSoUs = new List<FolhaLida> { new FolhaLida { Numero = "PL-001", DataEmissao = "01/17/19" } };
var resSoUs = AnaliseProjetoLegal.Executar(fSoUs, dadosOk, pelotas, cfgPl);
Certo("data 01/17/19 aparece só em FOL-11 e FOL-10 fica NaoSeAplica com 'ver FOL-11'",
    resSoUs.Achados.Single(a => a.RegraId == "FOL-11").Situacao == SituacaoAchado.Corrigir
    && resSoUs.Achados.Single(a => a.RegraId == "FOL-10").Situacao == SituacaoAchado.NaoSeAplica
    && resSoUs.Achados.Single(a => a.RegraId == "FOL-10").Mensagem.Contains("ver FOL-11"));

Certo("nenhum achado contém o CPF fictício inteiro (nem OK nem Corrigir)",
    resOk.Achados.All(a => !a.Mensagem.Contains("111.222.333-44") && !a.Encontrado.Contains("111.222.333-44"))
    && resErros.Achados.All(a => !a.Mensagem.Contains("999.888.777-66") && !a.Encontrado.Contains("999.888.777-66"))
    && resOk.Achados.Single(a => a.RegraId == "SEL-1").Encontrado.Contains("terminado em 44"));

// Complemento: SEL-1 (parâmetro sem relação, ausente, divergente, RT ignorado) e escolha de vista
var fCpfSemRel = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Selos = GrupoLido<SeloLido>.ComItens(new SeloLido
        {
            ElementoId = "s1",
            Parametros = new List<ParametroInventario>
            {
                new ParametroInventario { Nome = "Proprietário", Valor = "Fulano Fictício" },
                new ParametroInventario { Nome = "Campo Extra 1", Valor = "111.222.333-44" }
            }
        })
    }
};
var achCpfSemRel = AnaliseProjetoLegal.Executar(fCpfSemRel, dadosOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "SEL-1");
Certo("SEL-1: CPF em parâmetro com nome sem relação dá OK com aviso e nome do parâmetro",
    achCpfSemRel.Situacao == SituacaoAchado.Ok
    && achCpfSemRel.Mensagem.Contains("Campo Extra 1")
    && achCpfSemRel.Mensagem.Contains("confirme se aparece no selo"));

var fCpfAusente = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Selos = GrupoLido<SeloLido>.ComItens(new SeloLido
        {
            ElementoId = "s1",
            Parametros = new List<ParametroInventario>
            {
                new ParametroInventario { Nome = "Proprietário", Valor = "Fulano Fictício" },
                new ParametroInventario { Nome = "CPF Responsável Técnico", Valor = "555.666.777-88" }
            }
        })
    }
};
var achCpfAusente = AnaliseProjetoLegal.Executar(fCpfAusente, dadosOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "SEL-1");
Certo("SEL-1: CPF ausente dá ConferirAMao e CPF de responsável técnico não acusa divergência",
    achCpfAusente.Situacao == SituacaoAchado.ConferirAMao
    && !achCpfAusente.Mensagem.Contains("termina em 88"));

var fCpfDifProp = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Selos = GrupoLido<SeloLido>.ComItens(new SeloLido
        {
            ElementoId = "s1",
            Parametros = new List<ParametroInventario>
            {
                new ParametroInventario { Nome = "Proprietário", Valor = "Fulano Fictício" },
                new ParametroInventario { Nome = "CPF Proprietário", Valor = "555.666.777-88" }
            }
        })
    }
};
var achCpfDif = AnaliseProjetoLegal.Executar(fCpfDifProp, dadosOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "SEL-1");
Certo("SEL-1: CPF diferente em campo de proprietário dá Corrigir sem mostrar CPF inteiro",
    achCpfDif.Situacao == SituacaoAchado.Corrigir
    && achCpfDif.Mensagem.Contains("terminado em 88")
    && achCpfDif.Mensagem.Contains("termina em 44")
    && !achCpfDif.Mensagem.Contains("555.666.777-88")
    && !achCpfDif.Mensagem.Contains("111.222.333-44"));

var vCobertura = new VistaLida { VistaId = "vCob", Nome = "Cobertura", Tipo = TipoVistaLegal.Cobertura };
var vOutroNivel = new VistaLida { VistaId = "vSup", Nome = "Superior", Tipo = TipoVistaLegal.Planta };
var vNivelElem = new VistaLida { VistaId = "vTer", Nome = "Térreo", Tipo = TipoVistaLegal.Planta };
var escolhida = AnaliseProjetoLegal.EscolherMelhorVistaParaElemento(
    new[] { (Vista: vCobertura, MesmoNivel: false), (Vista: vOutroNivel, MesmoNivel: false), (Vista: vNivelElem, MesmoNivel: true) },
    x => x.Vista,
    x => x.MesmoNivel);
Certo("escolha da vista: planta do nível do elemento vence cobertura e outros níveis",
    escolhida.Vista.VistaId == "vTer");

// --- Testes de agrupamento de locais OK, VistaId em locais e SEL-1 com nome do parâmetro ---
var locaisParaAgrupar = new List<LocalAchado>();
for (var i = 0; i < 24; i++)
    locaisParaAgrupar.Add(new LocalAchado { Folha = "PL-001", Vista = "Térreo", VistaId = "v1", ElementoId = $"e{i}" });
for (var i = 0; i < 3; i++)
    locaisParaAgrupar.Add(new LocalAchado { Folha = "PL-001", Vista = "Superior", VistaId = "v2", ElementoId = $"s{i}" });
for (var i = 0; i < 2; i++)
    locaisParaAgrupar.Add(new LocalAchado { Folha = "PL-002", Vista = "Térreo", VistaId = "v1", ElementoId = $"t{i}" });
for (var i = 0; i < 5; i++)
    locaisParaAgrupar.Add(new LocalAchado { Folha = "PL-003", Vista = "", VistaId = "", ElementoId = $"f{i}" });

var gruposAgrupados = AnaliseProjetoLegal.AgruparLocaisPorVista(locaisParaAgrupar);
Certo("AgruparLocaisPorVista: agrupa várias vistas, mesma vista em folhas diferentes e local sem vista",
    gruposAgrupados.Count == 4
    && gruposAgrupados[0].Rotulo == "PL-001 · Térreo (24)" && gruposAgrupados[0].VistaId == "v1" && gruposAgrupados[0].Quantidade == 24
    && gruposAgrupados[1].Rotulo == "PL-001 · Superior (3)" && gruposAgrupados[1].VistaId == "v2" && gruposAgrupados[1].Quantidade == 3
    && gruposAgrupados[2].Rotulo == "PL-002 · Térreo (2)" && gruposAgrupados[2].VistaId == "v1" && gruposAgrupados[2].Quantidade == 2
    && gruposAgrupados[3].Rotulo == "PL-003 (5)" && gruposAgrupados[3].VistaId == "" && gruposAgrupados[3].Quantidade == 5);

// FOL-9: VistaId preenchido e ElementoId vazio (Ok e Corrigir)
var fFol9Vista = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida { VistaId = "vTer", Nome = "Térreo", TituloNaFolha = "Térreo", Tipo = TipoVistaLegal.Planta },
            new VistaLida { VistaId = "vTec", Nome = "PL - N1 - Superior", TituloNaFolha = "", Tipo = TipoVistaLegal.Planta }
        )
    }
};
var achFol9Lista = AnaliseProjetoLegal.Executar(fFol9Vista, dadosOk, pelotas, cfgPl).Achados.Where(a => a.RegraId == "FOL-9").ToList();
Certo("FOL-9: VistaId certo e ElementoId vazio em Corrigir",
    achFol9Lista.Any(a => a.Situacao == SituacaoAchado.Corrigir && a.Locais.Count > 0 && a.Locais.All(l => l.VistaId == "vTec" && string.IsNullOrEmpty(l.ElementoId))));

var fFol9Ok = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida { VistaId = "vTerOk", Nome = "Térreo", TituloNaFolha = "Térreo", Tipo = TipoVistaLegal.Planta }
        )
    }
};
var achFol9Ok = AnaliseProjetoLegal.Executar(fFol9Ok, dadosOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "FOL-9");
Certo("FOL-9 Ok: VistaId certo e ElementoId vazio",
    achFol9Ok.Situacao == SituacaoAchado.Ok
    && achFol9Ok.Locais.Count == 1
    && achFol9Ok.Locais[0].VistaId == "vTerOk"
    && string.IsNullOrEmpty(achFol9Ok.Locais[0].ElementoId));

// VistaId em FOL-5, FOL-7, FOL-8, FOL-12, SIT-5 e ALT-2 (Ok, Corrigir, Conferir)
var fVistasOk = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida
            {
                VistaId = "vSitOk", Nome = "Situação", Tipo = TipoVistaLegal.Situacao,
                Cotas = GrupoLido<CotaLida>.ComItens(
                    new CotaLida { ElementoId = "cs1", ValorM = 15.00 },
                    new CotaLida { ElementoId = "cs2", ValorM = 30.00 }),
                Textos = GrupoLido<TextoLido>.ComItens(new TextoLido { ElementoId = "n1", Texto = "NORTE" }),
                Vinculos = GrupoLido<VinculoLido>.ComItens(new VinculoLido { ElementoId = "dwg1", Nome = "topografia.dwg", Estado = EstadoVinculo.Carregado })
            },
            new VistaLida
            {
                VistaId = "vCorteOk", Nome = "Corte AA", Tipo = TipoVistaLegal.Corte,
                Cotas = GrupoLido<CotaLida>.ComItens(new CotaLida { ElementoId = "ca1", ValorM = 6.50, EhCotaAltura = true })
            },
            new VistaLida
            {
                VistaId = "vPlantaOk", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
                Cotas = GrupoLido<CotaLida>.ComItens(
                    new CotaLida { ElementoId = "cp1", ValorM = 15.00 },
                    new CotaLida { ElementoId = "cp2", ValorM = 30.00 }),
                Ambientes = GrupoLido<AmbienteLido>.ComItens(new AmbienteLido { ElementoId = "amb1", Nome = "Sala", AreaM2 = 20.0 }),
                MarcasVista = GrupoLido<MarcaVistaLida>.ComItens(new MarcaVistaLida { ElementoId = "mc1", Nome = "Corte AA", FolhaDestino = "PL-001" })
            }
        )
    }
};
var dadosAltOk = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Casa,
    DataHoje = dadosOk.DataHoje,
    MedidasTerreno = new List<double> { 15.00, 30.00 },
    Quadro = new QuadroLido
    {
        FoiLido = true, Presente = true, EhDoPlugin = true,
        Linhas = new List<LinhaQuadroLida> { new LinhaQuadroLida { Chave = "altura.exist", Valor = "6,50 m" } }
    }
};
var resOkVistas = AnaliseProjetoLegal.Executar(fVistasOk, dadosAltOk, pelotas, cfgPl).Achados;
foreach (var id in new[] { "FOL-5", "FOL-7", "FOL-8", "FOL-12", "SIT-5", "ALT-2" })
{
    var achOk = resOkVistas.FirstOrDefault(x => x.RegraId == id && x.Situacao == SituacaoAchado.Ok);
    Certo($"VistaId preenchido em Ok para {id}",
        achOk != null && achOk.Locais.Count > 0 && achOk.Locais.All(l => !string.IsNullOrWhiteSpace(l.VistaId)));
}

var fVistasErr = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida
            {
                VistaId = "vSitErr", Nome = "Situação", Tipo = TipoVistaLegal.Situacao,
                Cotas = GrupoLido<CotaLida>.ComItens(new CotaLida { ElementoId = "cse1", ValorM = 10.00, ComTextoSubstituido = 1 }),
                Vinculos = GrupoLido<VinculoLido>.ComItens(new VinculoLido { ElementoId = "dwgErr", Nome = "erro.dwg", Estado = EstadoVinculo.NaoEncontrado })
            },
            new VistaLida
            {
                VistaId = "vPlantaErr", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
                Ambientes = GrupoLido<AmbienteLido>.ComItens(new AmbienteLido { ElementoId = "ambErr", Nome = "Ambiente", AreaM2 = 0 }),
                MarcasVista = GrupoLido<MarcaVistaLida>.ComItens(new MarcaVistaLida { ElementoId = "mcErr", Nome = "Corte AA", FolhaDestino = "PL-099" })
            }
        )
    }
};
var resErrVistas = AnaliseProjetoLegal.Executar(fVistasErr, dadosAltOk, pelotas, cfgPl).Achados;
Certo("VistaId preenchido em Corrigir para FOL-5, FOL-7, FOL-8, FOL-12 e SIT-5",
    new[] { "FOL-5", "FOL-7", "FOL-8", "FOL-12", "SIT-5" }.All(id =>
    {
        var a = resErrVistas.FirstOrDefault(x => x.RegraId == id && x.Situacao == SituacaoAchado.Corrigir);
        return a != null && a.Locais.Count > 0 && a.Locais.All(l => !string.IsNullOrWhiteSpace(l.VistaId));
    }));

var fVistasConf = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida
            {
                VistaId = "vSitConf", Nome = "Situação", Tipo = TipoVistaLegal.Situacao,
                Cotas = GrupoLido<CotaLida>.NaoLido("erro cotas"),
                Vinculos = GrupoLido<VinculoLido>.ComItens(new VinculoLido { ElementoId = "dwgConf", Nome = "outro.dwg", Estado = EstadoVinculo.OutroEstado })
            },
            new VistaLida
            {
                VistaId = "vPlantaConf", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
                Ambientes = GrupoLido<AmbienteLido>.NaoLido("erro amb"),
                MarcasVista = GrupoLido<MarcaVistaLida>.NaoLido("erro marcas")
            },
            new VistaLida
            {
                VistaId = "vCorteConf", Nome = "Corte AA", Tipo = TipoVistaLegal.Corte,
                Cotas = GrupoLido<CotaLida>.ComItens(new CotaLida { ElementoId = "cac1", ValorM = 7.20, EhCotaAltura = true })
            }
        )
    }
};
var resConfVistas = AnaliseProjetoLegal.Executar(fVistasConf, dadosAltOk, pelotas, cfgPl).Achados;
Certo("VistaId preenchido em Conferir para FOL-5, FOL-7, FOL-8, FOL-12, SIT-5 e ALT-2",
    new[] { "FOL-5", "FOL-7", "FOL-8", "FOL-12", "SIT-5", "ALT-2" }.All(id =>
    {
        var a = resConfVistas.FirstOrDefault(x => x.RegraId == id && x.Situacao == SituacaoAchado.ConferirAMao);
        return a != null && a.Locais.Count > 0 && a.Locais.All(l => !string.IsNullOrWhiteSpace(l.VistaId));
    }));

// SEL-1: cita nome do parâmetro sem expor o CPF/CNPJ
var dadosCpfParam = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Casa,
    DataHoje = dadosOk.DataHoje,
    Proprietarios = new List<string> { "Fulano Fictício" },
    DocumentosProprietarios = new List<string> { "111.222.333-44" },
    ParametrosProjeto = new List<ParametroInventario>
    {
        new ParametroInventario { Nome = "Número do projeto", Valor = "111.222.333-44" }
    }
};
var fCpfParam = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Selos = GrupoLido<SeloLido>.ComItens(new SeloLido
        {
            ElementoId = "s1",
            Parametros = new List<ParametroInventario>
            {
                new ParametroInventario { Nome = "Proprietário", Valor = "Fulano Fictício" }
            }
        })
    }
};
var achCpfParam = AnaliseProjetoLegal.Executar(fCpfParam, dadosCpfParam, pelotas, cfgPl).Achados.Single(a => a.RegraId == "SEL-1");
Certo("SEL-1: cita o parâmetro onde o CPF/CNPJ foi achado e não expõe o número",
    achCpfParam.Situacao == SituacaoAchado.Ok
    && achCpfParam.Mensagem.Contains("Número do projeto")
    && !achCpfParam.Mensagem.Contains("111.222.333-44")
    && !achCpfParam.Mensagem.Contains("11122233344"));

// --- Data impressa no selo (Do projeto, Da folha, Não sei), dado salvo antigo e capa PL-000 na FOL-4 ---
var dadosDoProjetoOk = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Casa,
    DataHoje = dadosOk.DataHoje,
    DataEmissaoProjeto = "15/12/2026"
};
var fDoProjeto = new List<FolhaLida>
{
    new FolhaLida { Numero = "PL-001", DataEmissao = "01/17/19", RevisaoAtual = "R00" }
};
var resDoProjOk = AnaliseProjetoLegal.Executar(fDoProjeto, dadosDoProjetoOk, pelotas, cfgPl).Achados;
Certo("Data do selo (Do projeto): avalia DataEmissaoProjeto e ignora 01/17/19 da folha",
    new[] { "FOL-2", "FOL-10", "FOL-11" }.All(id =>
        resDoProjOk.Any(x => x.RegraId == id && x.Situacao == SituacaoAchado.Ok)));

var dadosDoProjetoVazio = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Casa,
    DataHoje = dadosOk.DataHoje,
    DataEmissaoProjeto = ""
};
var achFol2ProjVazio = AnaliseProjetoLegal.Executar(fDoProjeto, dadosDoProjetoVazio, pelotas, cfgPl).Achados.Single(a => a.RegraId == "FOL-2");
Certo("Data do selo (Do projeto): vazia dá Corrigir em FOL-2 dizendo qual campo preencher",
    achFol2ProjVazio.Situacao == SituacaoAchado.Corrigir
    && achFol2ProjVazio.Mensagem.Contains("Data de emissão do projeto"));

var dadosDoProjetoPadrao = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Casa,
    DataHoje = dadosOk.DataHoje,
    DataEmissaoProjeto = "insira aqui"
};
Certo("Data do selo (Do projeto): texto padrão do modelo dá Corrigir em FOL-2",
    AnaliseProjetoLegal.Executar(fDoProjeto, dadosDoProjetoPadrao, pelotas, cfgPl).Achados.Single(a => a.RegraId == "FOL-2").Situacao == SituacaoAchado.Corrigir);

var dadosDoProjetoUs = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Casa,
    DataHoje = dadosOk.DataHoje,
    DataEmissaoProjeto = "01/17/19"
};
Certo("Data do selo (Do projeto): data americana em DataEmissaoProjeto dá Corrigir em FOL-11",
    AnaliseProjetoLegal.Executar(fDoProjeto, dadosDoProjetoUs, pelotas, cfgPl).Achados.Single(a => a.RegraId == "FOL-11").Situacao == SituacaoAchado.Corrigir);

var dadosDoProjetoAntiga = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Casa,
    DataHoje = dadosOk.DataHoje,
    DataEmissaoProjeto = "01/01/2020"
};
Certo("Data do selo (Do projeto): data antiga em DataEmissaoProjeto dá ConferirAMao em FOL-11",
    AnaliseProjetoLegal.Executar(fDoProjeto, dadosDoProjetoAntiga, pelotas, cfgPl).Achados.Single(a => a.RegraId == "FOL-11").Situacao == SituacaoAchado.ConferirAMao);

var fRevDif = new List<FolhaLida>
{
    new FolhaLida { Numero = "PL-001", RevisaoAtual = "R00", Revisoes = new List<RevisaoLida> { new RevisaoLida { Sequencia = 1, Numero = "R00", Data = "10/12/2026" } } },
    new FolhaLida { Numero = "PL-002", RevisaoAtual = "R01", Revisoes = new List<RevisaoLida> { new RevisaoLida { Sequencia = 1, Numero = "R01", Data = "10/12/2027" } } }
};
var resDoProjRev = AnaliseProjetoLegal.Executar(fRevDif, dadosDoProjetoOk, pelotas, cfgPl).Achados;
Certo("Data do selo (Do projeto): revisões continuam sendo conferidas em FOL-2 e FOL-10",
    resDoProjRev.Single(a => a.RegraId == "FOL-2").Situacao == SituacaoAchado.Corrigir
    && resDoProjRev.Any(a => a.RegraId == "FOL-10" && a.Situacao == SituacaoAchado.Corrigir));

// Da folha: ignora DataEmissaoProjeto e exige datas iguais entre folhas
var dadosDaFolha = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Casa,
    DataImpressaNoSelo = OrigemDataSelo.DaFolha,
    DataHoje = dadosOk.DataHoje,
    DataEmissaoProjeto = "01/17/19"
};
var fFolhasDif = new List<FolhaLida>
{
    new FolhaLida { Numero = "PL-001", DataEmissao = "10/12/2026", RevisaoAtual = "R00" },
    new FolhaLida { Numero = "PL-002", DataEmissao = "11/12/2026", RevisaoAtual = "R00" }
};
Certo("Data do selo (Da folha): datas diferentes entre folhas dão Corrigir em FOL-2",
    AnaliseProjetoLegal.Executar(fFolhasDif, dadosDaFolha, pelotas, cfgPl).Achados.Single(a => a.RegraId == "FOL-2").Situacao == SituacaoAchado.Corrigir);

var fFolhasIguais = new List<FolhaLida>
{
    new FolhaLida { Numero = "PL-001", DataEmissao = "10/12/2026", RevisaoAtual = "R00" }
};
Certo("Data do selo (Da folha): ignora DataEmissaoProjeto americana quando a folha está válida",
    new[] { "FOL-2", "FOL-10", "FOL-11" }.All(id =>
        AnaliseProjetoLegal.Executar(fFolhasIguais, dadosDaFolha, pelotas, cfgPl).Achados.Any(a => a.RegraId == id && a.Situacao == SituacaoAchado.Ok)));

// Não sei: um único ConferirAMao só na FOL-2; FOL-10 e FOL-11 não repetem
var dadosNaoSei = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Casa,
    DataImpressaNoSelo = OrigemDataSelo.NaoSei,
    DataHoje = dadosOk.DataHoje,
    DataEmissaoProjeto = "15/12/2026"
};
var resNaoSei = AnaliseProjetoLegal.Executar(fDoProjeto, dadosNaoSei, pelotas, cfgPl).Achados;
var achFol2NaoSei = resNaoSei.Single(a => a.RegraId == "FOL-2");
Certo("Data do selo (Não sei): único ConferirAMao só na FOL-2 com as duas datas, sem repetir em FOL-10/FOL-11",
    achFol2NaoSei.Situacao == SituacaoAchado.ConferirAMao
    && achFol2NaoSei.Mensagem.Contains("15/12/2026")
    && achFol2NaoSei.Mensagem.Contains("01/17/19")
    && !resNaoSei.Any(a => (a.RegraId == "FOL-10" || a.RegraId == "FOL-11") && a.Situacao == SituacaoAchado.ConferirAMao));

// Dado salvo antigo sem DataImpressaNoSelo abre em DoProjeto
var desserAntigo = System.Text.Json.JsonSerializer.Deserialize<DadosProjetoLegal>("{\"TipoProjeto\":1}");
Certo("Dado salvo antigo sem DataImpressaNoSelo abre em DoProjeto",
    desserAntigo != null && desserAntigo.DataImpressaNoSelo == OrigemDataSelo.DoProjeto);

// Capa PL-000 na FOL-4: não confere escala da capa
var fCapaFol4 = new List<FolhaLida>
{
    new FolhaLida { Numero = "PL-000", EscalaFolha = "" },
    new FolhaLida
    {
        Numero = "PL-001", EscalaFolha = "1:50",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida { VistaId = "vP1", Nome = "Térreo", Tipo = TipoVistaLegal.Planta, Escala = 50 })
    }
};
Certo("Capa PL-000: FOL-4 não confere escala da capa",
    AnaliseProjetoLegal.Executar(fCapaFol4, dadosDoProjetoOk, pelotas, cfgPl).Achados
        .Single(a => a.RegraId == "FOL-4").Situacao == SituacaoAchado.Ok);

// Capa PL-000 não entra no total e não precisa de dados de selo
var seloPadrao = new SeloLido
{
    ElementoId = "sCapa1",
    Parametros = new List<ParametroInventario>
    {
        new ParametroInventario { Nome = "Proprietário", Valor = "Fulano Fictício" },
        new ParametroInventario { Nome = "CPF", Valor = "111.222.333-44" },
        new ParametroInventario { Nome = "Endereço", Valor = "Rua Modelo, 100" }
    }
};
var fComCapa = new List<FolhaLida>
{
    new FolhaLida { Numero = "PL-000" }, // Capa sem selo e sem data
    new FolhaLida
    {
        Numero = "PL-001", DataEmissao = "10/12/2026", RevisaoAtual = "R00",
        ParametrosFolha = new List<ParametroInventario> { new ParametroInventario { Nome = "Folhas", Valor = "1/2" } },
        Selos = GrupoLido<SeloLido>.ComItens(seloPadrao)
    },
    new FolhaLida
    {
        Numero = "PL-002", DataEmissao = "10/12/2026", RevisaoAtual = "R00",
        ParametrosFolha = new List<ParametroInventario> { new ParametroInventario { Nome = "Folhas", Valor = "2/2" } },
        Selos = GrupoLido<SeloLido>.ComItens(seloPadrao)
    }
};
var resCapa = AnaliseProjetoLegal.Executar(fComCapa, dadosOk, pelotas, cfgPl).Achados;
Certo("Capa PL-000: não entra na contagem do total (FOL-1) nem exige selo/data (FOL-2, SEL-1, SEL-2)",
    new[] { "FOL-1", "FOL-2", "SEL-1", "SEL-2" }.All(id =>
        resCapa.Any(x => x.RegraId == id && x.Situacao == SituacaoAchado.Ok)));

// Status do projeto diferente de projeto legal dá ConferirAMao mostrando o valor atual
var dadosExecutivo = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Casa,
    DataHoje = dadosOk.DataHoje,
    Endereco = "Rua Modelo",
    NumeroEndereco = "100",
    StatusProjeto = "EXECUTIVO"
};
var fStatus = new List<FolhaLida>
{
    new FolhaLida { Numero = "PL-001", Selos = GrupoLido<SeloLido>.ComItens(seloPadrao) }
};
var resExec = AnaliseProjetoLegal.Executar(fStatus, dadosExecutivo, pelotas, cfgPl).Achados;
Certo("Status: EXECUTIVO no selo dá ConferirAMao (não Corrigir) mostrando o valor atual",
    resExec.Any(x => x.RegraId == "SEL-2" && x.Situacao == SituacaoAchado.ConferirAMao && x.Mensagem.Contains("EXECUTIVO"))
    && !resExec.Any(x => x.RegraId == "SEL-2" && x.Situacao == SituacaoAchado.Corrigir));

var dadosLegal = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Casa,
    DataHoje = dadosOk.DataHoje,
    Endereco = "Rua Modelo",
    NumeroEndereco = "100",
    StatusProjeto = "PROJETO LEGAL"
};
var resLegal = AnaliseProjetoLegal.Executar(fStatus, dadosLegal, pelotas, cfgPl).Achados;
Certo("Status: PROJETO LEGAL não gera ConferirAMao de status",
    !resLegal.Any(x => x.RegraId == "SEL-2" && x.Situacao == SituacaoAchado.ConferirAMao));

// --- Detecção de mudança no formulário (parte 3) e regras de data (parte 4) ---
var formSugerido = new DadosFormularioProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Casa,
    Proprietarios = "Fulano Fictício",
    DocumentosProprietarios = "",
    Endereco = "Rua Modelo",
    NumeroEndereco = "",
    MedidasTerreno = "15,00; 30,00",
    DataImpressaNoSelo = OrigemDataSelo.DoProjeto
};
var formSemMudanca = new DadosFormularioProjetoLegal
{
    TipoProjeto = formSugerido.TipoProjeto,
    Proprietarios = formSugerido.Proprietarios,
    DocumentosProprietarios = formSugerido.DocumentosProprietarios,
    Endereco = formSugerido.Endereco,
    NumeroEndereco = formSugerido.NumeroEndereco,
    MedidasTerreno = formSugerido.MedidasTerreno,
    DataImpressaNoSelo = formSugerido.DataImpressaNoSelo
};
Certo("Formulário: dados sugeridos na abertura não contam como mudança",
    !formSemMudanca.TemAlteracaoEmRelacaoA(formSugerido));

formSemMudanca.NumeroEndereco = "100";
Certo("Formulário: alteração em campo é detectada",
    formSemMudanca.TemAlteracaoEmRelacaoA(formSugerido));

formSemMudanca.NumeroEndereco = "";
Certo("Formulário: voltar ao valor inicial limpa a mudança",
    !formSemMudanca.TemAlteracaoEmRelacaoA(formSugerido));

// FOL-2 em Não sei: revisões e datas divergentes geram Corrigir (revisão) e ConferirAMao (data)
var fFol2NaoSeiAmbos = new List<FolhaLida>
{
    new FolhaLida { Numero = "PL-001", DataEmissao = "10/12/2026", RevisaoAtual = "R00" },
    new FolhaLida { Numero = "PL-002", DataEmissao = "10/12/2026", RevisaoAtual = "R01" }
};
var achFol2NaoSeiAmbos = AnaliseProjetoLegal.Executar(fFol2NaoSeiAmbos, dadosNaoSei, pelotas, cfgPl).Achados
    .Where(a => a.RegraId == "FOL-2").ToList();
Certo("FOL-2 (Não sei): revisão e data divergentes geram Corrigir e ConferirAMao",
    achFol2NaoSeiAmbos.Any(a => a.Situacao == SituacaoAchado.Corrigir)
    && achFol2NaoSeiAmbos.Any(a => a.Situacao == SituacaoAchado.ConferirAMao && a.Mensagem.Contains("15/12/2026")));

// FOL-11: revisão antiga (> 365 dias) não dispara ConferirAMao; emissão antiga + "insira aqui" gera os dois
var fFol11RevAntiga = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001", DataEmissao = "15/12/2026",
        Revisoes = new List<RevisaoLida> { new RevisaoLida { Sequencia = 1, Numero = "R00", Data = "01/01/2020" } }
    }
};
Certo("FOL-11: data antiga de revisão não gera aviso",
    AnaliseProjetoLegal.Executar(fFol11RevAntiga, dadosDoProjetoOk, pelotas, cfgPl).Achados
        .Single(a => a.RegraId == "FOL-11").Situacao == SituacaoAchado.Ok);

var fFol11Misto = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        TextosNaFolha = GrupoLido<TextoLido>.ComItens(new TextoLido { ElementoId = "tPad", Texto = "insira aqui o título" })
    }
};
var achFol11Misto = AnaliseProjetoLegal.Executar(fFol11Misto, dadosDoProjetoAntiga, pelotas, cfgPl).Achados
    .Where(a => a.RegraId == "FOL-11").ToList();
Certo("FOL-11: emissão antiga + texto padrão geram ConferirAMao e Corrigir juntos",
    achFol11Misto.Any(a => a.Situacao == SituacaoAchado.Corrigir)
    && achFol11Misto.Any(a => a.Situacao == SituacaoAchado.ConferirAMao));

// --- FOL-12 agrupado por arquivo e estado; ESQ-3 um cartão por código ---
var fFol12Agrup = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida
            {
                VistaId = "vF12_1", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
                Vinculos = GrupoLido<VinculoLido>.ComItens(
                    new VinculoLido { ElementoId = "d1", Tipo = "Vínculo DWG", Nome = "base.dwg", Caminho = @"C:\ficticio\a\base.dwg", Estado = EstadoVinculo.NaoEncontrado },
                    new VinculoLido { ElementoId = "d4", Tipo = "Vínculo DWG", Nome = "base.dwg", Caminho = @"C:\ficticio\b\base.dwg", Estado = EstadoVinculo.NaoEncontrado })
            },
            new VistaLida
            {
                VistaId = "vF12_2", Nome = "Superior", Tipo = TipoVistaLegal.Planta,
                Vinculos = GrupoLido<VinculoLido>.ComItens(
                    new VinculoLido { ElementoId = "d2", Tipo = "Vínculo DWG", Nome = "base.dwg", Caminho = @"C:\ficticio\a\base.dwg", Estado = EstadoVinculo.NaoEncontrado })
            })
    },
    new FolhaLida
    {
        Numero = "PL-002",
        VinculosNaFolha = GrupoLido<VinculoLido>.ComItens(
            new VinculoLido { ElementoId = "d3", Tipo = "Vínculo DWG", Nome = "base.dwg", Caminho = @"C:\ficticio\a\base.dwg", Estado = EstadoVinculo.NaoEncontrado },
            new VinculoLido { ElementoId = "p1", Tipo = "PDF", Nome = "base.dwg", Caminho = @"C:\ficticio\a\base.dwg", Estado = EstadoVinculo.Carregado })
    }
};
var achFol12Agrup = AnaliseProjetoLegal.Executar(fFol12Agrup, dadosDoProjetoOk, pelotas, cfgPl).Achados
    .Where(a => a.RegraId == "FOL-12").ToList();
Certo("FOL-12: um cartão por arquivo e estado com todos os locais, sem juntar caminhos ou tipos distintos e sem mostrar caminho",
    achFol12Agrup.Count == 3
    && achFol12Agrup.Count(a => a.Situacao == SituacaoAchado.Corrigir) == 2
    && achFol12Agrup.Any(a => a.Situacao == SituacaoAchado.Corrigir && a.Locais.Count == 3 && a.Mensagem.Contains("base.dwg") && !a.Mensagem.Contains(@"C:\ficticio"))
    && achFol12Agrup.Any(a => a.Situacao == SituacaoAchado.Corrigir && a.Locais.Count == 1)
    && achFol12Agrup.Any(a => a.Situacao == SituacaoAchado.Ok && a.Locais.Count == 1));

var j01Lista = new List<EsquadriaLida>();
for (var i = 0; i < 6; i++)
    j01Lista.Add(new EsquadriaLida { ElementoId = $"j6_{i}", Codigo = "J01", LarguraM = i == 0 ? 1.504 : 1.50, AlturaM = 1.20, PeitorilM = 0.90, TemDimensoes = true });
for (var i = 0; i < 2; i++)
    j01Lista.Add(new EsquadriaLida { ElementoId = $"j2_{i}", Codigo = "J01", LarguraM = 2.00, AlturaM = 1.20, PeitorilM = 0.90, TemDimensoes = true });

var fEsq3Agrup = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vE3", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
            Janelas = GrupoLido<EsquadriaLida>.ComItens(j01Lista.ToArray()),
            Portas = GrupoLido<EsquadriaLida>.ComItens(
                new EsquadriaLida { ElementoId = "p1", EhPorta = true, Codigo = "P01", LarguraM = 0.80, AlturaM = 2.10, TemDimensoes = true },
                new EsquadriaLida { ElementoId = "p2", EhPorta = true, Codigo = "P01", LarguraM = 0.80, AlturaM = 2.10, TemDimensoes = true },
                new EsquadriaLida { ElementoId = "p3", EhPorta = true, Codigo = "P01", LarguraM = 0.80, AlturaM = 2.10, TemDimensoes = true },
                new EsquadriaLida { ElementoId = "p4", EhPorta = true, Codigo = "P01", LarguraM = 0.90, AlturaM = 2.10, TemDimensoes = true })
        })
    }
};
var achEsq3Agrup = AnaliseProjetoLegal.Executar(fEsq3Agrup, dadosDoProjetoOk, pelotas, cfgPl).Achados
    .Where(a => a.RegraId == "ESQ-3").ToList();
var cardJ01 = achEsq3Agrup.FirstOrDefault(a => a.Mensagem.Contains("J01:"));
Certo("ESQ-3: um cartão por código, medidas da mais usada para a menos usada, locais com menos usadas primeiro",
    achEsq3Agrup.Count == 2
    && achEsq3Agrup.All(a => a.Situacao == SituacaoAchado.Corrigir)
    && cardJ01 != null
    && cardJ01.Mensagem.Contains("J01: 1,50x1,20/0,90 (6) · 2,00x1,20/0,90 (2)")
    && cardJ01.Locais.Count == 8
    && cardJ01.Locais[0].ElementoId.StartsWith("j2_")
    && cardJ01.Locais[1].ElementoId.StartsWith("j2_"));

// --- Passo 1B (primeira parte): NIV-1, ESC-2, PAS-5, VAG-2, PER-3, REC-4, ACE-2/3/4 ---
// 1. NIV-1: certo, planta sem nível (Corrigir), garagem sem nível dentro (Conferir), nível fora dos cortes (Conferir), não lido (Conferir)
var fNivOk = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida
            {
                VistaId = "vN1", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
                Ambientes = GrupoLido<AmbienteLido>.ComItens(new AmbienteLido { ElementoId = "gar1", Nome = "Garagem", AreaM2 = 30 }),
                Niveis = GrupoLido<NivelAnotadoLido>.ComItens(new NivelAnotadoLido { ElementoId = "sp1", ValorM = 0.35, EhSpotElevation = true, DentroDeAmbiente = true, TipoEmMetros = true, AmbientesQueContem = new List<string> { "gar1" } })
            },
            new VistaLida
            {
                VistaId = "vC1", Nome = "Corte AA", Tipo = TipoVistaLegal.Corte,
                Niveis = GrupoLido<NivelAnotadoLido>.ComItens(new NivelAnotadoLido { ElementoId = "sc1", ValorM = 0.35, EhSpotElevation = true, TipoEmMetros = true })
            })
    }
};
Certo("NIV-1: planta, garagem e corte com níveis iguais dá Ok",
    AnaliseProjetoLegal.Executar(fNivOk, dadosDoProjetoOk, pelotas, cfgPl).Achados
        .Single(a => a.RegraId == "NIV-1").Situacao == SituacaoAchado.Ok);

var fNivErr = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida { VistaId = "vSemNiv", Nome = "Superior", Tipo = TipoVistaLegal.Planta },
            new VistaLida
            {
                VistaId = "vGar", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
                Ambientes = GrupoLido<AmbienteLido>.ComItens(new AmbienteLido { ElementoId = "gar2", Nome = "Estacionamento", AreaM2 = 40 }),
                Niveis = GrupoLido<NivelAnotadoLido>.ComItens(new NivelAnotadoLido { ElementoId = "sp2", ValorM = 1.25, EhSpotElevation = true, DentroDeAmbiente = true, TipoEmMetros = true })
            },
            new VistaLida
            {
                VistaId = "vCort", Nome = "Corte AA", Tipo = TipoVistaLegal.Corte,
                Niveis = GrupoLido<NivelAnotadoLido>.ComItens(new NivelAnotadoLido { ElementoId = "sc2", ValorM = 0.00, EhSpotElevation = true })
            })
    }
};
var achNivErr = AnaliseProjetoLegal.Executar(fNivErr, dadosDoProjetoOk, pelotas, cfgPl).Achados.Where(a => a.RegraId == "NIV-1").ToList();
Certo("NIV-1: planta sem nível dá Corrigir; garagem sem nível e nível ausente em corte dão ConferirAMao",
    achNivErr.Any(a => a.Situacao == SituacaoAchado.Corrigir)
    && achNivErr.Any(a => a.Situacao == SituacaoAchado.ConferirAMao && a.Locais.Any(l => l.ElementoId == "gar2"))
    && achNivErr.Any(a => a.Situacao == SituacaoAchado.ConferirAMao && a.Mensagem.Contains("+1,25")));

var fNivNaoLido = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida { VistaId = "vNL", Nome = "Térreo", Tipo = TipoVistaLegal.Planta, Niveis = GrupoLido<NivelAnotadoLido>.NaoLido("erro") })
    }
};
Certo("NIV-1: grupo não lido dá ConferirAMao",
    AnaliseProjetoLegal.Executar(fNivNaoLido, dadosDoProjetoOk, pelotas, cfgPl).Achados
        .Single(a => a.RegraId == "NIV-1").Situacao == SituacaoAchado.ConferirAMao);

var fNivCmEMetros = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida
            {
                VistaId = "vCm", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
                Ambientes = GrupoLido<AmbienteLido>.ComItens(new AmbienteLido { ElementoId = "sCm", Nome = "Sala", AreaM2 = 20 }),
                Niveis = GrupoLido<NivelAnotadoLido>.ComItens(new NivelAnotadoLido { ElementoId = "spCm", ValorM = 0.35, Texto = "35", EhSpotElevation = true, DentroDeAmbiente = true, TipoEmMetros = true })
            },
            new VistaLida
            {
                VistaId = "vMet", Nome = "Corte AA", Tipo = TipoVistaLegal.Corte,
                Niveis = GrupoLido<NivelAnotadoLido>.ComItens(new NivelAnotadoLido { ElementoId = "scMet", ValorM = 0.35, Texto = "+0,35", EhSpotElevation = true, TipoEmMetros = true })
            })
    }
};
Certo("NIV-1: SpotElevation em cm na planta e em m no corte com mesmo Origin.Z dá Ok",
    AnaliseProjetoLegal.Executar(fNivCmEMetros, dadosDoProjetoOk, pelotas, cfgPl).Achados
        .Single(a => a.RegraId == "NIV-1").Situacao == SituacaoAchado.Ok);

var fNivSemValor = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida
            {
                VistaId = "vSemVal", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
                Niveis = GrupoLido<NivelAnotadoLido>.ComItens(new NivelAnotadoLido { ElementoId = "spNull", ValorM = null, Texto = "", EhSpotElevation = true }),
                Textos = GrupoLido<TextoLido>.ComItens(new TextoLido { ElementoId = "tNiv", Texto = "Nível +0,35 m" })
            },
            new VistaLida
            {
                VistaId = "vCortSem", Nome = "Corte AA", Tipo = TipoVistaLegal.Corte,
                Niveis = GrupoLido<NivelAnotadoLido>.ComItens(new NivelAnotadoLido { ElementoId = "sc0", ValorM = 0.00, EhSpotElevation = true })
            })
    }
};
var achNivSemVal = AnaliseProjetoLegal.Executar(fNivSemValor, dadosDoProjetoOk, pelotas, cfgPl).Achados
    .Where(a => a.RegraId == "NIV-1").ToList();
Certo("NIV-1: marca sem valor legível dá ConferirAMao (não OK) e não compara texto com corte",
    achNivSemVal.Count == 1 && achNivSemVal[0].Situacao == SituacaoAchado.ConferirAMao && achNivSemVal[0].Mensagem.Contains("não foi possível comparar"));

// --- Correções adicionais do Passo 1B (itens 1 a 5) ---
// PAS-5 sem posição não relaciona a cota 0,60 m
var fPas5SemPos = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vPasSP", Nome = "Situação", Tipo = TipoVistaLegal.Situacao,
            Textos = GrupoLido<TextoLido>.ComItens(new TextoLido { ElementoId = "tpSP", Texto = "Piso tátil direcional", PosicaoMm = null }),
            Cotas = GrupoLido<CotaLida>.ComItens(new CotaLida { ElementoId = "cpSP", ValorM = 0.60, PosicaoMm = null })
        })
    }
};
var achPas5SemPos = AnaliseProjetoLegal.Executar(fPas5SemPos, dadosDoProjetoOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "PAS-1");
Certo("PAS-1 (absorve PAS-5): sem posição diz que não foi possível relacionar a cota de 0,60 m",
    achPas5SemPos.Situacao == SituacaoAchado.ConferirAMao && achPas5SemPos.Mensagem.Contains("não foi possível relacionar"));

// VAG-2: WC PcD e unidade PcD não contam como vaga; PcD dentro de garagem conta
var fVag2Falso = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vVagFalso", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
            Ambientes = GrupoLido<AmbienteLido>.ComItens(
                new AmbienteLido { ElementoId = "wcF", Nome = "WC PcD", AreaM2 = 3.2 },
                new AmbienteLido { ElementoId = "uhF", Nome = "Unidade PcD", AreaM2 = 45.0 })
        })
    }
};
var achVag2Falso = AnaliseProjetoLegal.Executar(fVag2Falso, new DadosProjetoLegal { TipoProjeto = TipoProjetoLegal.Multifamiliar, DataHoje = dadosOk.DataHoje, DataEmissaoProjeto = "15/12/2026" }, pelotas, cfgPl).Achados.Single(a => a.RegraId == "VAG-2");
Certo("VAG-2: WC PcD e unidade PcD não são contados como vaga",
    achVag2Falso.Situacao == SituacaoAchado.ConferirAMao && achVag2Falso.Mensagem.Contains("indicação da vaga PcD"));

var fVag2Garagem = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vVagGar", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
            Anotacoes = GrupoLido<TextoLido>.ComItens(
                new TextoLido { ElementoId = "anVag", Texto = "PcD", DentroDeGaragem = true, PosicaoMm = new PontoMm { X = 100, Y = 100 } })
        })
    }
};
var achVag2Gar = AnaliseProjetoLegal.Executar(fVag2Garagem, new DadosProjetoLegal { TipoProjeto = TipoProjetoLegal.Multifamiliar, DataHoje = dadosOk.DataHoje, DataEmissaoProjeto = "15/12/2026" }, pelotas, cfgPl).Achados.Single(a => a.RegraId == "VAG-2");
Certo("VAG-2: PcD em anotação dentro de garagem conta como vaga encontrada",
    achVag2Gar.Mensagem.Contains("Encontrado: vaga PcD") && achVag2Gar.Mensagem.Contains("faixa de transição"));

// NIV-1: falsos positivos ("Sala - 12,50 m²", "8,33%"), símbolo de nível, e sem corte
var fNivFalso = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vNivF", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
            Textos = GrupoLido<TextoLido>.ComItens(
                new TextoLido { ElementoId = "tf1", Texto = "Sala - 12,50 m²" },
                new TextoLido { ElementoId = "tf2", Texto = "Rampa -8,33%" })
        })
    }
};
var achNivFalso = AnaliseProjetoLegal.Executar(fNivFalso, dadosDoProjetoOk, pelotas, cfgPl).Achados.Where(a => a.RegraId == "NIV-1").ToList();
Certo("NIV-1: área e inclinação em % não contam como nível (gera Corrigir) e sem corte gera ConferirAMao",
    achNivFalso.Any(a => a.Situacao == SituacaoAchado.Corrigir)
    && achNivFalso.Any(a => a.Situacao == SituacaoAchado.ConferirAMao && a.Mensagem.Contains("Nenhum corte")));

var fNivSimbolo = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida
            {
                VistaId = "vNivSym", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
                Anotacoes = GrupoLido<TextoLido>.ComItens(new TextoLido { ElementoId = "symN", Texto = "Símbolo de Nível" })
            },
            new VistaLida
            {
                VistaId = "vCortSym", Nome = "Corte AA", Tipo = TipoVistaLegal.Corte,
                Niveis = GrupoLido<NivelAnotadoLido>.ComItens(new NivelAnotadoLido { ElementoId = "scSym", ValorM = 0.00, EhSpotElevation = true })
            })
    }
};
var achNivSimbolo = AnaliseProjetoLegal.Executar(fNivSimbolo, dadosDoProjetoOk, pelotas, cfgPl).Achados.Where(a => a.RegraId == "NIV-1").ToList();
Certo("NIV-1: símbolo de nível em Anotacoes dá ConferirAMao (não Corrigir)",
    achNivSimbolo.Count == 1 && achNivSimbolo[0].Situacao == SituacaoAchado.ConferirAMao && !achNivSimbolo.Any(a => a.Situacao == SituacaoAchado.Corrigir));

// Regra antiga (FOL-11) não muda resultado com texto em Anotacoes
var fAnotIsolada = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001", DataEmissao = "15/12/2026",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vIso", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
            Anotacoes = GrupoLido<TextoLido>.ComItens(new TextoLido { ElementoId = "anPad", Texto = "insira aqui" })
        })
    }
};
Certo("Anotacoes isoladas não afetam FOL-11",
    AnaliseProjetoLegal.Executar(fAnotIsolada, dadosDoProjetoOk, pelotas, cfgPl).Achados
        .Single(a => a.RegraId == "FOL-11").Situacao == SituacaoAchado.Ok);

// 2. ESC-2 (M): área de resgate com cota próxima, sem cota próxima, sem indicação, não lido e Casa (não se aplica)
var dadosMulti1B = new DadosProjetoLegal { TipoProjeto = TipoProjetoLegal.Multifamiliar, DataHoje = dadosOk.DataHoje, DataEmissaoProjeto = "15/12/2026" };
var fEsc2Ok = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vEsc2", Nome = "Tipo", Tipo = TipoVistaLegal.Planta,
            Textos = GrupoLido<TextoLido>.ComItens(new TextoLido { ElementoId = "tr1", Texto = "Área de resgate", PosicaoMm = new PontoMm { X = 1000, Y = 1000 } }),
            Cotas = GrupoLido<CotaLida>.ComItens(new CotaLida { ElementoId = "ce1", ValorM = 1.20, PosicaoMm = new PontoMm { X = 1800, Y = 1000 } })
        })
    }
};
Certo("ESC-2: área de resgate com cota próxima em Multifamiliar dá ConferirAMao (nunca OK)",
    AnaliseProjetoLegal.Executar(fEsc2Ok, dadosMulti1B, pelotas, cfgPl).Achados.Single(a => a.RegraId == "ESC-2").Situacao == SituacaoAchado.ConferirAMao);

var fEsc2SemCota = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vEsc2", Nome = "Tipo", Tipo = TipoVistaLegal.Planta,
            Textos = GrupoLido<TextoLido>.ComItens(new TextoLido { ElementoId = "tr1", Texto = "Área de resgate", PosicaoMm = new PontoMm { X = 1000, Y = 1000 } }),
            Cotas = GrupoLido<CotaLida>.ComItens(new CotaLida { ElementoId = "ce2", ValorM = 1.20, PosicaoMm = new PontoMm { X = 15000, Y = 15000 } })
        })
    }
};
var achEsc2SemCota = AnaliseProjetoLegal.Executar(fEsc2SemCota, dadosMulti1B, pelotas, cfgPl).Achados.Single(a => a.RegraId == "ESC-2");
Certo("ESC-2: indicação sem cota próxima dá ConferirAMao dizendo que falta a cota",
    achEsc2SemCota.Situacao == SituacaoAchado.ConferirAMao && achEsc2SemCota.Mensagem.Contains("Falta: cota próxima"));
Certo("ESC-2: não se aplica em Casa",
    !AnaliseProjetoLegal.Executar(fEsc2Ok, dadosDoProjetoOk, pelotas, cfgPl).Achados.Any(a => a.RegraId == "ESC-2"));
Certo("ESC-2: grupo não lido dá ConferirAMao",
    AnaliseProjetoLegal.Executar(fNivNaoLido, dadosMulti1B, pelotas, cfgPl).Achados.Single(a => a.RegraId == "ESC-2").Situacao == SituacaoAchado.ConferirAMao);

// 3. PAS-5: piso tátil + 0,60 m (Ok com lembrete lindeiros), faltando cota (ConferirAMao), não lido
var fPas5Ok = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vPas5", Nome = "Situação", Tipo = TipoVistaLegal.Situacao,
            Textos = GrupoLido<TextoLido>.ComItens(new TextoLido { ElementoId = "tp1", Texto = "Piso tátil direcional", PosicaoMm = new PontoMm { X = 1000, Y = 1000 } }),
            Cotas = GrupoLido<CotaLida>.ComItens(new CotaLida { ElementoId = "cp1", ValorM = 0.60, PosicaoMm = new PontoMm { X = 1500, Y = 1000 } })
        })
    }
};
var achPas5Ok = AnaliseProjetoLegal.Executar(fPas5Ok, dadosDoProjetoOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "PAS-1");
Certo("PAS-1 (absorve PAS-5): piso tátil e cota 0,60 m próxima dão ConferirAMao (nunca OK) com lembrete dos lindeiros",
    achPas5Ok.Situacao == SituacaoAchado.ConferirAMao && achPas5Ok.Mensagem.Contains("Encontrado:") && achPas5Ok.Mensagem.Contains("lindeiros"));

var fPas5Falta = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vPas5F", Nome = "Situação", Tipo = TipoVistaLegal.Situacao,
            Textos = GrupoLido<TextoLido>.ComItens(new TextoLido { ElementoId = "tp2", Texto = "Piso tátil direcional" })
        })
    }
};
var achPas5Falta = AnaliseProjetoLegal.Executar(fPas5Falta, dadosDoProjetoOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "PAS-1");
Certo("PAS-1 (absorve PAS-5): sem cota 0,60 m dá ConferirAMao com lembrete",
    achPas5Falta.Situacao == SituacaoAchado.ConferirAMao && achPas5Falta.Mensagem.Contains("0,60") && achPas5Falta.Mensagem.Contains("lindeiros"));

// 4. VAG-2 (M, N): 3 partes (Ok), faltando faixa de transição (ConferirAMao citando a parte), Casa (não se aplica)
var fVag2Ok = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vVag", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
            Textos = GrupoLido<TextoLido>.ComItens(
                new TextoLido { ElementoId = "tv1", Texto = "Vaga PNE", PosicaoMm = new PontoMm { X = 1000, Y = 1000 } },
                new TextoLido { ElementoId = "tv2", Texto = "Faixa de transição", PosicaoMm = new PontoMm { X = 1200, Y = 1000 } }),
            Cotas = GrupoLido<CotaLida>.ComItens(new CotaLida { ElementoId = "cv1", ValorM = 2.50, PosicaoMm = new PontoMm { X = 1400, Y = 1000 } })
        })
    }
};
var achVag2Ok = AnaliseProjetoLegal.Executar(fVag2Ok, dadosMulti1B, pelotas, cfgPl).Achados.Single(a => a.RegraId == "VAG-2");
Certo("VAG-2: vaga PNE, faixa e dimensão próxima dão ConferirAMao (nunca OK) separando encontrado",
    achVag2Ok.Situacao == SituacaoAchado.ConferirAMao && achVag2Ok.Mensagem.Contains("Encontrado: vaga PcD, faixa de transição, dimensões"));

var fVag2Falta = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vVagF", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
            Textos = GrupoLido<TextoLido>.ComItens(new TextoLido { ElementoId = "tv3", Texto = "Vaga PcD" })
        })
    }
};
var achVag2Falta = AnaliseProjetoLegal.Executar(fVag2Falta, dadosMulti1B, pelotas, cfgPl).Achados.Single(a => a.RegraId == "VAG-2");
Certo("VAG-2: faltando faixa de transição e dimensões cita as duas partes",
    achVag2Falta.Situacao == SituacaoAchado.ConferirAMao
    && achVag2Falta.Mensagem.Contains("faixa de transição")
    && achVag2Falta.Mensagem.Contains("dimensões"));
Certo("VAG-2: não se aplica em Casa",
    !AnaliseProjetoLegal.Executar(fVag2Ok, dadosDoProjetoOk, pelotas, cfgPl).Achados.Any(a => a.RegraId == "VAG-2"));

// 5. PER-3: sempre ConferirAMao; com piso drenante lembra do laudo do fabricante
var fPer3Dren = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vPer3", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
            Textos = GrupoLido<TextoLido>.ComItens(
                new TextoLido { ElementoId = "pa1", Texto = "Arborização" },
                new TextoLido { ElementoId = "pd1", Texto = "Piso drenante" })
        })
    }
};
var achPer3Dren = AnaliseProjetoLegal.Executar(fPer3Dren, dadosDoProjetoOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "PER-3");
Certo("PER-3: sempre ConferirAMao apenas para vegetação/arborização e sem lembrete de laudo",
    achPer3Dren.Situacao == SituacaoAchado.ConferirAMao && !achPer3Dren.Mensagem.Contains("laudo do fabricante"));

// 6. REC-1 (absorve REC-4): sempre ConferirAMao (10 m, 13 m e sem estudo em Casa vs Multifamiliar)
var dadosRec10 = new DadosProjetoLegal { TipoProjeto = TipoProjetoLegal.Casa, DataHoje = dadosOk.DataHoje, DataEmissaoProjeto = "15/12/2026", AlturaEstudoGravadoM = 10.0 };
var achRec10 = AnaliseProjetoLegal.Executar(fNivOk, dadosRec10, pelotas, cfgPl).Achados.Single(a => a.RegraId == "REC-1");
Certo("REC-1 (absorve REC-4, 10 m): ConferirAMao com 3,00 m (PD 123, V) e referência 2,60 m",
    achRec10.Situacao == SituacaoAchado.ConferirAMao && achRec10.Mensagem.Contains("3,00 m") && achRec10.Mensagem.Contains("2,60 m") && achRec10.Mensagem.Contains("123, V"));

var dadosRec13 = new DadosProjetoLegal { TipoProjeto = TipoProjetoLegal.Multifamiliar, DataHoje = dadosOk.DataHoje, DataEmissaoProjeto = "15/12/2026", AlturaEstudoGravadoM = 13.0 };
var achRec13 = AnaliseProjetoLegal.Executar(fNivOk, dadosRec13, pelotas, cfgPl).Achados.Single(a => a.RegraId == "REC-1");
Certo("REC-1 (absorve REC-4, 13 m): ConferirAMao com R = 2,60 m e aviso de 3,00 m",
    achRec13.Situacao == SituacaoAchado.ConferirAMao && achRec13.Mensagem.Contains("2,60 m") && achRec13.Mensagem.Contains("um analista já pediu 3,00 m"));

var achRecSemCasa = AnaliseProjetoLegal.Executar(fNivOk, dadosDoProjetoOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "REC-1");
Certo("REC-1 (Casa sem estudo): mostra 3,00 m e 2,60 m sem mandar rodar Viabilidade",
    achRecSemCasa.Situacao == SituacaoAchado.ConferirAMao
    && !achRecSemCasa.Mensagem.Contains("Viabilidade")
    && achRecSemCasa.Mensagem.Contains("3,00 m")
    && achRecSemCasa.Mensagem.Contains("2,60 m")
    && achRecSemCasa.Mensagem.Contains("um analista já pediu 3,00 m"));

var achRecSemMulti = AnaliseProjetoLegal.Executar(fNivOk, dadosMulti1B, pelotas, cfgPl).Achados.Single(a => a.RegraId == "REC-1");
Certo("REC-1 (Multifamiliar sem estudo): continua pedindo para rodar Viabilidade",
    achRecSemMulti.Situacao == SituacaoAchado.ConferirAMao && achRecSemMulti.Mensagem.Contains("Viabilidade") && achRecSemMulti.Mensagem.Contains("2,60 m"));

// 7. ACE-2/3/4: cartão único Acessibilidade em Multifamiliar e Comercial; não se aplica em Casa
var fAce = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vAce", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
            Ambientes = GrupoLido<AmbienteLido>.ComItens(
                new AmbienteLido { ElementoId = "wc1", Nome = "WC PcD", AreaM2 = 3.2 },
                new AmbienteLido { ElementoId = "cor1", Nome = "Corredor", AreaM2 = 12.0 })
        })
    }
};
var achAceM = AnaliseProjetoLegal.Executar(fAce, dadosMulti1B, pelotas, cfgPl).Achados.Where(a => a.RegraId.StartsWith("ACE-")).ToList();
Certo("ACE-2/3/4 (Multifamiliar): cartão único Acessibilidade com links dos ambientes",
    achAceM.Count == 1 && achAceM[0].Titulo == "Acessibilidade" && achAceM[0].Situacao == SituacaoAchado.ConferirAMao
    && achAceM[0].Mensagem.Contains("1,50 m") && achAceM[0].Mensagem.Contains("ACE-4")
    && achAceM[0].Locais.Count == 2);

var dadosCom1B = new DadosProjetoLegal { TipoProjeto = TipoProjetoLegal.Comercial, DataHoje = dadosOk.DataHoje, DataEmissaoProjeto = "15/12/2026" };
var achAceN = AnaliseProjetoLegal.Executar(fAce, dadosCom1B, pelotas, cfgPl).Achados.Where(a => a.RegraId.StartsWith("ACE-")).ToList();
Certo("ACE-2/3 (Comercial): cartão único sem ACE-4",
    achAceN.Count == 1 && !achAceN[0].Mensagem.Contains("ACE-4"));
Certo("ACE-2/3/4: não se aplica em Casa",
    !AnaliseProjetoLegal.Executar(fAce, dadosDoProjetoOk, pelotas, cfgPl).Achados.Any(a => a.RegraId.StartsWith("ACE-")));

// --- Ajustes do teste em prédio (itens 1 a 7) ---
// 1. Tipo: contagem de pavimentos para alerta de edifício e contagem de regras não aplicáveis
var f4Pav = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida { VistaId = "vp1", Nome = "Térreo", NivelNome = "N1", Tipo = TipoVistaLegal.Planta },
            new VistaLida { VistaId = "vp2", Nome = "Tipo 1", NivelNome = "N2", Tipo = TipoVistaLegal.Planta },
            new VistaLida { VistaId = "vp3", Nome = "Tipo 2", NivelNome = "N3", Tipo = TipoVistaLegal.Planta },
            new VistaLida { VistaId = "vp4", Nome = "Ático", NivelNome = "N4", Tipo = TipoVistaLegal.Planta })
    }
};
var resCasa4 = AnaliseProjetoLegal.Executar(f4Pav, dadosDoProjetoOk, pelotas, cfgPl);
Certo("Tipo: ContarPavimentosPlantas >= 4 e resumo informa tipo e regras não aplicáveis",
    AnaliseProjetoLegal.ContarPavimentosPlantas(f4Pav) == 4
    && resCasa4.TipoAnalisadoNome == "Casa"
    && resCasa4.RegrasNaoAplicaveisAoTipo == 6);
Certo("Tipo: formulário sem escolha mantém TipoProjeto == null",
    new DadosFormularioProjetoLegal().TipoProjeto == null);

// 2. NIV-1: marca externa não comparada (com link), e garagem ausente em M/N
var fNivExterna = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida
            {
                VistaId = "vNE", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
                Ambientes = GrupoLido<AmbienteLido>.ComItens(new AmbienteLido { ElementoId = "sala1", Nome = "Sala", AreaM2 = 20 }),
                Niveis = GrupoLido<NivelAnotadoLido>.ComItens(
                    new NivelAnotadoLido { ElementoId = "spInt", ValorM = 0.35, EhSpotElevation = true, DentroDeAmbiente = true, TipoEmMetros = true },
                    new NivelAnotadoLido { ElementoId = "spExt", ValorM = -0.15, EhSpotElevation = true, DentroDeAmbiente = false, TipoEmMetros = true })
            },
            new VistaLida
            {
                VistaId = "vCE", Nome = "Corte AA", Tipo = TipoVistaLegal.Corte,
                Niveis = GrupoLido<NivelAnotadoLido>.ComItens(new NivelAnotadoLido { ElementoId = "scInt", ValorM = 0.35, EhSpotElevation = true, TipoEmMetros = true })
            })
    }
};
var achNivExt = AnaliseProjetoLegal.Executar(fNivExterna, dadosCom1B, pelotas, cfgPl).Achados.Where(a => a.RegraId == "NIV-1").ToList();
Certo("NIV-1: marca externa vai em texto à parte com link e garagem ausente em Comercial avisa",
    achNivExt.Any(a => a.Situacao == SituacaoAchado.ConferirAMao && a.Mensagem.Contains("1 marca(s) externa(s)") && a.Locais.Any(l => l.ElementoId == "spExt" && l.Descricao == "-0,15 m"))
    && achNivExt.Any(a => a.Situacao == SituacaoAchado.ConferirAMao && a.Mensagem.Contains("Nenhum ambiente de garagem encontrado")));

var fNivGarOkComExt = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida
            {
                VistaId = "vNGE", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
                Ambientes = GrupoLido<AmbienteLido>.ComItens(new AmbienteLido { ElementoId = "garOk1", Nome = "Garagem", AreaM2 = 30 }),
                Niveis = GrupoLido<NivelAnotadoLido>.ComItens(
                    new NivelAnotadoLido { ElementoId = "spGar1", ValorM = 0.20, EhSpotElevation = true, DentroDeAmbiente = true, TipoEmMetros = true, AmbientesQueContem = new List<string> { "garOk1" } },
                    new NivelAnotadoLido { ElementoId = "spExt1", ValorM = -0.10, EhSpotElevation = true, DentroDeAmbiente = false, TipoEmMetros = true })
            },
            new VistaLida
            {
                VistaId = "vCGE", Nome = "Corte AA", Tipo = TipoVistaLegal.Corte,
                Niveis = GrupoLido<NivelAnotadoLido>.ComItens(new NivelAnotadoLido { ElementoId = "scGar1", ValorM = 0.20, EhSpotElevation = true, TipoEmMetros = true })
            })
    }
};
var achNivGarExt = AnaliseProjetoLegal.Executar(fNivGarOkComExt, dadosMulti1B, pelotas, cfgPl).Achados.Where(a => a.RegraId == "NIV-1").ToList();
Certo("NIV-1: garagem com nível mostra confirmação mesmo havendo marca externa, sem virar OK",
    achNivGarExt.Count == 1
    && achNivGarExt[0].Situacao == SituacaoAchado.ConferirAMao
    && achNivGarExt[0].Mensagem.Contains("1 marca(s) externa(s)")
    && achNivGarExt[0].Mensagem.Contains("Garagem(ns) com cota de nível dentro do contorno."));

var fNivGarOkComCorrigir = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida
            {
                VistaId = "vNGC1", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
                Ambientes = GrupoLido<AmbienteLido>.ComItens(new AmbienteLido { ElementoId = "garOk2", Nome = "Garagem", AreaM2 = 28 }),
                Niveis = GrupoLido<NivelAnotadoLido>.ComItens(
                    new NivelAnotadoLido { ElementoId = "spGar2", ValorM = 0.20, EhSpotElevation = true, DentroDeAmbiente = true, TipoEmMetros = true, AmbientesQueContem = new List<string> { "garOk2" } })
            },
            new VistaLida { VistaId = "vNGC2", Nome = "Superior", Tipo = TipoVistaLegal.Planta },
            new VistaLida
            {
                VistaId = "vCGC", Nome = "Corte AA", Tipo = TipoVistaLegal.Corte,
                Niveis = GrupoLido<NivelAnotadoLido>.ComItens(new NivelAnotadoLido { ElementoId = "scGar2", ValorM = 0.20, EhSpotElevation = true, TipoEmMetros = true })
            })
    }
};
var achNivGarCor = AnaliseProjetoLegal.Executar(fNivGarOkComCorrigir, dadosDoProjetoOk, pelotas, cfgPl).Achados.Where(a => a.RegraId == "NIV-1").ToList();
Certo("NIV-1: garagem com nível mostra confirmação mesmo havendo planta sem nível (Corrigir) sem virar OK",
    achNivGarCor.Count == 1
    && achNivGarCor[0].Situacao == SituacaoAchado.Corrigir
    && achNivGarCor[0].Mensagem.Contains("Garagem(ns) com cota de nível dentro do contorno."));

var fNivGarSemComExt = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida
            {
                VistaId = "vNGSE", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
                Ambientes = GrupoLido<AmbienteLido>.ComItens(new AmbienteLido { ElementoId = "garSem1", Nome = "Garagem", AreaM2 = 25 }),
                Niveis = GrupoLido<NivelAnotadoLido>.ComItens(
                    new NivelAnotadoLido { ElementoId = "spExt2", ValorM = -0.10, EhSpotElevation = true, DentroDeAmbiente = false, TipoEmMetros = true })
            },
            new VistaLida
            {
                VistaId = "vCGSE", Nome = "Corte AA", Tipo = TipoVistaLegal.Corte,
                Niveis = GrupoLido<NivelAnotadoLido>.ComItens(new NivelAnotadoLido { ElementoId = "scGar3", ValorM = 0.20, EhSpotElevation = true, TipoEmMetros = true })
            })
    }
};
var achNivGarSemExt = AnaliseProjetoLegal.Executar(fNivGarSemComExt, dadosMulti1B, pelotas, cfgPl).Achados.Where(a => a.RegraId == "NIV-1").ToList();
Certo("NIV-1: garagem sem nível não exibe confirmação mesmo com marca externa",
    achNivGarSemExt.All(a => a.Situacao == SituacaoAchado.ConferirAMao)
    && !achNivGarSemExt.Any(a => a.Mensagem.Contains("Garagem(ns) com cota de nível dentro do contorno.")));

// 3 & 6. SEL-1: folhas agrupadas e CPF não preenchido na janela nunca dá OK
var seloComCpf = new SeloLido
{
    ElementoId = "sCpf",
    Parametros = new List<ParametroInventario>
    {
        new ParametroInventario { Nome = "Proprietário", Valor = "Fulano Fictício" },
        new ParametroInventario { Nome = "CPF", Valor = "111.222.333-44" }
    }
};
var seloSemCpf = new SeloLido
{
    ElementoId = "sSemCpf",
    Parametros = new List<ParametroInventario>
    {
        new ParametroInventario { Nome = "Proprietário", Valor = "Fulano Fictício" }
    }
};
var f11FolhasSemCpf = Enumerable.Range(1, 11)
    .Select(i => new FolhaLida { Numero = $"PL-{i:000}", Selos = GrupoLido<SeloLido>.ComItens(seloSemCpf) })
    .ToList();
var dadosSemDoc = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Casa, DataHoje = dadosOk.DataHoje,
    Proprietarios = new List<string> { "Fulano Fictício" },
    DocumentosProprietarios = new List<string>()
};
var achSelSemCpf = AnaliseProjetoLegal.Executar(f11FolhasSemCpf, dadosSemDoc, pelotas, cfgPl).Achados.Single(a => a.RegraId == "SEL-1");
Certo("SEL-1: agrupa 11 folhas (PL-001 a PL-011) e sem CPF na janela nunca dá OK",
    achSelSemCpf.Situacao == SituacaoAchado.ConferirAMao
    && achSelSemCpf.Mensagem.Contains("11 folhas (PL-001 a PL-011)")
    && achSelSemCpf.Mensagem.Contains("a prefeitura exige"));

var f1FolhaComCpf = new List<FolhaLida> { new FolhaLida { Numero = "PL-001", Selos = GrupoLido<SeloLido>.ComItens(seloComCpf) } };
var achSelAchouSelo = AnaliseProjetoLegal.Executar(f1FolhaComCpf, dadosSemDoc, pelotas, cfgPl).Achados.Single(a => a.RegraId == "SEL-1");
Certo("SEL-1: sem CPF na janela mas com CPF no selo dá ConferirAMao mostrando só 2 dígitos",
    achSelAchouSelo.Situacao == SituacaoAchado.ConferirAMao
    && achSelAchouSelo.Mensagem.Contains("terminado em 44")
    && !achSelAchouSelo.Mensagem.Contains("111.222.333-44"));

var dadosMaisProps = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Casa, DataHoje = dadosOk.DataHoje,
    Proprietarios = new List<string> { "Fulano Fictício", "Beltrano Fictício" },
    DocumentosProprietarios = new List<string> { "111.222.333-44" }
};
var selo2Props = new SeloLido
{
    ElementoId = "s2p",
    Parametros = new List<ParametroInventario>
    {
        new ParametroInventario { Nome = "Proprietário", Valor = "Fulano Fictício / Beltrano Fictício" },
        new ParametroInventario { Nome = "CPF", Valor = "111.222.333-44" }
    }
};
var achMaisProps = AnaliseProjetoLegal.Executar(new List<FolhaLida> { new FolhaLida { Numero = "PL-001", Selos = GrupoLido<SeloLido>.ComItens(selo2Props) } }, dadosMaisProps, pelotas, cfgPl).Achados
    .Single(a => a.RegraId == "SEL-1");
Certo("SEL-1: mais proprietários do que documentos avisa quantos faltam",
    achMaisProps.Situacao == SituacaoAchado.ConferirAMao && achMaisProps.Mensagem.Contains("falta(m) 1"));

// 4. FOL-13: cotas em metros (Ok), tipo em cm (ConferirAMao por tipo), detalhe ignorado, tipo não lido (ConferirAMao)
var fFol13Cm = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida
            {
                VistaId = "vP13", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
                Cotas = GrupoLido<CotaLida>.ComItens(
                    new CotaLida { ElementoId = "cCm1", ValorM = 1.50, NomeTipo = "Cota Cm", UnidadeTipo = "Centímetros", TipoEmMetros = false },
                    new CotaLida { ElementoId = "cCm2", ValorM = 2.00, NomeTipo = "Cota Cm", UnidadeTipo = "Centímetros", TipoEmMetros = false })
            },
            new VistaLida
            {
                VistaId = "vDet13", Nome = "Detalhe Banheiro", Tipo = TipoVistaLegal.Detalhe,
                Cotas = GrupoLido<CotaLida>.ComItens(new CotaLida { ElementoId = "cDet", ValorM = 0.80, NomeTipo = "Detalhe Cm", UnidadeTipo = "Centímetros", TipoEmMetros = false })
            })
    }
};
var achFol13Cm = AnaliseProjetoLegal.Executar(fFol13Cm, dadosDoProjetoOk, pelotas, cfgPl).Achados.Where(a => a.RegraId == "FOL-13").ToList();
Certo("FOL-13: tipo em cm gera cartão ConferirAMao com nome, unidade e quantidade, ignorando detalhe",
    achFol13Cm.Count == 1
    && achFol13Cm[0].Situacao == SituacaoAchado.ConferirAMao
    && achFol13Cm[0].Mensagem.Contains("Cota Cm")
    && achFol13Cm[0].Mensagem.Contains("Centímetros")
    && achFol13Cm[0].Mensagem.Contains("2 ocorrência")
    && !achFol13Cm.Any(a => a.Mensagem.Contains("Detalhe Cm")));

var fFol13Ok = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vM13", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
            Cotas = GrupoLido<CotaLida>.ComItens(new CotaLida { ElementoId = "cM1", ValorM = 3.00, NomeTipo = "Cota M", UnidadeTipo = "Metros", TipoEmMetros = true })
        })
    }
};
Certo("FOL-13: todas as cotas em metros dá Ok",
    AnaliseProjetoLegal.Executar(fFol13Ok, dadosDoProjetoOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "FOL-13").Situacao == SituacaoAchado.Ok);

var fFol13NaoLido = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vNL13", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
            Cotas = GrupoLido<CotaLida>.ComItens(new CotaLida { ElementoId = "cNL", ValorM = 3.00, TipoEmMetros = null })
        })
    }
};
Certo("FOL-13: tipo não lido nunca dá Ok",
    AnaliseProjetoLegal.Executar(fFol13NaoLido, dadosDoProjetoOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "FOL-13").Situacao == SituacaoAchado.ConferirAMao);

// 5 & 7. Descrição nos links de PER-3, VAG-2 e ACE-2
Certo("PER-3, VAG-2 e ACE-2 incluem texto/ambiente na descrição do link",
    achPer3Dren.Locais.Any(l => !string.IsNullOrWhiteSpace(l.Descricao))
    && achVag2Ok.Locais.Any(l => !string.IsNullOrWhiteSpace(l.Descricao))
    && achAceM[0].Locais.Any(l => !string.IsNullOrWhiteSpace(l.Descricao)));

// --- Ajustes após teste em casa aprovada (itens 1 a 7) ---
// 1. FOL-11: texto padrão só nos parâmetros do Projeto vira ConferirAMao em cartão separado; na folha/selo/vista continua Corrigir
var dadosFol11SoProj = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Casa,
    DataHoje = dadosOk.DataHoje,
    DataEmissaoProjeto = "15/12/2026",
    ParametrosProjeto = new List<ParametroInventario>
    {
        new ParametroInventario { Nome = "Observações", Valor = "insira aqui" }
    }
};
var fFol11Limpa = new List<FolhaLida> { new FolhaLida { Numero = "PL-001", DataEmissao = "15/12/2026" } };
var achFol11SoProj = AnaliseProjetoLegal.Executar(fFol11Limpa, dadosFol11SoProj, pelotas, cfgPl).Achados
    .Where(a => a.RegraId == "FOL-11").ToList();
Certo("FOL-11: texto padrão só nos parâmetros do Projeto dá ConferirAMao em cartão próprio (sem Corrigir)",
    achFol11SoProj.Count == 1
    && achFol11SoProj[0].Situacao == SituacaoAchado.ConferirAMao
    && achFol11SoProj[0].Mensagem == "Campo do projeto com texto padrão do modelo; corrija se ele aparecer no selo.");

var fFol11TambemSelo = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        DataEmissao = "15/12/2026",
        Selos = GrupoLido<SeloLido>.ComItens(new SeloLido { ElementoId = "sPad", TextosFixos = new List<string> { "digite aqui" } })
    }
};
var achFol11Ambos = AnaliseProjetoLegal.Executar(fFol11TambemSelo, dadosFol11SoProj, pelotas, cfgPl).Achados
    .Where(a => a.RegraId == "FOL-11").ToList();
Certo("FOL-11: texto padrão no Projeto e no selo gera ConferirAMao (projeto) e Corrigir (selo) separados",
    achFol11Ambos.Count == 2
    && achFol11Ambos.Any(a => a.Situacao == SituacaoAchado.Corrigir)
    && achFol11Ambos.Any(a => a.Situacao == SituacaoAchado.ConferirAMao && a.Mensagem.Contains("Campo do projeto")));

// 2. Quadro antigo conta como 1 em TotalConferir (reduz 3 em relação a 4 cartões separados)
var dadosSemQuadro = new DadosProjetoLegal { DataHoje = new DateTime(2026, 12, 29), Quadro = new QuadroLido { FoiLido = true, Presente = false } };
var resSemQuadro = AnaliseProjetoLegal.Executar(folhasOk, dadosSemQuadro, pelotas, cfgPl);
Certo("Quadro antigo conta como 1 em Conferir à mão (3 a menos do que 4 cartões separados)",
    resQuadroAntigo.TotalConferir == resSemQuadro.TotalConferir - 3);

// 3 & 7. FOL-13: um link por vista e tipo de cota com ElementoIds; Metros e centímetros aceito como metros
var fFol13Agrup = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida
            {
                VistaId = "vTer13", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
                Cotas = GrupoLido<CotaLida>.ComItens(
                    new CotaLida { ElementoId = "c1", ValorM = 1.0, NomeTipo = "Cota Cm", UnidadeTipo = "Centímetros", TipoEmMetros = false },
                    new CotaLida { ElementoId = "c2", ValorM = 2.0, NomeTipo = "Cota Cm", UnidadeTipo = "Centímetros", TipoEmMetros = false },
                    new CotaLida { ElementoId = "c3", ValorM = 3.0, NomeTipo = "Cota Cm", UnidadeTipo = "Centímetros", TipoEmMetros = false },
                    new CotaLida { ElementoId = "cMc", ValorM = 4.0, NomeTipo = "Cota Mcm", UnidadeTipo = "Metros e centímetros", TipoEmMetros = true })
            },
            new VistaLida
            {
                VistaId = "vSup13", Nome = "Superior", Tipo = TipoVistaLegal.Planta,
                Cotas = GrupoLido<CotaLida>.ComItens(
                    new CotaLida { ElementoId = "c4", ValorM = 1.5, NomeTipo = "Cota Cm", UnidadeTipo = "Centímetros", TipoEmMetros = false })
            })
    }
};
var achFol13Agrup = AnaliseProjetoLegal.Executar(fFol13Agrup, dadosDoProjetoOk, pelotas, cfgPl).Achados
    .Single(a => a.RegraId == "FOL-13");
Certo("FOL-13: agrupa 1 link por vista e tipo de cota com quantidade e todos os ElementoIds (Metros e centímetros aceito)",
    achFol13Agrup.Situacao == SituacaoAchado.ConferirAMao
    && achFol13Agrup.Locais.Count == 2
    && achFol13Agrup.Locais[0].Vista == "Térreo"
    && achFol13Agrup.Locais[0].Descricao == "3 cotas"
    && achFol13Agrup.Locais[0].ElementoIds.SequenceEqual(new[] { "c1", "c2", "c3" })
    && achFol13Agrup.Locais[1].Vista == "Superior"
    && achFol13Agrup.Locais[1].Descricao == "1 cota"
    && achFol13Agrup.Locais[1].ElementoIds.SequenceEqual(new[] { "c4" }));

// 5. ESQ-1: em Encontrado, usar "Porta sem código" / "Janela sem código" no lugar do ID; link mantém ElementoId
var fEsq1SemCod = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vEsqSC", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
            Portas = GrupoLido<EsquadriaLida>.ComItens(new EsquadriaLida { ElementoId = "99001", EhPorta = true, Codigo = "", TemDimensoes = false }),
            Janelas = GrupoLido<EsquadriaLida>.ComItens(new EsquadriaLida { ElementoId = "99002", EhPorta = false, Codigo = "", TemDimensoes = false })
        })
    }
};
var achEsq1SemCod = AnaliseProjetoLegal.Executar(fEsq1SemCod, dadosDoProjetoOk, pelotas, cfgPl).Achados
    .Single(a => a.RegraId == "ESQ-1");
Certo("ESQ-1: sem código mostra 'Porta sem código' e 'Janela sem código' em Encontrado sem expor ID, mantendo links",
    achEsq1SemCod.Situacao == SituacaoAchado.Corrigir
    && achEsq1SemCod.Encontrado.Contains("Porta sem código")
    && achEsq1SemCod.Encontrado.Contains("Janela sem código")
    && !achEsq1SemCod.Encontrado.Contains("99001")
    && !achEsq1SemCod.Encontrado.Contains("99002")
    && achEsq1SemCod.Locais.Any(l => l.ElementoId == "99001")
    && achEsq1SemCod.Locais.Any(l => l.ElementoId == "99002"));

// 6. Textos: sem ponto duplo quando nome da vista termina em ponto; SEL-1 sem repetição e com inicial maiúscula
var fVistaPonto = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida { VistaId = "vPto", Nome = "Planta Térreo.", Tipo = TipoVistaLegal.Planta })
    }
};
var achVistaPonto = AnaliseProjetoLegal.Executar(fVistaPonto, dadosDoProjetoOk, pelotas, cfgPl).Achados
    .Where(a => a.RegraId == "NIV-1").ToList();
Certo("Textos: nome de vista terminando em ponto não gera ponto duplo na mensagem",
    achVistaPonto.Any(a => a.Mensagem.Contains("Planta Térreo."))
    && achVistaPonto.All(a => !a.Mensagem.Contains("..")));

Certo("SEL-1: começa com maiúscula, sem repetição 'CPF/CNPJ (CPF/CNPJ' e sem número completo",
    char.IsUpper(achSelAchouSelo.Mensagem[0])
    && !achSelAchouSelo.Mensagem.Contains("CPF/CNPJ (CPF/CNPJ")
    && achSelAchouSelo.Mensagem.Contains("CPF/CNPJ no selo (terminado em 44)")
    && !achSelAchouSelo.Mensagem.Contains("111.222.333-44"));

var seloDocAmb = new SeloLido
{
    ElementoId = "sAmb",
    Parametros = new List<ParametroInventario>
    {
        new ParametroInventario { Nome = "Proprietário", Valor = "Fulano Fictício" },
        new ParametroInventario { Nome = "Campo Livre", Valor = "111.222.333-55" }
    }
};
var achSelAmb = AnaliseProjetoLegal.Executar(
    new List<FolhaLida> { new FolhaLida { Numero = "PL-001", Selos = GrupoLido<SeloLido>.ComItens(seloDocAmb) } },
    dadosSemDoc, pelotas, cfgPl).Achados.Single(a => a.RegraId == "SEL-1");
Certo("SEL-1 (titular incerto): começa com maiúscula, sem repetição 'CPF/CNPJ (CPF/CNPJ' e sem número completo",
    achSelAmb.Mensagem.StartsWith("Encontrado CPF/CNPJ (terminado em 55)", StringComparison.Ordinal)
    && !achSelAmb.Mensagem.Contains("CPF/CNPJ (CPF/CNPJ")
    && !achSelAmb.Mensagem.Contains("111.222.333-55"));

// --- Passo 1B (segunda parte): conferência manual + Passeio, Muros, Situação, PER-1 e FOL-6 ---
// A. Conferência manual: marcar, desfazer, mudou desde a última conferência, mesma assinatura em outro dia e em outra ordem
var resConfBase = AnaliseProjetoLegal.Executar(fNivExterna, dadosCom1B, pelotas, cfgPl);
var achConfAlvo = resConfBase.Achados.First(a => a.RegraId == "NIV-1" && a.Mensagem.Contains("1 marca(s) externa(s)"));
var totConfAntes = resConfBase.TotalConferir;
var totOkAntes = resConfBase.TotalOk;

var regsManuais = AnaliseProjetoLegal.MarcarConferenciaManual(null, achConfAlvo, TipoConferenciaManual.JaConferido, "Conferido no projeto fictício", "30/12/2026 10:00");
AnaliseProjetoLegal.AplicarConferenciasManuais(resConfBase, regsManuais);
Certo("Conferência manual: marcar Já conferi move para ConferidosManual sem contar como OK nem pendente",
    achConfAlvo.EstaConferidoManualmente
    && resConfBase.TotalConferidosManual == 1
    && resConfBase.TotalConferir == totConfAntes - 1
    && resConfBase.TotalOk == totOkAntes);

// Não se aplica exige motivo obrigatório; Corrigir não aceita Já conferi
var recusouSemMotivo = false;
try { AnaliseProjetoLegal.MarcarConferenciaManual(regsManuais, achConfAlvo, TipoConferenciaManual.NaoSeAplica, "   ", "30/12/2026"); }
catch (ArgumentException) { recusouSemMotivo = true; }
Certo("Conferência manual: Não se aplica sem motivo é recusado", recusouSemMotivo);

var achCorrigirTeste = resErros.Achados.First(a => a.Situacao == SituacaoAchado.Corrigir);
var recusouJaConferiEmCorrigir = false;
try { AnaliseProjetoLegal.MarcarConferenciaManual(null, achCorrigirTeste, TipoConferenciaManual.JaConferido, "ok", "30/12/2026"); }
catch (InvalidOperationException) { recusouJaConferiEmCorrigir = true; }
Certo("Conferência manual: Corrigir não aceita Já conferi (só Não se aplica)", recusouJaConferiEmCorrigir);

// Desfazer volta o achado para pendente
var regsDesfeitos = AnaliseProjetoLegal.DesfazerConferenciaManual(regsManuais, achConfAlvo.Assinatura);
AnaliseProjetoLegal.AplicarConferenciasManuais(resConfBase, regsDesfeitos);
Certo("Conferência manual: desfazer devolve o cartão para pendente",
    !achConfAlvo.EstaConferidoManualmente
    && !achConfAlvo.MudouDesdeConferencia
    && resConfBase.TotalConferidosManual == 0
    && resConfBase.TotalConferir == totConfAntes);

// Achado que mudou: volta a pendente com MudouDesdeConferencia = true
var fNivExtMudou = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida
            {
                VistaId = "vNE", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
                Ambientes = GrupoLido<AmbienteLido>.ComItens(new AmbienteLido { ElementoId = "sala1", Nome = "Sala", AreaM2 = 20 }),
                Niveis = GrupoLido<NivelAnotadoLido>.ComItens(
                    new NivelAnotadoLido { ElementoId = "spInt", ValorM = 0.35, EhSpotElevation = true, DentroDeAmbiente = true, TipoEmMetros = true },
                    new NivelAnotadoLido { ElementoId = "spExt", ValorM = -0.15, EhSpotElevation = true, DentroDeAmbiente = false, TipoEmMetros = true },
                    new NivelAnotadoLido { ElementoId = "spExtNovo", ValorM = -0.30, EhSpotElevation = true, DentroDeAmbiente = false, TipoEmMetros = true })
            },
            new VistaLida
            {
                VistaId = "vCE", Nome = "Corte AA", Tipo = TipoVistaLegal.Corte,
                Niveis = GrupoLido<NivelAnotadoLido>.ComItens(new NivelAnotadoLido { ElementoId = "scInt", ValorM = 0.35, EhSpotElevation = true, TipoEmMetros = true })
            })
    }
};
var resMudou = AnaliseProjetoLegal.Executar(fNivExtMudou, dadosCom1B, pelotas, cfgPl);
AnaliseProjetoLegal.AplicarConferenciasManuais(resMudou, regsManuais);
var achExtMudou = resMudou.Achados.First(a => a.RegraId == "NIV-1" && a.Mensagem.Contains("2 marca(s) externa(s)"));
Certo("Conferência manual: quando o achado muda, volta a pendente com MudouDesdeConferencia = true",
    !achExtMudou.EstaConferidoManualmente && achExtMudou.MudouDesdeConferencia);

// Mesma assinatura em outro dia (inclusive FOL-11 com data antiga citando DataHoje)
var dDia1 = new DadosProjetoLegal { TipoProjeto = TipoProjetoLegal.Casa, DataHoje = new DateTime(2026, 12, 30), DataEmissaoProjeto = "01/01/2020" };
var dDia2 = new DadosProjetoLegal { TipoProjeto = TipoProjetoLegal.Casa, DataHoje = new DateTime(2027, 1, 15), DataEmissaoProjeto = "01/01/2020" };
var achDia1 = AnaliseProjetoLegal.Executar(fFol11Limpa, dDia1, pelotas, cfgPl).Achados.Single(a => a.RegraId == "FOL-11");
var achDia2 = AnaliseProjetoLegal.Executar(fFol11Limpa, dDia2, pelotas, cfgPl).Achados.Single(a => a.RegraId == "FOL-11");
Certo("Conferência manual: assinatura independe da data de hoje (mesmo em FOL-11 com data antiga)",
    !string.IsNullOrWhiteSpace(achDia1.Assinatura) && achDia1.Assinatura == achDia2.Assinatura);

// Mesma assinatura em outra ordem de leitura
var achOrdA = new AchadoProjetoLegal
{
    RegraId = "ESQ-1", Situacao = SituacaoAchado.Corrigir, Encontrado = "PL-001: P01; PL-002: J01",
    Folhas = new List<string> { "PL-001", "PL-002" },
    Locais = new List<LocalAchado>
    {
        new LocalAchado { Folha = "PL-001", Vista = "Térreo", VistaId = "v1", ElementoId = "e1" },
        new LocalAchado { Folha = "PL-002", Vista = "Superior", VistaId = "v2", ElementoId = "e2" }
    }
};
var achOrdB = new AchadoProjetoLegal
{
    RegraId = "ESQ-1", Situacao = SituacaoAchado.Corrigir, Encontrado = "PL-002: J01; PL-001: P01",
    Folhas = new List<string> { "PL-002", "PL-001" },
    Locais = new List<LocalAchado>
    {
        new LocalAchado { Folha = "PL-002", Vista = "Superior", VistaId = "v2", ElementoId = "e2" },
        new LocalAchado { Folha = "PL-001", Vista = "Térreo", VistaId = "v1", ElementoId = "e1" }
    }
};
Certo("Conferência manual: assinatura independe da ordem de leitura das folhas e elementos",
    AnaliseProjetoLegal.CalcularAssinatura(achOrdA) == AnaliseProjetoLegal.CalcularAssinatura(achOrdB));

// C.1 Passeio (PAS-1 a PAS-5): achado completo (ConferirAMao), faltando itens e grupo não lido
var dadosPasseio = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Casa, DataHoje = dadosOk.DataHoje, DataEmissaoProjeto = "15/12/2026",
    LarguraPasseioM = 2.50, DistanciaEsquinaM = 35.00
};
var fPasseioCompleto = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vPasC", Nome = "Situação", Tipo = TipoVistaLegal.Situacao,
            Textos = GrupoLido<TextoLido>.ComItens(
                new TextoLido { ElementoId = "tp1", Texto = "Passeio em paver com inclinação 1,5 %", PosicaoMm = new PontoMm { X = 100, Y = 100 } },
                new TextoLido { ElementoId = "tp2", Texto = "Rampa de veículos", PosicaoMm = new PontoMm { X = 200, Y = 100 } },
                new TextoLido { ElementoId = "tp3", Texto = "Piso tátil direcional", PosicaoMm = new PontoMm { X = 300, Y = 100 } }),
            Cotas = GrupoLido<CotaLida>.ComItens(
                new CotaLida { ElementoId = "cpLarg", ValorM = 2.50, PosicaoMm = new PontoMm { X = 150, Y = 100 } },
                new CotaLida { ElementoId = "cpTat", ValorM = 0.60, PosicaoMm = new PontoMm { X = 320, Y = 100 } })
        })
    }
};
var achPasComp = AnaliseProjetoLegal.Executar(fPasseioCompleto, dadosPasseio, pelotas, cfgPl).Achados.Single(a => a.RegraId == "PAS-1");
Certo("PAS-1 (Passeio): completo dá ConferirAMao (nunca OK) citando piso, largura igual, inclinação 1% a 2%, rampa e piso tátil",
    achPasComp.Situacao == SituacaoAchado.ConferirAMao
    && achPasComp.Titulo == "Passeio"
    && achPasComp.Mensagem.Contains("paver")
    && achPasComp.Mensagem.Contains("2,50 m")
    && achPasComp.Mensagem.Contains("1,5 %")
    && achPasComp.Mensagem.Contains("1 % a 2 %")
    && achPasComp.Mensagem.Contains("rampa de veículos")
    && achPasComp.Mensagem.Contains("piso tátil direcional")
    && !achPasComp.Mensagem.Contains("Falta:")
    && achPasComp.Locais.Count >= 4);

var fPasseioVazio = new List<FolhaLida>
{
    new FolhaLida { Numero = "PL-001", Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida { VistaId = "vPasV", Nome = "Situação", Tipo = TipoVistaLegal.Situacao }) }
};
var achPasVazio = AnaliseProjetoLegal.Executar(fPasseioVazio, dadosPasseio, pelotas, cfgPl).Achados.Single(a => a.RegraId == "PAS-1");
Certo("PAS-1 (Passeio): sem itens aponta Falta com largura informada, piso, inclinação, rampa e piso tátil",
    achPasVazio.Situacao == SituacaoAchado.ConferirAMao && achPasVazio.Mensagem.Contains("Falta:") && achPasVazio.Mensagem.Contains("2,50 m"));

var fGrupoNaoLido1B = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vNL1B", Nome = "Situação", Tipo = TipoVistaLegal.Situacao,
            Textos = GrupoLido<TextoLido>.NaoLido("erro"),
            Ambientes = GrupoLido<AmbienteLido>.NaoLido("erro")
        }, new VistaLida
        {
            VistaId = "vNL1BP", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
            Ambientes = GrupoLido<AmbienteLido>.NaoLido("erro")
        })
    }
};
var resNL1B = AnaliseProjetoLegal.Executar(fGrupoNaoLido1B, dadosPasseio, pelotas, cfgPl);
Certo("PAS-1, FEC-1, SIT-2 e PER-1: grupo não lido gera ConferirAMao com 'não lido'",
    new[] { "PAS-1", "FEC-1", "SIT-2", "PER-1" }.All(id =>
    {
        var a = resNL1B.Achados.Single(x => x.RegraId == id);
        return a.Situacao == SituacaoAchado.ConferirAMao && a.Encontrado == "não lido";
    }));

// C.2 Muros e fechamentos (FEC-1 a FEC-3): achado com altura e portão, e faltando
var fFecOk = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vFec", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
            Textos = GrupoLido<TextoLido>.ComItens(
                new TextoLido { ElementoId = "tfM1", Texto = "Muro de alvenaria h=2,20 m" },
                new TextoLido { ElementoId = "tfP1", Texto = "Portão basculante de veículos" })
        })
    }
};
var achFecOk = AnaliseProjetoLegal.Executar(fFecOk, dadosDoProjetoOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "FEC-1");
Certo("FEC-1 (Muros e fechamentos): identifica muro, altura escrita, portão e lembra 70 % e 0,80 m (ConferirAMao)",
    achFecOk.Situacao == SituacaoAchado.ConferirAMao
    && achFecOk.Titulo == "Muros e fechamentos"
    && achFecOk.Mensagem.Contains("2,20 m")
    && achFecOk.Mensagem.Contains("70 %")
    && achFecOk.Mensagem.Contains("0,80 m")
    && achFecOk.Locais.Count == 2);

var achFecFalta = AnaliseProjetoLegal.Executar(fPasseioVazio, dadosDoProjetoOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "FEC-1");
Certo("FEC-1 (Muros e fechamentos): sem textos lista o que falta",
    achFecFalta.Situacao == SituacaoAchado.ConferirAMao && achFecFalta.Mensagem.Contains("Falta:"));

// C.3 Situação (SIT-2 a SIT-4): esquina por cota única e por soma de trechos da mesma cadeia
var fSitUnica = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vSitU", Nome = "Situação", Tipo = TipoVistaLegal.Situacao,
            Anotacoes = GrupoLido<TextoLido>.ComItens(new TextoLido { ElementoId = "anN", Texto = "Norte" }),
            Textos = GrupoLido<TextoLido>.ComItens(
                new TextoLido { ElementoId = "tL1", Texto = "Rua Alfa" },
                new TextoLido { ElementoId = "tL2", Texto = "Rua Beta" },
                new TextoLido { ElementoId = "tL3", Texto = "Avenida Gama" }),
            Cotas = GrupoLido<CotaLida>.ComItens(new CotaLida { ElementoId = "cEsqU", ValorM = 35.00 })
        })
    }
};
var achSitUnica = AnaliseProjetoLegal.Executar(fSitUnica, dadosPasseio, pelotas, cfgPl).Achados.Single(a => a.RegraId == "SIT-2");
Certo("SIT-2 (Situação): norte, 3 logradouros e esquina por cota única dá ConferirAMao sem Falta",
    achSitUnica.Situacao == SituacaoAchado.ConferirAMao
    && achSitUnica.Titulo == "Situação"
    && achSitUnica.Mensagem.Contains("norte indicado")
    && achSitUnica.Mensagem.Contains("3 logradouro(s)")
    && achSitUnica.Mensagem.Contains("35,00 m")
    && !achSitUnica.Mensagem.Contains("Falta:"));

var fSitSoma = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vSitS", Nome = "Situação", Tipo = TipoVistaLegal.Situacao,
            Textos = GrupoLido<TextoLido>.ComItens(new TextoLido { ElementoId = "tL1", Texto = "Rua Alfa" }),
            Cotas = GrupoLido<CotaLida>.ComItens(new CotaLida
            {
                ElementoId = "cCad",
                ValoresSegmentosM = new List<double> { 10.00, 12.00, 23.00 },
                ValorTotalM = 45.00,
                TotalSegmentos = 3
            })
        })
    }
};
var achSitSoma = AnaliseProjetoLegal.Executar(fSitSoma, dadosPasseio, pelotas, cfgPl).Achados.Single(a => a.RegraId == "SIT-2");
Certo("SIT-2 (Situação): esquina por soma de trechos da mesma cadeia acha 12+23=35 e pede para escrever o total",
    achSitSoma.Situacao == SituacaoAchado.ConferirAMao
    && achSitSoma.Mensagem.Contains("12,00 + 23,00 = 35,00 m")
    && achSitSoma.Mensagem.Contains("escrever o total da distância até a esquina")
    && achSitSoma.Mensagem.Contains("indicação do norte"));

// C.4 PER-1: áreas permeáveis com m² e revestimento vs sem um dos dois
var fPer1Misto = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vPer1", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
            Ambientes = GrupoLido<AmbienteLido>.ComItens(
                new AmbienteLido { ElementoId = "apOk", Nome = "Jardim / Grama", AreaM2 = 40.0, EhPermeavel = true },
                new AmbienteLido { ElementoId = "apSemRev", Nome = "Área permeável", AreaM2 = 15.0, EhPermeavel = true },
                new AmbienteLido { ElementoId = "apSemM2", Nome = "Canteiro", AreaM2 = 0, EhPermeavel = true })
        })
    }
};
var achPer1 = AnaliseProjetoLegal.Executar(fPer1Misto, dadosDoProjetoOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "PER-1");
Certo("PER-1: identifica completas e aponta áreas sem tipo de revestimento e sem m² (ConferirAMao)",
    achPer1.Situacao == SituacaoAchado.ConferirAMao
    && achPer1.Mensagem.Contains("3 área(s) permeável(is) (1 com m² e tipo de revestimento)")
    && achPer1.Mensagem.Contains("sem tipo de revestimento")
    && achPer1.Mensagem.Contains("sem indicação de m²")
    && achPer1.Locais.Count == 3);

// C.5 FOL-6: conjunto mínimo (OK com os 6, ConferirAMao faltando, capa não conta, não lido)
var fFol6Ok = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida { VistaId = "v1", Nome = "Situação", Tipo = TipoVistaLegal.Situacao },
            new VistaLida { VistaId = "v2", Nome = "Localização", Tipo = TipoVistaLegal.Localizacao },
            new VistaLida { VistaId = "v3", Nome = "Cobertura", Tipo = TipoVistaLegal.Cobertura },
            new VistaLida { VistaId = "v4", Nome = "Térreo", Tipo = TipoVistaLegal.Planta },
            new VistaLida { VistaId = "v5", Nome = "Corte AA", Tipo = TipoVistaLegal.Corte },
            new VistaLida { VistaId = "v6", Nome = "Fachada Frontal", Tipo = TipoVistaLegal.Fachada })
    }
};
Certo("FOL-6: todos os 6 grupos presentes dá Ok",
    AnaliseProjetoLegal.Executar(fFol6Ok, dadosDoProjetoOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "FOL-6").Situacao == SituacaoAchado.Ok);

var fFol6FaltaECapa = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-000", Nome = "Capa",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida { VistaId = "vCap", Nome = "Fachada Capa", Tipo = TipoVistaLegal.Fachada })
    },
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida { VistaId = "vP", Nome = "Térreo", Tipo = TipoVistaLegal.Planta },
            new VistaLida { VistaId = "vC", Nome = "Corte AA", Tipo = TipoVistaLegal.Corte })
    }
};
var achFol6Falta = AnaliseProjetoLegal.Executar(fFol6FaltaECapa, dadosDoProjetoOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "FOL-6");
Certo("FOL-6: capa não conta e faltando grupos dá ConferirAMao listando o que falta",
    achFol6Falta.Situacao == SituacaoAchado.ConferirAMao
    && achFol6Falta.Mensagem.Contains("situação")
    && achFol6Falta.Mensagem.Contains("fachadas"));

var fFol6NL = new List<FolhaLida> { new FolhaLida { Numero = "PL-001", Vistas = GrupoLido<VistaLida>.NaoLido("erro") } };
Certo("FOL-6: vistas não lidas dá ConferirAMao",
    AnaliseProjetoLegal.Executar(fFol6NL, dadosDoProjetoOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "FOL-6").Situacao == SituacaoAchado.ConferirAMao);

// --- Correções pré-teste no Revit: assinatura completa, versão, ilegível, falsos termos, Situação, Passeio, Muros cm e PER-1 com posição ---
// 1. PAS-1: cota 0,60 m aparece nos links; apagar a cota de 0,60 m faz o cartão conferido voltar
Certo("PAS-1: cota de 0,60 m do piso tátil aparece nos links (Locais)",
    achPasComp.Locais.Any(l => l.ElementoId == "cpTat" && l.Descricao.Contains("0,60 m")));

var regsPas = AnaliseProjetoLegal.MarcarConferenciaManual(null, achPasComp, TipoConferenciaManual.JaConferido, "Conferido", "30/12/2026 11:00");
var fPasseioSemTatilCota = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vPasC", Nome = "Situação", Tipo = TipoVistaLegal.Situacao,
            Textos = GrupoLido<TextoLido>.ComItens(
                new TextoLido { ElementoId = "tp1", Texto = "Passeio em paver com inclinação 1,5 %", PosicaoMm = new PontoMm { X = 100, Y = 100 } },
                new TextoLido { ElementoId = "tp2", Texto = "Rampa de veículos", PosicaoMm = new PontoMm { X = 200, Y = 100 } },
                new TextoLido { ElementoId = "tp3", Texto = "Piso tátil direcional", PosicaoMm = new PontoMm { X = 300, Y = 100 } }),
            Cotas = GrupoLido<CotaLida>.ComItens(
                new CotaLida { ElementoId = "cpLarg", ValorM = 2.50, PosicaoMm = new PontoMm { X = 150, Y = 100 } })
        })
    }
};
var resPasSem060 = AnaliseProjetoLegal.Executar(fPasseioSemTatilCota, dadosPasseio, pelotas, cfgPl);
AnaliseProjetoLegal.AplicarConferenciasManuais(resPasSem060, regsPas);
var achPasSem060 = resPasSem060.Achados.Single(a => a.RegraId == "PAS-1");
Certo("Assinatura (PAS-1): apagar a cota de 0,60 m faz o cartão conferido voltar com MudouDesdeConferencia",
    !achPasSem060.EstaConferidoManualmente && achPasSem060.MudouDesdeConferencia);

// 2. PER-1: mudar a área permeável (mesmo mantendo 2/2 completas) faz o cartão conferido voltar
var fPer1Antes = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vP1A", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
            Ambientes = GrupoLido<AmbienteLido>.ComItens(
                new AmbienteLido { ElementoId = "a1", Nome = "Jardim", AreaM2 = 20.0, EhPermeavel = true },
                new AmbienteLido { ElementoId = "a2", Nome = "Grama", AreaM2 = 15.0, EhPermeavel = true })
        })
    }
};
var resPer1Antes = AnaliseProjetoLegal.Executar(fPer1Antes, dadosDoProjetoOk, pelotas, cfgPl);
var achPer1Antes = resPer1Antes.Achados.Single(a => a.RegraId == "PER-1");
var regsPer1 = AnaliseProjetoLegal.MarcarConferenciaManual(null, achPer1Antes, TipoConferenciaManual.JaConferido, "Conferido", "30/12/2026 11:00");

var fPer1Depois = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vP1A", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
            Ambientes = GrupoLido<AmbienteLido>.ComItens(
                new AmbienteLido { ElementoId = "a1", Nome = "Jardim", AreaM2 = 25.0, EhPermeavel = true },
                new AmbienteLido { ElementoId = "a2", Nome = "Grama", AreaM2 = 15.0, EhPermeavel = true })
        })
    }
};
var resPer1Depois = AnaliseProjetoLegal.Executar(fPer1Depois, dadosDoProjetoOk, pelotas, cfgPl);
AnaliseProjetoLegal.AplicarConferenciasManuais(resPer1Depois, regsPer1);
var achPer1Depois = resPer1Depois.Achados.Single(a => a.RegraId == "PER-1");
Certo("Assinatura (PER-1): mudar a área permeável mantendo '2/2 completas' faz o cartão conferido voltar",
    achPer1Antes.Encontrado == achPer1Depois.Encontrado
    && !achPer1Depois.EstaConferidoManualmente
    && achPer1Depois.MudouDesdeConferencia);

// 3. FEC-1: altura em centímetros (h=180cm = 1,80 m) e mudar a altura de um muro faz o cartão conferido voltar
var fFecCm = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vFecCm", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
            Textos = GrupoLido<TextoLido>.ComItens(
                new TextoLido { ElementoId = "mCm1", Texto = "Muro lateral h=180cm" },
                new TextoLido { ElementoId = "pCm1", Texto = "Portão deslizante" })
        })
    }
};
var resFecCm = AnaliseProjetoLegal.Executar(fFecCm, dadosDoProjetoOk, pelotas, cfgPl);
var achFecCm = resFecCm.Achados.Single(a => a.RegraId == "FEC-1");
Certo("FEC-1 (Muros): aceita altura em centímetros ('h=180cm' = 1,80 m)",
    achFecCm.Situacao == SituacaoAchado.ConferirAMao && achFecCm.Mensagem.Contains("1,80 m"));

var regsFec = AnaliseProjetoLegal.MarcarConferenciaManual(null, achFecCm, TipoConferenciaManual.JaConferido, "Conferido", "30/12/2026 11:00");
var fFecCmAlt = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vFecCm", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
            Textos = GrupoLido<TextoLido>.ComItens(
                new TextoLido { ElementoId = "mCm1", Texto = "Muro lateral h=200cm" },
                new TextoLido { ElementoId = "pCm1", Texto = "Portão deslizante" })
        })
    }
};
var resFecCmAlt = AnaliseProjetoLegal.Executar(fFecCmAlt, dadosDoProjetoOk, pelotas, cfgPl);
AnaliseProjetoLegal.AplicarConferenciasManuais(resFecCmAlt, regsFec);
var achFecCmAlt = resFecCmAlt.Achados.Single(a => a.RegraId == "FEC-1");
Certo("Assinatura (FEC-1): mudar a altura do muro faz o cartão conferido voltar",
    achFecCmAlt.Mensagem.Contains("2,00 m")
    && !achFecCmAlt.EstaConferidoManualmente
    && achFecCmAlt.MudouDesdeConferencia);

// 4. Quadro antigo: mudar texto faz o cartão conferido voltar; sem textos identificados, avisa no cartão
var dadosQAntigo1 = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Casa,
    DataHoje = new DateTime(2026, 12, 30),
    Quadro = new QuadroLido
    {
        FoiLido = true, Presente = true, EhDoPlugin = false, QuadroAntigoTextosSoltos = true,
        TextosQuadroAntigo = new List<string> { "QUADRO DE ÁREAS", "Terreno: 300,00 m²", "Total: 120,00 m²" }
    }
};
var achQAnt1 = AnaliseProjetoLegal.Executar(fFol11Limpa, dadosQAntigo1, pelotas, cfgPl).Achados
    .Single(a => a.RegraId == "PER-2, QUA-1, QUA-5, ALT-2");
Certo("Quadro antigo: quando textos são identificados, não exibe aviso de indisponibilidade",
    !achQAnt1.Mensagem.Contains("não percebe mudanças"));

var regsQAnt = AnaliseProjetoLegal.MarcarConferenciaManual(null, achQAnt1, TipoConferenciaManual.JaConferido, "Conferido quadro", "30/12/2026 11:00");
var dadosQAntigo2 = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Casa,
    DataHoje = new DateTime(2026, 12, 30),
    Quadro = new QuadroLido
    {
        FoiLido = true, Presente = true, EhDoPlugin = false, QuadroAntigoTextosSoltos = true,
        TextosQuadroAntigo = new List<string> { "QUADRO DE ÁREAS", "Terreno: 300,00 m²", "Total: 135,00 m²" }
    }
};
var resQAnt2 = AnaliseProjetoLegal.Executar(fFol11Limpa, dadosQAntigo2, pelotas, cfgPl);
AnaliseProjetoLegal.AplicarConferenciasManuais(resQAnt2, regsQAnt);
var achQAnt2 = resQAnt2.Achados.Single(a => a.RegraId == "PER-2, QUA-1, QUA-5, ALT-2");
Certo("Assinatura (Quadro antigo): mudar um texto do quadro antigo faz o cartão conferido voltar",
    !achQAnt2.EstaConferidoManualmente && achQAnt2.MudouDesdeConferencia);

var dadosQAntigoSemTxt = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Casa,
    DataHoje = new DateTime(2026, 12, 30),
    Quadro = new QuadroLido { FoiLido = true, Presente = true, EhDoPlugin = false, QuadroAntigoTextosSoltos = true }
};
var achQAntSemTxt = AnaliseProjetoLegal.Executar(fFol11Limpa, dadosQAntigoSemTxt, pelotas, cfgPl).Achados
    .Single(a => a.RegraId == "PER-2, QUA-1, QUA-5, ALT-2");
Certo("Quadro antigo: sem textos identificados, avisa no cartão que o plugin não percebe mudanças",
    achQAntSemTxt.Mensagem.Contains("não percebe mudanças"));

// 5. Versão anterior de assinatura volta a pendente; registro ilegível não é sobrescrito; serialização não guarda base
var regVersaoAntiga = new List<RegistroConferenciaManual>
{
    new RegistroConferenciaManual
    {
        RegraId = achPasComp.RegraId,
        Assinatura = achPasComp.Assinatura,
        Versao = 1,
        Tipo = TipoConferenciaManual.JaConferido,
        Motivo = "Antigo",
        Data = "29/12/2026"
    }
};
var resVerAntiga = AnaliseProjetoLegal.Executar(fPasseioCompleto, dadosPasseio, pelotas, cfgPl);
AnaliseProjetoLegal.AplicarConferenciasManuais(resVerAntiga, regVersaoAntiga);
var achVerAntiga = resVerAntiga.Achados.Single(a => a.RegraId == "PAS-1");
Certo("Assinatura: marcação de versão anterior volta a pendente com aviso de mudança",
    !achVerAntiga.EstaConferidoManualmente && achVerAntiga.MudouDesdeConferencia);

var jsonGravadoTeste = AnaliseProjetoLegal.SerializarConferenciasManuais(regsPas);
Certo("Assinatura: serialização grava versão e hash, sem gravar BaseAssinatura nem texto do achado",
    jsonGravadoTeste.Contains($"\"Versao\":{AnaliseProjetoLegal.VersaoAssinaturaAtual}")
    && jsonGravadoTeste.Contains(achPasComp.Assinatura)
    && !jsonGravadoTeste.Contains("piso tátil")
    && !jsonGravadoTeste.Contains("BaseAssinatura"));

var leituraCorrompida = AnaliseProjetoLegal.DesserializarConferenciasManuais("{json invalido!!!");
var bloqueouSobrescrita = false;
try { AnaliseProjetoLegal.PrepararGravacaoConferenciasManuais("{json invalido!!!", regsPas); }
catch (InvalidOperationException) { bloqueouSobrescrita = true; }
Certo("Assinatura: registro ilegível sinaliza falha e bloqueia sobrescrita",
    leituraCorrompida.FalhouLeitura
    && !string.IsNullOrWhiteSpace(leituraCorrompida.ErroLeitura)
    && bloqueouSobrescrita);

// 6. Repetir análise sem mudança, em outro dia e em outra ordem de leitura, mantém todos conferidos
var fOrdem1 = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida
            {
                VistaId = "vOrdSit", Nome = "Situação", Tipo = TipoVistaLegal.Situacao,
                Textos = GrupoLido<TextoLido>.ComItens(
                    new TextoLido { ElementoId = "ts1", Texto = "Rua Alfa" },
                    new TextoLido { ElementoId = "ts2", Texto = "Avenida Beta" },
                    new TextoLido { ElementoId = "ts3", Texto = "Passeio em paver e basalto com inclinação 1,5 %", PosicaoMm = new PontoMm { X = 100, Y = 100 } },
                    new TextoLido { ElementoId = "ts4", Texto = "Piso tátil direcional", PosicaoMm = new PontoMm { X = 200, Y = 100 } },
                    new TextoLido { ElementoId = "ts5", Texto = "Muro frontal h=180cm" },
                    new TextoLido { ElementoId = "ts6", Texto = "Muro lateral h=2,20 m" }),
                Cotas = GrupoLido<CotaLida>.ComItens(
                    new CotaLida { ElementoId = "cOrd1", ValorM = 0.60, PosicaoMm = new PontoMm { X = 210, Y = 100 } },
                    new CotaLida { ElementoId = "cOrd2", ValorM = 2.50, PosicaoMm = new PontoMm { X = 110, Y = 100 } })
            },
            new VistaLida
            {
                VistaId = "vOrdPl", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
                Ambientes = GrupoLido<AmbienteLido>.ComItens(
                    new AmbienteLido { ElementoId = "ao1", Nome = "Jardim", AreaM2 = 20.0, EhPermeavel = true },
                    new AmbienteLido { ElementoId = "ao2", Nome = "Canteiro", AreaM2 = 10.0, EhPermeavel = true })
            })
    }
};
var fOrdem2 = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida
            {
                VistaId = "vOrdPl", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
                Ambientes = GrupoLido<AmbienteLido>.ComItens(
                    new AmbienteLido { ElementoId = "ao2", Nome = "Canteiro", AreaM2 = 10.0, EhPermeavel = true },
                    new AmbienteLido { ElementoId = "ao1", Nome = "Jardim", AreaM2 = 20.0, EhPermeavel = true })
            },
            new VistaLida
            {
                VistaId = "vOrdSit", Nome = "Situação", Tipo = TipoVistaLegal.Situacao,
                Textos = GrupoLido<TextoLido>.ComItens(
                    new TextoLido { ElementoId = "ts6", Texto = "Muro lateral h=2,20 m" },
                    new TextoLido { ElementoId = "ts5", Texto = "Muro frontal h=180cm" },
                    new TextoLido { ElementoId = "ts4", Texto = "Piso tátil direcional", PosicaoMm = new PontoMm { X = 200, Y = 100 } },
                    new TextoLido { ElementoId = "ts3", Texto = "Passeio em paver e basalto com inclinação 1,5 %", PosicaoMm = new PontoMm { X = 100, Y = 100 } },
                    new TextoLido { ElementoId = "ts2", Texto = "Avenida Beta" },
                    new TextoLido { ElementoId = "ts1", Texto = "Rua Alfa" }),
                Cotas = GrupoLido<CotaLida>.ComItens(
                    new CotaLida { ElementoId = "cOrd2", ValorM = 2.50, PosicaoMm = new PontoMm { X = 110, Y = 100 } },
                    new CotaLida { ElementoId = "cOrd1", ValorM = 0.60, PosicaoMm = new PontoMm { X = 210, Y = 100 } })
            })
    }
};
var dOrdDia1 = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Casa, DataHoje = new DateTime(2026, 12, 30), DataEmissaoProjeto = "01/01/2020",
    LarguraPasseioM = 2.50, DistanciaEsquinaM = 35.00,
    Quadro = new QuadroLido
    {
        FoiLido = true, Presente = true, EhDoPlugin = false, QuadroAntigoTextosSoltos = true,
        TextosQuadroAntigo = new List<string> { "QUADRO DE ÁREAS", "Terreno: 300,00 m²", "Total: 120,00 m²" }
    }
};
var dOrdDia2 = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Casa, DataHoje = new DateTime(2027, 1, 20), DataEmissaoProjeto = "01/01/2020",
    LarguraPasseioM = 2.50, DistanciaEsquinaM = 35.00,
    Quadro = new QuadroLido
    {
        FoiLido = true, Presente = true, EhDoPlugin = false, QuadroAntigoTextosSoltos = true,
        TextosQuadroAntigo = new List<string> { "Total: 120,00 m²", "Terreno: 300,00 m²", "QUADRO DE ÁREAS" }
    }
};
var resOrd1 = AnaliseProjetoLegal.Executar(fOrdem1, dOrdDia1, pelotas, cfgPl);
var regsOrd = new List<RegistroConferenciaManual>();
foreach (var achOrd in resOrd1.Achados.Where(x => x.Situacao == SituacaoAchado.ConferirAMao))
    regsOrd = AnaliseProjetoLegal.MarcarConferenciaManual(regsOrd, achOrd, TipoConferenciaManual.JaConferido, "ok", "30/12/2026");

var resOrd2 = AnaliseProjetoLegal.Executar(fOrdem2, dOrdDia2, pelotas, cfgPl);
AnaliseProjetoLegal.AplicarConferenciasManuais(resOrd2, regsOrd);
Certo("Assinatura: repetir sem mudança, em outro dia e em outra ordem de leitura, mantém todos conferidos",
    resOrd2.Achados.Where(x => x.Situacao == SituacaoAchado.ConferirAMao).All(x => x.EstaConferidoManualmente && !x.MudouDesdeConferencia));

// 7. Falsos termos: "Pav." ≠ "av."; "terraço" ≠ "terra"; "degradê" ≠ "grade"; plural e abreviação aceitos
var fFalsosTermos = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida
            {
                VistaId = "vFT1", Nome = "Situação", Tipo = TipoVistaLegal.Situacao,
                Textos = GrupoLido<TextoLido>.ComItens(
                    new TextoLido { ElementoId = "ft1", Texto = "Pav. Térreo" },
                    new TextoLido { ElementoId = "ft2", Texto = "Pintura degradê na fachada" })
            },
            new VistaLida
            {
                VistaId = "vFT2", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
                Ambientes = GrupoLido<AmbienteLido>.ComItens(
                    new AmbienteLido { ElementoId = "ft3", Nome = "Terraço permeável", AreaM2 = 18.0, EhPermeavel = true })
            })
    }
};
var resFT = AnaliseProjetoLegal.Executar(fFalsosTermos, dadosDoProjetoOk, pelotas, cfgPl);
var achSitFT = resFT.Achados.Single(a => a.RegraId == "SIT-2");
var achFecFT = resFT.Achados.Single(a => a.RegraId == "FEC-1");
var achPerFT = resFT.Achados.Single(a => a.RegraId == "PER-1");
Certo("Falsos termos: 'Pav.' não é 'av.', 'degradê' não é 'grade' e 'terraço' não é 'terra'",
    achSitFT.Mensagem.Contains("encontrados 0 de 3 logradouros")
    && achFecFT.Mensagem.Contains("Encontrado: nenhum item localizado")
    && achPerFT.Mensagem.Contains("sem tipo de revestimento"));

Certo("Termos palavra inteira: aceita plurais (muros, gradis, portões, pavers) e abreviações com ponto (Av., R.)",
    AnaliseProjetoLegal.ContemTermoPalavraInteira("Muros e gradis frontais com portões", new[] { "muro" }, cfgPl)
    && AnaliseProjetoLegal.ContemTermoPalavraInteira("Gradis metálicos", new[] { "gradil" }, cfgPl)
    && AnaliseProjetoLegal.ContemTermoPalavraInteira("Portões basculantes", new[] { "portao" }, cfgPl)
    && AnaliseProjetoLegal.ContemTermoPalavraInteira("Passeio em pavers", new[] { "paver" }, cfgPl)
    && AnaliseProjetoLegal.ContemTermoPalavraInteira("Av. Central", new[] { "av." }, cfgPl)
    && AnaliseProjetoLegal.ContemTermoPalavraInteira("R. Alfa", new[] { "r." }, cfgPl)
    && !AnaliseProjetoLegal.ContemTermoPalavraInteira("Pav. Superior", new[] { "av." }, cfgPl)
    && !AnaliseProjetoLegal.ContemTermoPalavraInteira("Terraço descoberto", new[] { "terra" }, cfgPl, expandirSinonimos: false)
    && !AnaliseProjetoLegal.ContemTermoPalavraInteira("Efeito degradê", new[] { "grade" }, cfgPl));

// 8. Situação: "Rua Norte" não conta como norte; mesmo logradouro em mais de um texto/vista conta uma vez
var fSitNorteDup = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida
            {
                VistaId = "vSND1", Nome = "Situação", Tipo = TipoVistaLegal.Situacao,
                Textos = GrupoLido<TextoLido>.ComItens(
                    new TextoLido { ElementoId = "sn1", Texto = "Rua Norte" },
                    new TextoLido { ElementoId = "sn2", Texto = "Rua Alfa" })
            },
            new VistaLida
            {
                VistaId = "vSND2", Nome = "Localização", Tipo = TipoVistaLegal.Localizacao,
                Textos = GrupoLido<TextoLido>.ComItens(
                    new TextoLido { ElementoId = "sn3", Texto = "R. Alfa" },
                    new TextoLido { ElementoId = "sn4", Texto = "RUA NORTE" })
            })
    }
};
var achSitNorteDup = AnaliseProjetoLegal.Executar(fSitNorteDup, dadosDoProjetoOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "SIT-2");
Certo("SIT-2: 'Rua Norte' não conta como norte e mesmo logradouro em vários textos/vistas conta uma vez (2 no total)",
    !achSitNorteDup.Mensagem.Contains("norte indicado")
    && achSitNorteDup.Mensagem.Contains("indicação do norte")
    && achSitNorteDup.Mensagem.Contains("2 logradouro(s)"));

// 9. Passeio: piso e inclinação sem citar passeio/calçada ficam em 'Possível, confirme se é do passeio' e continuam em Falta
var fPasSemCitar = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vPSC", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
            Textos = GrupoLido<TextoLido>.ComItens(
                new TextoLido { ElementoId = "psc1", Texto = "Piso em paver no pátio" },
                new TextoLido { ElementoId = "psc2", Texto = "Inclinação 2 %" })
        })
    }
};
var achPasSemCitar = AnaliseProjetoLegal.Executar(fPasSemCitar, dadosDoProjetoOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "PAS-1");
Certo("PAS-1: tipo de piso e inclinação sem citar passeio/calçada vão para 'Possível, confirme se é do passeio' e seguem em Falta",
    achPasSemCitar.Mensagem.Contains("Possível, confirme se é do passeio")
    && achPasSemCitar.Mensagem.Contains("paver")
    && achPasSemCitar.Mensagem.Contains("2 %")
    && achPasSemCitar.Mensagem.Contains("Falta:")
    && achPasSemCitar.Mensagem.Contains("tipo de piso do passeio")
    && achPasSemCitar.Mensagem.Contains("inclinação transversal (1 % a 2 %)"));

// 10. PER-1 com pisos/regiões: só conta texto próximo; longe não conta; sem posição diz que não foi possível relacionar
var fPer1PisosPos = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vPP", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
            PermeavelPisosERegioes = GrupoLido<AreaPermeavelElementoLido>.ComItens(
                new AreaPermeavelElementoLido { ElementoId = "prPerto", AreaM2 = 18.0, PosicaoMm = new PontoMm { X = 1000, Y = 1000 } },
                new AreaPermeavelElementoLido { ElementoId = "prLonge", AreaM2 = 12.0, PosicaoMm = new PontoMm { X = 25000, Y = 25000 } },
                new AreaPermeavelElementoLido { ElementoId = "prSemPos", AreaM2 = 9.0, PosicaoMm = null }),
            Textos = GrupoLido<TextoLido>.ComItens(
                new TextoLido { ElementoId = "tpp1", Texto = "Grama 18,00 m²", PosicaoMm = new PontoMm { X = 1500, Y = 1200 } })
        })
    }
};
var achPer1PisosPos = AnaliseProjetoLegal.Executar(fPer1PisosPos, dadosDoProjetoOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "PER-1");
Certo("PER-1 com pisos/regiões: texto próximo completa 1 área, longe não conta e sem posição avisa que não foi possível relacionar",
    achPer1PisosPos.Situacao == SituacaoAchado.ConferirAMao
    && achPer1PisosPos.Encontrado == "1/3 completas"
    && achPer1PisosPos.Mensagem.Contains("12,00 m²")
    && achPer1PisosPos.Mensagem.Contains("não foi possível relacionar")
    && achPer1PisosPos.Mensagem.Contains("9,00 m²"));

// --- Ajustes pós-teste f6a5b48 (Commit 1) ---
// 1. PAS-1: largura informada só conta em situação, localização e térreo; outro pavimento ignora; indeterminado vira Possível; repetida conta 1 vez mantendo links
var fPasOutroPav = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vSupPas", Nome = "2º Pavimento", NivelNome = "N2", Tipo = TipoVistaLegal.Planta,
            Cotas = GrupoLido<CotaLida>.ComItens(new CotaLida { ElementoId = "cSup250", ValorM = 2.50 })
        })
    }
};
var achPasOutroPav = AnaliseProjetoLegal.Executar(fPasOutroPav, dadosPasseio, pelotas, cfgPl).Achados.Single(a => a.RegraId == "PAS-1");
Certo("PAS-1: cota igual à largura em outro pavimento (2º Pavimento) é ignorada (nem encontrada nem possível)",
    achPasOutroPav.Mensagem.Contains("Falta:")
    && achPasOutroPav.Mensagem.Contains("cota de largura igual à informada (2,50 m)")
    && !achPasOutroPav.Mensagem.Contains("Possível, confirme se é do passeio")
    && !achPasOutroPav.Locais.Any(l => l.ElementoId == "cSup250"));

var fPasIndet = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vIndPas", Nome = "Planta Baixa", Tipo = TipoVistaLegal.Planta,
            Cotas = GrupoLido<CotaLida>.ComItens(new CotaLida { ElementoId = "cInd250", ValorM = 2.50 })
        })
    }
};
var achPasIndet = AnaliseProjetoLegal.Executar(fPasIndet, dadosPasseio, pelotas, cfgPl).Achados.Single(a => a.RegraId == "PAS-1");
Certo("PAS-1: planta sem indicação de térreo mostra largura como 'Possível, confirme se é do passeio' e mantém em Falta",
    achPasIndet.Mensagem.Contains("Possível, confirme se é do passeio: cota de largura (2,50 m)")
    && achPasIndet.Mensagem.Contains("Falta:")
    && achPasIndet.Mensagem.Contains("cota de largura igual à informada (2,50 m)")
    && achPasIndet.Locais.Any(l => l.ElementoId == "cInd250"));

var fPasTerreoRep = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida
            {
                VistaId = "vSitRep", Nome = "Situação", Tipo = TipoVistaLegal.Situacao,
                Cotas = GrupoLido<CotaLida>.ComItens(new CotaLida { ElementoId = "cRep1", ValorM = 2.50 })
            },
            new VistaLida
            {
                VistaId = "vTerRep", Nome = "Planta Térreo", Tipo = TipoVistaLegal.Planta,
                Cotas = GrupoLido<CotaLida>.ComItens(new CotaLida { ElementoId = "cRep2", ValorM = 2.50 })
            })
    }
};
var achPasTerreoRep = AnaliseProjetoLegal.Executar(fPasTerreoRep, dadosPasseio, pelotas, cfgPl).Achados.Single(a => a.RegraId == "PAS-1");
var ocorrenciasLargMsg = System.Text.RegularExpressions.Regex.Matches(achPasTerreoRep.Mensagem, @"cota de largura igual à informada \(2,50 m\)").Count;
Certo("PAS-1: cota igual em situação e térreo conta uma vez na mensagem e mantém os dois links",
    ocorrenciasLargMsg == 1
    && achPasTerreoRep.Locais.Any(l => l.ElementoId == "cRep1")
    && achPasTerreoRep.Locais.Any(l => l.ElementoId == "cRep2"));

// 2. SIT-2: compara rua do Endereço (sem tipo/número/bairro/acento/maiúscula), aceita sem "Rua/Av.", conta sem duplicar, e nova frase "encontrados X de Y logradouros"
var dadosEndFlores = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Casa, DataHoje = dadosOk.DataHoje, DataEmissaoProjeto = "15/12/2026",
    Endereco = "Rua das Flôres, 123 - Centro"
};
var fSitSemPrefixo = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida
            {
                VistaId = "vSitFl1", Nome = "Situação", Tipo = TipoVistaLegal.Situacao,
                Textos = GrupoLido<TextoLido>.ComItens(
                    new TextoLido { ElementoId = "tf1", Texto = "DAS FLORES" },
                    new TextoLido { ElementoId = "tf2", Texto = "Rua Beta" })
            },
            new VistaLida
            {
                VistaId = "vSitFl2", Nome = "Localização", Tipo = TipoVistaLegal.Localizacao,
                Textos = GrupoLido<TextoLido>.ComItens(
                    new TextoLido { ElementoId = "tf3", Texto = "R. das Flores" })
            })
    }
};
var achSitFlores = AnaliseProjetoLegal.Executar(fSitSemPrefixo, dadosEndFlores, pelotas, cfgPl).Achados.Single(a => a.RegraId == "SIT-2");
Certo("SIT-2: aceita rua do endereço sem 'Rua/Av.', conta no total sem duplicar e usa 'encontrados 2 de 3 logradouros'",
    achSitFlores.Mensagem.Contains("2 logradouro(s)")
    && achSitFlores.Mensagem.Contains("encontrados 2 de 3 logradouros")
    && achSitFlores.Mensagem.Contains("rua do endereço do lote")
    && !achSitFlores.Mensagem.Contains("pode estar dentro do DWG"));

var fSitSemRuaLote = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vSitSRL", Nome = "Situação", Tipo = TipoVistaLegal.Situacao,
            Textos = GrupoLido<TextoLido>.ComItens(
                new TextoLido { ElementoId = "tsl1", Texto = "Rua Alfa" },
                new TextoLido { ElementoId = "tsl2", Texto = "Avenida Beta" })
        })
    }
};
var achSitSemRuaLote = AnaliseProjetoLegal.Executar(fSitSemRuaLote, dadosEndFlores, pelotas, cfgPl).Achados.Single(a => a.RegraId == "SIT-2");
Certo("SIT-2: quando falta a rua do lote, avisa que pode estar dentro do DWG",
    achSitSemRuaLote.Mensagem.Contains("a rua do endereço do lote (pode estar dentro do DWG, que o plugin não lê)")
    && achSitSemRuaLote.Mensagem.Contains("encontrados 2 de 3 logradouros"));

// 4. Janela: ocultar linha Encontrado repetitiva e limpar quebras de linha nos links sem alterar assinatura
var achComQuebra = new AchadoProjetoLegal
{
    RegraId = "PAS-1", Situacao = SituacaoAchado.ConferirAMao,
    Mensagem = "Encontrado: tipo de piso (paver). Falta: rampa de veículos.",
    Encontrado = "tipo de piso (paver)",
    Locais = new List<LocalAchado> { new LocalAchado { Folha = "PL-001", Vista = "Situação", ElementoId = "e1", Descricao = "Passeio em paver\r\n" } }
};
var assAntesUi = AnaliseProjetoLegal.CalcularAssinatura(achComQuebra);
var ocultaRep = AnaliseProjetoLegal.DeveOcultarLinhaEncontrado(achComQuebra.Mensagem, achComQuebra.Encontrado);
var mostraNovo = !AnaliseProjetoLegal.DeveOcultarLinhaEncontrado("2 esquadria(s) sem dimensões.", "PL-001: Porta sem código");
var rotuloLimpo = AnaliseProjetoLegal.FormatarRotuloLink("Passeio em paver\r\n1,5%\r");
var assDepoisUi = AnaliseProjetoLegal.CalcularAssinatura(achComQuebra);
Certo("Janela: esconde Encontrado repetitivo, limpa quebras de linha em links e mantém assinatura intacta",
    ocultaRep && mostraNovo && rotuloLimpo == "Passeio em paver 1,5%" && assAntesUi == assDepoisUi);

// --- Último lote do Passo 1B (Commit 2): A a G ---
// A. Recuos e divisas (REC-1..4, BAL-1, JAN-1)
var fRecDiv = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001", Nome = "Planta Baixa",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vRec1", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
            Textos = GrupoLido<TextoLido>.ComItens(
                new TextoLido { ElementoId = "tr1", Texto = "Recuo frontal 4,00 m" },
                new TextoLido { ElementoId = "tr2", Texto = "Sacada em balanço" },
                new TextoLido { ElementoId = "tr3", Texto = "Pergolado de madeira" })
        })
    }
};
var achRecDiv = AnaliseProjetoLegal.Executar(fRecDiv, dadosDoProjetoOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "REC-1");
Certo("A (Recuos e divisas): acha recuo e balanço, avisa pergolado sem 'sem cobertura', lembra 4,00 m e CC 1301 e mantém 2,60/3,00 m",
    achRecDiv.Situacao == SituacaoAchado.ConferirAMao
    && achRecDiv.Titulo == "Recuos e divisas"
    && achRecDiv.Mensagem.Contains("frontal: 4,00 m")
    && achRecDiv.Mensagem.Contains("1/20 da largura da via")
    && !achRecDiv.Mensagem.Contains("L/20")
    && achRecDiv.Mensagem.Contains("pergolado sem indicação de \"sem cobertura\"")
    && achRecDiv.Mensagem.Contains("4,00 m")
    && achRecDiv.Mensagem.Contains("Código Civil 1301")
    && achRecDiv.Mensagem.Contains("2,60 m")
    && achRecDiv.Mensagem.Contains("3,00 m")
    && achRecDiv.Locais.Count == 3);

var fRecPergOk = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001", Nome = "Planta Baixa",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vRec1", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
            Textos = GrupoLido<TextoLido>.ComItens(
                new TextoLido { ElementoId = "tr1", Texto = "Recuo frontal 4,00 m" },
                new TextoLido { ElementoId = "tr3", Texto = "Pergolado sem cobertura" })
        })
    }
};
var regsRec = AnaliseProjetoLegal.MarcarConferenciaManual(null, achRecDiv, TipoConferenciaManual.JaConferido, "ok", "30/12/2026");
var resRecPergOk = AnaliseProjetoLegal.Executar(fRecPergOk, dadosDoProjetoOk, pelotas, cfgPl);
AnaliseProjetoLegal.AplicarConferenciasManuais(resRecPergOk, regsRec);
var achRecPergOk = resRecPergOk.Achados.Single(a => a.RegraId == "REC-1");
Certo("A (Recuos e divisas): pergolado com 'sem cobertura' sai de Falta e assinatura detecta a mudança",
    achRecPergOk.Mensagem.Contains("pergolado indicado como \"sem cobertura\"")
    && !achRecPergOk.Mensagem.Contains("pergolado sem indicação")
    && !achRecPergOk.EstaConferidoManualmente
    && achRecPergOk.MudouDesdeConferencia);

// B. Alturas e proteções (PED-1, GUA-1, SAC-1, PAR-1, ALT-1)
var fAltCasa = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001", Nome = "Planta e Corte",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida
            {
                VistaId = "vAltPl", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
                Ambientes = GrupoLido<AmbienteLido>.ComItens(new AmbienteLido { ElementoId = "amSala", Nome = "Sala", AreaM2 = 20 }),
                ParedesExternas = GrupoLido<ParedeExternaLida>.ComItens(
                    new ParedeExternaLida { ElementoId = "pw1", NomeTipo = "Alvenaria 15cm", EspessuraM = 0.15 },
                    new ParedeExternaLida { ElementoId = "pw2", NomeTipo = "Alvenaria 15cm", EspessuraM = 0.15 },
                    new ParedeExternaLida { ElementoId = "pwMuro", NomeTipo = "Muro lateral 15cm", EspessuraM = 0.15 },
                    new ParedeExternaLida { ElementoId = "pwCort", NomeTipo = "Fachada vidro", EspessuraM = 0.10, EhParedeCortina = true },
                    new ParedeExternaLida { ElementoId = "pwGrossa", NomeTipo = "Alvenaria 25cm", EspessuraM = 0.25 })
            },
            new VistaLida
            {
                VistaId = "vAltCt", Nome = "Corte AA", Tipo = TipoVistaLegal.Corte,
                Cotas = GrupoLido<CotaLida>.ComItens(new CotaLida { ElementoId = "cPd1", ValorM = 2.80 })
            })
    }
};
var achAltCasa = AnaliseProjetoLegal.Executar(fAltCasa, dadosDoProjetoOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "PED-1");
Certo("B (Alturas e proteções em Casa): PED-1 como possível, PAR-1 conta 2 paredes de 0,15 m ignorando muro/cortina, cita CO 102, sem sacada não lista GUA-1/SAC-1 e não inclui ALT-1",
    achAltCasa.Situacao == SituacaoAchado.ConferirAMao
    && achAltCasa.Titulo == "Alturas e proteções"
    && achAltCasa.Mensagem.Contains("Possível:")
    && achAltCasa.Mensagem.Contains("2,80 m")
    && achAltCasa.Mensagem.Contains("2 de 0,15 m (Alvenaria 15cm)")
    && achAltCasa.Mensagem.Contains("laudo técnico")
    && System.Text.RegularExpressions.Regex.Matches(achAltCasa.Mensagem, @"\(recomendação para casa unifamiliar, CO 102\)").Count == 1
    && achAltCasa.Mensagem.EndsWith("PED-1 e PAR-1 (recomendação para casa unifamiliar, CO 102).", StringComparison.Ordinal)
    && !achAltCasa.Mensagem.Contains("GUA-1")
    && !achAltCasa.Mensagem.Contains("SAC-1")
    && !achAltCasa.Mensagem.Contains("ALT-1")
    && !achAltCasa.Locais.Any(l => l.ElementoId == "pwMuro" || l.ElementoId == "pwCort"));

var fAltMultiSac = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001", Nome = "Planta e Corte",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida
            {
                VistaId = "vAM1", Nome = "Tipo", Tipo = TipoVistaLegal.Planta,
                Ambientes = GrupoLido<AmbienteLido>.ComItens(new AmbienteLido { ElementoId = "amSac", Nome = "Sacada", AreaM2 = 6 }),
                Textos = GrupoLido<TextoLido>.ComItens(new TextoLido { ElementoId = "tGua", Texto = "Guarda-corpo h=95cm" })
            },
            new VistaLida
            {
                VistaId = "vAM2", Nome = "Corte AA", Tipo = TipoVistaLegal.Corte,
                Cotas = GrupoLido<CotaLida>.ComItens(new CotaLida { ElementoId = "cAltCt", ValorM = 14.50, EhCotaAltura = true })
            })
    }
};
var dadosMultiAlt = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Multifamiliar, DataHoje = dadosOk.DataHoje, DataEmissaoProjeto = "15/12/2026",
    AlturaEstudoGravadoM = 13.0, AlturaMaximaEstudoGravadoM = 14.95,
    Quadro = new QuadroLido { FoiLido = true, Presente = true, EhDoPlugin = true, Linhas = new List<LinhaQuadroLida> { new LinhaQuadroLida { Chave = "altura.exist", Valor = "14,20 m" } } }
};
var achAltMulti = AnaliseProjetoLegal.Executar(fAltMultiSac, dadosMultiAlt, pelotas, cfgPl).Achados.Single(a => a.RegraId == "PED-1");
Certo("B (Alturas e proteções em Multifamiliar): destaca guarda-corpo 0,95 m < 1,10 m lembrando mureta, lista falta de SAC-1 com sacada e compara ALT-1 com estudo gravado",
    achAltMulti.Situacao == SituacaoAchado.ConferirAMao
    && achAltMulti.Mensagem.Contains("0,95 m")
    && achAltMulti.Mensagem.Contains("mureta")
    && achAltMulti.Mensagem.Contains("SAC-1")
    && achAltMulti.Mensagem.Contains("14,20 m")
    && achAltMulti.Mensagem.Contains("14,95 m")
    && achAltMulti.Mensagem.Contains("ALT-1")
    && !achAltMulti.Mensagem.Contains("CO 102"));

// Assinatura em B: mudar espessura de parede externa faz cartão conferido voltar
var regsAlt = AnaliseProjetoLegal.MarcarConferenciaManual(null, achAltCasa, TipoConferenciaManual.JaConferido, "ok", "30/12/2026");
var fAltCasaMudou = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001", Nome = "Planta e Corte",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida
            {
                VistaId = "vAltPl", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
                Ambientes = GrupoLido<AmbienteLido>.ComItens(new AmbienteLido { ElementoId = "amSala", Nome = "Sala", AreaM2 = 20 }),
                ParedesExternas = GrupoLido<ParedeExternaLida>.ComItens(
                    new ParedeExternaLida { ElementoId = "pw1", NomeTipo = "Alvenaria 18cm", EspessuraM = 0.18 },
                    new ParedeExternaLida { ElementoId = "pw2", NomeTipo = "Alvenaria 15cm", EspessuraM = 0.15 })
            },
            new VistaLida
            {
                VistaId = "vAltCt", Nome = "Corte AA", Tipo = TipoVistaLegal.Corte,
                Cotas = GrupoLido<CotaLida>.ComItens(new CotaLida { ElementoId = "cPd1", ValorM = 2.80 })
            })
    }
};
var resAltMudou = AnaliseProjetoLegal.Executar(fAltCasaMudou, dadosDoProjetoOk, pelotas, cfgPl);
AnaliseProjetoLegal.AplicarConferenciasManuais(resAltMudou, regsAlt);
Certo("B (Assinatura): mudar parede externa faz cartão Alturas e proteções voltar com MudouDesdeConferencia",
    !resAltMudou.Achados.Single(a => a.RegraId == "PED-1").EstaConferidoManualmente
    && resAltMudou.Achados.Single(a => a.RegraId == "PED-1").MudouDesdeConferencia);

// C. Vagas (VAG-1, VAG-3; M e N; não se aplica em Casa)
var fVag1 = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001", Nome = "Planta Térreo",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vVag1", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
            VagasFamilia = GrupoLido<VagaFamiliaLida>.ComItens(
                new VagaFamiliaLida { ElementoId = "vf1", Nome = "Vaga Auto", PosicaoMm = new PontoMm { X = 1000, Y = 1000 } }),
            Cotas = GrupoLido<CotaLida>.ComItens(
                new CotaLida { ElementoId = "cv500", ValorM = 5.00, PosicaoMm = new PontoMm { X = 1500, Y = 1000 } })
        })
    }
};
var achVag1M = AnaliseProjetoLegal.Executar(fVag1, dadosMulti1B, pelotas, cfgPl).Achados.Single(a => a.RegraId == "VAG-1");
Certo("C (Vagas): encontra família de vaga e cota >= 5,00 m próxima, lembra VAG-3 e não aparece em Casa",
    achVag1M.Situacao == SituacaoAchado.ConferirAMao
    && achVag1M.Titulo == "Vagas"
    && achVag1M.Mensagem.Contains("1 família(s) de vaga")
    && achVag1M.Mensagem.Contains("5,00 m")
    && achVag1M.Mensagem.Contains("manobra")
    && achVag1M.Locais.Any(l => l.ElementoId == "vf1")
    && achVag1M.Locais.Any(l => l.ElementoId == "cv500")
    && !AnaliseProjetoLegal.Executar(fVag1, dadosDoProjetoOk, pelotas, cfgPl).Achados.Any(a => a.RegraId == "VAG-1"));

// D. Quadro: unidades e vagas (QUA-2 M, QUA-3 N, QUA-4 só se reforma; quadro antigo absorve)
Certo("D (Quadro unidades): não aparece em Casa sem texto de reforma",
    !AnaliseProjetoLegal.Executar(fVag1, dadosDoProjetoOk, pelotas, cfgPl).Achados.Any(a => a.RegraId == "QUA-2"));

var fReforma = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001", Nome = "Reforma Residencial",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vRef1", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
            Textos = GrupoLido<TextoLido>.ComItens(new TextoLido { ElementoId = "tRef1", Texto = "Área a demolir" })
        })
    }
};
var dadosCasaRefPlugin = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Casa, DataHoje = dadosOk.DataHoje, DataEmissaoProjeto = "15/12/2026",
    Quadro = new QuadroLido
    {
        FoiLido = true, Presente = true, EhDoPlugin = true,
        Linhas = new List<LinhaQuadroLida> { new LinhaQuadroLida { Chave = "ref.exist", Nome = "Existente com Habite-se", Valor = "80,00 m²" } }
    }
};
var achQua4Casa = AnaliseProjetoLegal.Executar(fReforma, dadosCasaRefPlugin, pelotas, cfgPl).Achados.Single(a => a.RegraId == "QUA-2");
Certo("D (Quadro unidades): Casa com texto de reforma/a demolir exibe QUA-4 conferindo quadro do plugin",
    achQua4Casa.Situacao == SituacaoAchado.ConferirAMao
    && achQua4Casa.Titulo == "Quadro: unidades e vagas"
    && achQua4Casa.Mensagem.Contains("QUA-4")
    && achQua4Casa.Mensagem.Contains("existente com Habite-se")
    && achQua4Casa.Mensagem.Contains("a demolir"));

var dadosMultiAntigo = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Multifamiliar, DataHoje = dadosOk.DataHoje, DataEmissaoProjeto = "15/12/2026",
    Quadro = new QuadroLido { FoiLido = true, Presente = true, EhDoPlugin = false, QuadroAntigoTextosSoltos = true, TextosQuadroAntigo = new List<string> { "QUADRO DE ÁREAS" } }
};
var resMultiAntigo = AnaliseProjetoLegal.Executar(fReforma, dadosMultiAntigo, pelotas, cfgPl);
Certo("D (Quadro antigo em Multifamiliar com reforma): junta QUA-2 e QUA-4 no cartão único do quadro antigo sem criar cartão separado",
    resMultiAntigo.Achados.Any(a => a.RegraId == "PER-2, QUA-1, QUA-5, ALT-2, QUA-2, QUA-4")
    && !resMultiAntigo.Achados.Any(a => a.RegraId == "QUA-2"));

// E. Acessibilidade absorvendo ACE-1 (M, N) e SAN-1 (N)
var achAceComSan = AnaliseProjetoLegal.Executar(fAce, dadosCom1B, pelotas, cfgPl).Achados.Single(a => a.RegraId == "ACE-2");
var achAceMultiComAce1 = AnaliseProjetoLegal.Executar(fAce, dadosMulti1B, pelotas, cfgPl).Achados.Single(a => a.RegraId == "ACE-2");
Certo("E (Acessibilidade): absorve ACE-1 em M/N e SAN-1 só em Comercial",
    achAceComSan.Mensagem.Contains("ACE-1")
    && achAceComSan.Mensagem.Contains("SAN-1")
    && achAceMultiComAce1.Mensagem.Contains("ACE-1")
    && !achAceMultiComAce1.Mensagem.Contains("SAN-1"));

// F. Lembretes finais (FOT-1 e ESQ-2 sem fração; recomendação CO 102 em Casa)
var fFoto = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001", Nome = "Situação",
        VinculosNaFolha = GrupoLido<VinculoLido>.ComItens(new VinculoLido { ElementoId = "img1", Tipo = "Imagem", Nome = "foto_fachada.jpg" }),
        TextosNaFolha = GrupoLido<TextoLido>.ComItens(new TextoLido { ElementoId = "tfot1", Texto = "Levantamento fotográfico do entorno" })
    }
};
var achFotCasa = AnaliseProjetoLegal.Executar(fFoto, dadosDoProjetoOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "FOT-1");
Certo("F (Lembretes finais): acha imagem e texto fotográfico, inclui ESQ-2 sem fração e cita CO 102 em Casa",
    achFotCasa.Situacao == SituacaoAchado.ConferirAMao
    && achFotCasa.Titulo == "Lembretes finais"
    && achFotCasa.Mensagem.Contains("1 imagem(ns)")
    && achFotCasa.Mensagem.Contains("1 texto(s) de levantamento fotográfico")
    && achFotCasa.Mensagem.Contains("ESQ-2")
    && achFotCasa.Mensagem.Contains("CO 102")
    && !achFotCasa.Mensagem.Contains("1/6")
    && !achFotCasa.Mensagem.Contains("1/8"));

// G. FOL-3: título/conteúdo do selo vs vistas (ignora capa; sem diferença = NaoSeAplica; campo ausente dito 1 vez)
var fFol3Ok = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-000", Nome = "Capa",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida { VistaId = "vCap3", Nome = "Fachada", Tipo = TipoVistaLegal.Fachada })
    },
    new FolhaLida
    {
        Numero = "PL-001", Nome = "Planta de Situação e Localização",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida { VistaId = "vS3", Nome = "Situação", Tipo = TipoVistaLegal.Situacao },
            new VistaLida { VistaId = "vL3", Nome = "Localização", Tipo = TipoVistaLegal.Localizacao })
    },
    new FolhaLida
    {
        Numero = "PL-002", Nome = "Planta Baixa e Cortes",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida { VistaId = "vP3", Nome = "Térreo", Tipo = TipoVistaLegal.Planta },
            new VistaLida { VistaId = "vC3", Nome = "Corte AA", Tipo = TipoVistaLegal.Corte })
    }
};
Certo("G (FOL-3): sem diferença entre selo e vistas (ignorando capa e 'Planta de Situação') dá NaoSeAplica",
    AnaliseProjetoLegal.Executar(fFol3Ok, dadosDoProjetoOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "FOL-3").Situacao == SituacaoAchado.NaoSeAplica);

var fFol3Dif = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001", Nome = "Planta Baixa",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida { VistaId = "vP3d", Nome = "Térreo", Tipo = TipoVistaLegal.Planta },
            new VistaLida { VistaId = "vC3d", Nome = "Corte AA", Tipo = TipoVistaLegal.Corte })
    },
    new FolhaLida
    {
        Numero = "PL-002", Nome = "Fachadas",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida { VistaId = "vF3d", Nome = "Fachada Frontal", Tipo = TipoVistaLegal.Fachada })
    }
};
var achFol3Dif = AnaliseProjetoLegal.Executar(fFol3Dif, dadosDoProjetoOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "FOL-3");
Certo("G (FOL-3): um único cartão listando só a folha com diferença (PL-001, sem PL-002)",
    achFol3Dif.Situacao == SituacaoAchado.ConferirAMao
    && achFol3Dif.Mensagem.Contains("PL-001")
    && achFol3Dif.Mensagem.Contains("corte")
    && !achFol3Dif.Mensagem.Contains("PL-002"));

var fFol3SemCampo = new List<FolhaLida>
{
    new FolhaLida { Numero = "PL-001", Nome = "", Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida { VistaId = "v1", Nome = "Térreo", Tipo = TipoVistaLegal.Planta }) },
    new FolhaLida { Numero = "PL-002", Nome = "Sem nome", Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida { VistaId = "v2", Nome = "Corte AA", Tipo = TipoVistaLegal.Corte }) }
};
var achFol3SemCampo = AnaliseProjetoLegal.Executar(fFol3SemCampo, dadosDoProjetoOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "FOL-3");
var qtdAvisoCampo = System.Text.RegularExpressions.Regex.Matches(achFol3SemCampo.Mensagem, "Campo de título/conteúdo do selo não encontrado").Count;
Certo("G (FOL-3): campo de conteúdo não encontrado em 2 folhas avisa apenas uma vez",
    achFol3SemCampo.Situacao == SituacaoAchado.ConferirAMao && qtdAvisoCampo == 1);

// Grupos não lidos nos novos cartões (A, B, C, E, F, G)
var fNLNovoLote = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001", Nome = "Planta Baixa",
        VinculosNaFolha = GrupoLido<VinculoLido>.NaoLido("erro"),
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vNL2", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
            Textos = GrupoLido<TextoLido>.NaoLido("erro"),
            ParedesExternas = GrupoLido<ParedeExternaLida>.NaoLido("erro"),
            VagasFamilia = GrupoLido<VagaFamiliaLida>.NaoLido("erro")
        })
    }
};
var resNLNovoLote = AnaliseProjetoLegal.Executar(fNLNovoLote, dadosMulti1B, pelotas, cfgPl);
Certo("Grupos não lidos: novos cartões (REC-1, PED-1, VAG-1, ACE-2, FOT-1) avisam que grupo não foi lido",
    new[] { "REC-1", "PED-1", "VAG-1", "ACE-2", "FOT-1" }.All(id =>
    {
        var a = resNLNovoLote.Achados.Single(x => x.RegraId == id);
        return a.Situacao == SituacaoAchado.ConferirAMao && a.Mensagem.Contains("não lidos");
    }));

// --- Ajustes pós-teste 87bdc3d (Commit 1: itens 1 a 5) ---
// 1. SIT-2: parênteses com nome alternativo vs sem nome de rua (número, lote, quadra), contando uma rua só
var dadosEndPar = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Casa, DataHoje = dadosOk.DataHoje, DataEmissaoProjeto = "15/12/2026",
    Endereco = "Rua das Flores (Beco Azul), 100"
};
var fSitParAmbos = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001", Nome = "Situação",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vSP1", Nome = "Situação", Tipo = TipoVistaLegal.Situacao,
            Textos = GrupoLido<TextoLido>.ComItens(
                new TextoLido { ElementoId = "sp1", Texto = "Rua das Flores" },
                new TextoLido { ElementoId = "sp2", Texto = "Beco Azul" },
                new TextoLido { ElementoId = "sp3", Texto = "Rua Beta" })
        })
    }
};
var achSitParAmbos = AnaliseProjetoLegal.Executar(fSitParAmbos, dadosEndPar, pelotas, cfgPl).Achados.Single(a => a.RegraId == "SIT-2");
Certo("1 (SIT-2): 'Rua das Flores (Beco Azul), 100' aceita ambos os nomes e conta uma rua só (2 logradouros com Rua Beta)",
    achSitParAmbos.Mensagem.Contains("rua do endereço do lote")
    && achSitParAmbos.Mensagem.Contains("2 logradouro(s)")
    && achSitParAmbos.Mensagem.Contains("encontrados 2 de 3 logradouros"));

var fSitParSoAlt = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001", Nome = "Situação",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vSP2", Nome = "Situação", Tipo = TipoVistaLegal.Situacao,
            Textos = GrupoLido<TextoLido>.ComItens(new TextoLido { ElementoId = "spAlt", Texto = "Beco Azul" })
        })
    }
};
Certo("1 (SIT-2): achar só o nome entre parênteses ('Beco Azul') satisfaz a rua do lote",
    AnaliseProjetoLegal.Executar(fSitParSoAlt, dadosEndPar, pelotas, cfgPl).Achados.Single(a => a.RegraId == "SIT-2")
        .Mensagem.Contains("rua do endereço do lote"));

var nucleosIgnorados = AnaliseProjetoLegal.ExtrairNucleosLogradouro("Rua das Flores (lote 5) (quadra B) (100), 200");
Certo("1 (SIT-2): ignora parênteses com número, lote ou quadra",
    nucleosIgnorados.Count == 1 && nucleosIgnorados[0] == "das flores");

// 2. Links: remove "↵" de ResumirTexto só na exibição (no meio vira espaço, no fim some), sem mudar ResumirTexto nem assinatura
var resumidoComSeta = InventarioFolhas.ResumirTexto("Linha 1\r\nLinha 2\r");
var rotuloSemSeta = AnaliseProjetoLegal.FormatarRotuloLink(resumidoComSeta);
Certo("2 (Links): FormatarRotuloLink troca '↵' no meio por espaço e remove no fim, mantendo ResumirTexto intacto",
    resumidoComSeta.Contains("↵") && rotuloSemSeta == "Linha 1 Linha 2");

// 3a, 3b, 3c, 3d. PED-1: sem "balcao", link da sacada, paredes agrupadas por tipo/espessura, revestimento <= 0,08 m separado, 1 link por grupo de parede e por cota distinta em cada corte, ordem dos links e CO 102 uma vez no fim
var fPedBalcao = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001", Nome = "Planta",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vBalc", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
            Ambientes = GrupoLido<AmbienteLido>.ComItens(new AmbienteLido { ElementoId = "aBalc", Nome = "Balcão de atendimento", AreaM2 = 8 })
        })
    }
};
var achPedBalcao = AnaliseProjetoLegal.Executar(fPedBalcao, dadosDoProjetoOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "PED-1");
Certo("3a (PED-1): 'Balcão' não é tratado como sacada e não cobra GUA-1 nem SAC-1",
    !achPedBalcao.Mensagem.Contains("GUA-1") && !achPedBalcao.Mensagem.Contains("SAC-1"));

var fPedCompleto = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001", Nome = "Planta e Corte",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida
            {
                VistaId = "vPcPl", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
                Ambientes = GrupoLido<AmbienteLido>.ComItens(new AmbienteLido { ElementoId = "ambSacLink", Nome = "Sacada frontal", AreaM2 = 6 }),
                ParedesExternas = GrupoLido<ParedeExternaLida>.ComItens(
                    new ParedeExternaLida { ElementoId = "pA1", NomeTipo = "Alvenaria 15", EspessuraM = 0.15 },
                    new ParedeExternaLida { ElementoId = "pA2", NomeTipo = "Alvenaria 15", EspessuraM = 0.15 },
                    new ParedeExternaLida { ElementoId = "pB1", NomeTipo = "Bloco 18", EspessuraM = 0.18 },
                    new ParedeExternaLida { ElementoId = "pRev1", NomeTipo = "Reboco", EspessuraM = 0.03 },
                    new ParedeExternaLida { ElementoId = "pRev2", NomeTipo = "Reboco", EspessuraM = 0.03 })
            },
            new VistaLida
            {
                VistaId = "vPcCt", Nome = "Corte AA", Tipo = TipoVistaLegal.Corte,
                Cotas = GrupoLido<CotaLida>.ComItens(
                    new CotaLida { ElementoId = "cPdA", ValorM = 2.80 },
                    new CotaLida { ElementoId = "cPdB", ValorM = 2.80 },
                    new CotaLida { ElementoId = "cPdC", ValorM = 3.00 })
            })
    }
};
var achPedComp = AnaliseProjetoLegal.Executar(fPedCompleto, dadosDoProjetoOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "PED-1");
Certo("3a/b/c (PED-1): mostra link da sacada, agrupa paredes com tipo, separa revestimento <= 0,08 m, 1 link por grupo de parede e por cota distinta, na ordem sacada -> paredes -> pé-direito",
    achPedComp.Mensagem.Contains("2 de 0,15 m (Alvenaria 15)")
    && achPedComp.Mensagem.Contains("1 de 0,18 m (Bloco 18)")
    && achPedComp.Mensagem.Contains("provável revestimento, não contadas; se o revestimento for modelado separado, somar as camadas")
    && achPedComp.Locais.Count == 6
    && achPedComp.Locais[0].ElementoId == "ambSacLink"
    && achPedComp.Locais[1].Descricao == "2 de 0,15 m (Alvenaria 15)"
    && achPedComp.Locais[2].Descricao == "1 de 0,18 m (Bloco 18)"
    && achPedComp.Locais[3].Descricao.Contains("Reboco")
    && achPedComp.Locais[4].Descricao.Contains("2,80 m (2 cotas)")
    && achPedComp.Locais[5].Descricao.Contains("3,00 m"));

// Assinatura em 3c: apagar uma das cotas de 2,80 m (mantendo o mesmo link) muda a assinatura
var regsPedComp = AnaliseProjetoLegal.MarcarConferenciaManual(null, achPedComp, TipoConferenciaManual.JaConferido, "ok", "30/12/2026");
var fPedMenosUmaCota = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001", Nome = "Planta e Corte",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida
            {
                VistaId = "vPcPl", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
                Ambientes = GrupoLido<AmbienteLido>.ComItens(new AmbienteLido { ElementoId = "ambSacLink", Nome = "Sacada frontal", AreaM2 = 6 }),
                ParedesExternas = GrupoLido<ParedeExternaLida>.ComItens(
                    new ParedeExternaLida { ElementoId = "pA1", NomeTipo = "Alvenaria 15", EspessuraM = 0.15 },
                    new ParedeExternaLida { ElementoId = "pA2", NomeTipo = "Alvenaria 15", EspessuraM = 0.15 },
                    new ParedeExternaLida { ElementoId = "pB1", NomeTipo = "Bloco 18", EspessuraM = 0.18 },
                    new ParedeExternaLida { ElementoId = "pRev1", NomeTipo = "Reboco", EspessuraM = 0.03 },
                    new ParedeExternaLida { ElementoId = "pRev2", NomeTipo = "Reboco", EspessuraM = 0.03 })
            },
            new VistaLida
            {
                VistaId = "vPcCt", Nome = "Corte AA", Tipo = TipoVistaLegal.Corte,
                Cotas = GrupoLido<CotaLida>.ComItens(
                    new CotaLida { ElementoId = "cPdA", ValorM = 2.80 },
                    new CotaLida { ElementoId = "cPdC", ValorM = 3.00 })
            })
    }
};
var resPedMenosCota = AnaliseProjetoLegal.Executar(fPedMenosUmaCota, dadosDoProjetoOk, pelotas, cfgPl);
AnaliseProjetoLegal.AplicarConferenciasManuais(resPedMenosCota, regsPedComp);
Certo("3c (Assinatura PED-1): apagar 1 cota de 2,80 m faz o cartão conferido voltar",
    !resPedMenosCota.Achados.Single(a => a.RegraId == "PED-1").EstaConferidoManualmente
    && resPedMenosCota.Achados.Single(a => a.RegraId == "PED-1").MudouDesdeConferencia);

// 5. Box: só conta como vaga com número ou letra; "Box" de banheiro é ignorado; família de vaga conta sempre; quadro do plugin mantém "box"
var fBoxBanheiro = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001", Nome = "Planta",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vBoxB", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
            Textos = GrupoLido<TextoLido>.ComItens(
                new TextoLido { ElementoId = "tb1", Texto = "Box de vidro" },
                new TextoLido { ElementoId = "tb2", Texto = "Box" })
        })
    }
};
var achBoxBanh = AnaliseProjetoLegal.Executar(fBoxBanheiro, dadosMulti1B, pelotas, cfgPl).Achados.Single(a => a.RegraId == "VAG-1");
Certo("5 (Box): 'Box' e 'Box de vidro' não contam como vaga em VAG-1",
    achBoxBanh.Mensagem.Contains("Encontrado: nenhum item localizado"));

var fBoxVaga = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001", Nome = "Planta",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vBoxV", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
            Textos = GrupoLido<TextoLido>.ComItens(
                new TextoLido { ElementoId = "tbv1", Texto = "Box 12" },
                new TextoLido { ElementoId = "tbv2", Texto = "Box A" }),
            VagasFamilia = GrupoLido<VagaFamiliaLida>.ComItens(new VagaFamiliaLida { ElementoId = "vfBox", Nome = "Box" })
        })
    }
};
var achBoxVaga = AnaliseProjetoLegal.Executar(fBoxVaga, dadosMulti1B, pelotas, cfgPl).Achados.Single(a => a.RegraId == "VAG-1");
var dadosQuadroBox = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Comercial, DataHoje = dadosOk.DataHoje, DataEmissaoProjeto = "15/12/2026",
    Quadro = new QuadroLido { FoiLido = true, Presente = true, EhDoPlugin = true, Linhas = new List<LinhaQuadroLida> { new LinhaQuadroLida { Chave = "vagas", Nome = "Box", Valor = "10" } } }
};
var achQuadroBox = AnaliseProjetoLegal.Executar(fBoxBanheiro, dadosQuadroBox, pelotas, cfgPl).Achados.Single(a => a.RegraId == "QUA-2");
Certo("5 (Box): 'Box 12', 'Box A', família 'Box' e linha 'Box' no quadro do plugin contam como vaga",
    achBoxVaga.Mensagem.Contains("2 vaga(s) em textos")
    && achBoxVaga.Mensagem.Contains("1 família(s) de vaga")
    && achQuadroBox.Mensagem.Contains("vagas no quadro"));

// --- Commit 2: usar melhor o que já é lido (itens 6 a 9) ---
// 6. VAG-1: lê número e medidas (m/cm), comprimento = maior, mesma vaga em 2 vistas conta 1 vez (não repetida), 2 na mesma vista é repetida, faltando na sequência, sem número/medida, contagens separadas e assinatura
var fVagDetalhe = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001", Nome = "Planta Térreo",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida
            {
                VistaId = "vVg1", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
                Textos = GrupoLido<TextoLido>.ComItens(
                    new TextoLido { ElementoId = "tv1", Texto = "Vaga 01 / 5,00x2,50" },
                    new TextoLido { ElementoId = "tv2a", Texto = "Vaga 02 PcD 370x500cm" },
                    new TextoLido { ElementoId = "tv2b", Texto = "Vaga 02 / 5,00x2,50" }, // repetida na mesma vista!
                    new TextoLido { ElementoId = "tv4", Texto = "Box 04 / 2,40x4,70" },   // falta nº 3 e comprimento 4,70 < 5,00!
                    new TextoLido { ElementoId = "tvSn", Texto = "Vaga visitante" }),     // sem número e sem medida
                Ambientes = GrupoLido<AmbienteLido>.ComItens(new AmbienteLido { ElementoId = "aGar", Nome = "Garagem", AreaM2 = 120 }),
                VagasFamilia = GrupoLido<VagaFamiliaLida>.ComItens(new VagaFamiliaLida { ElementoId = "vfDet", Nome = "Vaga Auto" })
            },
            new VistaLida
            {
                VistaId = "vVg2", Nome = "Localização", Tipo = TipoVistaLegal.Localizacao,
                Textos = GrupoLido<TextoLido>.ComItens(
                    new TextoLido { ElementoId = "tv1Outro", Texto = "Vaga 01 / 5,00x2,50" }) // mesma vaga em outra vista: conta 1 vez e não é repetida!
            })
    }
};
var achVagDet = AnaliseProjetoLegal.Executar(fVagDetalhe, dadosMulti1B, pelotas, cfgPl).Achados.Single(a => a.RegraId == "VAG-1");
Certo("6 (VAG-1): total sem duplicar entre vistas, PcD, medidas agrupadas (m/cm), curta < 5 m, repetida só na mesma vista, falta na sequência, sem número/medida e contagens separadas",
    achVagDet.Situacao == SituacaoAchado.ConferirAMao
    && achVagDet.Mensagem.Contains("4 vaga(s) em textos (1 PcD/PNE)")
    && achVagDet.Mensagem.Contains("1 família(s) de vaga")
    && achVagDet.Mensagem.Contains("1 ambiente(s) de estacionamento/garagem")
    && achVagDet.Mensagem.Contains("5,00 × 2,50 m")
    && achVagDet.Mensagem.Contains("5,00 × 3,70 m")
    && achVagDet.Mensagem.Contains("comprimento menor que 5,00 m")
    && achVagDet.Mensagem.Contains("nº 4 (4,70 × 2,40 m)")
    && achVagDet.Mensagem.Contains("números repetidos na mesma vista: 2")
    && !achVagDet.Mensagem.Contains("repetidos na mesma vista: 1")
    && achVagDet.Mensagem.Contains("números faltando na sequência: 3")
    && achVagDet.Mensagem.Contains("1 texto(s) de vaga sem número")
    && achVagDet.Mensagem.Contains("1 vaga(s) sem medida no texto"));

// Assinatura em 6 (VAG-1): corrigir comprimento da vaga 4 faz cartão conferido voltar
var regsVagDet = AnaliseProjetoLegal.MarcarConferenciaManual(null, achVagDet, TipoConferenciaManual.JaConferido, "ok", "30/12/2026");
var fVagDetMudou = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001", Nome = "Planta Térreo",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida
            {
                VistaId = "vVg1", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
                Textos = GrupoLido<TextoLido>.ComItens(
                    new TextoLido { ElementoId = "tv1", Texto = "Vaga 01 / 5,00x2,50" },
                    new TextoLido { ElementoId = "tv2a", Texto = "Vaga 02 PcD 370x500cm" },
                    new TextoLido { ElementoId = "tv2b", Texto = "Vaga 02 / 5,00x2,50" },
                    new TextoLido { ElementoId = "tv4", Texto = "Box 04 / 2,40x5,00" },
                    new TextoLido { ElementoId = "tvSn", Texto = "Vaga visitante" }),
                Ambientes = GrupoLido<AmbienteLido>.ComItens(new AmbienteLido { ElementoId = "aGar", Nome = "Garagem", AreaM2 = 120 }),
                VagasFamilia = GrupoLido<VagaFamiliaLida>.ComItens(new VagaFamiliaLida { ElementoId = "vfDet", Nome = "Vaga Auto" })
            },
            new VistaLida
            {
                VistaId = "vVg2", Nome = "Localização", Tipo = TipoVistaLegal.Localizacao,
                Textos = GrupoLido<TextoLido>.ComItens(new TextoLido { ElementoId = "tv1Outro", Texto = "Vaga 01 / 5,00x2,50" })
            })
    }
};
var resVagMudou = AnaliseProjetoLegal.Executar(fVagDetMudou, dadosMulti1B, pelotas, cfgPl);
AnaliseProjetoLegal.AplicarConferenciasManuais(resVagMudou, regsVagDet);
Certo("6 (Assinatura VAG-1): mudar medida de vaga faz cartão conferido voltar",
    !resVagMudou.Achados.Single(a => a.RegraId == "VAG-1").EstaConferidoManualmente
    && resVagMudou.Achados.Single(a => a.RegraId == "VAG-1").MudouDesdeConferencia);

// 7. VAG-2: sem texto de faixa mas vaga PcD com menor medida >= 3,60 m vira Possível (1,20 m); menor que 3,60 m mantém Falta; assinatura muda
var fVag2Larga = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001", Nome = "Planta",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vV2L", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
            Textos = GrupoLido<TextoLido>.ComItens(
                new TextoLido { ElementoId = "vpcd1", Texto = "Vaga PcD 5,00x3,70", PosicaoMm = new PontoMm { X = 100, Y = 100 } }),
            Cotas = GrupoLido<CotaLida>.ComItens(
                new CotaLida { ElementoId = "cv21", ValorM = 5.00, PosicaoMm = new PontoMm { X = 150, Y = 100 } })
        })
    }
};
var achVag2Larga = AnaliseProjetoLegal.Executar(fVag2Larga, dadosMulti1B, pelotas, cfgPl).Achados.Single(a => a.RegraId == "VAG-2");
Certo("7 (VAG-2): vaga PcD com menor medida >= 3,60 m sem texto de faixa troca Falta por Possível (1,20 m)",
    achVag2Larga.Situacao == SituacaoAchado.ConferirAMao
    && achVag2Larga.Mensagem.Contains("Possível: a largura pode já incluir a faixa de 1,20 m; confirme se ela está desenhada")
    && !achVag2Larga.Mensagem.Contains("Falta: faixa de transição"));

var fVag2Estreita = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001", Nome = "Planta",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vV2L", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
            Textos = GrupoLido<TextoLido>.ComItens(
                new TextoLido { ElementoId = "vpcd1", Texto = "Vaga PcD 5,00x2,50", PosicaoMm = new PontoMm { X = 100, Y = 100 } }),
            Cotas = GrupoLido<CotaLida>.ComItens(
                new CotaLida { ElementoId = "cv21", ValorM = 5.00, PosicaoMm = new PontoMm { X = 150, Y = 100 } })
        })
    }
};
var regsVag2 = AnaliseProjetoLegal.MarcarConferenciaManual(null, achVag2Larga, TipoConferenciaManual.JaConferido, "ok", "30/12/2026");
var resVag2Estreita = AnaliseProjetoLegal.Executar(fVag2Estreita, dadosMulti1B, pelotas, cfgPl);
AnaliseProjetoLegal.AplicarConferenciasManuais(resVag2Estreita, regsVag2);
var achVag2Estreita = resVag2Estreita.Achados.Single(a => a.RegraId == "VAG-2");
Certo("7 (VAG-2 negativo + assinatura): largura 2,50 m < 3,60 m mantém Falta faixa de transição e invalida assinatura",
    achVag2Estreita.Mensagem.Contains("Falta: faixa de transição")
    && !achVag2Estreita.EstaConferidoManualmente
    && achVag2Estreita.MudouDesdeConferencia);

// 8. REC-1: recuos por posição sem repetir iguais, compara só fundos com REC-4 (abaixo/entre/acima; estudo 10 m e R calculado) e Balanço permitido > limite do estudo
var fRecPos = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001", Nome = "Situação",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vRp1", Nome = "Situação", Tipo = TipoVistaLegal.Situacao,
            Textos = GrupoLido<TextoLido>.ComItens(
                new TextoLido { ElementoId = "r1", Texto = "Recuo frontal 4,00 m" },
                new TextoLido { ElementoId = "r2", Texto = "Recuo de frente 4,00 m" }, // igual: não repetir
                new TextoLido { ElementoId = "r3", Texto = "Recuo lateral 1,50 m" },   // lateral < 2,60 não deve disparar REC-4!
                new TextoLido { ElementoId = "r4", Texto = "Recuo de fundos 2,80 m" },
                new TextoLido { ElementoId = "r5", Texto = "Recuo 2,00 m" },
                new TextoLido { ElementoId = "r6", Texto = "Balanço permitido: 1,20 m" })
        })
    }
};
var dadosRecBal = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Multifamiliar, DataHoje = dadosOk.DataHoje, DataEmissaoProjeto = "15/12/2026",
    BalancoMaximoEstudoGravadoM = 0.90
};
var achRecEntre = AnaliseProjetoLegal.Executar(fRecPos, dadosRecBal, pelotas, cfgPl).Achados.Single(a => a.RegraId == "REC-1");
Certo("8 (REC-1): lista recuos por posição sem repetir, lista 'balanço até a divisa' sem avaliar contra BAL-1, e compara só fundos (2,80 m entre 2,60 e 3,00)",
    achRecEntre.Situacao == SituacaoAchado.ConferirAMao
    && achRecEntre.Mensagem.Contains("frontal: 4,00 m; lateral: 1,50 m; fundos: 2,80 m; sem posição: 2,00 m; balanço até a divisa: 1,20 m")
    && achRecEntre.Mensagem.Contains("atende ao art. 124; um analista já pediu 3,00 m")
    && !achRecEntre.Mensagem.Contains("ATENÇÃO: recuo de fundos")
    && !achRecEntre.Mensagem.Contains("acima do limite do estudo")
    && achRecEntre.Mensagem.Contains("limite do estudo 0,90 m"));

// Regime até 10 m: 2,80 m nos fundos fica abaixo do mínimo de 3,00 m
var dadosRecAte10 = new DadosProjetoLegal { TipoProjeto = TipoProjetoLegal.Casa, DataHoje = dadosOk.DataHoje, DataEmissaoProjeto = "15/12/2026", AlturaEstudoGravadoM = 10.0 };
var achRecAte10 = AnaliseProjetoLegal.Executar(fRecPos, dadosRecAte10, pelotas, cfgPl).Achados.Single(a => a.RegraId == "REC-1");
Certo("8 (REC-1 regime 10 m): fundos 2,80 m destacado como abaixo de 3,00 m",
    achRecAte10.Mensagem.Contains("ATENÇÃO: recuo de fundos (2,80 m) abaixo do mínimo de 3,00 m"));

// Estudo 20 m -> R = 4,00 m: fundos 2,80 m fica abaixo de 4,00 m; fundos 3,20 m sem estudo atende aos dois
var dadosRec20 = new DadosProjetoLegal { TipoProjeto = TipoProjetoLegal.Multifamiliar, DataHoje = dadosOk.DataHoje, DataEmissaoProjeto = "15/12/2026", AlturaEstudoGravadoM = 20.0 };
var achRec20 = AnaliseProjetoLegal.Executar(fRecPos, dadosRec20, pelotas, cfgPl).Achados.Single(a => a.RegraId == "REC-1");
Certo("8 (REC-1 estudo 20 m): usa R = 4,00 m no lugar de 2,60 m e destaca fundos 2,80 m abaixo de 4,00 m",
    achRec20.Mensagem.Contains("ATENÇÃO: recuo de fundos (2,80 m) abaixo de 4,00 m"));

var fRecFundos320 = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001", Nome = "Situação",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vRp2", Nome = "Situação", Tipo = TipoVistaLegal.Situacao,
            Textos = GrupoLido<TextoLido>.ComItens(new TextoLido { ElementoId = "rf320", Texto = "Recuo de fundos 3,20 m" })
        })
    }
};
var achRec320 = AnaliseProjetoLegal.Executar(fRecFundos320, dadosDoProjetoOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "REC-1");
var regsRec8 = AnaliseProjetoLegal.MarcarConferenciaManual(null, achRecEntre, TipoConferenciaManual.JaConferido, "ok", "30/12/2026");
var resRecMudou8 = AnaliseProjetoLegal.Executar(fRecFundos320, dadosRecBal, pelotas, cfgPl);
AnaliseProjetoLegal.AplicarConferenciasManuais(resRecMudou8, regsRec8);
Certo("8 (REC-1 >= 3,00 m + assinatura): fundos 3,20 m atende aos dois e mudança invalida assinatura",
    achRec320.Mensagem.Contains("atende aos dois")
    && !resRecMudou8.Achados.Single(a => a.RegraId == "REC-1").EstaConferidoManualmente
    && resRecMudou8.Achados.Single(a => a.RegraId == "REC-1").MudouDesdeConferencia);

// 9. QUA-2/QUA-3 com quadro do plugin: Comercial mantém aviso de quadro sem linhas + "Possível, em outro texto"; Multifamiliar sem campos preenchidos pede para preencher e atualizar o quadro
var fOutrosTextosQuadro = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001", Nome = "Situação",
        TextosNaFolha = GrupoLido<TextoLido>.ComItens(
            new TextoLido { ElementoId = "to1", Texto = "Total: 8 apartamentos e 1 unidade PcD" },
            new TextoLido { ElementoId = "to2", Texto = "Estacionamento: 10 vagas" },
            new TextoLido { ElementoId = "to3", Texto = "4 lojas comerciais" })
    }
};
var dadosMultiQuadroPlugin = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Multifamiliar, DataHoje = dadosOk.DataHoje, DataEmissaoProjeto = "15/12/2026",
    Quadro = new QuadroLido
    {
        FoiLido = true, Presente = true, EhDoPlugin = true,
        Linhas = new List<LinhaQuadroLida> { new LinhaQuadroLida { Chave = "areas.total", Nome = "Total", Valor = "650,00 m²" } }
    }
};
var achQua2Outro = AnaliseProjetoLegal.Executar(fOutrosTextosQuadro, dadosMultiQuadroPlugin, pelotas, cfgPl).Achados.Single(a => a.RegraId == "QUA-2");
Certo("9 (QUA-2 Multifamiliar sem campos preenchidos): pede para preencher e atualizar o quadro e mostra 'Possível, em outro texto' com links",
    achQua2Outro.Situacao == SituacaoAchado.ConferirAMao
    && achQua2Outro.Mensagem.Contains("Preencha na janela do Projeto legal")
    && achQua2Outro.Mensagem.Contains("Atualizar quadro")
    && achQua2Outro.Mensagem.Contains("Possível, em outro texto:")
    && achQua2Outro.Locais.Any(l => l.ElementoId == "to1")
    && achQua2Outro.Locais.Any(l => l.ElementoId == "to2"));

var dadosComQuadroPlugin = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Comercial, DataHoje = dadosOk.DataHoje, DataEmissaoProjeto = "15/12/2026",
    Quadro = dadosMultiQuadroPlugin.Quadro
};
var achQua3Outro = AnaliseProjetoLegal.Executar(fOutrosTextosQuadro, dadosComQuadroPlugin, pelotas, cfgPl).Achados.Single(a => a.RegraId == "QUA-2");
Certo("9 (QUA-3 Comercial com quadro do plugin): continua igual, explicando que o quadro atual não tem linhas e mostrando 'Possível, em outro texto'",
    achQua3Outro.Situacao == SituacaoAchado.ConferirAMao
    && achQua3Outro.Mensagem.Contains("O quadro de áreas atual do plugin ainda não tem linhas de unidades e vagas.")
    && achQua3Outro.Mensagem.Contains("Possível, em outro texto:")
    && achQua3Outro.Locais.Any(l => l.ElementoId == "to3"));

// Assinatura em 9 (QUA-2): mudar texto em outra folha invalida assinatura
var regsQua2 = AnaliseProjetoLegal.MarcarConferenciaManual(null, achQua2Outro, TipoConferenciaManual.JaConferido, "ok", "30/12/2026");
var fOutrosTextosMudou = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001", Nome = "Situação",
        TextosNaFolha = GrupoLido<TextoLido>.ComItens(
            new TextoLido { ElementoId = "to1", Texto = "Total: 10 apartamentos e 1 unidade PcD" },
            new TextoLido { ElementoId = "to2", Texto = "Estacionamento: 10 vagas" })
    }
};
var resQua2Mudou = AnaliseProjetoLegal.Executar(fOutrosTextosMudou, dadosMultiQuadroPlugin, pelotas, cfgPl);
AnaliseProjetoLegal.AplicarConferenciasManuais(resQua2Mudou, regsQua2);
Certo("9 (Assinatura QUA-2): mudar outro texto com unidades/vagas faz cartão conferido voltar",
    !resQua2Mudou.Achados.Single(a => a.RegraId == "QUA-2").EstaConferidoManualmente
    && resQua2Mudou.Achados.Single(a => a.RegraId == "QUA-2").MudouDesdeConferencia);

// --- Unidades, unidades PcD e vagas no quadro de áreas (somente Multifamiliar) ---

// 1. Arredondamento PcD mínimo (3 % arredondado para cima, sem ponto flutuante) + JSON da cidade
Certo("Quadro Multifamiliar (PcD mínimo 3 %): 1->1, 33->1, 34->2, 100->3, 101->4 e 0->0 sem erro de ponto flutuante",
    QuadroAreas.CalcularUnidadesPcdMinimo(0, 3) == 0
    && QuadroAreas.CalcularUnidadesPcdMinimo(1, 3) == 1
    && QuadroAreas.CalcularUnidadesPcdMinimo(33, 3) == 1
    && QuadroAreas.CalcularUnidadesPcdMinimo(34, 3) == 2
    && QuadroAreas.CalcularUnidadesPcdMinimo(100, 3) == 3
    && QuadroAreas.CalcularUnidadesPcdMinimo(101, 3) == 4);

Certo("JSON pelotas.projeto-legal.json: percentual 3 %, fonte 'critério do escritório', conferidoNaLei=false e QUA-2 sem artigo",
    cfgPl.QuadroUnidades.PercentualUnidadesPcdMin == 3
    && cfgPl.QuadroUnidades.FonteUnidadesPcdMin == "critério do escritório"
    && !cfgPl.QuadroUnidades.ConferidoNaLei
    && !cfgPl.Regras.Single(r => r.Id == "QUA-2").Artigo.Contains("CO 34"));

// 2. Validação dos campos inteiros opcionais na janela
var valOk = ResultadoValidacaoProgramaMultifamiliar.Validar("40", "2", "45", "");
var valZero = ResultadoValidacaoProgramaMultifamiliar.Validar("10", "0", "0", "0");
var valNeg = ResultadoValidacaoProgramaMultifamiliar.Validar("-5", "", "-1", "");
var valDec = ResultadoValidacaoProgramaMultifamiliar.Validar("12,5", "1.5", "10", "0,5");
var valPcdMaior = ResultadoValidacaoProgramaMultifamiliar.Validar("10", "11", "8", "9");
var valPcdSemTotal = ResultadoValidacaoProgramaMultifamiliar.Validar("", "1", "", "2");
Certo("Validação campos Multifamiliar: aceita inteiros/vazios/zero e recusa negativo, decimal, PcD maior que total e PcD sem total",
    valOk.Valido && valOk.UnidadesPrivativas == 40 && valOk.UnidadesPcd == 2 && valOk.Vagas == 45 && !valOk.VagasPcd.HasValue
    && valZero.Valido && valZero.UnidadesPcd == 0 && valZero.Vagas == 0 && valZero.VagasPcd == 0
    && !valNeg.Valido && !string.IsNullOrEmpty(valNeg.ErroUnidadesPrivativas) && !string.IsNullOrEmpty(valNeg.ErroVagas)
    && !valDec.Valido && !string.IsNullOrEmpty(valDec.ErroUnidadesPrivativas) && !string.IsNullOrEmpty(valDec.ErroUnidadesPcd) && !string.IsNullOrEmpty(valDec.ErroVagasPcd)
    && !valPcdMaior.Valido && !string.IsNullOrEmpty(valPcdMaior.ErroUnidadesPcd) && !string.IsNullOrEmpty(valPcdMaior.ErroVagasPcd)
    && !valPcdSemTotal.Valido && !string.IsNullOrEmpty(valPcdSemTotal.ErroUnidadesPcd) && !string.IsNullOrEmpty(valPcdSemTotal.ErroVagasPcd));

// 3. Dados antigos salvos (JSON sem os 4 campos novos) continuam abrindo normalmente
var jsonLegadoForm = "{\"TipoProjeto\":1,\"Proprietarios\":\"Fulano Ficticio\",\"Endereco\":\"Rua das Flores\",\"NumeroEndereco\":\"100\"}";
var formLegado = System.Text.Json.JsonSerializer.Deserialize<DadosFormularioProjetoLegal>(jsonLegadoForm);
var formComPrograma = new DadosFormularioProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Multifamiliar,
    Proprietarios = "Fulano Ficticio",
    Endereco = "Rua das Flores",
    NumeroEndereco = "100",
    UnidadesPrivativas = "40",
    UnidadesPcd = "2",
    Vagas = "45",
    VagasPcd = "2"
};
Certo("Compatibilidade com dados antigos: JSON sem campos de unidades/vagas abre com strings vazias e detecta alteração",
    formLegado != null
    && formLegado.TipoProjeto == TipoProjetoLegal.Multifamiliar
    && formLegado.UnidadesPrivativas == ""
    && formLegado.UnidadesPcd == ""
    && formLegado.Vagas == ""
    && formLegado.VagasPcd == ""
    && formComPrograma.TemAlteracaoEmRelacaoA(formLegado)
    && formComPrograma.TemAlteracaoProgramaEmRelacaoA(formLegado));

// 4. Quadro sem dados Multifamiliar (e EV / Casa / Comercial) fica idêntico ao atual
var tabBaseSemProg = QuadroAreas.Montar(medEdificio, entQuadro, limQuadro);
var tabCasaComProg = QuadroAreas.Montar(medEdificio, entQuadro, limQuadro, programa: new DadosProgramaQuadro
{
    EhMultifamiliar = false,
    UnidadesPrivativas = 40,
    UnidadesPcd = 2,
    Vagas = 45,
    VagasPcd = 2
});
var tabMultiVazio = QuadroAreas.Montar(medEdificio, entQuadro, limQuadro, programa: new DadosProgramaQuadro
{
    EhMultifamiliar = true
});
Certo("Quadro sem dados ou não-Multifamiliar fica idêntico ao atual (inclusive EV)",
    tabBaseSemProg.Grupos.Select(g => g.Chave).SequenceEqual(tabCasaComProg.Grupos.Select(g => g.Chave))
    && tabBaseSemProg.TodasLinhas.Select(l => (l.Chave, l.Linha, l.Valor)).SequenceEqual(tabCasaComProg.TodasLinhas.Select(l => (l.Chave, l.Linha, l.Valor)))
    && tabBaseSemProg.TodasLinhas.Select(l => (l.Chave, l.Linha, l.Valor)).SequenceEqual(tabMultiVazio.TodasLinhas.Select(l => (l.Chave, l.Linha, l.Valor)))
    && tabBaseSemProg.Grupos.Last().Chave == "grupo.uso");

// 5. Quadro Multifamiliar: grupos Unidades e Vagas após Uso do solo, PcD vazio como "—", grupo omitido se total vazio, sem artigo
var tabMultiCompleto = QuadroAreas.Montar(medEdificio, entQuadro, limQuadro, programa: new DadosProgramaQuadro
{
    EhMultifamiliar = true,
    UnidadesPrivativas = 34,
    UnidadesPcd = null,
    Vagas = 40,
    VagasPcd = null,
    PercentualUnidadesPcdMin = 3
});
var linMultiC = tabMultiCompleto.TodasLinhas.ToDictionary(l => l.Chave, l => l);
Certo("Quadro Multifamiliar: grupos Unidades e Vagas entram após Uso do solo, PcD vazio vira '—' (nunca '0') e sem artigo",
    tabMultiCompleto.Grupos.Skip(tabMultiCompleto.Grupos.Count - 3).Select(g => g.Nome).SequenceEqual(new[] { "Uso do solo", "Unidades", "Vagas" })
    && linMultiC["unidades.privativas"].Linha == "Privativas" && linMultiC["unidades.privativas"].Valor == "34"
    && linMultiC["unidades.pcd.min"].Linha == "PcD mínimo" && linMultiC["unidades.pcd.min"].Valor == "2"
    && linMultiC["unidades.pcd.exist"].Linha == "PcD existente" && linMultiC["unidades.pcd.exist"].Valor == "—" && linMultiC["unidades.pcd.exist"].NaoMedido
    && linMultiC["vagas.total"].Linha == "Total" && linMultiC["vagas.total"].Valor == "40"
    && linMultiC["vagas.pcd"].Linha == "PcD" && linMultiC["vagas.pcd"].Valor == "—" && linMultiC["vagas.pcd"].NaoMedido
    && !tabMultiCompleto.TodasLinhas.Any(l => l.Valor.Contains("CO ") || l.Valor.Contains("art.")));

var tabSoUnidades = QuadroAreas.Montar(medEdificio, entQuadro, limQuadro, programa: new DadosProgramaQuadro
{
    EhMultifamiliar = true,
    UnidadesPrivativas = 33,
    UnidadesPcd = 0,
    Vagas = null,
    VagasPcd = null
});
Certo("Quadro Multifamiliar: só desenha grupo com total preenchido e respeita PcD=0 quando digitado explicitamente",
    tabSoUnidades.Grupos.Any(g => g.Chave == "grupo.unidades")
    && !tabSoUnidades.Grupos.Any(g => g.Chave == "grupo.vagas")
    && tabSoUnidades.TodasLinhas.Single(l => l.Chave == "unidades.pcd.min").Valor == "1"
    && tabSoUnidades.TodasLinhas.Single(l => l.Chave == "unidades.pcd.exist").Valor == "0");

// 6. Valores editados à mão mantidos ao adicionar os novos grupos no quadro existente
var tabMultiComManuais = QuadroAreas.Montar(
    medEdificio,
    entSemMicro,
    limQuadro,
    nomesPersonalizados: new Dictionary<string, string> { ["unidades.privativas"] = "Apartamentos" },
    valoresManuais: new Dictionary<string, string>
    {
        ["terreno.microrregiao"] = "ZZ.9.9",
        ["vagas.pcd"] = "1 (manual)"
    },
    programa: new DadosProgramaQuadro
    {
        EhMultifamiliar = true,
        UnidadesPrivativas = 34,
        UnidadesPcd = 2,
        Vagas = 40,
        VagasPcd = null
    }).TodasLinhas.ToDictionary(l => l.Chave, l => l);
Certo("Atualizar quadro com Unidades/Vagas mantém nomes personalizados e valores editados à mão em itens '—'",
    tabMultiComManuais["terreno.microrregiao"].Valor == "ZZ.9.9"
    && tabMultiComManuais["unidades.privativas"].Linha == "Apartamentos"
    && tabMultiComManuais["vagas.pcd"].Valor == "1 (manual)" && tabMultiComManuais["vagas.pcd"].NaoMedido);

// 7. Análise QUA-2 com quadro do plugin (5 estados + sem comparar unidades com desenho + assinatura)
List<LinhaQuadroLida> LinhasQuadroMulti(string uPriv, string uPcdMin, string uPcdExist, string vTot, string vPcd)
{
    var l = new List<LinhaQuadroLida> { new LinhaQuadroLida { Chave = "areas.total", Nome = "Total", Valor = "1.200,00 m²" } };
    if (uPriv != null) l.Add(new LinhaQuadroLida { Chave = "unidades.privativas", Nome = "Unidades — Privativas", Valor = uPriv });
    if (uPcdMin != null) l.Add(new LinhaQuadroLida { Chave = "unidades.pcd.min", Nome = "Unidades — PcD mínimo", Valor = uPcdMin });
    if (uPcdExist != null) l.Add(new LinhaQuadroLida { Chave = "unidades.pcd.exist", Nome = "Unidades — PcD existente", Valor = uPcdExist });
    if (vTot != null) l.Add(new LinhaQuadroLida { Chave = "vagas.total", Nome = "Vagas — Total", Valor = vTot });
    if (vPcd != null) l.Add(new LinhaQuadroLida { Chave = "vagas.pcd", Nome = "Vagas — PcD", Valor = vPcd });
    return l;
}

var fMultiPlantas10Vagas = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-002", Nome = "Plantas",
        Vistas = GrupoLido<VistaLida>.ComItens(
            new VistaLida
            {
                VistaId = "vTerreoQ2", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
                Textos = GrupoLido<TextoLido>.ComItens(
                    Enumerable.Range(1, 10).Select(i => new TextoLido { ElementoId = $"vg{i}", Texto = $"Vaga {i:00} / 5,00x2,50" }).ToArray())
            },
            new VistaLida
            {
                VistaId = "vTipoQ2", Nome = "Pavimento tipo", Tipo = TipoVistaLegal.Planta,
                // Só 4 apartamentos desenhados no pavimento tipo (prédio tem 34 unidades no total): QUA-2 NÃO deve comparar unidades com desenho!
                Ambientes = GrupoLido<AmbienteLido>.ComItens(
                    new AmbienteLido { ElementoId = "ap1", Nome = "Apartamento 101", AreaM2 = 55 },
                    new AmbienteLido { ElementoId = "ap2", Nome = "Apartamento 102", AreaM2 = 55 },
                    new AmbienteLido { ElementoId = "ap3", Nome = "Apartamento 103", AreaM2 = 55 },
                    new AmbienteLido { ElementoId = "ap4", Nome = "Apartamento 104", AreaM2 = 55 })
            })
    }
};

// 7a. Tudo coerente -> OK (mostrando valores e sem comparar unidades com o desenho)
var dadosQua2Ok = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Multifamiliar,
    DataHoje = dadosOk.DataHoje,
    DataEmissaoProjeto = "15/12/2026",
    UnidadesPrivativas = 34,
    UnidadesPcd = 2,
    Vagas = 10,
    VagasPcd = 1,
    Quadro = new QuadroLido { FoiLido = true, Presente = true, EhDoPlugin = true, Linhas = LinhasQuadroMulti("34", "2", "2", "10", "1") }
};
var achQua2Ok = AnaliseProjetoLegal.Executar(fMultiPlantas10Vagas, dadosQua2Ok, pelotas, cfgPl).Achados.Single(a => a.RegraId == "QUA-2");
Certo("QUA-2 (tudo coerente): dá OK mostrando valores, sem comparar unidades com desenho e sem citar artigo",
    achQua2Ok.Situacao == SituacaoAchado.Ok
    && achQua2Ok.Mensagem.Contains("34 unidades privativas")
    && achQua2Ok.Mensagem.Contains("10 vagas")
    && !achQua2Ok.Mensagem.Contains("CO 34")
    && !achQua2Ok.Artigo.Contains("CO 34"));

// 7b. Quadro diferente dos dados salvos -> Corrigir com os dois valores e pedido de atualizar o quadro
var dadosQua2DiffQuadro = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Multifamiliar,
    DataHoje = dadosOk.DataHoje,
    DataEmissaoProjeto = "15/12/2026",
    UnidadesPrivativas = 34,
    UnidadesPcd = 2,
    Vagas = 10,
    VagasPcd = 1,
    Quadro = new QuadroLido { FoiLido = true, Presente = true, EhDoPlugin = true, Linhas = LinhasQuadroMulti("30", "1", "2", "10", "1") }
};
var achQua2Diff = AnaliseProjetoLegal.Executar(fMultiPlantas10Vagas, dadosQua2DiffQuadro, pelotas, cfgPl).Achados.Single(a => a.RegraId == "QUA-2");
Certo("QUA-2 (quadro diferente dos dados salvos): dá Corrigir com os dois valores e pede para atualizar o quadro",
    achQua2Diff.Situacao == SituacaoAchado.Corrigir
    && achQua2Diff.Mensagem.Contains("34")
    && achQua2Diff.Mensagem.Contains("30")
    && achQua2Diff.Mensagem.Contains("Atualizar quadro"));

// 7c. Unidades PcD abaixo do mínimo -> Conferir à mão, critério do escritório, confirmar com prefeitura, sem artigo
var dadosQua2PcdBaixo = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Multifamiliar,
    DataHoje = dadosOk.DataHoje,
    DataEmissaoProjeto = "15/12/2026",
    UnidadesPrivativas = 34,
    UnidadesPcd = 1,
    Vagas = 10,
    VagasPcd = 1,
    Quadro = new QuadroLido { FoiLido = true, Presente = true, EhDoPlugin = true, Linhas = LinhasQuadroMulti("34", "2", "1", "10", "1") }
};
var achQua2PcdBaixo = AnaliseProjetoLegal.Executar(fMultiPlantas10Vagas, dadosQua2PcdBaixo, pelotas, cfgPl).Achados.Single(a => a.RegraId == "QUA-2");
Certo("QUA-2 (Unidades PcD abaixo do mínimo): Conferir à mão citando critério do escritório e prefeitura, sem artigo",
    achQua2PcdBaixo.Situacao == SituacaoAchado.ConferirAMao
    && achQua2PcdBaixo.Mensagem.Contains("critério do escritório")
    && achQua2PcdBaixo.Mensagem.Contains("prefeitura")
    && !achQua2PcdBaixo.Mensagem.Contains("CO 34")
    && !achQua2PcdBaixo.Mensagem.Contains("art."));

// 7d. Vagas diferentes das contadas nas plantas (VAG-1) -> Conferir à mão com os dois números
var dadosQua2VagasDiff = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Multifamiliar,
    DataHoje = dadosOk.DataHoje,
    DataEmissaoProjeto = "15/12/2026",
    UnidadesPrivativas = 34,
    UnidadesPcd = 2,
    Vagas = 12,
    VagasPcd = 1,
    Quadro = new QuadroLido { FoiLido = true, Presente = true, EhDoPlugin = true, Linhas = LinhasQuadroMulti("34", "2", "2", "12", "1") }
};
var achQua2VagasDiff = AnaliseProjetoLegal.Executar(fMultiPlantas10Vagas, dadosQua2VagasDiff, pelotas, cfgPl).Achados.Single(a => a.RegraId == "QUA-2");
Certo("QUA-2 (vagas diferentes das contadas nas plantas VAG-1): Conferir à mão com os dois números",
    achQua2VagasDiff.Situacao == SituacaoAchado.ConferirAMao
    && achQua2VagasDiff.Mensagem.Contains("12")
    && achQua2VagasDiff.Mensagem.Contains("10")
    && achQua2VagasDiff.Mensagem.Contains("VAG-1"));

// 7e. Assinatura da conferência manual em QUA-2: estável sem mudança e invalida ao mudar valores salvos/quadro/plantas
var regsQua2Pcd = AnaliseProjetoLegal.MarcarConferenciaManual(null, achQua2PcdBaixo, TipoConferenciaManual.JaConferido, "prefeitura aceitou 1", "30/12/2026");
var resQua2Mesmo = AnaliseProjetoLegal.Executar(fMultiPlantas10Vagas, dadosQua2PcdBaixo, pelotas, cfgPl);
AnaliseProjetoLegal.AplicarConferenciasManuais(resQua2Mesmo, regsQua2Pcd);
var dadosQua2PcdMudou = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Multifamiliar,
    DataHoje = dadosOk.DataHoje,
    DataEmissaoProjeto = "15/12/2026",
    UnidadesPrivativas = 35,
    UnidadesPcd = 1,
    Vagas = 10,
    VagasPcd = 1,
    Quadro = new QuadroLido { FoiLido = true, Presente = true, EhDoPlugin = true, Linhas = LinhasQuadroMulti("35", "2", "1", "10", "1") }
};
var resQua2PcdMudou = AnaliseProjetoLegal.Executar(fMultiPlantas10Vagas, dadosQua2PcdMudou, pelotas, cfgPl);
AnaliseProjetoLegal.AplicarConferenciasManuais(resQua2PcdMudou, regsQua2Pcd);
Certo("QUA-2 (assinatura): mantém conferido sem mudança e volta a pendente ao mudar unidades/quadro",
    resQua2Mesmo.Achados.Single(a => a.RegraId == "QUA-2").EstaConferidoManualmente
    && !resQua2PcdMudou.Achados.Single(a => a.RegraId == "QUA-2").EstaConferidoManualmente
    && resQua2PcdMudou.Achados.Single(a => a.RegraId == "QUA-2").MudouDesdeConferencia);

// --- Correções da revisão (4 casos) ---

// Caso 1: VAG-1 e QUA-2 não contam textos genéricos ("GARAGEM", "Estacionamento", "Acesso à garagem", "Vagas de estacionamento", "40 vagas")
var textosDezVagasMaisGenericos = Enumerable.Range(1, 10)
    .Select(i => new TextoLido { ElementoId = $"vg10_{i}", Texto = $"Vaga {i:00} / 5,00x2,50" })
    .Concat(new[]
    {
        new TextoLido { ElementoId = "gen1", Texto = "GARAGEM" },
        new TextoLido { ElementoId = "gen2", Texto = "Estacionamento" },
        new TextoLido { ElementoId = "gen3", Texto = "Acesso à garagem" },
        new TextoLido { ElementoId = "gen4", Texto = "Vagas de estacionamento" },
        new TextoLido { ElementoId = "gen5", Texto = "40 vagas" }
    })
    .ToArray();

var fVag10MaisGaragem = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-002", Nome = "Planta Garagem",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vGarRev", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
            Textos = GrupoLido<TextoLido>.ComItens(textosDezVagasMaisGenericos)
        })
    }
};
var resVag10Gar = AnaliseProjetoLegal.Executar(fVag10MaisGaragem, dadosQua2Ok, pelotas, cfgPl);
var achVag10Gar = resVag10Gar.Achados.Single(a => a.RegraId == "VAG-1");
var achQua2Gar = resVag10Gar.Achados.Single(a => a.RegraId == "QUA-2");
Certo("Revisão 1 (VAG-1 e QUA-2): 10 vagas + textos genéricos contam 10 (não 11), sem 'sem número'/'sem medida', com indicação de garagem e link",
    achVag10Gar.Mensagem.Contains("10 vaga(s) em textos")
    && !achVag10Gar.Mensagem.Contains("11 vaga(s)")
    && !achVag10Gar.Mensagem.Contains("sem número")
    && !achVag10Gar.Mensagem.Contains("sem medida")
    && achVag10Gar.Mensagem.Contains("5 indicação(ões) de garagem/estacionamento em textos")
    && achVag10Gar.Locais.Any(l => l.ElementoId == "gen1")
    && achQua2Gar.Situacao == SituacaoAchado.Ok
    && achQua2Gar.Mensagem.Contains("coerente (10)"));

var fVagQualif = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-002", Nome = "Planta",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vQual", Nome = "Térreo", Tipo = TipoVistaLegal.Planta,
            Textos = GrupoLido<TextoLido>.ComItens(
                new TextoLido { ElementoId = "vq1", Texto = "Vaga PcD" },
                new TextoLido { ElementoId = "vq2", Texto = "Vaga visitante" },
                new TextoLido { ElementoId = "vq3", Texto = "Vaga 5,00x2,50" },
                new TextoLido { ElementoId = "vq4", Texto = "Box A" })
        })
    }
};
var achVagQualif = AnaliseProjetoLegal.Executar(fVagQualif, dadosMulti1B, pelotas, cfgPl).Achados.Single(a => a.RegraId == "VAG-1");
Certo("Revisão 1 (VAG-1): 'Vaga PcD', 'Vaga visitante', 'Vaga 5,00x2,50' e 'Box A' contam como vaga",
    achVagQualif.Mensagem.Contains("4 vaga(s) em textos (1 PcD/PNE)"));

// Caso 2: REC-1 conta com "/" e "="; conta sem resultado não vira medida; "Recuo lateral 2,60 m / Fundos 3,00 m" separa por posição
var fRecConta = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001", Nome = "Situação",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vRcConta", Nome = "Situação", Tipo = TipoVistaLegal.Situacao,
            Textos = GrupoLido<TextoLido>.ComItens(
                new TextoLido { ElementoId = "rc1", Texto = "Recuo de fundos (0,4 x 13,00 / 2) = 2,60 m" })
        })
    }
};
var achRecConta = AnaliseProjetoLegal.Executar(fRecConta, dadosDoProjetoOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "REC-1");
Certo("Revisão 2 (REC-1 conta com / e =): lê somente 2,60 m (não 0,40 nem 13,00)",
    achRecConta.Mensagem.Contains("fundos: 2,60 m")
    && !achRecConta.Mensagem.Contains("0,40 m")
    && !achRecConta.Mensagem.Contains("13,00 m"));

var fRecContaSemRes = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001", Nome = "Situação",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vRcSemRes", Nome = "Situação", Tipo = TipoVistaLegal.Situacao,
            Textos = GrupoLido<TextoLido>.ComItens(
                new TextoLido { ElementoId = "rc2", Texto = "Recuo de fundos (0,4 x 13,00 / 2)" },
                new TextoLido { ElementoId = "rc3", Texto = "Recuo de fundos = 0,4 x 13,00 / 2" })
        })
    }
};
var achRecSemRes = AnaliseProjetoLegal.Executar(fRecContaSemRes, dadosDoProjetoOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "REC-1");
Certo("Revisão 2 (REC-1 conta sem resultado): conta sem resultado não vira medida",
    !achRecSemRes.Mensagem.Contains("recuos escritos")
    && !achRecSemRes.Mensagem.Contains("0,40 m")
    && !achRecSemRes.Mensagem.Contains("13,00 m"));

var fRecBarraPos = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001", Nome = "Situação",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vRcBarra", Nome = "Situação", Tipo = TipoVistaLegal.Situacao,
            Textos = GrupoLido<TextoLido>.ComItens(
                new TextoLido { ElementoId = "rc4", Texto = "Recuo lateral 2,60 m / Fundos 3,00 m" })
        })
    }
};
var achRecBarraPos = AnaliseProjetoLegal.Executar(fRecBarraPos, dadosDoProjetoOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "REC-1");
Certo("Revisão 2 (REC-1 barra entre posições): 'Recuo lateral 2,60 m / Fundos 3,00 m' separa em lateral 2,60 m e fundos 3,00 m",
    achRecBarraPos.Mensagem.Contains("lateral: 2,60 m; fundos: 3,00 m"));

// Caso 3: REC-1 linha seguinte herda posição; "Balanço permitido: 0,00 m" aceita zero só nesse caso
var fRecMultilinhaEZero = new List<FolhaLida>
{
    new FolhaLida
    {
        Numero = "PL-001", Nome = "Situação",
        Vistas = GrupoLido<VistaLida>.ComItens(new VistaLida
        {
            VistaId = "vRcMl", Nome = "Situação", Tipo = TipoVistaLegal.Situacao,
            Textos = GrupoLido<TextoLido>.ComItens(
                new TextoLido { ElementoId = "rml1", Texto = "Recuo de fundos\n3,00 m" },
                new TextoLido { ElementoId = "rml2", Texto = "Recuo lateral\n(0,4 x 13,00 / 2) = 2,60 m" },
                new TextoLido { ElementoId = "rml3", Texto = "Recuo frontal 0,00 m" },
                new TextoLido { ElementoId = "rml4", Texto = "Balanço permitido: 0,00 m" })
        })
    }
};
var achRecMlZero = AnaliseProjetoLegal.Executar(fRecMultilinhaEZero, dadosDoProjetoOk, pelotas, cfgPl).Achados.Single(a => a.RegraId == "REC-1");
Certo("Revisão 3 (REC-1): linha só com medida/conta herda posição, 'Balanço permitido: 0,00 m' aparece e zero não entra em recuo comum",
    achRecMlZero.Mensagem.Contains("lateral: 2,60 m; fundos: 3,00 m; balanço até a divisa: 0,00 m")
    && !achRecMlZero.Mensagem.Contains("frontal: 0,00 m"));

// Caso 4: QUA-2 com PcD vazio na janela e valor digitado à mão no quadro -> ConferirAMao; divergência entre dois valores preenchidos -> Corrigir
var dadosQua2UnidPcdManual = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Multifamiliar,
    DataHoje = dadosOk.DataHoje,
    DataEmissaoProjeto = "15/12/2026",
    UnidadesPrivativas = 34,
    UnidadesPcd = null,
    Vagas = 10,
    VagasPcd = 1,
    Quadro = new QuadroLido { FoiLido = true, Presente = true, EhDoPlugin = true, Linhas = LinhasQuadroMulti("34", "2", "1", "10", "1") }
};
var achQua2UnidPcdMan = AnaliseProjetoLegal.Executar(fMultiPlantas10Vagas, dadosQua2UnidPcdManual, pelotas, cfgPl).Achados.Single(a => a.RegraId == "QUA-2");
Certo("Revisão 4 (QUA-2 unidades PcD manual): PcD vazio na janela e '1' no quadro dá ConferirAMao orientando preencher e salvar",
    achQua2UnidPcdMan.Situacao == SituacaoAchado.ConferirAMao
    && achQua2UnidPcdMan.Mensagem.Contains("PcD foi escrito à mão no quadro (1), mas está vazio na janela. Preencha o campo na janela e salve."));

var dadosQua2VagPcdManual = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Multifamiliar,
    DataHoje = dadosOk.DataHoje,
    DataEmissaoProjeto = "15/12/2026",
    UnidadesPrivativas = 34,
    UnidadesPcd = 2,
    Vagas = 10,
    VagasPcd = null,
    Quadro = new QuadroLido { FoiLido = true, Presente = true, EhDoPlugin = true, Linhas = LinhasQuadroMulti("34", "2", "2", "10", "1") }
};
var achQua2VagPcdMan = AnaliseProjetoLegal.Executar(fMultiPlantas10Vagas, dadosQua2VagPcdManual, pelotas, cfgPl).Achados.Single(a => a.RegraId == "QUA-2");
Certo("Revisão 4 (QUA-2 vagas PcD manual): Vagas PcD vazio na janela e '1' no quadro dá ConferirAMao orientando preencher e salvar",
    achQua2VagPcdMan.Situacao == SituacaoAchado.ConferirAMao
    && achQua2VagPcdMan.Mensagem.Contains("PcD foi escrito à mão no quadro (1), mas está vazio na janela. Preencha o campo na janela e salve."));

var dadosQua2PcdDivergPreenchido = new DadosProjetoLegal
{
    TipoProjeto = TipoProjetoLegal.Multifamiliar,
    DataHoje = dadosOk.DataHoje,
    DataEmissaoProjeto = "15/12/2026",
    UnidadesPrivativas = 34,
    UnidadesPcd = 2,
    Vagas = 10,
    VagasPcd = 2,
    Quadro = new QuadroLido { FoiLido = true, Presente = true, EhDoPlugin = true, Linhas = LinhasQuadroMulti("34", "2", "1", "10", "1") }
};
var achQua2PcdDivPreench = AnaliseProjetoLegal.Executar(fMultiPlantas10Vagas, dadosQua2PcdDivergPreenchido, pelotas, cfgPl).Achados.Single(a => a.RegraId == "QUA-2");
Certo("Revisão 4 (QUA-2 divergência entre preenchidos): PcD preenchido na janela e diferente no quadro continua Corrigir",
    achQua2PcdDivPreench.Situacao == SituacaoAchado.Corrigir
    && achQua2PcdDivPreench.Mensagem.Contains("Atualizar quadro"));

// === Tipo de projeto nunca assumido em silêncio (sugestão do estudo, dados antigos sem tipo e conversão para análise/quadro) ===
Console.WriteLine("\n-- Projeto Legal: tipo nunca assumido em silêncio --");

// 1. Sugestão a partir do uso do estudo de viabilidade: só sugere quando o uso corresponde claramente ao tipo
Certo("Tipo do estudo: só unifamiliar/multifamiliar/comercial sugerem tipo; residencial, misto, misto_geral e vazio exigem escolha",
    DadosFormularioProjetoLegal.SugerirTipoDoUsoEstudo("unifamiliar") == TipoProjetoLegal.Casa
    && DadosFormularioProjetoLegal.SugerirTipoDoUsoEstudo("UNIFAMILIAR") == TipoProjetoLegal.Casa
    && DadosFormularioProjetoLegal.SugerirTipoDoUsoEstudo("multifamiliar") == TipoProjetoLegal.Multifamiliar
    && DadosFormularioProjetoLegal.SugerirTipoDoUsoEstudo("comercial") == TipoProjetoLegal.Comercial
    && DadosFormularioProjetoLegal.SugerirTipoDoUsoEstudo("residencial") == null
    && DadosFormularioProjetoLegal.SugerirTipoDoUsoEstudo("misto") == null
    && DadosFormularioProjetoLegal.SugerirTipoDoUsoEstudo("misto_geral") == null
    && DadosFormularioProjetoLegal.SugerirTipoDoUsoEstudo("") == null
    && DadosFormularioProjetoLegal.SugerirTipoDoUsoEstudo(null) == null
    && DadosFormularioProjetoLegal.SugerirTipoDoUsoEstudo("outro") == null);

var entradaMisto = new Entrada { Uso = "misto", Testadas = new List<double> { 12.0 }, Profundidade = 30.0 };
var entradaResid = new Entrada { Uso = "residencial", Testadas = new List<double> { 15.0 }, Profundidade = 25.0 };
var entradaUnif = new Entrada { Uso = "unifamiliar", Testadas = new List<double> { 10.0 }, Profundidade = 20.0 };
var iniMisto = DadosFormularioProjetoLegal.ResolverIniciais<DadosFormularioProjetoLegal>(null, "Nome do cliente", "Rua Ficticia", entradaMisto, null);
var iniResid = DadosFormularioProjetoLegal.ResolverIniciais<DadosFormularioProjetoLegal>(null, "Maria Ficticia", "Av. Exemplo", entradaResid, null);
var iniUnif = DadosFormularioProjetoLegal.ResolverIniciais<DadosFormularioProjetoLegal>(null, "Joao Ficticio", "Rua Modelo", entradaUnif, null);
Certo("Sugerir iniciais com estudo misto/residencial mantém TipoProjeto nulo e ainda sugere medidas e endereço",
    iniMisto.TipoProjeto == null
    && iniMisto.Proprietarios == ""
    && iniMisto.Endereco == "Rua Ficticia"
    && iniMisto.MedidasTerreno == "12,00; 30,00"
    && iniResid.TipoProjeto == null
    && iniResid.Proprietarios == "Maria Ficticia"
    && iniResid.MedidasTerreno == "15,00; 25,00"
    && iniUnif.TipoProjeto == TipoProjetoLegal.Casa
    && iniUnif.MedidasTerreno == "10,00; 20,00");

// 2. Dados antigos sem tipo (JSON sem chave TipoProjeto, com null ou fora do enum) não perdem nenhum valor salvo
var jsonSemTipo = "{\"Proprietarios\":\"Fulano Teste\",\"DocumentosProprietarios\":\"000.000.000-00\",\"Endereco\":\"Rua das Acacias\",\"NumeroEndereco\":\"42\",\"MedidasTerreno\":\"12,00; 30,00\",\"LarguraPasseio\":\"2,50\",\"DistanciaEsquina\":\"18,00\",\"UnidadesPrivativas\":\"20\",\"UnidadesPcd\":\"1\",\"Vagas\":\"22\",\"VagasPcd\":\"1\",\"DataImpressaNoSelo\":1}";
var formAntigoSemTipo = DadosFormularioProjetoLegal.Desserializar<DadosFormularioProjetoLegal>(jsonSemTipo);
var formResolvidoComEstudo = DadosFormularioProjetoLegal.ResolverIniciais(formAntigoSemTipo, "Outro Cliente", "Outra Rua", entradaUnif, null);
var jsonTipoInvalido = "{\"TipoProjeto\":99,\"Proprietarios\":\"Beltrano Teste\",\"Endereco\":\"Rua B\"}";
var formTipoInvalido = DadosFormularioProjetoLegal.Desserializar<DadosFormularioProjetoLegal>(jsonTipoInvalido);
Certo("Dados antigos sem tipo (ou com tipo inválido) preservam todos os demais campos salvos e exigem escolha mesmo havendo estudo",
    formAntigoSemTipo != null
    && formAntigoSemTipo.TipoProjeto == null
    && formResolvidoComEstudo.TipoProjeto == null
    && formResolvidoComEstudo.Proprietarios == "Fulano Teste"
    && formResolvidoComEstudo.DocumentosProprietarios == "000.000.000-00"
    && formResolvidoComEstudo.Endereco == "Rua das Acacias"
    && formResolvidoComEstudo.NumeroEndereco == "42"
    && formResolvidoComEstudo.MedidasTerreno == "12,00; 30,00"
    && formResolvidoComEstudo.LarguraPasseio == "2,50"
    && formResolvidoComEstudo.DistanciaEsquina == "18,00"
    && formResolvidoComEstudo.UnidadesPrivativas == "20"
    && formResolvidoComEstudo.UnidadesPcd == "1"
    && formResolvidoComEstudo.Vagas == "22"
    && formResolvidoComEstudo.VagasPcd == "1"
    && formResolvidoComEstudo.DataImpressaNoSelo == OrigemDataSelo.DaFolha
    && formTipoInvalido != null
    && formTipoInvalido.TipoProjeto == null
    && formTipoInvalido.Proprietarios == "Beltrano Teste"
    && formTipoInvalido.Endereco == "Rua B");

// 3. Conversão para análise recusa TipoProjeto nulo ou inválido (nunca assume Casa em silêncio)
var recusouSemTipo = false;
try { formAntigoSemTipo.ParaDadosAnalise(new DateTime(2026, 12, 31)); }
catch (InvalidOperationException ex) { recusouSemTipo = ex.Message.Contains("Escolha o tipo"); }

var recusouTipoForaEnum = false;
try { new DadosFormularioProjetoLegal { TipoProjeto = (TipoProjetoLegal)99 }.ParaDadosAnalise(new DateTime(2026, 12, 31)); }
catch (InvalidOperationException) { recusouTipoForaEnum = true; }

// Depois que o usuário escolhe o tipo, todos os valores antigos vão intactos para a análise e para o quadro
var progSemTipo = formAntigoSemTipo.ParaProgramaQuadro();
formAntigoSemTipo.TipoProjeto = TipoProjetoLegal.Multifamiliar;
var dadosConvertidos = formAntigoSemTipo.ParaDadosAnalise(new DateTime(2026, 12, 31));
var progComTipo = formAntigoSemTipo.ParaProgramaQuadro();
Certo("ParaDadosAnalise recusa tipo nulo/inválido sem assumir Casa; após escolher tipo, preserva dados antigos na análise e no quadro",
    recusouSemTipo
    && recusouTipoForaEnum
    && progSemTipo == null
    && dadosConvertidos.TipoProjeto == TipoProjetoLegal.Multifamiliar
    && dadosConvertidos.Proprietarios.SequenceEqual(new[] { "Fulano Teste" })
    && dadosConvertidos.Endereco == "Rua das Acacias"
    && dadosConvertidos.NumeroEndereco == "42"
    && dadosConvertidos.MedidasTerreno.SequenceEqual(new[] { 12.0, 30.0 })
    && dadosConvertidos.LarguraPasseioM == 2.5
    && dadosConvertidos.DistanciaEsquinaM == 18.0
    && dadosConvertidos.UnidadesPrivativas == 20
    && dadosConvertidos.UnidadesPcd == 1
    && dadosConvertidos.Vagas == 22
    && dadosConvertidos.VagasPcd == 1
    && progComTipo != null
    && progComTipo.EhMultifamiliar
    && progComTipo.UnidadesPrivativas == 20
    && progComTipo.Vagas == 22);

Console.WriteLine($"\n{total - falhas} de {total} testes passaram.");
return falhas == 0 ? 0 : 1;
