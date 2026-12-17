using System;
using Autodesk.Revit.DB;
using Prancheta.Regras;

namespace Prancheta.Revit
{
    /// <summary>Passos 3.2 e 3.2.b: os textos do recuo frontal e do alinhamento predial.</summary>
    public class TextoRecuo
    {
        private readonly Document _doc;
        private readonly ViewPlan _vista;
        private readonly ElementId _tipo;
        private readonly Segmento _frente;
        private readonly XYZ _u;
        private readonly XYZ _dentro;
        private readonly double _angulo;
        private readonly bool _invertido;
        /// <summary>2 mm no papel, em pés do modelo.</summary>
        private readonly double _folga;

        public TextoRecuo(Document doc, ViewPlan vista, ElementId tipo, Segmento frente)
        {
            _doc = doc; _vista = vista; _tipo = tipo; _frente = frente;
            _u = new XYZ(frente.B.X - frente.A.X, frente.B.Y - frente.A.Y, 0).Normalize();
            _dentro = new XYZ(-_u.Y, _u.X, 0);
            // A rotação do texto é medida na vista, que pode estar girada em relação ao projeto.
            (_angulo, _invertido) = Afastamentos.AnguloLegivel(Math.Atan2(_u.DotProduct(vista.UpDirection), _u.DotProduct(vista.RightDirection)));
            _folga = Pes(0.002) * vista.Scale;
        }

        /// <summary>No meio do recuo frontal, ao lado da linha de cota.</summary>
        public void RecuoFrontal(RecuoCotado recuo)
        {
            var naCota = No(_frente.A) + _u * Pes(recuo.Posicao) + _dentro * Pes(recuo.Metros / 2);
            var nota = Criar(naCota, Afastamentos.TextoRecuoFrontal(recuo.Metros), HorizontalTextAlignment.Center, VerticalTextAlignment.Middle);
            _doc.Regenerate();
            var afastar = nota.Width * _vista.Scale / 2 + _folga;
            // Se não couber depois da cota, vai para o outro lado dela.
            var sentido = Pes(recuo.Posicao) + afastar * 2 <= Pes(_frente.Comprimento) ? 1 : -1;
            ElementTransformUtils.MoveElement(_doc, nota.Id, _u * (sentido * afastar));
        }

        /// <summary>
        /// No canto esquerdo da frente, visto da rua, do lado de fora do lote.
        /// Devolve quanto o texto avança para a rua, em metros no modelo.
        /// </summary>
        public double Alinhamento()
        {
            var canto = No(_frente.A) - _u * _folga - _dentro * _folga;
            // O texto termina antes do canto e cresce para o lado da rua, mesmo quando é virado para ficar legível.
            var nota = Criar(canto, "Alinhamento predial",
                _invertido ? HorizontalTextAlignment.Left : HorizontalTextAlignment.Right,
                _invertido ? VerticalTextAlignment.Bottom : VerticalTextAlignment.Top);
            _doc.Regenerate();
            return UnitUtils.ConvertFromInternalUnits(nota.Height * _vista.Scale + _folga, UnitTypeId.Meters);
        }

        private TextNote Criar(XYZ onde, string texto, HorizontalTextAlignment horizontal, VerticalTextAlignment vertical)
        {
            var nota = TextNote.Create(_doc, _vista.Id, onde, texto, new TextNoteOptions(_tipo)
            {
                HorizontalAlignment = horizontal,
                VerticalAlignment = vertical,
                Rotation = _angulo
            });
            Marca.Gravar(nota);
            return nota;
        }

        private XYZ No(Ponto p) => new XYZ(Pes(p.X), Pes(p.Y), _vista.GenLevel.ProjectElevation);
        private static double Pes(double metros) => UnitUtils.ConvertToInternalUnits(metros, UnitTypeId.Meters);
    }
}
