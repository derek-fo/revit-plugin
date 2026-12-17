using System;
using System.Collections.Generic;
using System.Linq;

namespace Prancheta.Regras
{
    public class Ponto
    {
        public double X { get; set; }
        public double Y { get; set; }
        public Ponto() { }
        public Ponto(double x, double y) { X = x; Y = y; }
    }

    /// <summary>
    /// Geometria de lotes irregulares. Os polígonos andam no sentido anti-horário.
    /// O lado i vai do ponto i ao ponto i + 1, e o lado 0 é a frente.
    /// </summary>
    public static class Poligonos
    {
        private const double Tol = 1e-5;

        public static double Area(IList<Ponto> p)
        {
            var s = 0.0;
            for (var i = 0; i < p.Count; i++) { var a = p[i]; var b = p[(i + 1) % p.Count]; s += a.X * b.Y - b.X * a.Y; }
            return s / 2;
        }

        public static double Distancia(Ponto a, Ponto b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

        public static double Lado(IList<Ponto> p, int i) => Distancia(p[i], p[(i + 1) % p.Count]);

        /// <summary>Aceita a marcação nos dois sentidos. Mantém o primeiro lado como frente.</summary>
        public static List<Ponto> Orientar(IList<Ponto> p)
        {
            if (Area(p) >= 0) return p.ToList();
            var r = new List<Ponto> { p[1], p[0] };
            for (var i = p.Count - 1; i >= 2; i--) r.Add(p[i]);
            return r;
        }

        /// <summary>Verdadeiro quando dois lados que não são vizinhos se cruzam ou se tocam.</summary>
        public static bool SeCruza(IList<Ponto> p)
        {
            var n = p.Count;
            for (var i = 0; i < n; i++)
                for (var j = i + 1; j < n; j++)
                {
                    if (j == i + 1 || (i == 0 && j == n - 1)) continue;
                    Ponto a = p[i], b = p[i + 1], c = p[j], d = p[(j + 1) % n];
                    if (Cruz(a, b, c) * Cruz(a, b, d) <= 0 && Cruz(c, d, a) * Cruz(c, d, b) <= 0) return true;
                }
            return false;
        }

        /// <summary>Sugere o tipo de cada lado. O usuário pode trocar na tela.</summary>
        public static List<string> SugerirLados(IList<Ponto> p)
        {
            var u = Direcao(p[0], p[1]);
            var tipos = new List<string>();
            for (var i = 0; i < p.Count; i++)
            {
                if (i == 0) { tipos.Add("frente"); continue; }
                var v = Direcao(p[i], p[(i + 1) % p.Count]);
                // Fundos: lado que corre no sentido contrário ao da frente, com até 45° de desvio.
                var oposto = -(u.X * v.X + u.Y * v.Y) >= Math.Cos(Math.PI / 4) - 1e-9;
                tipos.Add(oposto && i != 1 && i != p.Count - 1 ? "fundos" : "lateral");
            }
            return tipos;
        }

        /// <summary>
        /// Área que sobra depois de aplicar um recuo em cada lado, paralelo a ele.
        /// Pode devolver mais de um contorno, quando os recuos dividem o lote.
        /// </summary>
        public static List<List<Ponto>> Recuar(IList<Ponto> lote, IList<double> recuos)
        {
            var pecas = Triangular(lote);
            for (var i = 0; i < lote.Count; i++)
            {
                if (recuos[i] <= Tol) continue;
                foreach (var faixa in Faixas(lote, i, recuos))
                    pecas = pecas.SelectMany(t => Subtrair(t, faixa)).ToList();
            }
            return Contornos(pecas);
        }

        private static double Cruz(Ponto a, Ponto b, Ponto c) => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);

        private static Ponto Direcao(Ponto a, Ponto b) { var d = Distancia(a, b); return new Ponto((b.X - a.X) / d, (b.Y - a.Y) / d); }

        /// <summary>Faixa de recuo de um lado, prolongada nos cantos até encontrar a faixa do vizinho.</summary>
        private static IEnumerable<List<Ponto>> Faixas(IList<Ponto> p, int i, IList<double> recuos)
        {
            var n = p.Count;
            var d = recuos[i];
            Ponto a = p[i], b = p[(i + 1) % n];
            var u = Direcao(a, b);
            var antes = Prolongar(Direcao(p[(i + n - 1) % n], a), u, d, recuos[(i + n - 1) % n]);
            var depois = Prolongar(u, Direcao(b, p[(i + 2) % n]), d, recuos[(i + 1) % n]);
            Ponto P(Ponto o, double ao, double para) => new Ponto(o.X + u.X * ao - u.Y * para, o.Y + u.Y * ao + u.X * para);
            yield return new List<Ponto> { P(a, -antes, 0), P(b, depois, 0), P(b, depois, d), P(a, -antes, d) };

            // Canto reentrante ao lado de um vizinho com recuo menor: protege também a volta do canto.
            foreach (var fim in new[] { false, true })
            {
                var entra = fim ? u : Direcao(p[(i + n - 1) % n], a);
                var sai = fim ? Direcao(b, p[(i + 2) % n]) : u;
                var outro = recuos[fim ? (i + 1) % n : (i + n - 1) % n];
                if (entra.X * sai.Y - entra.Y * sai.X >= 0 || d <= outro + 1e-9) continue;
                var volta = entra.X * sai.X + entra.Y * sai.Y < 0 ? d : 0;
                double x0 = fim ? -volta : -d, x1 = fim ? d : volta;
                var v = fim ? b : a;
                yield return new List<Ponto> { P(v, x0, -d), P(v, x1, -d), P(v, x1, d), P(v, x0, d) };
            }
        }

        /// <summary>
        /// Quanto a faixa avança além do canto. Nunca passa do próprio recuo, para um lado com recuo
        /// não avançar sobre um vizinho quase alinhado que é isento.
        /// </summary>
        private static double Prolongar(Ponto u, Ponto v, double d, double doVizinho)
        {
            var giro = Math.Atan2(u.X * v.Y - u.Y * v.X, u.X * v.X + u.Y * v.Y);
            if (giro >= Math.PI / 2 - 1e-9) return 0;
            if (giro > 1e-9) return Math.Min(d / Math.Tan(giro), d);
            // Canto reentrante: com recuos iguais, as duas linhas paralelas se encontram na bissetriz.
            return Math.Abs(d - doVizinho) < 1e-9 ? Math.Min(d * Math.Tan(-giro / 2), 2 * d) : d;
        }

        private static List<List<Ponto>> Triangular(IList<Ponto> lote)
        {
            var p = lote.ToList();
            var saida = new List<List<Ponto>>();
            while (p.Count > 2)
            {
                var achou = false;
                for (var i = 0; i < p.Count && !achou; i++)
                {
                    Ponto a = p[(i + p.Count - 1) % p.Count], b = p[i], c = p[(i + 1) % p.Count];
                    var area = Cruz(a, b, c);
                    if (Math.Abs(area) < 1e-9) { p.RemoveAt(i); achou = true; continue; }
                    if (area < 0) continue;
                    if (p.Any(q => q != a && q != b && q != c && Cruz(a, b, q) >= -1e-9 && Cruz(b, c, q) >= -1e-9 && Cruz(c, a, q) >= -1e-9)) continue;
                    saida.Add(new List<Ponto> { a, b, c });
                    p.RemoveAt(i);
                    achou = true;
                }
                if (!achou) throw new InvalidOperationException("Não foi possível ler o contorno do lote. Marque os cantos de novo.");
            }
            return saida;
        }

        /// <summary>Parte de um polígono convexo à esquerda (ou à direita) da reta a→b.</summary>
        private static List<Ponto> Cortar(List<Ponto> p, Ponto a, Ponto b, bool esquerda)
        {
            var comprimento = Distancia(a, b);
            var r = new List<Ponto>();
            double L(Ponto q) => (esquerda ? 1 : -1) * Cruz(a, b, q) / comprimento;
            for (var i = 0; i < p.Count; i++)
            {
                Ponto q = p[i], s = p[(i + 1) % p.Count];
                double lq = L(q), ls = L(s);
                if (lq >= -1e-9) r.Add(q);
                if ((lq > 1e-9 && ls < -1e-9) || (lq < -1e-9 && ls > 1e-9))
                {
                    var t = lq / (lq - ls);
                    r.Add(new Ponto(q.X + (s.X - q.X) * t, q.Y + (s.Y - q.Y) * t));
                }
            }
            return r;
        }

        private static IEnumerable<List<Ponto>> Subtrair(List<Ponto> peca, List<Ponto> convexo)
        {
            var resto = peca;
            for (var k = 0; k < convexo.Count && resto.Count > 2; k++)
            {
                Ponto a = convexo[k], b = convexo[(k + 1) % convexo.Count];
                var fora = Cortar(resto, a, b, false);
                if (fora.Count > 2 && Area(fora) > 1e-7) yield return fora;
                resto = Cortar(resto, a, b, true);
            }
        }

        /// <summary>Junta as peças e devolve só o contorno de fora de cada região, da maior para a menor.</summary>
        private static List<List<Ponto>> Contornos(List<List<Ponto>> pecas)
        {
            var v = new List<Ponto>();
            int Vertice(Ponto p)
            {
                var i = v.FindIndex(q => Math.Abs(q.X - p.X) < Tol && Math.Abs(q.Y - p.Y) < Tol);
                if (i >= 0) return i;
                v.Add(p);
                return v.Count - 1;
            }
            var indices = pecas.Select(p => p.Select(Vertice).ToList()).ToList();
            var arestas = new HashSet<(int, int)>();
            foreach (var p in indices)
                for (var i = 0; i < p.Count; i++)
                {
                    int a = p[i], b = p[(i + 1) % p.Count];
                    if (a == b) continue;
                    var c = Distancia(v[a], v[b]);
                    double T(int k) => ((v[k].X - v[a].X) * (v[b].X - v[a].X) + (v[k].Y - v[a].Y) * (v[b].Y - v[a].Y)) / (c * c);
                    // Divide a aresta em todo vértice que cai sobre ela, para as peças vizinhas se anularem.
                    var meio = Enumerable.Range(0, v.Count).Where(k => k != a && k != b && Math.Abs(Cruz(v[a], v[b], v[k])) / c < Tol * 2 && T(k) > 0 && T(k) < 1).OrderBy(T);
                    var anterior = a;
                    foreach (var k in meio.Concat(new[] { b }))
                    {
                        if (!arestas.Remove((k, anterior))) arestas.Add((anterior, k));
                        anterior = k;
                    }
                }

            var saida = new List<List<Ponto>>();
            while (arestas.Count > 0)
            {
                var inicio = arestas.First();
                arestas.Remove(inicio);
                var volta = new List<int> { inicio.Item1, inicio.Item2 };
                while (volta[volta.Count - 1] != volta[0])
                {
                    var fim = volta[volta.Count - 1];
                    var proxima = arestas.Where(e => e.Item1 == fim).ToList();
                    if (proxima.Count == 0) break;
                    arestas.Remove(proxima[0]);
                    volta.Add(proxima[0].Item2);
                }
                if (volta[volta.Count - 1] != volta[0]) continue;
                volta.RemoveAt(volta.Count - 1);
                var limpo = Limpar(volta.Select(i => v[i]).ToList());
                if (limpo.Count > 2 && Area(limpo) > 0.01) saida.Add(limpo);
            }
            return saida.OrderByDescending(Area).ToList();
        }

        private static List<Ponto> Limpar(List<Ponto> p)
        {
            for (var i = 0; i < p.Count && p.Count > 3;)
            {
                Ponto a = p[(i + p.Count - 1) % p.Count], b = p[i], c = p[(i + 1) % p.Count];
                var base_ = Distancia(a, c);
                if (Distancia(a, b) < 0.002 || (base_ > Tol && Math.Abs(Cruz(a, c, b)) / base_ < 1e-4)) { p.RemoveAt(i); i = Math.Max(0, i - 1); }
                else i++;
            }
            return p;
        }
    }
}
