using System;
using System.Collections.Generic;
using System.Globalization;

namespace Prancheta.Regras
{
    /// <summary>Geometria 2D das cotas: recuos, linha de alinhamento e frente. Medidas em metros.</summary>
    public static class Afastamentos
    {
        private const double Tol = 0.01;
        private const double TolAlinhamento = 0.05;
        private const double Ambiguo = 0.50;

        public static bool Paralelos(Segmento a, Segmento b, double toleranciaGraus = 1)
        {
            if (a.Comprimento < 1e-9 || b.Comprimento < 1e-9) return false;
            double ux = a.B.X - a.A.X, uy = a.B.Y - a.A.Y, vx = b.B.X - b.A.X, vy = b.B.Y - b.A.Y;
            var seno = Math.Abs(ux * vy - uy * vx) / (a.Comprimento * b.Comprimento);
            return seno <= Math.Sin(toleranciaGraus * Math.PI / 180) + 1e-12;
        }

        /// <summary>Trecho da divisa, a partir da ponta A, sobre o qual a face se projeta. Nulo quando não há.</summary>
        public static (double De, double Ate)? Sobreposicao(Segmento face, Segmento divisa)
        {
            double a = Contorno.Ao(divisa.A, divisa.B, face.A), b = Contorno.Ao(divisa.A, divisa.B, face.B);
            double de = Math.Max(Math.Min(a, b), 0), ate = Math.Min(Math.Max(a, b), divisa.Comprimento);
            if (ate - de < Tol) return null;
            return (de, ate);
        }

        /// <summary>Menor distância da face até a reta da divisa, no trecho em que as duas se sobrepõem.</summary>
        public static double DistanciaPerpendicular(Segmento face, Segmento divisa)
        {
            double a = Contorno.Ao(divisa.A, divisa.B, face.A), b = Contorno.Ao(divisa.A, divisa.B, face.B);
            var trecho = Sobreposicao(face, divisa);
            if (trecho == null)
                return Math.Min(Contorno.DaReta(divisa.A, divisa.B, face.A), Contorno.DaReta(divisa.A, divisa.B, face.B));
            double Em(double s)
            {
                var t = (s - a) / (b - a);
                return Contorno.DaReta(divisa.A, divisa.B, new Ponto(face.A.X + (face.B.X - face.A.X) * t, face.A.Y + (face.B.Y - face.A.Y) * t));
            }
            return Math.Min(Em(trecho.Value.De), Em(trecho.Value.Ate));
        }

        /// <summary>Índice da face paralela, com sobreposição e mais perto da divisa. -1 quando não há.</summary>
        public static int FaceMaisProxima(Segmento divisa, IList<Segmento> faces)
        {
            var melhor = -1;
            var menor = double.MaxValue;
            for (var i = 0; i < faces.Count; i++)
            {
                if (!Paralelos(faces[i], divisa) || Sobreposicao(faces[i], divisa) == null) continue;
                var d = DistanciaPerpendicular(faces[i], divisa);
                if (d < menor) { menor = d; melhor = i; }
            }
            return melhor;
        }

        /// <summary>Índice do lado com que a linha é colinear e que ela ultrapassa nas duas pontas. -1 quando nenhum.</summary>
        public static int LinhaDeAlinhamento(Segmento linha, IList<Segmento> contorno)
        {
            for (var i = 0; i < contorno.Count; i++)
            {
                var lado = contorno[i];
                if (lado.Curvo || linha.Curvo || !Paralelos(linha, lado)) continue;
                if (Contorno.DaReta(linha.A, linha.B, lado.A) > TolAlinhamento || Contorno.DaReta(linha.A, linha.B, lado.B) > TolAlinhamento) continue;
                double a = Contorno.Ao(linha.A, linha.B, lado.A), b = Contorno.Ao(linha.A, linha.B, lado.B);
                if (Math.Min(a, b) > Tol && Math.Max(a, b) < linha.Comprimento - Tol) return i;
            }
            return -1;
        }

        /// <summary>
        /// Lado da frente a partir do texto "Alinhamento predial". Com a linha de alinhamento, vale o lado dela.
        /// Sem ela, o lado mais perto do texto. Devolve -1 quando dois lados ficam quase à mesma distância.
        /// </summary>
        public static int FrentePeloTexto(Ponto texto, IList<Segmento> contorno, IList<Segmento> alinhamentos)
        {
            var frente = -1;
            var menor = double.MaxValue;
            foreach (var linha in alinhamentos)
            {
                var lado = LinhaDeAlinhamento(linha, contorno);
                if (lado < 0) continue;
                var d = Distancia(texto, linha);
                if (d < menor) { menor = d; frente = lado; }
            }
            if (frente >= 0) return frente;

            var segundo = double.MaxValue;
            for (var i = 0; i < contorno.Count; i++)
            {
                var d = Distancia(texto, contorno[i]);
                if (d < menor) { segundo = menor; menor = d; frente = i; }
                else if (d < segundo) segundo = d;
            }
            return segundo - menor < Ambiguo ? -1 : frente;
        }

        /// <summary>Lado cujas duas pontas ficam junto dos dois cantos, em qualquer ordem. -1 quando nenhum.</summary>
        public static int LadoPelosCantos(Ponto a, Ponto b, IList<Segmento> contorno, double tolerancia = 0.10)
        {
            bool Perto(Ponto p, Ponto q) => Poligonos.Distancia(p, q) <= tolerancia;
            for (var i = 0; i < contorno.Count; i++)
            {
                var l = contorno[i];
                if ((Perto(l.A, a) && Perto(l.B, b)) || (Perto(l.A, b) && Perto(l.B, a))) return i;
            }
            return -1;
        }

        /// <summary>
        /// Nome de cada lado de um contorno anti-horário, visto da rua: "frente", "fundos", "lateral direita",
        /// "lateral esquerda" ou, quando sobra, "lateral".
        /// </summary>
        public static List<string> Classificar(IList<Segmento> contorno, int frente)
        {
            var n = contorno.Count;
            int direita = (frente + 1) % n, esquerda = (frente + n - 1) % n;
            var f = contorno[frente];
            var fundos = -1;
            var maisOposto = 0.0;
            for (var i = 0; i < n; i++)
            {
                // Com 4 lados ou mais, os vizinhos da frente são sempre laterais.
                if (i == frente || (n >= 4 && (i == direita || i == esquerda))) continue;
                var l = contorno[i];
                var cosseno = ((f.B.X - f.A.X) * (l.B.X - l.A.X) + (f.B.Y - f.A.Y) * (l.B.Y - l.A.Y)) / (f.Comprimento * l.Comprimento);
                if (cosseno < maisOposto) { maisOposto = cosseno; fundos = i; }
            }

            var nomes = new List<string>();
            for (var i = 0; i < n; i++)
                nomes.Add(i == frente ? "frente" : i == fundos ? "fundos" : i == direita ? "lateral direita" : i == esquerda ? "lateral esquerda" : "lateral");
            return nomes;
        }

        /// <summary>
        /// Ângulo de um texto que segue uma direção sem ficar de cabeça para baixo: fica entre -90° e +90°.
        /// <c>Invertido</c> diz que o texto passou a correr no sentido contrário ao da direção.
        /// </summary>
        public static (double Angulo, bool Invertido) AnguloLegivel(double radianos)
        {
            var a = Math.Atan2(Math.Sin(radianos), Math.Cos(radianos));
            if (a > Math.PI / 2 + 1e-6) return (a - Math.PI, true);
            if (a <= -Math.PI / 2 + 1e-6) return (a + Math.PI, true);
            return (a, false);
        }

        public static string TextoRecuoFrontal(double metros) =>
            "Recuo Frontal: " + Math.Round(metros, 2, MidpointRounding.AwayFromZero).ToString("0.00", CultureInfo.GetCultureInfo("pt-BR")) + "m";

        public static bool Dentro(Ponto q, IList<Ponto> p)
        {
            var dentro = false;
            for (int i = 0, j = p.Count - 1; i < p.Count; j = i++)
                if ((p[i].Y > q.Y) != (p[j].Y > q.Y) && q.X < (p[j].X - p[i].X) * (q.Y - p[i].Y) / (p[j].Y - p[i].Y) + p[i].X) dentro = !dentro;
            return dentro;
        }

        /// <summary>Distância de um ponto ao segmento, e não à reta dele.</summary>
        private static double Distancia(Ponto q, Segmento s)
        {
            var comprimento = s.Comprimento;
            if (comprimento < 1e-9) return Poligonos.Distancia(q, s.A);
            var t = Math.Max(0, Math.Min(1, Contorno.Ao(s.A, s.B, q) / comprimento));
            return Poligonos.Distancia(q, new Ponto(s.A.X + (s.B.X - s.A.X) * t, s.A.Y + (s.B.Y - s.A.Y) * t));
        }
    }
}
