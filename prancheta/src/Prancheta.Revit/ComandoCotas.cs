using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Prancheta.Regras;

namespace Prancheta.Revit
{
    /// <summary>Cotas do estudo de viabilidade: perímetro do lote, recuos, textos e relatório.</summary>
    [Transaction(TransactionMode.Manual)]
    public class ComandoCotas : IExternalCommand
    {
        private const string Titulo = "Cotas";
        private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

        public Result Execute(ExternalCommandData dados, ref string mensagem, ElementSet elementos)
        {
            try
            {
                var uidoc = Terreno.Conferir(dados.Application);
                var doc = uidoc.Document;
                var vista = (ViewPlan)doc.ActiveView;
                if (vista.IsTemplate) throw new InvalidOperationException("Abra uma planta. A vista atual é um modelo de vista.");

                var janela = new OpcoesCotas(
                    TiposDeCota(doc), TiposDeTexto(doc), Divisas.EstilosNaVista(doc, vista),
                    Preferencias.Ler(), NomePadrao(doc, ElementTypeGroup.LinearDimensionType), NomePadrao(doc, ElementTypeGroup.TextNoteType));
                new WindowInteropHelper(janela).Owner = dados.Application.MainWindowHandle;
                if (janela.ShowDialog() != true) return Result.Cancelled;
                var escolha = janela.Escolha;
                Preferencias.Salvar(escolha);

                var divisas = Divisas.Coletar(uidoc, vista, escolha.SelecionarNaTela ? null : escolha.EstiloLinha);
                var paredes = FacesParedes.Coletar(doc, vista, divisas.Contorno);
                var avisos = new List<string>(paredes.Avisos);
                var frente = Frente.Achar(uidoc, vista, divisas, avisos);
                Desenhar(doc, vista, escolha, divisas, paredes, frente, avisos);
                return Result.Succeeded;
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException) { return Result.Cancelled; }
            catch (InvalidOperationException e)
            {
                TaskDialog.Show(Titulo, e.Message);
                return Result.Cancelled;
            }
            catch (Exception e)
            {
                TaskDialog.Show(Titulo, "Não foi possível cotar.\n\n" + e.Message);
                return Result.Cancelled;
            }
        }

        private static List<string> TiposDeCota(Document doc) =>
            new FilteredElementCollector(doc).OfClass(typeof(DimensionType)).Cast<DimensionType>()
                .Where(t => t.StyleType == DimensionStyleType.Linear && !string.IsNullOrEmpty(t.Name))
                .Select(t => t.Name).Distinct().OrderBy(n => n, StringComparer.Create(Br, true)).ToList();

        private static List<string> TiposDeTexto(Document doc) =>
            new FilteredElementCollector(doc).OfClass(typeof(TextNoteType))
                .Select(t => t.Name).Distinct().OrderBy(n => n, StringComparer.Create(Br, true)).ToList();

        private static string NomePadrao(Document doc, ElementTypeGroup grupo) => doc.GetElement(doc.GetDefaultElementTypeId(grupo))?.Name;

        /// <summary>Passos 2 e 3, numa transação só: se algo falhar, nada fica pela metade.</summary>
        private static void Desenhar(Document doc, ViewPlan vista, Preferencias escolha, ResultadoDivisas divisas,
            ResultadoParedes paredes, (int Lado, string Origem) frente, List<string> avisos)
        {
            var tipoCota = new FilteredElementCollector(doc).OfClass(typeof(DimensionType)).Cast<DimensionType>()
                .First(t => t.StyleType == DimensionStyleType.Linear && t.Name == escolha.TipoCota);
            var tipoTexto = new FilteredElementCollector(doc).OfClass(typeof(TextNoteType)).First(t => t.Name == escolha.TipoTexto).Id;

            var lados = divisas.Contorno.Lados.Select(l => l.Trecho).ToList();
            var nomes = frente.Lado >= 0
                ? Afastamentos.Classificar(lados, frente.Lado)
                : lados.Select((l, i) => $"lado {i + 1}").ToList();
            for (var i = 0; i < nomes.Count; i++)
                if (nomes[i] == "lateral") { nomes[i] = $"lateral (lado {i + 1})"; avisos.Add($"o lado {i + 1} foi tratado como lateral."); }

            int perimetro;
            Dictionary<int, RecuoCotado> recuos;
            var textos = new List<string>();
            using (var t = new Transaction(doc, "Cotas de viabilidade"))
            {
                t.Start();
                Marca.Apagar(doc, vista);
                var cotador = new Cotador(doc, vista, tipoCota, divisas, avisos);
                perimetro = cotador.Perimetro(nomes, escolha.Afastamento);
                recuos = cotador.Recuos(nomes, paredes);

                if (frente.Lado < 0) avisos.Add("sem frente definida, os textos não foram criados.");
                else
                {
                    var texto = new TextoRecuo(doc, vista, tipoTexto, lados[frente.Lado]);
                    if (recuos.TryGetValue(frente.Lado, out var recuo)) { texto.RecuoFrontal(recuo); textos.Add("recuo frontal"); }
                    else avisos.Add("sem recuo frontal cotado, o texto do recuo não foi criado.");
                    if (texto.Alinhamento() >= escolha.Afastamento)
                        avisos.Add("o texto \"Alinhamento predial\" pode encostar na cota do perímetro. Aumente o afastamento das cotas.");
                    textos.Add("alinhamento predial");
                }
                if (t.Commit() != TransactionStatus.Committed) throw new InvalidOperationException("O Revit recusou as cotas.");
            }
            Relatorio(divisas, paredes, nomes, frente, perimetro, recuos, textos, avisos);
        }

        private static void Relatorio(ResultadoDivisas divisas, ResultadoParedes paredes, IList<string> nomes, (int Lado, string Origem) frente,
            int perimetro, Dictionary<int, RecuoCotado> recuos, List<string> textos, List<string> avisos)
        {
            var lados = divisas.Contorno.Lados;
            var texto = new StringBuilder();
            texto.AppendLine($"Cotas criadas: perímetro {perimetro}, recuos {recuos.Count}.");
            texto.AppendLine("Textos inseridos: " + (textos.Count == 0 ? "nenhum." : string.Join(" e ", textos) + "."));
            texto.AppendLine($"Frente: {frente.Origem}.");
            texto.AppendLine();
            for (var i = 0; i < lados.Count; i++)
            {
                var l = lados[i];
                texto.AppendLine(string.Format(Br, "{0}: {1:0.00} m{2}{3}", char.ToUpper(nomes[i][0], Br) + nomes[i].Substring(1), l.Trecho.Comprimento,
                    l.Trecho.Curvo ? " (arco, medida da corda)" : "",
                    recuos.TryGetValue(i, out var r) ? string.Format(Br, ", recuo {0:0.00} m", r.Metros) : ""));
            }
            if (divisas.Contorno.Alinhamentos.Count > 0)
                texto.AppendLine("Linha de alinhamento predial separada do contorno: " + string.Join(", ", divisas.Contorno.Alinhamentos.Select(k => divisas.Linhas[k].Nome)));
            texto.AppendLine($"Paredes dentro do lote: {paredes.Paredes.Count}.");
            if (avisos.Count > 0)
            {
                texto.AppendLine();
                foreach (var aviso in avisos) texto.AppendLine("Atenção: " + aviso);
            }

            // As distâncias deixam conferir se cada face é a do acabamento: mudar o reboco muda o número.
            var detalhe = new StringBuilder();
            foreach (var parede in paredes.Paredes)
            {
                detalhe.AppendLine($"Parede {parede.Id}, {parede.Tipo}");
                for (var i = 0; i < parede.Faces.Count; i++)
                {
                    var face = parede.Faces[i];
                    if (face.Trecho == null) { detalhe.AppendLine($"  Face {i + 1}: {face.Motivo}, não cotável para recuo"); continue; }
                    var recuo = lados.Select((l, k) => (l, k)).Where(x => !x.l.Trecho.Curvo)
                        .Where(x => Afastamentos.FaceMaisProxima(x.l.Trecho, new[] { face.Trecho }) == 0)
                        .Select(x => string.Format(Br, "{0:0.000} m ({1})", Afastamentos.DistanciaPerpendicular(face.Trecho, x.l.Trecho), nomes[x.k]))
                        .ToList();
                    detalhe.AppendLine(string.Format(Br, "  Face {0}: {1:0.00} m, {2}", i + 1, face.Trecho.Comprimento,
                        recuo.Count == 0 ? "sem divisa paralela" : string.Join("; ", recuo)));
                }
            }

            new TaskDialog(Titulo)
            {
                TitleAutoPrefix = false,
                MainInstruction = "Cotagem concluída.",
                MainContent = texto.ToString(),
                ExpandedContent = detalhe.ToString()
            }.Show();
        }
    }
}
