using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Prancheta.Regras;

namespace Prancheta.Revit
{
    public class FaceDeParede
    {
        public Reference Referencia { get; set; }
        /// <summary>A face vista em planta, em metros. Nulo quando não serve para recuo.</summary>
        public Segmento Trecho { get; set; }
        /// <summary>Por que não serve para recuo.</summary>
        public string Motivo { get; set; }
    }

    public class ParedeDoLote
    {
        public ElementId Id { get; set; }
        public string Tipo { get; set; }
        public List<FaceDeParede> Faces { get; set; }
    }

    public class ResultadoParedes
    {
        public List<ParedeDoLote> Paredes { get; } = new List<ParedeDoLote>();
        public List<string> Avisos { get; } = new List<string>();
    }

    /// <summary>Passos 1.2 e 1.3: paredes dentro do lote e as duas faces de acabamento de cada uma.</summary>
    public static class FacesParedes
    {
        public static ResultadoParedes Coletar(Document doc, ViewPlan vista, ContornoDoLote contorno)
        {
            var resultado = new ResultadoParedes();
            var corte = AlturaDoCorte(vista);

            // Membro de parede empilhada volta para a parede dona, para não contar duas vezes.
            var paredes = new FilteredElementCollector(doc, vista.Id).OfClass(typeof(Wall)).Cast<Wall>()
                .Select(w => w.IsStackedWallMember ? (Wall)doc.GetElement(w.StackedWallOwnerId) : w)
                .GroupBy(w => w.Id).Select(g => g.First());

            foreach (var parede in paredes)
            {
                if (!(parede.Location is LocationCurve local)) continue;
                if (!Afastamentos.Dentro(Divisas.EmMetros(local.Curve.Evaluate(0.5, true)), contorno.Vertices)) continue;

                switch (parede.WallType.Kind)
                {
                    case WallKind.Basic:
                        Acrescentar(resultado, parede, corte);
                        break;
                    case WallKind.Stacked:
                        foreach (var membro in parede.GetStackedWallMemberIds().Select(id => (Wall)doc.GetElement(id)))
                        {
                            var caixa = membro.get_BoundingBox(null);
                            if (caixa != null && caixa.Min.Z <= corte && caixa.Max.Z >= corte) Acrescentar(resultado, membro, corte);
                        }
                        break;
                    case WallKind.Curtain:
                        resultado.Avisos.Add($"parede cortina não cotada ({parede.Id}).");
                        break;
                    default:
                        resultado.Avisos.Add($"parede {parede.Id} de tipo não reconhecido, não cotada.");
                        break;
                }
            }
            return resultado;
        }

        private static double AlturaDoCorte(ViewPlan vista)
        {
            var nivel = vista.GenLevel ?? throw new InvalidOperationException("Esta vista não tem nível. Abra uma planta baixa ou de implantação.");
            return nivel.ProjectElevation + vista.GetViewRange().GetOffset(PlanViewPlane.CutPlane);
        }

        private static void Acrescentar(ResultadoParedes resultado, Wall parede, double corte)
        {
            var faces = new List<FaceDeParede>();
            try
            {
                // Cada chamada devolve a face de acabamento de um lado. As camadas internas não entram.
                foreach (var lado in new[] { ShellLayerType.Exterior, ShellLayerType.Interior })
                    foreach (var referencia in HostObjectUtils.GetSideFaces(parede, lado))
                        faces.Add(Face(parede, referencia, corte));
            }
            catch (Autodesk.Revit.Exceptions.ApplicationException)
            {
                resultado.Avisos.Add($"não foi possível ler as faces da parede {parede.Id}.");
                return;
            }
            resultado.Paredes.Add(new ParedeDoLote { Id = parede.Id, Tipo = parede.WallType.Name, Faces = faces });
        }

        private static FaceDeParede Face(Wall parede, Reference referencia, double corte)
        {
            var resultado = new FaceDeParede { Referencia = referencia };
            if (!(parede.GetGeometryObjectFromReference(referencia) is PlanarFace face))
            {
                resultado.Motivo = "parede curva";
                return resultado;
            }
            if (Math.Abs(face.FaceNormal.Z) > 1e-6)
            {
                resultado.Motivo = "face inclinada";
                return resultado;
            }

            // Onde as arestas cruzam o plano de corte. Se a face não chega até ele, usa a face inteira.
            var noCorte = new List<XYZ>();
            var todos = new List<XYZ>();
            foreach (EdgeArray volta in face.EdgeLoops)
                foreach (Edge aresta in volta)
                {
                    var p = aresta.Tessellate();
                    todos.AddRange(p);
                    for (var i = 1; i < p.Count; i++)
                    {
                        XYZ a = p[i - 1], b = p[i];
                        if (Math.Abs(b.Z - a.Z) < 1e-9 || (a.Z - corte) * (b.Z - corte) > 0) continue;
                        noCorte.Add(a + (b - a) * ((corte - a.Z) / (b.Z - a.Z)));
                    }
                }

            var direcao = XYZ.BasisZ.CrossProduct(face.FaceNormal).Normalize();
            var ordenados = (noCorte.Count >= 2 ? noCorte : todos).OrderBy(p => p.DotProduct(direcao)).ToList();
            var trecho = new Segmento(Divisas.EmMetros(ordenados[0]), Divisas.EmMetros(ordenados[ordenados.Count - 1]));
            if (trecho.Comprimento < 0.01) resultado.Motivo = "face sem comprimento em planta";
            else resultado.Trecho = trecho;
            return resultado;
        }
    }
}
