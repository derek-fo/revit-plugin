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
Certo("cidade nova entra como rascunho", Cidade.Ler(json).Situacao == "rascunho");
var recusou = false; try { Cidade.Ler(json.Replace("art. X", "")); } catch (InvalidDataException) { recusou = true; }
Certo("arquivo sem artigo é recusado", recusou);

Console.WriteLine("\nCotas");
Ponto Girar(double x, double y, double graus) { var r = graus * Math.PI / 180; return new Ponto(x * Math.Cos(r) - y * Math.Sin(r), x * Math.Sin(r) + y * Math.Cos(r)); }
Segmento S(double ax, double ay, double bx, double by, double graus = 0) => new Segmento(Girar(ax, ay, graus), Girar(bx, by, graus));
foreach (var giro in new[] { 0.0, 30.0 })
{
    // Lote 15 × 30, com as linhas fora de ordem e a de fundos no sentido contrário.
    var lote = Contorno.Montar(new[] { S(0, 0, 15, 0, giro), S(0, 30, 15, 30, giro), S(15, 0, 15, 30, giro), S(0, 30, 0, 0, giro) });
    var lados = lote.Lados.Select(l => l.Trecho).ToList();
    Certo($"girado {giro}°: 4 lados no sentido anti-horário", lados.Count == 4 && Poligonos.Area(lote.Vertices) > 0);
    // Prédio de x = 2,6 a 12,4 e de y = 4 a 27.
    var faces = new List<Segmento> { S(2.6, 4, 12.4, 4, giro), S(2.6, 27, 12.4, 27, giro), S(2.6, 4, 2.6, 27, giro), S(12.4, 4, 12.4, 27, giro) };
    var recuos = lados.Select(l => Afastamentos.DistanciaPerpendicular(faces[Afastamentos.FaceMaisProxima(l, faces)], l)).OrderByDescending(v => v).ToList();
    foreach (var (esperado, i) in new[] { 4.0, 3, 2.6, 2.6 }.Select((v, i) => (v, i)))
        Igual($"girado {giro}°, recuo {i + 1}", esperado, recuos[i], 0.001);
}
var divisa = S(0, 0, 20, 0);
Certo("divisa a 0,5° da parede é paralela", Afastamentos.Paralelos(S(0, 4, 10, 4, 0.5), divisa));
Certo("divisa a 5° da parede não é paralela", !Afastamentos.Paralelos(S(0, 4, 10, 4, 5), divisa));
Certo("face fora do trecho não tem sobreposição", Afastamentos.Sobreposicao(S(25, 4, 30, 4), divisa) == null);
Igual("prédio em L, vale a face mais próxima", 1, Afastamentos.FaceMaisProxima(divisa, new[] { S(0, 8, 6, 8), S(6, 4, 14, 4) }), 0);
Igual("parede com duas faces, vale a voltada para a divisa", 1, Afastamentos.FaceMaisProxima(divisa, new[] { S(2, 4.2, 12, 4.2), S(2, 4, 12, 4) }), 0);

var retangulo = new[] { S(0, 0, 15, 0), S(15, 0, 15, 30), S(15, 30, 0, 30), S(0, 30, 0, 0) };
var alinhamento = S(-3, 0, 18, 0);
Igual("linha que passa da frente", 0, Afastamentos.LinhaDeAlinhamento(alinhamento, retangulo), 0);
Igual("a própria divisa não é alinhamento", -1, Afastamentos.LinhaDeAlinhamento(retangulo[0], retangulo), 0);
var noCanto = new Ponto(-0.2, -0.2);
Igual("texto no canto, com a linha", 0, Afastamentos.FrentePeloTexto(noCanto, retangulo, new[] { alinhamento }), 0);
Igual("texto no canto, sem a linha, é ambíguo", -1, Afastamentos.FrentePeloTexto(noCanto, retangulo, new Segmento[0]), 0);
Igual("texto no meio da frente, sem a linha", 0, Afastamentos.FrentePeloTexto(new Ponto(7.5, -0.3), retangulo, new Segmento[0]), 0);

var comAlinhamento = Contorno.Montar(retangulo.Concat(new[] { alinhamento }).ToList());
Certo("alinhamento com o mesmo estilo é retirado e o contorno fecha", comAlinhamento.Lados.Count == 4 && comAlinhamento.Alinhamentos.SequenceEqual(new[] { 4 }));
var emDuas = Contorno.Montar(new[] { S(0, 0, 7, 0), S(15, 0, 7, 0), retangulo[1], retangulo[2], retangulo[3] });
var frenteUnida = emDuas.Lados.Single(l => l.Linhas.Count == 2);
Igual("frente em duas linhas vira um lado", 15, frenteUnida.Trecho.Comprimento, 0.001);
Certo("lado unido guarda as pontas das duas linhas", frenteUnida.Inicio.Linha == 0 && frenteUnida.Inicio.Ponta == 0 && frenteUnida.Fim.Linha == 1 && frenteUnida.Fim.Ponta == 0);
string Recusa(params Segmento[] linhas) { try { Contorno.Montar(linhas); return ""; } catch (InvalidOperationException e) { return e.Message; } }
Certo("contorno aberto diz onde", Recusa(retangulo[0], retangulo[1], retangulo[2], S(0, 30, 0, 1)).Contains("aberto em X ="));
Certo("dois contornos são recusados", Recusa(retangulo.Concat(new[] { S(2, 4, 12, 4), S(12, 4, 12, 27), S(12, 27, 2, 27), S(2, 27, 2, 4) }).ToArray()).Contains("mais de um contorno"));
Certo("ponto dentro e fora do lote", Afastamentos.Dentro(new Ponto(7, 15), comAlinhamento.Vertices) && !Afastamentos.Dentro(new Ponto(16, 15), comAlinhamento.Vertices));

foreach (var (metros, texto) in new[] { (4.0, "4,00"), (2.605, "2,61"), (0.5, "0,50"), (12.3456, "12,35") })
    Certo($"texto do recuo {texto}", Afastamentos.TextoRecuoFrontal(metros) == $"Recuo Frontal: {texto}m");

Igual("frente pelos cantos gravados, em qualquer ordem", 0, Afastamentos.LadoPelosCantos(new Ponto(15.05, 0), new Ponto(0, 0.05), retangulo), 0);
Igual("cantos a mais de 10 cm não valem", -1, Afastamentos.LadoPelosCantos(new Ponto(0.2, 0), new Ponto(15, 0), retangulo), 0);
Certo("nomes dos lados, frente embaixo", string.Join(",", Afastamentos.Classificar(retangulo, 0)) == "frente,lateral direita,fundos,lateral esquerda");
Certo("nomes dos lados, frente em cima", string.Join(",", Afastamentos.Classificar(retangulo, 2)) == "fundos,lateral esquerda,frente,lateral direita");
Certo("triângulo tem frente e duas laterais", !Afastamentos.Classificar(new[] { S(0, 0, 20, 0), S(20, 0, 10, 30), S(10, 30, 0, 0) }, 0).Contains("lateral"));
foreach (var (graus, esperado, invertido) in new[] { (0.0, 0.0, false), (30, 30, false), (90, 90, false), (180, 0, true), (210, 30, true), (-90, 90, true), (-30, -30, false) })
{
    var (angulo, virou) = Afastamentos.AnguloLegivel(graus * Math.PI / 180);
    Certo($"texto a {graus}° fica legível a {esperado}°", Math.Abs(angulo * 180 / Math.PI - esperado) < 0.001 && virou == invertido);
}

Console.WriteLine($"\n{total - falhas} de {total} testes passaram.");
return falhas == 0 ? 0 : 1;
