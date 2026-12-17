using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.Revit.DB;
using Prancheta.Regras;

namespace Prancheta.Revit
{
    /// <summary>Recuo cotado de um lado.</summary>
    public class RecuoCotado
    {
        public double Metros { get; set; }
        /// <summary>Posição da linha de cota ao longo do lado, a partir da ponta A.</summary>
        public double Posicao { get; set; }
    }

    /// <summary>Passo 2: cotas do perímetro e dos recuos. Precisa de uma transação aberta.</summary>
    public class Cotador
    {
        private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
        private const double Folga = 0.30;

        private readonly Document _doc;
        private readonly ViewPlan _vista;
        private readonly DimensionType _tipo;
        private readonly ResultadoDivisas _divisas;
        private readonly List<string> _avisos;
        private readonly double _z;

        public Cotador(Document doc, ViewPlan vista, DimensionType tipo, ResultadoDivisas divisas, List<string> avisos)
        {
            _doc = doc; _vista = vista; _tipo = tipo; _divisas = divisas; _avisos = avisos;
            _z = vista.GenLevel.ProjectElevation;
        }

        /// <summary>Cota cada lado reto, por fora do lote. Devolve quantas criou.</summary>
        public int Perimetro(IList<string> nomes, double afastamento)
        {
            var criadas = 0;
            for (var i = 0; i < _divisas.Contorno.Lados.Count; i++)
            {
                var lado = _divisas.Contorno.Lados[i];
                var t = lado.Trecho;
                if (t.Curvo) { _avisos.Add($"{nomes[i]}: divisa em arco, sem cota."); continue; }

                var a = Ponta(lado.Inicio);
                var b = Ponta(lado.Fim);
                if (a == null || b == null) { _avisos.Add($"{nomes[i]}: a linha não tem referência nas pontas, sem cota de perímetro."); continue; }
                var refs = new ReferenceArray();
                refs.Append(a);
                refs.Append(b);

                // No contorno anti-horário, o lado de fora é a direção girada -90°.
                double ux = (t.B.X - t.A.X) / t.Comprimento, uy = (t.B.Y - t.A.Y) / t.Comprimento;
                var linha = Line.CreateBound(
                    No(t.A.X + uy * afastamento, t.A.Y - ux * afastamento),
                    No(t.B.X + uy * afastamento, t.B.Y - ux * afastamento));
                if (Criar(linha, refs, $"{nomes[i]}: cota do perímetro") != null) criadas++;
            }
            return criadas;
        }

        /// <summary>Cota o recuo de cada lado até a face de parede mais próxima. A chave é o índice do lado.</summary>
        public Dictionary<int, RecuoCotado> Recuos(IList<string> nomes, ResultadoParedes paredes)
        {
            var faces = paredes.Paredes.SelectMany(p => p.Faces).Where(f => f.Trecho != null).ToList();
            var trechos = faces.Select(f => f.Trecho).ToList();
            var saida = new Dictionary<int, RecuoCotado>();

            for (var i = 0; i < _divisas.Contorno.Lados.Count; i++)
            {
                var lado = _divisas.Contorno.Lados[i];
                var t = lado.Trecho;
                if (t.Curvo) continue; // já avisado no perímetro

                var k = Afastamentos.FaceMaisProxima(t, trechos);
                if (k < 0) { _avisos.Add($"Recuo {nomes[i]}: nenhuma parede paralela à divisa."); continue; }
                var distancia = Afastamentos.DistanciaPerpendicular(trechos[k], t);
                if (distancia < 0.01) { _avisos.Add($"{nomes[i]}: sem recuo."); continue; }

                var sobre = Afastamentos.Sobreposicao(trechos[k], t).Value;
                var s = (sobre.De + sobre.Ate) / 2;
                double ux = (t.B.X - t.A.X) / t.Comprimento, uy = (t.B.Y - t.A.Y) / t.Comprimento;
                double x = t.A.X + ux * s, y = t.A.Y + uy * s;

                var divisa = Divisa(lado, x, y);
                if (divisa == null) { _avisos.Add($"Recuo {nomes[i]}: a linha da divisa não tem referência."); continue; }
                var refs = new ReferenceArray();
                refs.Append(divisa);
                refs.Append(faces[k].Referencia);

                // Para dentro do lote é a direção girada +90°. A linha passa um pouco das duas referências.
                var linha = Line.CreateBound(
                    No(x + uy * Folga, y - ux * Folga),
                    No(x - uy * (distancia + Folga), y + ux * (distancia + Folga)));
                var cota = Criar(linha, refs, $"Recuo {nomes[i]} (a parede pode não estar exatamente paralela)");
                if (cota == null) continue;

                _doc.Regenerate();
                if (cota.Value.HasValue)
                {
                    var medido = UnitUtils.ConvertFromInternalUnits(cota.Value.Value, UnitTypeId.Meters);
                    if (Math.Abs(medido - distancia) > 0.001)
                        _avisos.Add(string.Format(Br, "Recuo {0}: o cálculo deu {1:0.000} m e a cota mostra {2:0.000} m. Confira a face cotada.", nomes[i], distancia, medido));
                }
                saida[i] = new RecuoCotado { Metros = distancia, Posicao = s };
            }
            return saida;
        }

        private Dimension Criar(Line linha, ReferenceArray refs, string oQue)
        {
            try
            {
                var cota = _doc.Create.NewDimension(_vista, linha, refs, _tipo);
                Marca.Gravar(cota);
                return cota;
            }
            catch (Autodesk.Revit.Exceptions.ApplicationException e)
            {
                _avisos.Add($"{oQue}: o Revit recusou. {e.Message}");
                return null;
            }
        }

        private Reference Ponta(PontaDeLinha p) => Curva(p.Linha, c => c.GetEndPointReference(p.Ponta) != null)?.GetEndPointReference(p.Ponta);

        /// <summary>Referência da linha do lado que passa pelo ponto. Um lado pode ter mais de uma.</summary>
        private Reference Divisa(LadoDoContorno lado, double x, double y)
        {
            var linha = lado.Linhas.OrderBy(k =>
            {
                var s = _divisas.Linhas[k];
                return Poligonos.Distancia(s.A, new Ponto(x, y)) + Poligonos.Distancia(s.B, new Ponto(x, y)) - s.Comprimento;
            }).First();
            return Curva(linha, c => c.Reference != null)?.Reference;
        }

        /// <summary>A geometria da linha com referências. Se a direta não tiver, lê a geometria desta vista.</summary>
        private Curve Curva(int linha, Func<Curve, bool> serve)
        {
            var elemento = _divisas.Curvas[linha];
            var direta = elemento.GeometryCurve;
            if (serve(direta)) return direta;
            var opcoes = new Options { ComputeReferences = true, IncludeNonVisibleObjects = true, View = _vista };
            return elemento.get_Geometry(opcoes)?.OfType<Curve>().FirstOrDefault(c =>
                serve(c) && c.GetEndPoint(0).IsAlmostEqualTo(direta.GetEndPoint(0)));
        }

        private XYZ No(double x, double y) => new XYZ(Pes(x), Pes(y), _z);
        private static double Pes(double metros) => UnitUtils.ConvertToInternalUnits(metros, UnitTypeId.Meters);
    }
}
