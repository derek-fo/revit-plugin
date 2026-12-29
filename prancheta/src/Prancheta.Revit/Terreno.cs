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

            // As linhas de apoio só mostram o que já foi marcado. O grupo é desfeito no final (restaura o plano anterior em 3D).
            using (var grupo = new TransactionGroup(doc, "Marcar terreno"))
            {
                grupo.Start();
                try
                {
                    if (doc.ActiveView is View3D)
                    {
                        var niveis = new FilteredElementCollector(doc).OfClass(typeof(Level)).Cast<Level>().OrderBy(n => n.ProjectElevation).ToList();
                        var sugerido = Chamado(niveis, "calcada", "passeio") ?? Chamado(niveis, "terreno")
                            ?? niveis.OrderBy(n => Math.Abs(n.ProjectElevation)).FirstOrDefault();
                        if (sugerido != null) DefinirPlanoTemporario(doc, sugerido.ProjectElevation);
                    }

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
            var gravado = EstudoGravado.Ler(doc);
            return new
            {
                projeto = doc.Title,
                sugerido = sugerido?.UniqueId ?? "",
                niveis = niveis.Select(n => new { id = n.UniqueId, nome = n.Name, cota = Math.Round(Metros(n.ProjectElevation), 3) }).ToList(),
                cotaTerreoNivel = MedicaoProjeto.AcharCotaTerreo(niveis.Select(n => (n.Name, Math.Round(Metros(n.ProjectElevation), 3)))),
                platibandaNiveis = MedicaoProjeto.AlturaPlatibandaDosNiveis(niveis.Select(n => (n.Name, Metros(n.ProjectElevation)))),
                estudoGravado = gravado?.Limites == null ? null : new
                {
                    regime = gravado.Limites.RegimeNome,
                    data = gravado.Data,
                    versao = gravado.Versao,
                    alturaMaxima = gravado.Limites.Altura?.Maxima ?? 0,
                    balanco = gravado.Limites.Balanco?.Valor
                }
            };
        }

        public static object AlturasNiveis(UIApplication app, string baseId, double cotaTerreo)
        {
            var doc = app.ActiveUIDocument?.Document;
            if (doc == null || doc.IsFamilyDocument) return new { alturas = new List<double>(), detalhes = new object[0] };
            var niveis = new FilteredElementCollector(doc).OfClass(typeof(Level)).Cast<Level>().ToList();
            var baseNivel = niveis.FirstOrDefault(n => n.UniqueId == baseId);
            if (baseNivel == null) return new { alturas = new List<double>(), detalhes = new object[0] };
            var cotaBase = Metros(baseNivel.ProjectElevation) + cotaTerreo;
            var detalhes = MedicaoProjeto.AlturasEntreNiveisDetalhe(
                niveis.Select(n => (n.Name, Metros(n.ProjectElevation))),
                cotaBase);
            return new
            {
                alturas = detalhes.Select(d => d.Altura).ToList(),
                detalhes = detalhes.Select(d => new { nome = d.NomeNivel, altura = d.Altura }).ToList()
            };
        }

        /// <summary>Recupera o estudo gravado no projeto ativo e restaura a posição do lote para redesenhar sem marcar de novo.</summary>
        public static object Continuar(UIApplication app)
        {
            var doc = app.ActiveUIDocument?.Document;
            if (doc == null || doc.IsFamilyDocument) throw new InvalidOperationException("Abra um projeto no Revit primeiro.");
            var gravado = EstudoGravado.Ler(doc) ?? throw new InvalidOperationException("Este projeto ainda não tem um estudo gravado.");

            var marcacao = "";
            if (gravado.LoteMundo != null && gravado.LoteMundo.Count >= 2)
            {
                var a = gravado.LoteMundo[0];
                var b = gravado.LoteMundo[1];
                var dx = b.X - a.X;
                var dy = b.Y - a.Y;
                var comp = Math.Sqrt(dx * dx + dy * dy);
                if (comp > 0.01)
                {
                    marcacao = Guid.NewGuid().ToString("N");
                    _ultima = new Posicao
                    {
                        Id = marcacao,
                        Doc = doc,
                        Origem = new XYZ(Pes(a.X), Pes(a.Y), 0),
                        Ex = new XYZ(dx / comp, dy / comp, 0)
                    };
                }
            }

            return new { entrada = gravado.Entrada, cenarioId = gravado.CenarioId, marcacao };
        }

        public static object Desenhar(UIApplication app, Entrada entrada, Cenario cenario, string idNivel)
        {
            var uidoc = Conferir(app);
            var doc = uidoc.Document;
            var frente = entrada.Poligono != null ? Poligonos.Lado(entrada.Poligono, 0) : entrada.Testadas.Sum();
            var aviso = "";
            // A base vem do nível escolhido, e não da planta em que a pessoa clicou.
            var nivel = (string.IsNullOrEmpty(idNivel) ? null : doc.GetElement(idNivel)) as Level
                ?? throw new InvalidOperationException("O nível escolhido não existe neste projeto. Escolha a base do volume de novo.");

            var posicao = !string.IsNullOrEmpty(entrada.Marcacao) && _ultima != null && _ultima.Id == entrada.Marcacao && _ultima.Doc.IsValidObject && _ultima.Doc.Equals(doc) ? _ultima : null;
            if (posicao == null)
            {
                XYZ a, b;
                using (var grupo = new TransactionGroup(doc, "Marcar frente"))
                {
                    grupo.Start();
                    try
                    {
                        if (doc.ActiveView is View3D)
                            DefinirPlanoTemporario(doc, nivel.ProjectElevation);

                        a = uidoc.Selection.PickPoint(ObjectSnapTypes.Endpoints | ObjectSnapTypes.Intersections, "FRENTE do terreno: canto ESQUERDO, visto da rua");
                        b = uidoc.Selection.PickPoint(ObjectSnapTypes.Endpoints | ObjectSnapTypes.Intersections, "FRENTE do terreno: canto DIREITO, visto da rua");
                    }
                    finally { grupo.RollBack(); }
                }
                if (Plano(a, b) < Pes(0.5)) throw new InvalidOperationException("Os dois cantos estão muito próximos. Tente de novo.");
                posicao = new Posicao { Doc = doc, Origem = a, Ex = new XYZ(b.X - a.X, b.Y - a.Y, 0).Normalize() };
                var medida = Metros(Plano(a, b));
                if (Math.Abs(medida - frente) > 0.10)
                    aviso = string.Format(Br, " Atenção: os cliques medem {0:0.00} m, mas a frente do estudo tem {1:0.00} m. Foi usada a do estudo.", medida, frente);
            }

            posicao = new Posicao { Doc = doc, Ex = posicao.Ex, Origem = new XYZ(posicao.Origem.X, posicao.Origem.Y, nivel.ProjectElevation) };
            var substituiu = false;
            using (var t = new Transaction(doc, "Desenhar envoltória"))
            {
                t.Start();
                // Troca só o desenho anterior do plugin. Nada mais do projeto é apagado.
                var antigos = new FilteredElementCollector(doc).OfClass(typeof(DirectShape)).Cast<DirectShape>()
                    .Where(d => d.ApplicationId == Marca).Select(d => d.Id).ToList();
                if (antigos.Count > 0)
                {
                    try { doc.Delete(antigos); }
                    catch (Exception ex)
                    {
                        t.RollBack();
                        throw new InvalidOperationException("Não foi possível apagar o volume anterior do plugin. Nenhum elemento novo foi criado.", ex);
                    }
                    if (antigos.Any(id => doc.GetElement(id) != null))
                    {
                        t.RollBack();
                        throw new InvalidOperationException("Parte do volume anterior do plugin não pôde ser apagada. Nenhum elemento novo foi criado.");
                    }
                    substituiu = true;
                }

                Criar(doc, "Lote", Lotes(entrada, cenario).Select(l => Prisma(posicao, l, -0.05, 0.05)).ToList(), "Lote informado no estudo de viabilidade");
                var nota = string.Format(Br, "{0}: até {1:N0} m² de projeção, {2} pavimentos, {3:N0} m² construídos. Estudo preliminar.",
                    cenario.Nome, cenario.Projecao, cenario.Pavimentos, cenario.AreaConstruida);
                if (entrada.UsarFolgasAlturaToda)
                    nota += " Folga usada na altura toda: prática já aprovada, mas o CO, art. 18, §4º, trata do térreo. Confirmar com a prefeitura.";

                var vista = new OverrideGraphicSettings();
                vista.SetSurfaceTransparency(60);
                foreach (var bloco in cenario.Blocos)
                {
                    var forma = Criar(doc, bloco.Nome, new List<GeometryObject> { Prisma(posicao, bloco.Pontos, bloco.Base, bloco.Altura) }, nota);
                    doc.ActiveView.SetElementOverrides(forma.Id, vista);
                }

                if (cenario.AlturaContornoMaximo.HasValue)
                {
                    var arestas = cenario.Volumes.SelectMany(v => ContornoLinhas(posicao, v.Pontos, cenario.AlturaContornoMaximo.Value)).ToList();
                    if (arestas.Count > 0)
                        Criar(doc, "Altura máxima", arestas, string.Format(Br, "Altura máxima do regime ({0:0.##} m).", cenario.Altura));
                }

                EstudoGravado.Gravar(doc, entrada, cenario.Limites, ContornoLoteMundo(posicao, entrada), cenario.Id);
                if (t.Commit() != TransactionStatus.Committed) throw new InvalidOperationException("O Revit recusou o desenho.");
            }
            var terreo = entrada.CotaTerreo == 0 ? "" : string.Format(Br, ", com o térreo {0:0.00} m {1} dele", Math.Abs(entrada.CotaTerreo), entrada.CotaTerreo > 0 ? "acima" : "abaixo");
            var avisoTo = string.IsNullOrEmpty(cenario.AvisoTaxaOcupacao) ? "" : " " + cenario.AvisoTaxaOcupacao;
            var usaNiveis = cenario.UsouNiveis;
            var origemAlt = usaNiveis ? "níveis do projeto" : string.Format(Br, "padrão de {0:0.00} m", cenario.AlturaTipo);
            var detalhes = usaNiveis
                ? MedicaoProjeto.AlturasEntreNiveisDetalhe(
                    new FilteredElementCollector(doc).OfClass(typeof(Level)).Cast<Level>().Select(n => (n.Name, Metros(n.ProjectElevation))),
                    Metros(nivel.ProjectElevation) + entrada.CotaTerreo)
                : new List<(string NomeNivel, double Altura)>();
            var listaAlt = string.Join(", ", cenario.AlturasUsadas.Select((h, idx) =>
            {
                var rotulo = idx < detalhes.Count ? detalhes[idx].NomeNivel : $"{idx + 1}º pav.";
                return string.Format(Br, "{0}: {1:0.00} m", rotulo, h);
            }));
            var prefixoSub = substituiu ? "Volume anterior substituído. " : "";
            return new { mensagem = prefixoSub + string.Format(Br, "Envoltória desenhada com {0} pavimentos a partir do nível {1} ({2:0.00} m){3}. Alturas ({4}): {5}. Limites gravados no projeto.", cenario.Pavimentos, nivel.Name, Metros(nivel.ProjectElevation), terreo, origemAlt, listaAlt) + aviso + avisoTo };
        }

        private static List<Ponto> ContornoLoteMundo(Posicao o, Entrada e)
        {
            var local = e.Poligono ?? new List<Ponto>
            {
                new Ponto(0, 0),
                new Ponto(e.Testadas.Sum(), 0),
                new Ponto(e.Testadas.Sum(), e.Profundidade),
                new Ponto(0, e.Profundidade)
            };
            return local.Select(p =>
            {
                var w = o.Origem + o.Ex * Pes(p.X) + o.Ey * Pes(p.Y);
                return new Ponto(Metros(w.X), Metros(w.Y));
            }).ToList();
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

        private static UIDocument Conferir(UIApplication app)
        {
            var uidoc = app.ActiveUIDocument ?? throw new InvalidOperationException("Abra um projeto no Revit primeiro.");
            var doc = uidoc.Document;
            if (doc.IsFamilyDocument) throw new InvalidOperationException("Abra um projeto. O arquivo atual é uma família.");
            if (doc.IsReadOnly) throw new InvalidOperationException("Este projeto está aberto só para leitura.");
            if (doc.ActiveView is View3D v3d)
            {
                if (v3d.IsPerspective)
                    throw new InvalidOperationException("Esta vista 3D está em perspectiva. Abra uma vista 3D ortogonal ou uma planta.");
                return uidoc;
            }
            if (doc.ActiveView is ViewPlan) return uidoc;
            throw new InvalidOperationException("Não é possível marcar ou desenhar em folha, corte ou elevação. Abra uma planta ou uma vista 3D ortogonal.");
        }

        private static void DefinirPlanoTemporario(Document doc, double elevacaoPes)
        {
            using (var t = new Transaction(doc, "Plano de trabalho temporário"))
            {
                t.Start();
                var sp = SketchPlane.Create(doc, Plane.CreateByNormalAndOrigin(XYZ.BasisZ, new XYZ(0, 0, elevacaoPes)));
                doc.ActiveView.SketchPlane = sp;
                t.Commit();
            }
        }

        private static void Apoio(Document doc, XYZ a, XYZ b)
        {
            using (var t = new Transaction(doc, "Linha de apoio"))
            {
                t.Start();
                try
                {
                    var seg = Line.CreateBound(a, new XYZ(b.X, b.Y, a.Z));
                    if (doc.ActiveView is View3D)
                        doc.Create.NewModelCurve(seg, doc.ActiveView.SketchPlane);
                    else
                        doc.Create.NewDetailCurve(doc.ActiveView, seg);
                    t.Commit();
                }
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

        private static IEnumerable<GeometryObject> ContornoLinhas(Posicao o, List<Ponto> contorno, double z)
        {
            var c = contorno.Select(p => o.Origem + o.Ex * Pes(p.X) + o.Ey * Pes(p.Y) + XYZ.BasisZ * Pes(z)).ToList();
            for (var i = 0; i < c.Count; i++)
                yield return Line.CreateBound(c[i], c[(i + 1) % c.Count]);
        }

        /// <summary>Primeiro nível, de baixo para cima, cujo nome contém uma das palavras. Ignora maiúsculas e acentos.</summary>
        private static Level Chamado(List<Level> niveis, params string[] palavras) =>
            niveis.FirstOrDefault(n => palavras.Any(p => Br.CompareInfo.IndexOf(n.Name, p, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0));

        private static double Plano(XYZ a, XYZ b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
        private static double Pes(double metros) => UnitUtils.ConvertToInternalUnits(metros, UnitTypeId.Meters);
        private static double Metros(double pes) => UnitUtils.ConvertFromInternalUnits(pes, UnitTypeId.Meters);
    }
}
