using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Prancheta.Regras;

namespace Prancheta.Revit
{
    /// <summary>Desenha ou atualiza a vista de desenho "Quadro de áreas" preservando textos editados pelo arquiteto.</summary>
    internal static class DesenhadorQuadro
    {
        public const string NomeVista = "Quadro de áreas";
        private const string SufixoVermelho = " (Prancheta - Alerta)";

        public static (ViewDrafting Vista, List<string> Avisos) Desenhar(
            Document doc,
            ResultadoMedicao medicao,
            RegistroEstudo estudo,
            PreferenciasQuadro prefs)
        {
            var avisos = new List<string>();
            if (estudo == null)
                avisos.Add("Sem estudo de viabilidade gravado: rode a viabilidade para preencher os limites.");

            var tipoTexto = new FilteredElementCollector(doc)
                .OfClass(typeof(TextNoteType))
                .Cast<TextNoteType>()
                .FirstOrDefault(t => string.Equals(t.Name, prefs.NomeTipoTexto, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException($"Tipo de texto \"{prefs.NomeTipoTexto}\" não encontrado no projeto.");

            var estiloLinha = ObterEstilosLinha(doc)
                .FirstOrDefault(g => string.Equals(g.Name, prefs.NomeEstiloLinha, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException($"Estilo de linha \"{prefs.NomeEstiloLinha}\" não encontrado no projeto.");

            using var t = new Transaction(doc, "Atualizar quadro de áreas");
            t.Start();

            var vista = ObterOuCriarVista(doc);

            // 1. Ler edições do arquiteto antes de apagar o quadro anterior
            var elemsParaApagar = new List<ElementId>();
            foreach (var elem in new FilteredElementCollector(doc, vista.Id).WhereElementIsNotElementType())
            {
                if (!QuadroGravado.EhElementoDoPlugin(elem)) continue;
                elemsParaApagar.Add(elem.Id);

                if (elem is TextNote tn)
                {
                    var meta = QuadroGravado.LerMetaTexto(tn);
                    if (meta == null) continue;
                    var atual = NormalizarQuebras(tn.Text);
                    var original = NormalizarQuebras(meta.TextoOriginal);
                    if (string.Equals(atual, original, StringComparison.Ordinal)) continue;

                    if (meta.Coluna == 0 && !string.IsNullOrWhiteSpace(meta.Chave))
                    {
                        prefs.NomesPersonalizados[meta.Chave] = atual;
                    }
                    else if (meta.Coluna == 2 && original != "—")
                    {
                        avisos.Add($"O valor editado manualmente em \"{meta.Chave}\" foi recalculado pelo modelo.");
                    }
                }
            }

            if (elemsParaApagar.Count > 0) doc.Delete(elemsParaApagar);
            QuadroGravado.Gravar(doc, prefs);

            // 2. Montar tabela com os nomes personalizados preservados
            var tabela = QuadroAreas.Montar(
                medicao,
                estudo?.Entrada,
                estudo?.Limites,
                estudo?.LoteMundo,
                prefs.NomesPersonalizados);

            var tipoVermelho = ObterOuCriarTipoVermelho(doc, tipoTexto);

            // 3. Calcular dimensões em milímetros de papel × escala da vista
            var escala = Math.Max(1, vista.Scale);
            var tamTextoMm = ObterTamanhoTextoMm(tipoTexto);
            var larguraCharMm = tamTextoMm * 0.58;
            var folgaColunaMm = 8.0;

            var todas = tabela.TodasLinhas;
            var largCol0Mm = Math.Max(45.0, Math.Max("Item".Length, todas.Max(l => l.Item.Length)) * larguraCharMm + folgaColunaMm);
            var largCol1Mm = Math.Max(45.0, Math.Max("Limite".Length, todas.Max(l => l.Limite.Length)) * larguraCharMm + folgaColunaMm);
            var largCol2Mm = Math.Max(50.0, Math.Max("Projeto".Length, todas.Max(l => l.Projeto.Length)) * larguraCharMm + folgaColunaMm);

            var largTotalMm = largCol0Mm + largCol1Mm + largCol2Mm;
            var alturaLinhaMm = Math.Max(6.0, tamTextoMm * 2.4);
            var alturaGrupoMm = Math.Max(5.5, tamTextoMm * 2.2);
            var alturaTituloMm = Math.Max(8.0, tamTextoMm * 3.0);

            double Pes(double mm) => UnitUtils.ConvertToInternalUnits((mm * escala) / 1000.0, UnitTypeId.Meters);

            var yAtualMm = 0.0;

            void LinhaHorizontal(double yMm)
            {
                var seg = Line.CreateBound(new XYZ(0, Pes(yMm), 0), new XYZ(Pes(largTotalMm), Pes(yMm), 0));
                var dc = doc.Create.NewDetailCurve(vista, seg);
                dc.LineStyle = estiloLinha;
                QuadroGravado.MarcarElemento(dc);
            }

            void LinhaVertical(double xMm, double yTopoMm, double yBaseMm)
            {
                var seg = Line.CreateBound(new XYZ(Pes(xMm), Pes(yTopoMm), 0), new XYZ(Pes(xMm), Pes(yBaseMm), 0));
                var dc = doc.Create.NewDetailCurve(vista, seg);
                dc.LineStyle = estiloLinha;
                QuadroGravado.MarcarElemento(dc);
            }

            void EscreverTexto(double xMm, double yCentroMm, string conteudo, TextNoteType tipo, string chave, int coluna)
            {
                if (string.IsNullOrEmpty(conteudo)) return;
                var opts = new TextNoteOptions(tipo.Id)
                {
                    HorizontalAlignment = HorizontalTextAlignment.Left
                };
                var tn = TextNote.Create(doc, vista.Id, new XYZ(Pes(xMm + 2.0), Pes(yCentroMm + tamTextoMm * 0.65), 0), conteudo, opts);
                if (!string.IsNullOrEmpty(chave))
                    QuadroGravado.MarcarTexto(tn, new MetaTextoQuadro { Chave = chave, Coluna = coluna, TextoOriginal = conteudo });
                else
                    QuadroGravado.MarcarElemento(tn);
            }

            // Topo e Título
            LinhaHorizontal(yAtualMm);
            EscreverTexto(0, yAtualMm - alturaTituloMm / 2.0, tabela.Titulo, tipoTexto, "", -1);
            yAtualMm -= alturaTituloMm;
            LinhaHorizontal(yAtualMm);

            var yInicioColunasMm = yAtualMm;
            // Cabeçalho
            var yCabMm = yAtualMm - alturaLinhaMm / 2.0;
            EscreverTexto(0, yCabMm, "Item", tipoTexto, "", -1);
            EscreverTexto(largCol0Mm, yCabMm, "Limite", tipoTexto, "", -1);
            EscreverTexto(largCol0Mm + largCol1Mm, yCabMm, "Projeto", tipoTexto, "", -1);
            yAtualMm -= alturaLinhaMm;
            LinhaHorizontal(yAtualMm);

            // Grupos e linhas
            foreach (var grupo in tabela.Grupos)
            {
                EscreverTexto(0, yAtualMm - alturaGrupoMm / 2.0, grupo.Nome.ToUpperInvariant(), tipoTexto, "", -1);
                yAtualMm -= alturaGrupoMm;
                LinhaHorizontal(yAtualMm);

                foreach (var linha in grupo.Linhas)
                {
                    var yCentro = yAtualMm - alturaLinhaMm / 2.0;
                    EscreverTexto(0, yCentro, linha.Item, tipoTexto, linha.Chave, 0);
                    EscreverTexto(largCol0Mm, yCentro, linha.Limite, tipoTexto, linha.Chave, 1);
                    EscreverTexto(largCol0Mm + largCol1Mm, yCentro, linha.Projeto, linha.Excesso ? tipoVermelho : tipoTexto, linha.Chave, 2);

                    yAtualMm -= alturaLinhaMm;
                    LinhaHorizontal(yAtualMm);
                }
            }

            // Bordas e divisórias verticais
            LinhaVertical(0, 0, yAtualMm);
            LinhaVertical(largTotalMm, 0, yAtualMm);
            LinhaVertical(largCol0Mm, yInicioColunasMm, yAtualMm);
            LinhaVertical(largCol0Mm + largCol1Mm, yInicioColunasMm, yAtualMm);

            t.Commit();
            return (vista, avisos);
        }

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

        private static ViewDrafting ObterOuCriarVista(Document doc)
        {
            var existentes = new FilteredElementCollector(doc)
                .OfClass(typeof(ViewDrafting))
                .Cast<ViewDrafting>()
                .Where(v => !v.IsTemplate)
                .ToList();

            var marcada = existentes.FirstOrDefault(QuadroGravado.EhVistaDoPlugin);
            if (marcada != null) return marcada;

            var porNome = existentes.FirstOrDefault(v => string.Equals(v.Name, NomeVista, StringComparison.OrdinalIgnoreCase));
            if (porNome != null)
            {
                QuadroGravado.MarcarVista(porNome);
                return porNome;
            }

            var tipo = new FilteredElementCollector(doc)
                .OfClass(typeof(ViewFamilyType))
                .Cast<ViewFamilyType>()
                .FirstOrDefault(v => v.ViewFamily == ViewFamily.Drafting)
                ?? throw new InvalidOperationException("Nenhum tipo de vista de desenho encontrado no projeto.");

            var nova = ViewDrafting.Create(doc, tipo.Id);
            nova.Name = NomeVista;
            nova.Scale = 100;
            QuadroGravado.MarcarVista(nova);
            return nova;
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

        private static double ObterTamanhoTextoMm(TextNoteType tipo)
        {
            var p = tipo.get_Parameter(BuiltInParameter.TEXT_SIZE);
            if (p != null && p.StorageType == StorageType.Double)
                return UnitUtils.ConvertFromInternalUnits(p.AsDouble(), UnitTypeId.Millimeters);
            return 2.0;
        }

        private static string NormalizarQuebras(string s) =>
            (s ?? "").Replace("\r\n", "\n").Trim();
    }
}
