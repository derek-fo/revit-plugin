using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Prancheta.Regras;

namespace Prancheta.Revit
{
    /// <summary>Desenha ou atualiza a vista de desenho "Quadro de áreas" no padrão de 3 colunas com células unidas.</summary>
    internal static class DesenhadorQuadro
    {
        public const string NomeVista = "Quadro de áreas";
        public const string NomeVistaAlternativa = "Quadro de áreas (" + Identidade.Nome + ")";
        public const string SufixoNegrito = " (" + Identidade.Nome + " - Negrito)";
        public const string SufixoVermelho = " (" + Identidade.Nome + " - Alerta)";
        public const string SufixoNegritoAntigo = " (" + Identidade.NomeAntigo + " - Negrito)";
        public const string SufixoVermelhoAntigo = " (" + Identidade.NomeAntigo + " - Alerta)";

        private class CelulaTexto
        {
            public TextNote Nota;
            public TextNote NotaPalavraTemp;
            public double XCentroMm;
            public double YCentroMm;
            public double AlturaRealMm;
            public double LargColMm;
            public string ChaveAviso;
            public string NomeExibir;
        }

        public static (ViewDrafting Vista, List<string> Avisos) Desenhar(
            Document doc,
            ResultadoMedicao medicao,
            RegistroEstudo estudo,
            PreferenciasQuadro prefs,
            DadosProgramaQuadro programa = null)
        {
            var avisos = new List<string>();
            if (estudo == null)
                avisos.Add("Sem estudo de viabilidade gravado: rode a viabilidade para preencher os limites.");
            if (medicao.PermeavelMaiorQueTerreno && medicao.AreaTerrenoReferencia.HasValue)
                avisos.Add($"Atenção: a área permeável ({medicao.AreaPermeavel:0.00} m²) é maior que a área do terreno ({medicao.AreaTerrenoReferencia:0.00} m²).");

            var tipoNormal = BuscarTipoTexto(doc, prefs.NomeTipoTexto);
            TextNoteType tipoNegrito;
            if (string.IsNullOrWhiteSpace(prefs.NomeTipoTextoNegrito)
                || string.Equals(prefs.NomeTipoTextoNegrito, JanelaEstiloQuadro.NegritoIgualAoNormal, StringComparison.OrdinalIgnoreCase))
            {
                tipoNegrito = null; // criado/reaproveitado dentro da transação
            }
            else
            {
                tipoNegrito = BuscarTipoTexto(doc, prefs.NomeTipoTextoNegrito);
            }
            var tipoTitulo = !string.IsNullOrWhiteSpace(prefs.NomeTipoTextoTitulo)
                ? BuscarTipoTexto(doc, prefs.NomeTipoTextoTitulo)
                : (tipoNegrito ?? tipoNormal);

            var estiloLinha = ObterEstilosLinha(doc)
                .FirstOrDefault(g => string.Equals(g.Name, prefs.NomeEstiloLinha, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException($"Estilo de linha \"{prefs.NomeEstiloLinha}\" não encontrado no projeto.");

            using var t = new Transaction(doc, "Atualizar quadro de áreas");
            try
            {
            t.Start();

            var vista = ObterOuCriarVista(doc, avisos);

            // 1. Ler edições do arquiteto e posição atual antes de apagar o quadro anterior
            var elemsParaApagar = new List<ElementId>();
            double minXPes = double.MaxValue;
            double maxYPes = double.MinValue;
            var temPosicaoAnterior = false;
            foreach (var elem in new FilteredElementCollector(doc, vista.Id).WhereElementIsNotElementType())
            {
                if (!QuadroGravado.EhElementoDoPlugin(elem)) continue;
                elemsParaApagar.Add(elem.Id);

                if (elem is DetailCurve dc && dc.GeometryCurve != null)
                {
                    var p0 = dc.GeometryCurve.GetEndPoint(0);
                    var p1 = dc.GeometryCurve.GetEndPoint(1);
                    minXPes = Math.Min(minXPes, Math.Min(p0.X, p1.X));
                    maxYPes = Math.Max(maxYPes, Math.Max(p0.Y, p1.Y));
                    temPosicaoAnterior = true;
                }

                if (elem is TextNote tn)
                {
                    var meta = QuadroGravado.LerMetaTexto(tn);
                    if (meta == null) continue;
                    var atual = NormalizarQuebras(tn.Text);
                    var original = NormalizarQuebras(meta.TextoOriginal);
                    var nomeExibir = !string.IsNullOrWhiteSpace(meta.NomeLinha) ? meta.NomeLinha : "item do quadro";

                    if ((meta.Coluna == 0 || meta.Coluna == 1) && !string.IsNullOrWhiteSpace(meta.Chave))
                    {
                        if (!string.Equals(atual, original, StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(atual))
                            prefs.NomesPersonalizados[meta.Chave] = atual;
                    }
                    else if (meta.Coluna == 2 && !string.IsNullOrWhiteSpace(meta.Chave))
                    {
                        if (meta.EhValorManual)
                        {
                            if (string.IsNullOrWhiteSpace(atual) || atual == "—")
                                prefs.ValoresManuais.Remove(meta.Chave);
                            else
                                prefs.ValoresManuais[meta.Chave] = atual;
                        }
                        else if (!string.Equals(atual, original, StringComparison.Ordinal))
                        {
                            avisos.Add($"O valor editado manualmente na linha \"{nomeExibir}\" foi recalculado pelo modelo.");
                        }
                    }
                }
            }

            if (elemsParaApagar.Count > 0) doc.Delete(elemsParaApagar);

            // 2. Montar tabela no padrão de 3 colunas com células unidas
            var tabela = QuadroAreas.Montar(
                medicao,
                estudo?.Entrada,
                estudo?.Limites,
                estudo?.LoteMundo,
                prefs.NomesPersonalizados,
                prefs.ValoresManuais,
                prefs.Opcoes,
                programa);

            var chavesAtuais = new HashSet<string>(tabela.TodasLinhas.Select(l => l.Chave), StringComparer.Ordinal);
            var chavesPavObsoletas = prefs.NomesPersonalizados.Keys
                .Where(k => k.StartsWith("areas.pav.", StringComparison.Ordinal) && !chavesAtuais.Contains(k))
                .ToList();
            foreach (var chaveObs in chavesPavObsoletas)
            {
                var nomeAntigo = prefs.NomesPersonalizados[chaveObs];
                prefs.NomesPersonalizados.Remove(chaveObs);
                avisos.Add($"O grupo de pavimentos mudou; o nome personalizado \"{nomeAntigo}\" foi descartado e voltou ao padrão.");
            }

            QuadroGravado.Gravar(doc, prefs);

            tipoNegrito ??= ObterOuCriarTipoNegrito(doc, tipoNormal);
            var tipoVermelhoNormal = ObterOuCriarTipoVermelho(doc, tipoNormal);
            var tipoVermelhoNegrito = ObterOuCriarTipoVermelho(doc, tipoNegrito);

            // 3. Larguras fixas proporcionais a 38 / 45 / 87 mm sobre a largura total gravada (padrão 170 mm)
            var escala = Math.Max(1, vista.Scale);
            var largTotalMm = prefs.LarguraTotalMm >= 60.0 ? prefs.LarguraTotalMm : 170.0;
            var largCol0Mm = largTotalMm * (38.0 / 170.0);
            var largCol1Mm = largTotalMm * (45.0 / 170.0);
            var largCol2Mm = largTotalMm - largCol0Mm - largCol1Mm;
            var largUnidaMm = largCol0Mm + largCol1Mm;

            double Pes(double mm) => UnitUtils.ConvertToInternalUnits((mm * escala) / 1000.0, UnitTypeId.Meters);
            double PapelParaPes(double mm) => UnitUtils.ConvertToInternalUnits(mm / 1000.0, UnitTypeId.Meters);
            double PesPapelParaMm(double pes) => UnitUtils.ConvertFromInternalUnits(pes, UnitTypeId.Meters) * 1000.0;
            double PesVistaParaMm(double pes) => (UnitUtils.ConvertFromInternalUnits(pes, UnitTypeId.Meters) * 1000.0) / escala;

            var origemXMm = temPosicaoAnterior ? PesVistaParaMm(minXPes) : 0.0;
            var origemYMm = temPosicaoAnterior ? PesVistaParaMm(maxYPes) : 0.0;

            var textosCriados = new List<CelulaTexto>();
            var tempsParaApagar = new List<ElementId>();

            CelulaTexto CriarTexto(double xColMm, double largColMm, string conteudo, TextNoteType tipo, string chave, string nomeLinha, int coluna, bool ehValorManual, string chaveAviso)
            {
                if (string.IsNullOrEmpty(conteudo)) return null;
                var minWidth = TextElement.GetMinimumAllowedWidth(doc, tipo.Id);
                var maxWidth = TextElement.GetMaximumAllowedWidth(doc, tipo.Id);
                // TextNote.Create recebe width em pés no papel (sem multiplicar pela escala da vista).
                var larguraTexto = Math.Max(minWidth, Math.Min(maxWidth, PapelParaPes(Math.Max(1.0, largColMm - 1.0))));
                var opts = new TextNoteOptions(tipo.Id)
                {
                    HorizontalAlignment = HorizontalTextAlignment.Center
                };
                var tn = TextNote.Create(doc, vista.Id, new XYZ(Pes(origemXMm + xColMm + largColMm / 2.0), Pes(origemYMm), 0), larguraTexto, conteudo, opts);
                if (!string.IsNullOrEmpty(chave))
                {
                    QuadroGravado.MarcarTexto(tn, new MetaTextoQuadro
                    {
                        Chave = chave,
                        NomeLinha = nomeLinha,
                        Coluna = coluna,
                        TextoOriginal = conteudo,
                        EhValorManual = ehValorManual
                    });
                }
                else
                {
                    QuadroGravado.MarcarElemento(tn);
                }

                // Mede apenas a palavra mais longa com um TextNote temporário sem quebra para evitar avisos falsos da margem.
                TextNote notaPalavraTemp = null;
                var palavraMaisLonga = PalavraMaisLonga(conteudo);
                if (!string.IsNullOrEmpty(palavraMaisLonga))
                {
                    notaPalavraTemp = TextNote.Create(doc, vista.Id, XYZ.Zero, palavraMaisLonga, new TextNoteOptions(tipo.Id));
                    tempsParaApagar.Add(notaPalavraTemp.Id);
                }

                var cel = new CelulaTexto
                {
                    Nota = tn,
                    NotaPalavraTemp = notaPalavraTemp,
                    XCentroMm = origemXMm + xColMm + largColMm / 2.0,
                    LargColMm = largColMm,
                    ChaveAviso = chaveAviso,
                    NomeExibir = nomeLinha
                };
                textosCriados.Add(cel);
                return cel;
            }

            // Passo A: criar todos os textos com largura fixa para que quebrem dentro da coluna
            var celTitulo = CriarTexto(0, largTotalMm, tabela.Titulo, tipoTitulo, "", tabela.Titulo, -1, false, "titulo");
            var gruposRender = new List<(GrupoQuadro Grupo, CelulaTexto TextoGrupo, List<(LinhaQuadro Linha, CelulaTexto TextoLinha, CelulaTexto TextoValor)> Linhas)>();

            foreach (var grupo in tabela.Grupos)
            {
                CelulaTexto celGrupo;
                if (grupo.GrupoUnido)
                {
                    var primeira = grupo.Linhas[0];
                    celGrupo = CriarTexto(0, largUnidaMm, grupo.Nome, tipoNormal, grupo.Chave, grupo.Nome, 0, false, primeira.Chave);
                    var tipoVal = primeira.Excesso
                        ? (primeira.NegritoValor ? tipoVermelhoNegrito : tipoVermelhoNormal)
                        : (primeira.NegritoValor ? tipoNegrito : tipoNormal);
                    var celVal = CriarTexto(largUnidaMm, largCol2Mm, primeira.Valor, tipoVal, primeira.Chave, grupo.Nome, 2, primeira.NaoMedido, primeira.Chave);
                    gruposRender.Add((grupo, celGrupo, new List<(LinhaQuadro, CelulaTexto, CelulaTexto)> { (primeira, null, celVal) }));
                }
                else
                {
                    celGrupo = CriarTexto(0, largCol0Mm, grupo.Nome, tipoNormal, grupo.Chave, grupo.Nome, 0, false, grupo.Chave);
                    var listaLinhas = new List<(LinhaQuadro, CelulaTexto, CelulaTexto)>();
                    foreach (var linha in grupo.Linhas)
                    {
                        var tipoLin = linha.NegritoLinha ? tipoNegrito : tipoNormal;
                        var nomeExibir = $"{grupo.Nome} — {linha.Linha}";
                        var celLin = CriarTexto(largCol0Mm, largCol1Mm, linha.Linha, tipoLin, linha.Chave, nomeExibir, 1, false, linha.Chave);

                        var tipoVal = linha.Excesso
                            ? (linha.NegritoValor ? tipoVermelhoNegrito : tipoVermelhoNormal)
                            : (linha.NegritoValor ? tipoNegrito : tipoNormal);
                        var celVal = CriarTexto(largUnidaMm, largCol2Mm, linha.Valor, tipoVal, linha.Chave, nomeExibir, 2, linha.NaoMedido, linha.Chave);
                        listaLinhas.Add((linha, celLin, celVal));
                    }
                    gruposRender.Add((grupo, celGrupo, listaLinhas));
                }
            }

            // Passo B: regenerar para medir TextElement.Height e TextElement.Width (ambos em pés no papel, sem escala nem margem)
            doc.Regenerate();

            var linhasAvisadasLargura = new HashSet<string>(StringComparer.Ordinal);
            foreach (var cel in textosCriados)
            {
                cel.AlturaRealMm = PesPapelParaMm(cel.Nota.Height);
                if (cel.NotaPalavraTemp != null)
                {
                    var largPalavraMm = PesPapelParaMm(cel.NotaPalavraTemp.Width);
                    var caixaMm = Math.Max(1.0, cel.LargColMm - 1.0);
                    if (largPalavraMm > caixaMm + 0.1 && linhasAvisadasLargura.Add(cel.ChaveAviso))
                    {
                        avisos.Add($"A palavra mais longa de \"{cel.NomeExibir}\" não coube na largura da coluna ({cel.LargColMm:0.#} mm) com o tipo de texto escolhido.");
                    }
                }
            }

            if (tempsParaApagar.Count > 0) doc.Delete(tempsParaApagar);

            // Passo C: definir alturas das linhas (mínimo 10 mm; cresce se texto quebrou) e posicionar os textos
            var alturaTituloMm = Math.Max(10.0, (celTitulo?.AlturaRealMm ?? 0) + 3.0);
            var yAtualMm = origemYMm;

            void LinhaHorizontal(double xIniMm, double xFimMm, double yMm)
            {
                var seg = Line.CreateBound(new XYZ(Pes(origemXMm + xIniMm), Pes(yMm), 0), new XYZ(Pes(origemXMm + xFimMm), Pes(yMm), 0));
                var dc = doc.Create.NewDetailCurve(vista, seg);
                dc.LineStyle = estiloLinha;
                QuadroGravado.MarcarElemento(dc);
            }

            void LinhaVertical(double xMm, double yTopoMm, double yBaseMm)
            {
                var seg = Line.CreateBound(new XYZ(Pes(origemXMm + xMm), Pes(yTopoMm), 0), new XYZ(Pes(origemXMm + xMm), Pes(yBaseMm), 0));
                var dc = doc.Create.NewDetailCurve(vista, seg);
                dc.LineStyle = estiloLinha;
                QuadroGravado.MarcarElemento(dc);
            }

            void PosicionarTexto(CelulaTexto cel)
            {
                if (cel == null) return;
                var bb = cel.Nota.get_BoundingBox(vista);
                if (bb == null) return;
                var atualX = (bb.Min.X + bb.Max.X) / 2.0;
                var atualY = (bb.Min.Y + bb.Max.Y) / 2.0;
                var delta = new XYZ(Pes(cel.XCentroMm) - atualX, Pes(cel.YCentroMm) - atualY, 0);
                if (delta.GetLength() > 1e-6)
                    ElementTransformUtils.MoveElement(doc, cel.Nota.Id, delta);
            }

            LinhaHorizontal(0, largTotalMm, yAtualMm);
            if (celTitulo != null)
            {
                celTitulo.YCentroMm = yAtualMm - alturaTituloMm / 2.0;
                PosicionarTexto(celTitulo);
            }
            yAtualMm -= alturaTituloMm;
            LinhaHorizontal(0, largTotalMm, yAtualMm);

            var yTopoDadosMm = yAtualMm;
            foreach (var item in gruposRender)
            {
                var yInicioGrupoMm = yAtualMm;
                var alturasLinhas = new List<double>(item.Linhas.Count);

                foreach (var l in item.Linhas)
                {
                    var maxTextoMm = Math.Max(l.TextoLinha?.AlturaRealMm ?? 0, l.TextoValor?.AlturaRealMm ?? 0);
                    if (item.Grupo.GrupoUnido)
                        maxTextoMm = Math.Max(maxTextoMm, item.TextoGrupo?.AlturaRealMm ?? 0);
                    alturasLinhas.Add(Math.Max(10.0, maxTextoMm + 3.0));
                }

                // Se o texto do grupo unido verticalmente for mais alto que a soma das sublinhas, amplia as sublinhas
                var somaGrupoMm = alturasLinhas.Sum();
                var minGrupoMm = (item.TextoGrupo?.AlturaRealMm ?? 0) + 3.0;
                if (minGrupoMm > somaGrupoMm && alturasLinhas.Count > 0)
                {
                    var extra = (minGrupoMm - somaGrupoMm) / alturasLinhas.Count;
                    for (var k = 0; k < alturasLinhas.Count; k++) alturasLinhas[k] += extra;
                }

                for (var k = 0; k < item.Linhas.Count; k++)
                {
                    var h = alturasLinhas[k];
                    var yCentro = yAtualMm - h / 2.0;
                    var (_, celLin, celVal) = item.Linhas[k];

                    if (celLin != null) { celLin.YCentroMm = yCentro; PosicionarTexto(celLin); }
                    if (celVal != null) { celVal.YCentroMm = yCentro; PosicionarTexto(celVal); }

                    yAtualMm -= h;
                    var ehUltimaDoGrupo = k == item.Linhas.Count - 1;
                    if (ehUltimaDoGrupo)
                        LinhaHorizontal(0, largTotalMm, yAtualMm);
                    else
                        LinhaHorizontal(largCol0Mm, largTotalMm, yAtualMm);
                }

                if (item.TextoGrupo != null)
                {
                    item.TextoGrupo.YCentroMm = (yInicioGrupoMm + yAtualMm) / 2.0;
                    PosicionarTexto(item.TextoGrupo);
                }

                // Divisórias verticais do grupo (col 0 | col 1 só quando não unido; col 1 | col 2 sempre)
                if (!item.Grupo.GrupoUnido)
                    LinhaVertical(largCol0Mm, yInicioGrupoMm, yAtualMm);
                LinhaVertical(largUnidaMm, yInicioGrupoMm, yAtualMm);
            }

            // Bordas externas
            LinhaVertical(0, origemYMm, yAtualMm);
            LinhaVertical(largTotalMm, origemYMm, yAtualMm);

            t.Commit();
            return (vista, avisos);
            }
            catch
            {
                if (t.HasStarted() && !t.HasEnded()) t.RollBack();
                throw;
            }
        }

        private static TextNoteType BuscarTipoTexto(Document doc, string nome) =>
            new FilteredElementCollector(doc)
                .OfClass(typeof(TextNoteType))
                .Cast<TextNoteType>()
                .FirstOrDefault(t => string.Equals(t.Name, nome, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Tipo de texto \"{nome}\" não encontrado no projeto.");

        public static IList<GraphicsStyle> ObterEstilosLinha(Document doc)
        {
            var cat = Category.GetCategory(doc, BuiltInCategory.OST_Lines);
            if (cat?.SubCategories == null) return new List<GraphicsStyle>();
            return cat.SubCategories
                .Cast<Category>()
                .Select(c => c.GetGraphicsStyle(GraphicsStyleType.Projection))
                .Where(g => g != null)
                .OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static ViewDrafting ObterOuCriarVista(Document doc, List<string> avisos)
        {
            var existentes = new FilteredElementCollector(doc)
                .OfClass(typeof(ViewDrafting))
                .Cast<ViewDrafting>()
                .Where(v => !v.IsTemplate)
                .ToList();

            var marcada = existentes.FirstOrDefault(QuadroGravado.EhVistaDoPlugin);
            if (marcada != null) return marcada;

            var nomesVistas = new HashSet<string>(
                new FilteredElementCollector(doc).OfClass(typeof(View)).Cast<View>().Select(v => v.Name),
                StringComparer.OrdinalIgnoreCase);

            var nomeEscolhido = NomeVista;
            if (nomesVistas.Contains(NomeVista))
            {
                nomeEscolhido = NomeDisponivel(nomesVistas, NomeVistaAlternativa);
                avisos.Add($"Já existia uma vista \"{NomeVista}\" sem marca do plugin; o quadro foi criado em \"{nomeEscolhido}\".");
            }

            var tipo = new FilteredElementCollector(doc)
                .OfClass(typeof(ViewFamilyType))
                .Cast<ViewFamilyType>()
                .FirstOrDefault(v => v.ViewFamily == ViewFamily.Drafting)
                ?? throw new InvalidOperationException("Nenhum tipo de vista de desenho encontrado no projeto.");

            var nova = ViewDrafting.Create(doc, tipo.Id);
            nova.Name = nomeEscolhido;
            nova.Scale = 100;
            QuadroGravado.MarcarVista(nova);
            return nova;
        }

        private static string NomeDisponivel(HashSet<string> existentes, string baseNome)
        {
            if (!existentes.Contains(baseNome)) return baseNome;
            for (var i = 2; i < 100; i++)
            {
                var cand = $"{baseNome} ({i})";
                if (!existentes.Contains(cand)) return cand;
            }
            return baseNome + " " + Guid.NewGuid().ToString("N").Substring(0, 4);
        }

        private static TextNoteType ObterOuCriarTipoNegrito(Document doc, TextNoteType baseTipo)
        {
            var nomeNegrito = baseTipo.Name + SufixoNegrito;
            var existente = new FilteredElementCollector(doc)
                .OfClass(typeof(TextNoteType))
                .Cast<TextNoteType>()
                .FirstOrDefault(t => string.Equals(t.Name, nomeNegrito, StringComparison.OrdinalIgnoreCase));
            if (existente != null) return existente;

            if (baseTipo.Duplicate(nomeNegrito) is TextNoteType novo)
            {
                var boldParam = novo.get_Parameter(BuiltInParameter.TEXT_STYLE_BOLD);
                if (boldParam != null && !boldParam.IsReadOnly)
                    boldParam.Set(1);
                return novo;
            }
            return baseTipo;
        }

        private static string PalavraMaisLonga(string texto)
        {
            if (string.IsNullOrWhiteSpace(texto)) return "";
            var partes = texto.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            var maior = "";
            foreach (var p in partes)
                if (p.Length > maior.Length) maior = p;
            return maior;
        }

        private static TextNoteType ObterOuCriarTipoVermelho(Document doc, TextNoteType baseTipo)
        {
            var nomeVermelho = baseTipo.Name + SufixoVermelho;
            var existente = new FilteredElementCollector(doc)
                .OfClass(typeof(TextNoteType))
                .Cast<TextNoteType>()
                .FirstOrDefault(t => string.Equals(t.Name, nomeVermelho, StringComparison.OrdinalIgnoreCase));
            if (existente != null) return existente;

            if (baseTipo.Duplicate(nomeVermelho) is TextNoteType novo)
            {
                var corParam = novo.get_Parameter(BuiltInParameter.LINE_COLOR);
                if (corParam != null && !corParam.IsReadOnly)
                    corParam.Set(200 + (30 << 8) + (30 << 16));
                return novo;
            }
            return baseTipo;
        }

        private static string NormalizarQuebras(string s) =>
            (s ?? "").Replace("\r\n", "\n").Trim();
    }
}
