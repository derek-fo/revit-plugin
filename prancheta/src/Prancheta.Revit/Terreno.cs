using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using Prancheta.Regras;

namespace Prancheta.Revit
{
    /// <summary>Marca o terreno no Revit e desenha o lote e a envoltória.</summary>
    public static class Terreno
    {
        private const string Marca = "Prancheta.Viabilidade";
        private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

        /// <summary>Posição do lote no projeto. Origem no canto esquerdo da frente, Ex ao longo da frente.</summary>
        private class Posicao { public string Id; public Document Doc; public XYZ Origem; public XYZ Ex; public XYZ Ey => new XYZ(-Ex.Y, Ex.X, 0); }
        private static Posicao _ultima;

        /// <summary>Pede os cantos, começando pela frente, e devolve o contorno em metros.</summary>
        public static object Marcar(UIApplication app)
        {
            var uidoc = Conferir(app);
            var doc = uidoc.Document;
            var pontos = new List<XYZ>();

            // As linhas de apoio só mostram o que já foi marcado. O grupo é desfeito no final.
            using (var grupo = new TransactionGroup(doc, "Marcar terreno"))
            {
                grupo.Start();
                try
                {
                    while (true)
                    {
                        var texto = pontos.Count == 0 ? "FRENTE do terreno: canto ESQUERDO, visto da rua"
                            : pontos.Count == 1 ? "FRENTE do terreno: canto DIREITO, visto da rua"
                            : pontos.Count == 2 ? "Canto 3: siga contornando o terreno"
                            : $"Canto {pontos.Count + 1}, ou Esc se o último canto já foi marcado";
                        XYZ p;
                        try { p = uidoc.Selection.PickPoint(ObjectSnapTypes.Endpoints | ObjectSnapTypes.Intersections, texto); }
                        catch (Autodesk.Revit.Exceptions.OperationCanceledException)
                        {
                            if (pontos.Count >= 3) break;
                            throw;
                        }
                        if (pontos.Count >= 3 && Plano(p, pontos[0]) < Pes(0.05)) break; // voltou ao primeiro canto
                        if (pontos.Count > 0 && Plano(p, pontos[pontos.Count - 1]) < Pes(0.05)) continue; // clique repetido
                        if (pontos.Count > 0) Apoio(doc, pontos[pontos.Count - 1], p);
                        pontos.Add(p);
                    }
                }
                finally { grupo.RollBack(); }
            }

            // Se a pessoa contornou no outro sentido, inverte e mantém a mesma frente.
            var z = pontos[0].Z;
            var mundo = Poligonos.Orientar(pontos.Select(p => new Ponto(p.X, p.Y)).ToList());
            var origem = new XYZ(mundo[0].X, mundo[0].Y, z);
            var ex = new XYZ(mundo[1].X - mundo[0].X, mundo[1].Y - mundo[0].Y, 0).Normalize();
            var posicao = new Posicao { Id = Guid.NewGuid().ToString("N"), Doc = doc, Origem = origem, Ex = ex };
            var local = mundo.Select(p =>
            {
                double dx = p.X - origem.X, dy = p.Y - origem.Y;
                return new Ponto(Metros(dx * ex.X + dy * ex.Y), Metros(-dx * ex.Y + dy * ex.X));
            }).ToList();
            if (Poligonos.SeCruza(local)) throw new InvalidOperationException("Os lados do terreno se cruzaram. Marque os cantos na ordem, contornando o lote.");
            if (Poligonos.Area(local) < 10) throw new InvalidOperationException("A área marcada tem menos de 10 m². Confira os cantos e a unidade usada ao importar o DWG.");
            _ultima = posicao;
            Frente.Gravar(doc, new XYZ(mundo[0].X, mundo[0].Y, z), new XYZ(mundo[1].X, mundo[1].Y, z), posicao.Id);
            return new { marcacao = posicao.Id, poligono = local, lados = Poligonos.SugerirLados(local) };
        }

        /// <summary>Níveis do projeto aberto, de baixo para cima, com a sugestão de base.</summary>
        public static object Niveis(UIApplication app)
        {
            var doc = app.ActiveUIDocument?.Document;
            if (doc == null || doc.IsFamilyDocument) return new { projeto = "", sugerido = "", niveis = new object[0] };
            var niveis = new FilteredElementCollector(doc).OfClass(typeof(Level)).Cast<Level>().OrderBy(n => n.ProjectElevation).ToList();
            // Prefere "calçada" ou "passeio", depois "terreno". Sem eles, o mais próximo da cota zero.
            var sugerido = Chamado(niveis, "calcada", "passeio") ?? Chamado(niveis, "terreno")
                ?? niveis.OrderBy(n => Math.Abs(n.ProjectElevation)).FirstOrDefault();
            return new
            {
                projeto = doc.Title,
                sugerido = sugerido?.UniqueId ?? "",
                niveis = niveis.Select(n => new { id = n.UniqueId, nome = n.Name, cota = Math.Round(Metros(n.ProjectElevation), 3) }).ToList()
            };
        }

        public static object Desenhar(UIApplication app, Entrada entrada, Cenario cenario, string idNivel)
        {
            var uidoc = Conferir(app);
            var doc = uidoc.Document;
            var irregular = entrada.Poligono != null;
            var frente = irregular ? Poligonos.Lado(entrada.Poligono, 0) : entrada.Testadas.Sum();
            var aviso = "";
            // A base vem do nível escolhido, e não da planta em que a pessoa clicou.
            var nivel = (string.IsNullOrEmpty(idNivel) ? null : doc.GetElement(idNivel)) as Level
                ?? throw new InvalidOperationException("O nível escolhido não existe neste projeto. Escolha a base do volume de novo.");

            var posicao = irregular && _ultima != null && _ultima.Id == entrada.Marcacao && _ultima.Doc.IsValidObject && _ultima.Doc.Equals(doc) ? _ultima : null;
            if (posicao == null)
            {
                var a = uidoc.Selection.PickPoint(ObjectSnapTypes.Endpoints | ObjectSnapTypes.Intersections, "FRENTE do terreno: canto ESQUERDO, visto da rua");
                var b = uidoc.Selection.PickPoint(ObjectSnapTypes.Endpoints | ObjectSnapTypes.Intersections, "FRENTE do terreno: canto DIREITO, visto da rua");
                if (Plano(a, b) < Pes(0.5)) throw new InvalidOperationException("Os dois cantos estão muito próximos. Tente de novo.");
                posicao = new Posicao { Doc = doc, Origem = a, Ex = new XYZ(b.X - a.X, b.Y - a.Y, 0).Normalize() };
                Frente.Gravar(doc, a, b, entrada.Marcacao);
                var medida = Metros(Plano(a, b));
                if (Math.Abs(medida - frente) > 0.10)
                    aviso = string.Format(Br, " Atenção: os cliques medem {0:0.00} m, mas a frente do estudo tem {1:0.00} m. Foi usada a do estudo.", medida, frente);
            }

            posicao = new Posicao { Doc = doc, Ex = posicao.Ex, Origem = new XYZ(posicao.Origem.X, posicao.Origem.Y, nivel.ProjectElevation) };
            using (var t = new Transaction(doc, "Desenhar envoltória"))
            {
                t.Start();
                // Troca só o desenho anterior do plugin. Nada mais do projeto é apagado.
                var antigos = new FilteredElementCollector(doc).OfClass(typeof(DirectShape)).Cast<DirectShape>()
                    .Where(d => d.ApplicationId == Marca).Select(d => d.Id).ToList();
                if (antigos.Count > 0) doc.Delete(antigos);

                Criar(doc, "Lote", Lotes(entrada, cenario).Select(l => Prisma(posicao, l, -0.05, 0.05)).ToList(), "Lote informado no estudo de viabilidade");
                var nota = string.Format(Br, "{0}: até {1:N0} m² de projeção, {2} pavimentos, {3:N0} m² construídos. Estudo preliminar.",
                    cenario.Nome, cenario.Projecao, cenario.Pavimentos, cenario.AreaConstruida);
                var envoltoria = Criar(doc, "Envoltória " + cenario.Nome, cenario.Volumes.Select(v => Prisma(posicao, v.Pontos, v.Base, v.Altura)).ToList(), nota);

                var vista = new OverrideGraphicSettings();
                vista.SetSurfaceTransparency(60);
                doc.ActiveView.SetElementOverrides(envoltoria.Id, vista);
                if (t.Commit() != TransactionStatus.Committed) throw new InvalidOperationException("O Revit recusou o desenho.");
            }
            var terreo = entrada.CotaTerreo == 0 ? "" : string.Format(Br, ", com o térreo {0:0.00} m {1} dele", Math.Abs(entrada.CotaTerreo), entrada.CotaTerreo > 0 ? "acima" : "abaixo");
            return new { mensagem = string.Format(Br, "Envoltória desenhada a partir do nível {0} ({1:0.00} m){2}. Abra uma vista 3D para ver o volume.", nivel.Name, Metros(nivel.ProjectElevation), terreo) + aviso };
        }

        private static IEnumerable<List<Ponto>> Lotes(Entrada e, Cenario c)
        {
            if (e.Poligono != null) { yield return e.Poligono; yield break; }
            var x = 0.0;
            foreach (var w in c.Arranjo == "separados" ? e.Testadas : new List<double> { e.Testadas.Sum() })
            {
                yield return new List<Ponto> { new Ponto(x, 0), new Ponto(x + w, 0), new Ponto(x + w, e.Profundidade), new Ponto(x, e.Profundidade) };
                x += w;
            }
        }

        internal static UIDocument Conferir(UIApplication app)
        {
            var uidoc = app.ActiveUIDocument ?? throw new InvalidOperationException("Abra um projeto no Revit primeiro.");
            var doc = uidoc.Document;
            if (doc.IsFamilyDocument) throw new InvalidOperationException("Abra um projeto. O arquivo atual é uma família.");
            if (doc.IsReadOnly) throw new InvalidOperationException("Este projeto está aberto só para leitura.");
            if (!(doc.ActiveView is ViewPlan)) throw new InvalidOperationException("Abra uma planta, como a de implantação, e tente de novo.");
            return uidoc;
        }

        private static void Apoio(Document doc, XYZ a, XYZ b)
        {
            using (var t = new Transaction(doc, "Linha de apoio"))
            {
                t.Start();
                try { doc.Create.NewDetailCurve(doc.ActiveView, Line.CreateBound(a, new XYZ(b.X, b.Y, a.Z))); t.Commit(); }
                catch (Exception) { if (t.HasStarted() && !t.HasEnded()) t.RollBack(); } // é só visual: a marcação continua sem a linha
            }
        }

        private static DirectShape Criar(Document doc, string nome, IList<GeometryObject> solidos, string comentario)
        {
            // Modelo genérico aparece em qualquer vista. Massa costuma vir desligada.
            var forma = DirectShape.CreateElement(doc, new ElementId(BuiltInCategory.OST_GenericModel));
            forma.ApplicationId = Marca;
            forma.ApplicationDataId = nome;
            forma.SetShape(solidos);
            forma.SetName(nome);
            var p = forma.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS);
            if (p != null && !p.IsReadOnly) p.Set(comentario);
            return forma;
        }

        private static GeometryObject Prisma(Posicao o, List<Ponto> contorno, double z, double altura)
        {
            var c = contorno.Select(p => o.Origem + o.Ex * Pes(p.X) + o.Ey * Pes(p.Y) + XYZ.BasisZ * Pes(z)).ToList();
            var linha = new CurveLoop();
            for (var i = 0; i < c.Count; i++) linha.Append(Line.CreateBound(c[i], c[(i + 1) % c.Count]));
            return GeometryCreationUtilities.CreateExtrusionGeometry(new List<CurveLoop> { linha }, XYZ.BasisZ, Pes(altura));
        }

        /// <summary>Primeiro nível, de baixo para cima, cujo nome contém uma das palavras. Ignora maiúsculas e acentos.</summary>
        private static Level Chamado(List<Level> niveis, params string[] palavras) =>
            niveis.FirstOrDefault(n => palavras.Any(p => Br.CompareInfo.IndexOf(n.Name, p, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0));

        private static double Plano(XYZ a, XYZ b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
        private static double Pes(double metros) => UnitUtils.ConvertToInternalUnits(metros, UnitTypeId.Meters);
        private static double Metros(double pes) => UnitUtils.ConvertFromInternalUnits(pes, UnitTypeId.Meters);
    }
}
