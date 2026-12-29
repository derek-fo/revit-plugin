using System;
using System.Collections.Generic;
using System.Linq;
using Clipper2Lib;

namespace Prancheta.Regras
{
    /// <summary>Eixo de uma parede no plano XY (medidas em metros).</summary>
    public class ParedeEixo
    {
        public Ponto A { get; set; }
        public Ponto B { get; set; }
        public double Espessura { get; set; }

        public ParedeEixo() { }
        public ParedeEixo(Ponto a, Ponto b, double espessura) { A = a; B = b; Espessura = espessura; }
    }

    public class ContornoArea
    {
        public List<Ponto> Pontos { get; set; } = new List<Ponto>();
        public double Area { get; set; }
        public Ponto PontoInterno { get; set; }
    }

    public class ResultadoContornoParedes
    {
        public List<ContornoArea> Contornos { get; set; } = new List<ContornoArea>();
        public List<ContornoArea> EspacosInternos { get; set; } = new List<ContornoArea>();
        public List<string> Avisos { get; set; } = new List<string>();
    }

    public class ResultadoSacadas
    {
        public ResultadoContornoParedes Principal { get; set; } = new ResultadoContornoParedes();
        public List<ContornoArea> Sacadas { get; set; } = new List<ContornoArea>();
    }

    /// <summary>
    /// Calcula os contornos externos fechados por um conjunto de paredes (Passo 3A).
    /// Ignora portas/janelas e furos internos, fecha frestas de até 5 cm e descarta paredes soltas.
    /// </summary>
    public static class ContornoParedes
    {
        private const double FrestaMaxima = 0.05;
        private const double SegmentoMinimo = 0.01;

        public static ResultadoContornoParedes Calcular(IReadOnlyList<ParedeEixo> paredes)
        {
            var res = new ResultadoContornoParedes();
            if (paredes == null || paredes.Count == 0) return res;

            var validas = paredes
                .Where(p => p != null && p.Espessura > 0.001 && Poligonos.Distancia(p.A, p.B) > 0.001)
                .ToList();
            if (validas.Count == 0) return res;

            var retangulos = new PathsD();
            for (var i = 0; i < validas.Count; i++)
            {
                var p = validas[i];
                var len = Poligonos.Distancia(p.A, p.B);
                var ux = (p.B.X - p.A.X) / len;
                var uy = (p.B.Y - p.A.Y) / len;
                var nx = -uy * (p.Espessura / 2.0);
                var ny = ux * (p.Espessura / 2.0);

                var extA = ProlongarPonta(validas, i, p.A, -ux, -uy);
                var extB = ProlongarPonta(validas, i, p.B, ux, uy);

                var a = new Ponto(p.A.X - ux * extA, p.A.Y - uy * extA);
                var b = new Ponto(p.B.X + ux * extB, p.B.Y + uy * extB);

                retangulos.Add(new PathD
                {
                    new PointD(a.X - nx, a.Y - ny),
                    new PointD(b.X - nx, b.Y - ny),
                    new PointD(b.X + nx, b.Y + ny),
                    new PointD(a.X + nx, a.Y + ny)
                });
            }

            var clipper = new ClipperD(4);
            clipper.AddSubject(retangulos);
            var tree = new PolyTreeD();
            clipper.Execute(ClipType.Union, FillRule.NonZero, tree);

            var temAberto = false;
            for (var i = 0; i < tree.Count; i++)
            {
                var no = tree[i];
                var pts = Simplificar(no.Polygon);
                if (pts.Count < 3) continue;

                if (Poligonos.Area(pts) < 0) pts.Reverse();
                var area = Poligonos.Area(pts);
                if (area < 0.01) continue;

                if (no.Count > 0)
                {
                    // Contorno que fecha pelo menos um espaço interno: ignora os furos e pega a face externa.
                    res.Contornos.Add(new ContornoArea
                    {
                        Pontos = pts,
                        Area = area,
                        PontoInterno = AcharPontoInterno(pts)
                    });

                    for (var h = 0; h < no.Count; h++)
                    {
                        var fPts = Simplificar(no[h].Polygon);
                        if (fPts.Count < 3) continue;
                        if (Poligonos.Area(fPts) < 0) fPts.Reverse();
                        var fArea = Poligonos.Area(fPts);
                        if (fArea >= 1.0)
                        {
                            res.EspacosInternos.Add(new ContornoArea
                            {
                                Pontos = fPts,
                                Area = fArea,
                                PontoInterno = AcharPontoInterno(fPts)
                            });
                        }
                    }
                }
                else
                {
                    // Sem furo interno: parede solta (1 parede) ou contorno aberto (>= 2 paredes).
                    var paredesDentro = validas.Count(w =>
                    {
                        var meio = new Ponto((w.A.X + w.B.X) / 2.0, (w.A.Y + w.B.Y) / 2.0);
                        return PontoDentro(meio, pts);
                    });
                    if (paredesDentro >= 2) temAberto = true;
                }
            }

            if (temAberto)
                res.Avisos.Add("Contorno aberto: há paredes que não fecham um espaço (fresta maior que 5 cm ou lado faltando).");

            return res;
        }

        /// <summary>
        /// Calcula os contornos principais e identifica sacadas fechadas pelas muretas encostadas no contorno principal.
        /// </summary>
        public static ResultadoSacadas CalcularComSacadas(
            IReadOnlyList<ParedeEixo> paredesNormais,
            IReadOnlyList<ParedeEixo> muretas)
        {
            var principal = Calcular(paredesNormais);
            var saida = new ResultadoSacadas { Principal = principal };

            if (muretas == null || muretas.Count == 0 || principal.Contornos.Count == 0)
                return saida;

            var todas = new List<ParedeEixo>((paredesNormais?.Count ?? 0) + muretas.Count);
            if (paredesNormais != null) todas.AddRange(paredesNormais);
            todas.AddRange(muretas);

            var combinado = Calcular(todas);
            if (combinado.Contornos.Count == 0) return saida;

            var suj = new PathsD();
            foreach (var c in combinado.Contornos) suj.Add(ParaPathD(c.Pontos));
            var rec = new PathsD();
            foreach (var c in principal.Contornos) rec.Add(ParaPathD(c.Pontos));

            var cl = new ClipperD(4);
            cl.AddSubject(suj);
            cl.AddClip(rec);
            var diff = new PathsD();
            cl.Execute(ClipType.Difference, FillRule.NonZero, diff);

            foreach (var path in diff)
            {
                var pts = Simplificar(path);
                if (pts.Count < 3) continue;
                if (Poligonos.Area(pts) < 0) pts.Reverse();
                var area = Poligonos.Area(pts);
                if (area < 0.50) continue;

                // Só é sacada se estiver encostada em algum contorno principal.
                if (TocaContornos(pts, principal.Contornos, 0.15))
                {
                    saida.Sacadas.Add(new ContornoArea
                    {
                        Pontos = pts,
                        Area = area,
                        PontoInterno = AcharPontoInterno(pts)
                    });
                }
            }

            return saida;
        }

        public static bool SegmentoSobreContornos(Ponto a, Ponto b, IReadOnlyList<ContornoArea> contornos, double tol = 0.02)
        {
            if (contornos == null || contornos.Count == 0) return false;
            var meio = new Ponto((a.X + b.X) / 2.0, (a.Y + b.Y) / 2.0);
            return PontoNaBorda(a, contornos, tol)
                && PontoNaBorda(b, contornos, tol)
                && PontoNaBorda(meio, contornos, tol);
        }

        private static bool TocaContornos(List<Ponto> pts, IReadOnlyList<ContornoArea> contornos, double tol)
        {
            foreach (var p in pts)
                if (PontoNaBorda(p, contornos, tol)) return true;
            for (var i = 0; i < pts.Count; i++)
            {
                var a = pts[i];
                var b = pts[(i + 1) % pts.Count];
                if (PontoNaBorda(new Ponto((a.X + b.X) / 2.0, (a.Y + b.Y) / 2.0), contornos, tol)) return true;
            }
            return false;
        }

        private static bool PontoNaBorda(Ponto p, IReadOnlyList<ContornoArea> contornos, double tol)
        {
            foreach (var c in contornos)
            {
                for (var i = 0; i < c.Pontos.Count; i++)
                {
                    var a = c.Pontos[i];
                    var b = c.Pontos[(i + 1) % c.Pontos.Count];
                    if (DistanciaAoSegmento(p, a, b) <= tol) return true;
                }
            }
            return false;
        }

        private static PathD ParaPathD(IList<Ponto> pts)
        {
            var p = new PathD(pts.Count);
            foreach (var pt in pts) p.Add(new PointD(pt.X, pt.Y));
            return p;
        }

        private static double ProlongarPonta(List<ParedeEixo> paredes, int idx, Ponto ponta, double dirX, double dirY)
        {
            var melhor = 0.0;
            for (var j = 0; j < paredes.Count; j++)
            {
                if (j == idx) continue;
                var outra = paredes[j];
                var len = Poligonos.Distancia(outra.A, outra.B);
                var ox = (outra.B.X - outra.A.X) / len;
                var oy = (outra.B.Y - outra.A.Y) / len;

                var dist = DistanciaAoSegmento(ponta, outra.A, outra.B);
                var limite = outra.Espessura / 2.0 + FrestaMaxima + 1e-4;
                if (dist > limite) continue;

                // Se forem paralelas, só prolonga se a ponta estiver na frente da outra ponta (alinhada no eixo).
                var dot = Math.Abs(dirX * ox + dirY * oy);
                if (dot > 0.99)
                {
                    var distPontaA = Poligonos.Distancia(ponta, outra.A);
                    var distPontaB = Poligonos.Distancia(ponta, outra.B);
                    var dMin = Math.Min(distPontaA, distPontaB);
                    if (dMin <= FrestaMaxima + 1e-4)
                        melhor = Math.Max(melhor, dMin + 0.005);
                    continue;
                }

                // Prolonga na direção do eixo até cobrir a meia espessura da parede encontrada (e eventual fresta <= 5 cm).
                var proj = (outra.A.X - ponta.X) * dirX + (outra.A.Y - ponta.Y) * dirY;
                var projB = (outra.B.X - ponta.X) * dirX + (outra.B.Y - ponta.Y) * dirY;
                // Distância ao longo de dir até a reta da outra parede:
                var denom = dirX * oy - dirY * ox;
                var ext = outra.Espessura / 2.0;
                if (Math.Abs(denom) > 0.05)
                {
                    var t = ((outra.A.X - ponta.X) * oy - (outra.A.Y - ponta.Y) * ox) / denom;
                    if (t >= -1e-4 && t <= limite)
                        ext = Math.Max(ext, t + outra.Espessura / 2.0);
                }
                else if (Math.Max(proj, projB) >= -1e-4)
                {
                    ext = Math.Max(ext, dist + outra.Espessura / 2.0);
                }
                melhor = Math.Max(melhor, ext);
            }
            return melhor;
        }

        private static double DistanciaAoSegmento(Ponto p, Ponto a, Ponto b)
        {
            var dx = b.X - a.X;
            var dy = b.Y - a.Y;
            var len2 = dx * dx + dy * dy;
            if (len2 < 1e-12) return Poligonos.Distancia(p, a);
            var t = Math.Max(0, Math.Min(1, ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / len2));
            return Poligonos.Distancia(p, new Ponto(a.X + t * dx, a.Y + t * dy));
        }

        private static List<Ponto> Simplificar(PathD path)
        {
            var pts = path.Select(q => new Ponto(q.x, q.y)).ToList();
            if (pts.Count < 3) return pts;

            // Remove segmentos menores que 1 cm.
            var lim = new List<Ponto>();
            foreach (var p in pts)
            {
                if (lim.Count == 0 || Poligonos.Distancia(lim[lim.Count - 1], p) >= SegmentoMinimo)
                    lim.Add(p);
            }
            if (lim.Count >= 2 && Poligonos.Distancia(lim[0], lim[lim.Count - 1]) < SegmentoMinimo)
                lim.RemoveAt(lim.Count - 1);

            if (lim.Count < 3) return lim;

            // Remove pontos colineares.
            var final = new List<Ponto>();
            var n = lim.Count;
            for (var i = 0; i < n; i++)
            {
                var prev = lim[(i - 1 + n) % n];
                var curr = lim[i];
                var next = lim[(i + 1) % n];
                var baseLen = Poligonos.Distancia(prev, next);
                if (baseLen < 1e-9) continue;
                var cruz = Math.Abs((curr.X - prev.X) * (next.Y - prev.Y) - (curr.Y - prev.Y) * (next.X - prev.X));
                if (cruz / baseLen >= 0.001) // desvio >= 1 mm
                    final.Add(curr);
            }
            return final;
        }

        private static bool PontoDentro(Ponto q, List<Ponto> p)
        {
            var dentro = false;
            for (int i = 0, j = p.Count - 1; i < p.Count; j = i++)
            {
                if ((p[i].Y > q.Y) != (p[j].Y > q.Y) &&
                    q.X < (p[j].X - p[i].X) * (q.Y - p[i].Y) / (p[j].Y - p[i].Y) + p[i].X)
                    dentro = !dentro;
            }
            return dentro;
        }

        private static Ponto AcharPontoInterno(List<Ponto> pts)
        {
            var ys = pts.Select(p => p.Y).Distinct().OrderBy(y => y).ToList();
            double melhorLargura = -1;
            var melhorPonto = pts[0];

            for (var k = 0; k < ys.Count - 1; k++)
            {
                if (ys[k + 1] - ys[k] < 1e-5) continue;
                var yMid = (ys[k] + ys[k + 1]) / 2.0;
                var xs = new List<double>();
                for (int i = 0, j = pts.Count - 1; i < pts.Count; j = i++)
                {
                    var y1 = pts[j].Y;
                    var y2 = pts[i].Y;
                    if ((y1 > yMid) != (y2 > yMid))
                        xs.Add(pts[j].X + (yMid - y1) * (pts[i].X - pts[j].X) / (y2 - y1));
                }
                xs.Sort();
                for (var m = 0; m + 1 < xs.Count; m += 2)
                {
                    var larg = xs[m + 1] - xs[m];
                    if (larg > melhorLargura)
                    {
                        melhorLargura = larg;
                        melhorPonto = new Ponto((xs[m] + xs[m + 1]) / 2.0, yMid);
                    }
                }
            }
            return melhorPonto;
        }
    }
}
