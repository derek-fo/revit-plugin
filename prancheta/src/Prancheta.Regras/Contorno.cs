using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Prancheta.Regras
{
    /// <summary>Um trecho em planta, em metros. Arcos guardam os pontos intermediários em <see cref="Meio"/>.</summary>
    public class Segmento
    {
        public Ponto A { get; }
        public Ponto B { get; }
        /// <summary>Como o trecho aparece nas mensagens, por exemplo "linha 12345".</summary>
        public string Nome { get; }
        public List<Ponto> Meio { get; }
        public bool Curvo => Meio.Count > 0;
        public double Comprimento => Poligonos.Distancia(A, B);

        public Segmento(Ponto a, Ponto b, string nome = "", IEnumerable<Ponto> meio = null)
        {
            A = a; B = b; Nome = nome;
            Meio = meio?.ToList() ?? new List<Ponto>();
        }

        public Segmento(double ax, double ay, double bx, double by) : this(new Ponto(ax, ay), new Ponto(bx, by)) { }
    }

    /// <summary>Uma ponta de uma das linhas desenhadas: o índice na entrada e qual ponta (0 ou 1).</summary>
    public class PontaDeLinha
    {
        public int Linha { get; }
        public int Ponta { get; }
        public PontaDeLinha(int linha, int ponta) { Linha = linha; Ponta = ponta; }
    }

    /// <summary>Um lado do lote. Pode juntar várias linhas colineares.</summary>
    public class LadoDoContorno
    {
        public Segmento Trecho { get; set; }
        public List<int> Linhas { get; set; }
        public PontaDeLinha Inicio { get; set; }
        public PontaDeLinha Fim { get; set; }
    }

    public class ContornoDoLote
    {
        /// <summary>Lados em ordem, no sentido anti-horário.</summary>
        public List<LadoDoContorno> Lados { get; set; }
        /// <summary>Polígono do lote, com os pontos intermediários dos arcos.</summary>
        public List<Ponto> Vertices { get; set; }
        /// <summary>Índices das linhas retiradas por serem de alinhamento predial.</summary>
        public List<int> Alinhamentos { get; set; }
    }

    /// <summary>Monta o contorno do lote a partir de linhas soltas.</summary>
    public static class Contorno
    {
        private const double Tol = 0.01;
        private const double TolAlinhamento = 0.05;
        private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

        private class Trecho
        {
            public Ponto A, B;
            public PontaDeLinha Pa, Pb;
            public List<int> Linhas;
            public List<Ponto> Meio;
            public string Nome;
            public bool Curvo => Meio.Count > 0;
        }

        public static ContornoDoLote Montar(IList<Segmento> linhas)
        {
            var uteis = Enumerable.Range(0, linhas.Count).Where(i => linhas[i].Curvo || linhas[i].Comprimento > Tol).ToList();
            var alinhamentos = uteis.Where(i => EhAlinhamento(i, uteis, linhas)).ToList();
            var trechos = uteis.Except(alinhamentos).Select(i => new Trecho
            {
                A = linhas[i].A, B = linhas[i].B, Pa = new PontaDeLinha(i, 0), Pb = new PontaDeLinha(i, 1),
                Linhas = new List<int> { i }, Meio = linhas[i].Meio.ToList(), Nome = linhas[i].Nome
            }).ToList();

            Unir(trechos);
            var lados = Encadear(trechos);

            var vertices = Vertices(lados);
            if (Poligonos.Area(vertices) < 0)
            {
                lados.Reverse();
                foreach (var t in lados) Inverter(t);
                vertices = Vertices(lados);
            }
            if (vertices.Count < 3 || Math.Abs(Poligonos.Area(vertices)) < 1)
                throw new InvalidOperationException("As linhas não formam um lote. Use \"Selecionar as linhas na tela\" e escolha só as divisas.");
            if (vertices.Count > 3 && Poligonos.SeCruza(vertices))
                throw new InvalidOperationException("Os lados do contorno se cruzam. Use \"Selecionar as linhas na tela\" e escolha só as divisas.");

            return new ContornoDoLote
            {
                Lados = lados.Select(t => new LadoDoContorno
                {
                    Trecho = new Segmento(t.A, t.B, t.Nome, t.Meio), Linhas = t.Linhas, Inicio = t.Pa, Fim = t.Pb
                }).ToList(),
                Vertices = vertices,
                Alinhamentos = alinhamentos
            };
        }

        /// <summary>Linha que se sobrepõe a um lado e passa além das duas pontas dele.</summary>
        private static bool EhAlinhamento(int i, List<int> uteis, IList<Segmento> linhas)
        {
            var linha = linhas[i];
            if (linha.Curvo) return false;
            double de = double.MaxValue, ate = double.MinValue;
            foreach (var j in uteis)
            {
                if (j == i || linhas[j].Curvo || !Colineares(linha.A, linha.B, linhas[j].A, linhas[j].B, TolAlinhamento)) continue;
                double a = Ao(linha.A, linha.B, linhas[j].A), b = Ao(linha.A, linha.B, linhas[j].B);
                if (Math.Min(Math.Max(a, b), linha.Comprimento) - Math.Max(Math.Min(a, b), 0) <= Tol) continue; // só encosta
                de = Math.Min(de, Math.Min(a, b));
                ate = Math.Max(ate, Math.Max(a, b));
            }
            return de <= ate && de > Tol && ate < linha.Comprimento - Tol; // sem nenhuma linha sobreposta, não é alinhamento
        }

        /// <summary>Uma divisa desenhada em duas linhas vira um lado só.</summary>
        private static void Unir(List<Trecho> t)
        {
            for (var i = 0; i < t.Count; i++)
                for (var j = i + 1; j < t.Count; j++)
                {
                    Trecho x = t[i], y = t[j];
                    if (x.Curvo || y.Curvo) continue;
                    if (Poligonos.Distancia(x.A, x.B) < Poligonos.Distancia(y.A, y.B)) { var s = x; x = y; y = s; }
                    if (!Colineares(x.A, x.B, y.A, y.B, Tol)) continue;
                    double comprimento = Poligonos.Distancia(x.A, x.B), a = Ao(x.A, x.B, y.A), b = Ao(x.A, x.B, y.B);
                    if (Math.Min(a, b) > comprimento + Tol || Math.Max(a, b) < -Tol) continue;

                    var pontas = new[] { (s: 0.0, p: x.A, r: x.Pa), (s: comprimento, p: x.B, r: x.Pb), (s: a, p: y.A, r: y.Pa), (s: b, p: y.B, r: y.Pb) }
                        .OrderBy(q => q.s).ToList();
                    t[i] = new Trecho
                    {
                        A = pontas[0].p, Pa = pontas[0].r, B = pontas[3].p, Pb = pontas[3].r,
                        Linhas = x.Linhas.Concat(y.Linhas).ToList(), Meio = new List<Ponto>(), Nome = x.Nome
                    };
                    t.RemoveAt(j);
                    j = i; // o trecho cresceu: confere todos de novo
                }
        }

        /// <summary>Liga os trechos pelas pontas até fechar o polígono.</summary>
        private static List<Trecho> Encadear(List<Trecho> trechos)
        {
            if (trechos.Count == 0) throw new InvalidOperationException("Nenhuma linha válida para montar o contorno.");

            var nos = new List<Ponto>();
            int No(Ponto p)
            {
                var k = nos.FindIndex(q => Poligonos.Distancia(p, q) <= Tol);
                if (k >= 0) return k;
                nos.Add(p);
                return nos.Count - 1;
            }
            var pontas = trechos.Select(t => (a: No(t.A), b: No(t.B))).ToList();
            var grau = new int[nos.Count];
            foreach (var p in pontas) { grau[p.a]++; grau[p.b]++; }

            var solto = Array.FindIndex(grau, g => g == 1);
            if (solto >= 0) throw new InvalidOperationException(Falha(trechos, pontas, nos, solto));
            var junta = Array.FindIndex(grau, g => g > 2);
            if (junta >= 0)
                throw new InvalidOperationException($"Mais de duas linhas se encontram em {Onde(nos[junta])}. Use \"Selecionar as linhas na tela\" e escolha só as divisas.");

            var usado = new bool[trechos.Count];
            var saida = new List<Trecho> { trechos[0] };
            usado[0] = true;
            var atual = pontas[0].b;
            while (atual != pontas[0].a)
            {
                var k = Enumerable.Range(0, trechos.Count).First(i => !usado[i] && (pontas[i].a == atual || pontas[i].b == atual));
                usado[k] = true;
                if (pontas[k].a != atual) { Inverter(trechos[k]); atual = pontas[k].a; }
                else atual = pontas[k].b;
                saida.Add(trechos[k]);
            }
            if (saida.Count < trechos.Count)
                throw new InvalidOperationException("Há mais de um contorno fechado. Use \"Selecionar as linhas na tela\" e escolha só as linhas do lote.");
            return saida;
        }

        private static string Falha(List<Trecho> trechos, List<(int a, int b)> pontas, List<Ponto> nos, int solto)
        {
            var dono = Enumerable.Range(0, trechos.Count).First(i => pontas[i].a == solto || pontas[i].b == solto);
            var p = nos[solto];
            var vizinhos = Enumerable.Range(0, trechos.Count).Where(i => i != dono)
                .Select(i => (i, d: Math.Min(Poligonos.Distancia(p, trechos[i].A), Poligonos.Distancia(p, trechos[i].B))))
                .OrderBy(v => v.d).ToList();
            var outra = vizinhos.Count == 0 ? "" : string.Format(Br, " A ponta mais próxima é da {0}, a {1:0.00} m.", trechos[vizinhos[0].i].Nome, vizinhos[0].d);
            return $"O contorno está aberto em {Onde(p)}, na ponta da {trechos[dono].Nome}.{outra} Feche a falha ou use \"Selecionar as linhas na tela\".";
        }

        private static string Onde(Ponto p) => string.Format(Br, "X = {0:0.00} m, Y = {1:0.00} m", p.X, p.Y);

        private static void Inverter(Trecho t)
        {
            var p = t.A; t.A = t.B; t.B = p;
            var r = t.Pa; t.Pa = t.Pb; t.Pb = r;
            t.Meio.Reverse();
        }

        private static List<Ponto> Vertices(List<Trecho> lados) => lados.SelectMany(t => new[] { t.A }.Concat(t.Meio)).ToList();

        private static bool Colineares(Ponto a, Ponto b, Ponto c, Ponto d, double tol) =>
            Afastamentos.Paralelos(new Segmento(a, b), new Segmento(c, d), 1) && DaReta(a, b, c) <= tol && DaReta(a, b, d) <= tol;

        /// <summary>Posição de p ao longo da reta a→b, medida a partir de a.</summary>
        internal static double Ao(Ponto a, Ponto b, Ponto p) => ((p.X - a.X) * (b.X - a.X) + (p.Y - a.Y) * (b.Y - a.Y)) / Poligonos.Distancia(a, b);

        /// <summary>Distância de p até a reta que passa por a e b.</summary>
        internal static double DaReta(Ponto a, Ponto b, Ponto p) => Math.Abs((b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X)) / Poligonos.Distancia(a, b);
    }
}
