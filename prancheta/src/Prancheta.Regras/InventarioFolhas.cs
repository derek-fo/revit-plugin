using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Prancheta.Regras
{
    /// <summary>Relatório do Passo 0: inventário somente leitura das folhas PL- de um projeto.</summary>
    public class RelatorioInventario
    {
        public string TituloProjeto { get; set; } = "";
        public string VersaoRevit { get; set; } = "";
        public string GeradoEm { get; set; } = "";
        public int TotalFolhasNoProjeto { get; set; }
        public int TotalFolhasPL { get; set; }
        public bool TemEstudoViabilidadeGravado { get; set; }
        public List<string> Avisos { get; set; } = new List<string>();
        public List<ParametroInventario> ParametrosProjeto { get; set; } = new List<ParametroInventario>();
        public List<FolhaInventario> Folhas { get; set; } = new List<FolhaInventario>();
    }

    public class ParametroInventario
    {
        public string Nome { get; set; } = "";
        public string Origem { get; set; } = "";
        public string TipoArmazenamento { get; set; } = "";
        public string Valor { get; set; } = "";
        public bool Vazio { get; set; }
    }

    public class CaixaMm
    {
        public double MinX { get; set; }
        public double MinY { get; set; }
        public double MaxX { get; set; }
        public double MaxY { get; set; }
        public double Largura => Math.Round(MaxX - MinX, 1);
        public double Altura => Math.Round(MaxY - MinY, 1);
    }

    public class PontoMm
    {
        public double X { get; set; }
        public double Y { get; set; }
    }

    public class SeloInventario
    {
        public string Id { get; set; } = "";
        public string Familia { get; set; } = "";
        public string Tipo { get; set; } = "";
        public CaixaMm LimitesMm { get; set; }
        public List<ParametroInventario> ParametrosInstancia { get; set; } = new List<ParametroInventario>();
        public List<ParametroInventario> ParametrosTipo { get; set; } = new List<ParametroInventario>();
        public List<string> TextosFixosFamilia { get; set; } = new List<string>();
        public string AvisoTextosFixos { get; set; } = "";
        public string AvisoRotulos { get; set; } = "";
    }

    public class RevisaoInventario
    {
        public int Sequencia { get; set; }
        public string Numero { get; set; } = "";
        public string Data { get; set; } = "";
        public string Descricao { get; set; } = "";
        public bool Emitida { get; set; }
    }

    public class TabelaInventario
    {
        public string Id { get; set; } = "";
        public string Nome { get; set; } = "";
        public bool EhTabelaRevisaoSelo { get; set; }
        public PontoMm PosicaoMm { get; set; }
        public int LinhasCabecalho { get; set; }
        public int ColunasCabecalho { get; set; }
        public int LinhasCorpo { get; set; }
        public int ColunasCorpo { get; set; }
        public string Aviso { get; set; }
        public List<List<string>> AmostraCabecalho { get; set; } = new List<List<string>>();
        public List<List<string>> AmostraCorpo { get; set; } = new List<List<string>>();
    }

    public class GrupoContagemInventario
    {
        public int? Total { get; set; } = 0;
        public string NaoLido { get; set; }
        public List<ContagemTipoInventario> PorTipo { get; set; } = new List<ContagemTipoInventario>();
        public List<string> Exemplos { get; set; } = new List<string>();
    }

    public class ContagemTipoInventario
    {
        public string Nome { get; set; } = "";
        public int Quantidade { get; set; }
    }

    public class CotasInventario
    {
        public int? TotalLinearesOuAngulares { get; set; } = 0;
        public int? TotalSegmentos { get; set; } = 0;
        public int? ComTextoSubstituido { get; set; } = 0;
        public int? ComTextoVazio { get; set; } = 0;
        public int? TotalCotasPonto { get; set; } = 0;
        public string NaoLido { get; set; }
        public List<string> Exemplos { get; set; } = new List<string>();
        public List<string> ExemplosCotasPonto { get; set; } = new List<string>();
    }

    public class ConteudoElementosInventario
    {
        public GrupoContagemInventario Textos { get; set; } = new GrupoContagemInventario();
        public GrupoContagemInventario Identificadores { get; set; } = new GrupoContagemInventario();
        public CotasInventario Cotas { get; set; } = new CotasInventario();
        public GrupoContagemInventario Portas { get; set; } = new GrupoContagemInventario();
        public GrupoContagemInventario Janelas { get; set; } = new GrupoContagemInventario();
        public GrupoContagemInventario Escadas { get; set; } = new GrupoContagemInventario();
        public GrupoContagemInventario Ambientes { get; set; } = new GrupoContagemInventario();
        public GrupoContagemInventario Areas { get; set; } = new GrupoContagemInventario();
        public GrupoContagemInventario Niveis { get; set; } = new GrupoContagemInventario();
        public GrupoContagemInventario ImagensEPdfs { get; set; } = new GrupoContagemInventario();
        public GrupoContagemInventario VinculosDwg { get; set; } = new GrupoContagemInventario();
        public GrupoContagemInventario VinculosRvt { get; set; } = new GrupoContagemInventario();
        public GrupoContagemInventario SimbolosAnotacao { get; set; } = new GrupoContagemInventario();
        public GrupoContagemInventario MarcasVista { get; set; } = new GrupoContagemInventario();
    }

    public class VistaInventario
    {
        public string ViewportId { get; set; } = "";
        public string VistaId { get; set; } = "";
        public string Tipo { get; set; } = "";
        public string Nome { get; set; } = "";
        public string TituloNaFolha { get; set; } = "";
        public int Escala { get; set; }
        public string Nivel { get; set; } = "";
        public double? CotaNivelM { get; set; }
        public PontoMm CentroMm { get; set; }
        public CaixaMm LimitesMm { get; set; }
        public string Rotacao { get; set; } = "";
        public bool RecorteAtivo { get; set; }
        public string TipoViewport { get; set; } = "";
        public ConteudoElementosInventario Conteudo { get; set; } = new ConteudoElementosInventario();
        public List<string> Avisos { get; set; } = new List<string>();
    }

    public class FolhaInventario
    {
        public string Id { get; set; } = "";
        public string Numero { get; set; } = "";
        public string Nome { get; set; } = "";
        public bool Placeholder { get; set; }
        public string EscalaFolha { get; set; } = "";
        public string DataEmissao { get; set; } = "";
        public string RevisaoAtual { get; set; } = "";
        public List<ParametroInventario> ParametrosFolha { get; set; } = new List<ParametroInventario>();
        public List<SeloInventario> Selos { get; set; } = new List<SeloInventario>();
        public List<RevisaoInventario> Revisoes { get; set; } = new List<RevisaoInventario>();
        public List<TabelaInventario> Tabelas { get; set; } = new List<TabelaInventario>();
        public ConteudoElementosInventario ElementosNaFolha { get; set; } = new ConteudoElementosInventario();
        public List<VistaInventario> Vistas { get; set; } = new List<VistaInventario>();
        public List<string> Avisos { get; set; } = new List<string>();
    }

    /// <summary>Regras puras de filtragem, ordenação e formatação do inventário do Passo 0.</summary>
    public static class InventarioFolhas
    {
        private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
        private static readonly Regex EspacosMultiplos = new Regex(@"\s+", RegexOptions.Compiled);
        private static readonly Regex PartesNaturais = new Regex(@"(\d+|\D+)", RegexOptions.Compiled);

        private static readonly JsonSerializerOptions OpcoesJsonFormatado = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            WriteIndented = true
        };

        /// <summary>Identifica folhas cujo número começa com "PL-", ignorando espaços e maiúsculas.</summary>
        public static bool EhFolhaProjetoLegal(string numeroFolha)
        {
            if (string.IsNullOrWhiteSpace(numeroFolha)) return false;
            var compacto = new StringBuilder(numeroFolha.Length);
            foreach (var c in numeroFolha)
            {
                if (!char.IsWhiteSpace(c)) compacto.Append(c);
            }
            return compacto.ToString().StartsWith("PL-", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Ordena folhas de forma natural pelo número (ex.: PL-2 antes de PL-10).</summary>
        public static List<FolhaInventario> OrdenarFolhas(IEnumerable<FolhaInventario> folhas)
        {
            if (folhas == null) return new List<FolhaInventario>();
            var lista = folhas.ToList();
            lista.Sort((a, b) => CompararNatural(a?.Numero, b?.Numero));
            return lista;
        }

        /// <summary>Normaliza quebras de linha e espaços e trunca textos longos para caber no relatório.</summary>
        public static string ResumirTexto(string texto, int maximo = 160)
        {
            if (string.IsNullOrEmpty(texto)) return "";
            var limpo = texto.Replace("\r\n", " ↵ ").Replace("\n", " ↵ ").Replace("\r", " ↵ ");
            limpo = EspacosMultiplos.Replace(limpo, " ").Trim();
            if (maximo > 1 && limpo.Length > maximo)
                return limpo.Substring(0, maximo - 1).TrimEnd() + "…";
            return limpo;
        }

        /// <summary>Sugere um nome de arquivo seguro baseado no título do projeto.</summary>
        public static string NomeArquivoSugerido(string tituloProjeto, string extensao = ".md")
        {
            var baseNome = string.IsNullOrWhiteSpace(tituloProjeto) ? "projeto" : tituloProjeto.Trim();
            var invalidos = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder();
            var ultimoHifen = false;
            foreach (var c in baseNome)
            {
                var ok = !invalidos.Contains(c) && !char.IsControl(c);
                if (!ok || char.IsWhiteSpace(c))
                {
                    if (!ultimoHifen && sb.Length > 0) { sb.Append('-'); ultimoHifen = true; }
                }
                else
                {
                    sb.Append(c);
                    ultimoHifen = false;
                }
            }
            var limpo = sb.ToString().Trim('-', '.');
            if (string.IsNullOrEmpty(limpo)) limpo = "projeto";
            var ext = string.IsNullOrWhiteSpace(extensao) ? ".md" : (extensao.StartsWith(".") ? extensao : "." + extensao);
            return $"inventario-pl-{limpo}{ext}";
        }

        public static string FormatarJson(RelatorioInventario relatorio)
        {
            if (relatorio == null) throw new ArgumentNullException(nameof(relatorio));
            return JsonSerializer.Serialize(relatorio, OpcoesJsonFormatado);
        }

        public static string FormatarMarkdown(RelatorioInventario relatorio)
        {
            if (relatorio == null) throw new ArgumentNullException(nameof(relatorio));
            var sb = new StringBuilder();

            sb.AppendLine("# Inventário das folhas PL- (Passo 0)");
            sb.AppendLine();
            sb.AppendLine("| Item | Valor |");
            sb.AppendLine("|---|---|");
            sb.AppendLine($"| Projeto | {EscaparCelula(relatorio.TituloProjeto)} |");
            sb.AppendLine($"| Revit | {EscaparCelula(relatorio.VersaoRevit)} |");
            sb.AppendLine($"| Gerado em | {EscaparCelula(relatorio.GeradoEm)} |");
            sb.AppendLine($"| Total de folhas no projeto | {relatorio.TotalFolhasNoProjeto} |");
            sb.AppendLine($"| Folhas `PL-` encontradas | {relatorio.TotalFolhasPL} |");
            sb.AppendLine($"| Estudo de Viabilidade gravado | {(relatorio.TemEstudoViabilidadeGravado ? "Sim" : "Não")} |");
            sb.AppendLine();

            if (relatorio.Avisos != null && relatorio.Avisos.Count > 0)
            {
                foreach (var aviso in relatorio.Avisos)
                    sb.AppendLine($"> **Aviso:** {aviso}");
                sb.AppendLine();
            }

            if (relatorio.ParametrosProjeto.Count > 0)
            {
                sb.AppendLine("## Informações do projeto (`ProjectInformation`)");
                sb.AppendLine();
                EscreverTabelaParametros(sb, relatorio.ParametrosProjeto);
            }

            var folhasOrdenadas = OrdenarFolhas(relatorio.Folhas);
            if (folhasOrdenadas.Count == 0)
            {
                sb.AppendLine("Nenhuma folha com número iniciado por `PL-` foi encontrada.");
                return sb.ToString();
            }

            sb.AppendLine("## Resumo das folhas `PL-`");
            sb.AppendLine();
            sb.AppendLine("| Número | Nome | Selo | Vistas | Tabelas | Escala | Data | Revisão |");
            sb.AppendLine("|---|---|---|---:|---:|---|---|---|");
            foreach (var f in folhasOrdenadas)
            {
                var selo = f.Selos.Count == 0
                    ? (f.Placeholder ? "(placeholder)" : "(sem selo)")
                    : string.Join("; ", f.Selos.Select(s => $"{s.Familia}: {s.Tipo}"));
                sb.AppendLine($"| {EscaparCelula(f.Numero)} | {EscaparCelula(f.Nome)} | {EscaparCelula(selo)} | {f.Vistas.Count} | {f.Tabelas.Count} | {EscaparCelula(f.EscalaFolha)} | {EscaparCelula(f.DataEmissao)} | {EscaparCelula(f.RevisaoAtual)} |");
            }
            sb.AppendLine();

            foreach (var f in folhasOrdenadas)
            {
                sb.AppendLine("---");
                sb.AppendLine();
                sb.AppendLine($"## {f.Numero} — {f.Nome}");
                sb.AppendLine();
                sb.AppendLine($"- **Id:** `{f.Id}` | **Placeholder:** {(f.Placeholder ? "Sim" : "Não")} | **Escala da folha:** {ValorOuTraco(f.EscalaFolha)} | **Data:** {ValorOuTraco(f.DataEmissao)} | **Revisão atual:** {ValorOuTraco(f.RevisaoAtual)}");

                foreach (var aviso in f.Avisos)
                    sb.AppendLine($"- **Aviso:** {aviso}");
                sb.AppendLine();

                if (f.ParametrosFolha.Count > 0)
                {
                    sb.AppendLine("### Parâmetros da folha (`ViewSheet`)");
                    sb.AppendLine();
                    EscreverTabelaParametros(sb, f.ParametrosFolha);
                }

                sb.AppendLine($"### Selo (`TitleBlock`) ({f.Selos.Count})");
                sb.AppendLine();
                if (f.Selos.Count == 0)
                {
                    sb.AppendLine("_Nenhum selo encontrado nesta folha._");
                    sb.AppendLine();
                }
                else
                {
                    foreach (var s in f.Selos)
                    {
                        var caixa = s.LimitesMm == null
                            ? "não disponível"
                            : string.Format(Br, "{0:0.#} × {1:0.#} mm (X: {2:0.#}..{3:0.#}, Y: {4:0.#}..{5:0.#})",
                                s.LimitesMm.Largura, s.LimitesMm.Altura, s.LimitesMm.MinX, s.LimitesMm.MaxX, s.LimitesMm.MinY, s.LimitesMm.MaxY);
                        sb.AppendLine($"#### {s.Familia} — {s.Tipo} (`{s.Id}`)");
                        sb.AppendLine();
                        sb.AppendLine($"- **Limites na folha:** {caixa}");
                        sb.AppendLine();
                        if (s.ParametrosInstancia.Count > 0)
                        {
                            sb.AppendLine("**Parâmetros da instância do selo:**");
                            sb.AppendLine();
                            EscreverTabelaParametros(sb, s.ParametrosInstancia);
                        }
                        if (s.ParametrosTipo.Count > 0)
                        {
                            sb.AppendLine("**Parâmetros do tipo do selo (preenchidos):**");
                            sb.AppendLine();
                            EscreverTabelaParametros(sb, s.ParametrosTipo);
                        }
                        if (!string.IsNullOrWhiteSpace(s.AvisoTextosFixos))
                        {
                            sb.AppendLine($"- **Textos fixos da família do selo:** _Aviso: {s.AvisoTextosFixos}_");
                            sb.AppendLine();
                        }
                        else if (s.TextosFixosFamilia.Count > 0)
                        {
                            sb.AppendLine($"- **Textos fixos da família do selo ({s.TextosFixosFamilia.Count} distintos):**");
                            foreach (var txtFixo in s.TextosFixosFamilia)
                                sb.AppendLine($"  - {ResumirTexto(txtFixo, 0)}");
                            sb.AppendLine();
                        }
                        else
                        {
                            sb.AppendLine("- **Textos fixos da família do selo:** 0");
                            sb.AppendLine();
                        }
                        if (!string.IsNullOrWhiteSpace(s.AvisoRotulos))
                        {
                            sb.AppendLine($"- **Rótulos (labels) do selo:** {s.AvisoRotulos}");
                            sb.AppendLine();
                        }
                    }
                }

                if (f.Revisoes.Count > 0)
                {
                    sb.AppendLine($"### Revisões na folha ({f.Revisoes.Count})");
                    sb.AppendLine();
                    sb.AppendLine("| Seq. | Número | Data | Descrição | Emitida |");
                    sb.AppendLine("|---:|---|---|---|---|");
                    foreach (var r in f.Revisoes)
                        sb.AppendLine($"| {r.Sequencia} | {EscaparCelula(r.Numero)} | {EscaparCelula(r.Data)} | {EscaparCelula(r.Descricao)} | {(r.Emitida ? "Sim" : "Não")} |");
                    sb.AppendLine();
                }

                sb.AppendLine($"### Tabelas colocadas na folha ({f.Tabelas.Count})");
                sb.AppendLine();
                if (f.Tabelas.Count == 0)
                {
                    sb.AppendLine("_Nenhuma tabela (`ScheduleSheetInstance`) colocada nesta folha._");
                    sb.AppendLine();
                }
                else
                {
                    foreach (var t in f.Tabelas)
                    {
                        var pos = t.PosicaoMm == null ? "—" : string.Format(Br, "({0:0.#}, {1:0.#}) mm", t.PosicaoMm.X, t.PosicaoMm.Y);
                        var tipoTab = t.EhTabelaRevisaoSelo ? " _(tabela de revisões do selo)_" : "";
                        sb.AppendLine($"#### {t.Nome}{tipoTab} (`{t.Id}`)");
                        sb.AppendLine();
                        if (t.EhTabelaRevisaoSelo && t.LinhasCabecalho == 0 && t.ColunasCabecalho == 0 && t.LinhasCorpo == 0 && t.ColunasCorpo == 0)
                            sb.AppendLine($"- **Posição na folha:** {pos} | **Conteúdo:** conteúdo na seção Revisões");
                        else
                            sb.AppendLine($"- **Posição na folha:** {pos} | **Cabeçalho:** {t.LinhasCabecalho}×{t.ColunasCabecalho} | **Corpo:** {t.LinhasCorpo}×{t.ColunasCorpo}");
                        if (!string.IsNullOrWhiteSpace(t.Aviso))
                            sb.AppendLine($"- **Aviso:** {t.Aviso}");
                        sb.AppendLine();
                        EscreverAmostraTabela(sb, "Amostra do cabeçalho", t.AmostraCabecalho);
                        EscreverAmostraTabela(sb, "Amostra do corpo", t.AmostraCorpo);
                    }
                }

                sb.AppendLine("### Elementos diretamente na folha (fora das viewports)");
                sb.AppendLine();
                EscreverConteudoElementos(sb, f.ElementosNaFolha, mostrarNiveisEAmbientes: false);

                sb.AppendLine($"### Vistas colocadas na folha ({f.Vistas.Count})");
                sb.AppendLine();
                if (f.Vistas.Count == 0)
                {
                    sb.AppendLine("_Nenhuma vista (`Viewport`) colocada nesta folha._");
                    sb.AppendLine();
                }
                else
                {
                    foreach (var v in f.Vistas)
                    {
                        var titulo = string.IsNullOrWhiteSpace(v.TituloNaFolha) ? "(não preenchido)" : v.TituloNaFolha;
                        var escala = v.Escala > 0 ? $"1:{v.Escala}" : "—";
                        var nivel = string.IsNullOrWhiteSpace(v.Nivel)
                            ? "—"
                            : (v.CotaNivelM.HasValue ? string.Format(Br, "{0} ({1:0.###} m)", v.Nivel, v.CotaNivelM.Value) : v.Nivel);
                        var centro = v.CentroMm == null ? "—" : string.Format(Br, "({0:0.#}, {1:0.#}) mm", v.CentroMm.X, v.CentroMm.Y);
                        var caixa = v.LimitesMm == null
                            ? "—"
                            : string.Format(Br, "{0:0.#} × {1:0.#} mm (X: {2:0.#}..{3:0.#}, Y: {4:0.#}..{5:0.#})",
                                v.LimitesMm.Largura, v.LimitesMm.Altura, v.LimitesMm.MinX, v.LimitesMm.MaxX, v.LimitesMm.MinY, v.LimitesMm.MaxY);

                        sb.AppendLine($"#### [{v.Tipo}] {v.Nome}");
                        sb.AppendLine();
                        sb.AppendLine($"- **Título na folha (`VIEW_DESCRIPTION`):** {titulo}");
                        sb.AppendLine($"- **Escala:** {escala} | **Nível:** {nivel} | **Rotação:** {ValorOuTraco(v.Rotacao)} | **Recorte ativo:** {(v.RecorteAtivo ? "Sim" : "Não")}");
                        sb.AppendLine($"- **Posição na folha:** centro {centro} | caixa {caixa}");
                        sb.AppendLine($"- **Tipo de viewport:** {ValorOuTraco(v.TipoViewport)} | **ViewportId:** `{v.ViewportId}` | **VistaId:** `{v.VistaId}`");
                        foreach (var aviso in v.Avisos)
                            sb.AppendLine($"- **Aviso:** {aviso}");
                        sb.AppendLine();

                        EscreverConteudoElementos(sb, v.Conteudo, mostrarNiveisEAmbientes: true);
                    }
                }
            }

            return sb.ToString();
        }

        private static void EscreverTabelaParametros(StringBuilder sb, List<ParametroInventario> parametros)
        {
            sb.AppendLine("| Parâmetro | Origem | Tipo | Valor |");
            sb.AppendLine("|---|---|---|---|");
            foreach (var p in parametros)
            {
                var valor = p.Vazio ? "_(vazio)_" : EscaparCelula(ResumirTexto(p.Valor, 200));
                sb.AppendLine($"| {EscaparCelula(p.Nome)} | {EscaparCelula(p.Origem)} | {EscaparCelula(p.TipoArmazenamento)} | {valor} |");
            }
            sb.AppendLine();
        }

        private static void EscreverAmostraTabela(StringBuilder sb, string titulo, List<List<string>> linhas)
        {
            if (linhas == null || linhas.Count == 0) return;
            var cols = linhas.Max(l => l.Count);
            if (cols == 0) return;

            sb.AppendLine($"**{titulo}:**");
            sb.AppendLine();
            sb.Append('|');
            for (var c = 0; c < cols; c++) sb.Append($" Col {c + 1} |");
            sb.AppendLine();
            sb.Append('|');
            for (var c = 0; c < cols; c++) sb.Append("---|");
            sb.AppendLine();
            foreach (var linha in linhas)
            {
                sb.Append('|');
                for (var c = 0; c < cols; c++)
                {
                    var val = c < linha.Count ? EscaparCelula(ResumirTexto(linha[c], 100)) : "";
                    sb.Append($" {val} |");
                }
                sb.AppendLine();
            }
            sb.AppendLine();
        }

        private static void EscreverConteudoElementos(StringBuilder sb, ConteudoElementosInventario c, bool mostrarNiveisEAmbientes)
        {
            if (c == null) return;
            EscreverGrupo(sb, "Textos (`TextNote`)", c.Textos, semCorte: true);
            EscreverGrupo(sb, "Identificadores (`IndependentTag` / `SpatialElementTag`)", c.Identificadores);
            EscreverCotas(sb, c.Cotas);
            if (mostrarNiveisEAmbientes)
            {
                EscreverGrupo(sb, "Portas (`OST_Doors`)", c.Portas);
                EscreverGrupo(sb, "Janelas (`OST_Windows`)", c.Janelas);
                EscreverGrupo(sb, "Escadas (`OST_Stairs`)", c.Escadas);
                EscreverGrupo(sb, "Ambientes (`Room`)", c.Ambientes);
                EscreverGrupo(sb, "Áreas (`Area`)", c.Areas);
                EscreverGrupo(sb, "Níveis (`Level`)", c.Niveis);
            }
            EscreverGrupo(sb, "Imagens e PDFs (`ImageInstance`)", c.ImagensEPdfs);
            EscreverGrupo(sb, "Vínculos e importações DWG/CAD (`ImportInstance`)", c.VinculosDwg);
            EscreverGrupo(sb, "Vínculos do Revit (`RevitLinkInstance`)", c.VinculosRvt);
            if ((c.SimbolosAnotacao?.Total ?? 0) > 0 || !string.IsNullOrWhiteSpace(c.SimbolosAnotacao?.NaoLido))
                EscreverGrupo(sb, "Símbolos de anotação (`AnnotationSymbol`)", c.SimbolosAnotacao);
            if ((c.MarcasVista?.Total ?? 0) > 0 || !string.IsNullOrWhiteSpace(c.MarcasVista?.NaoLido))
                EscreverGrupo(sb, "Marcas de corte / elevação / chamada (`OST_Viewers`)", c.MarcasVista);
            sb.AppendLine();
        }

        private static void EscreverGrupo(StringBuilder sb, string rotulo, GrupoContagemInventario g, bool semCorte = false)
        {
            if (g != null && !string.IsNullOrWhiteSpace(g.NaoLido))
            {
                sb.AppendLine($"- **{rotulo}:** {g.NaoLido}");
                return;
            }
            if (g == null || (g.Total ?? 0) == 0)
            {
                sb.AppendLine($"- **{rotulo}:** 0");
                return;
            }
            var tipos = g.PorTipo != null && g.PorTipo.Count > 0
                ? " (" + string.Join("; ", g.PorTipo.Select(t => $"{t.Nome}: {t.Quantidade}")) + ")"
                : "";
            var distintos = semCorte ? $" — {g.Exemplos.Count} distinto(s), completos" : "";
            sb.AppendLine($"- **{rotulo}:** {g.Total}{tipos}{distintos}");
            if (g.Exemplos != null)
            {
                foreach (var ex in g.Exemplos)
                    sb.AppendLine($"  - {ResumirTexto(ex, semCorte ? 0 : 180)}");
            }
        }

        private static void EscreverCotas(StringBuilder sb, CotasInventario c)
        {
            if (c != null && !string.IsNullOrWhiteSpace(c.NaoLido))
            {
                sb.AppendLine($"- **Cotas (`Dimension` / `SpotDimension`):** {c.NaoLido}");
                return;
            }
            if (c == null || ((c.TotalLinearesOuAngulares ?? 0) == 0 && (c.TotalCotasPonto ?? 0) == 0))
            {
                sb.AppendLine("- **Cotas (`Dimension` / `SpotDimension`):** 0");
                return;
            }
            sb.AppendLine($"- **Cotas (`Dimension` / `SpotDimension`):** {c.TotalLinearesOuAngulares} cota(s) ({c.TotalSegmentos} segmento(s); {c.ComTextoSubstituido} com texto substituído; {c.ComTextoVazio} com texto vazio) | {c.TotalCotasPonto} cota(s) de ponto/nível");
            if (c.Exemplos != null)
            {
                foreach (var ex in c.Exemplos)
                    sb.AppendLine($"  - [Cota] {ResumirTexto(ex, 180)}");
            }
            if (c.ExemplosCotasPonto != null)
            {
                foreach (var ex in c.ExemplosCotasPonto)
                    sb.AppendLine($"  - [Ponto/Nível] {ResumirTexto(ex, 180)}");
            }
        }

        public static int ContarGruposNaoLidos(RelatorioInventario relatorio)
        {
            if (relatorio?.Folhas == null) return 0;
            var total = 0;
            foreach (var f in relatorio.Folhas)
            {
                total += ContarGruposNaoLidos(f.ElementosNaFolha);
                if (f.Vistas != null)
                {
                    foreach (var v in f.Vistas)
                        total += ContarGruposNaoLidos(v.Conteudo);
                }
            }
            return total;
        }

        private static int ContarGruposNaoLidos(ConteudoElementosInventario c)
        {
            if (c == null) return 0;
            var grupos = new[]
            {
                c.Textos, c.Identificadores, c.Portas, c.Janelas, c.Escadas,
                c.Ambientes, c.Areas, c.Niveis, c.ImagensEPdfs, c.VinculosDwg,
                c.VinculosRvt, c.SimbolosAnotacao, c.MarcasVista
            };
            var n = grupos.Count(g => g != null && !string.IsNullOrWhiteSpace(g.NaoLido));
            if (c.Cotas != null && !string.IsNullOrWhiteSpace(c.Cotas.NaoLido)) n++;
            return n;
        }

        private static readonly Regex RegexCpf = new Regex(@"\b\d{3}\.?\d{3}\.?\d{3}-\d{2}\b", RegexOptions.Compiled);
        private static readonly Regex RegexCnpj = new Regex(@"\b\d{2}\.?\d{3}\.?\d{3}/?\d{4}-\d{2}\b", RegexOptions.Compiled);
        private static readonly Regex RegexEmail = new Regex(@"\b[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}\b", RegexOptions.Compiled);
        private static readonly Regex RegexCaminhoArquivo = new Regex(@"(?:[A-Za-z]:\\|\\\\)[^\r\n|""<>]+", RegexOptions.Compiled);

        private static readonly string[] PalavrasChaveParametroPessoal =
        {
            "proprietario", "owner",
            "cliente", "client", "contratante",
            "cpf", "cnpj",
            "endereco", "address", "logradouro", "bairro", "cep",
            "autor", "author", "projetista",
            "responsavel", "responsaveis",
            "crea", "cau",
            "nome do projeto", "project name",
            "numero do projeto", "project number",
            "titulo do projeto", "project title", "titulo", "title",
            "caminho", "path", "arquivo", "file",
            "email", "e-mail", "telefone", "celular"
        };

        /// <summary>Retorna uma cópia do relatório com dados pessoais e identificadores do projeto substituídos por [OCULTO].</summary>
        public static RelatorioInventario OcultarDadosPessoais(RelatorioInventario relatorio)
        {
            if (relatorio == null) throw new ArgumentNullException(nameof(relatorio));
            var copia = JsonSerializer.Deserialize<RelatorioInventario>(FormatarJson(relatorio), OpcoesJsonFormatado)
                ?? new RelatorioInventario();

            var valoresSensiveis = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void RegistrarSensivel(string valor)
            {
                if (string.IsNullOrWhiteSpace(valor)) return;
                var v = valor.Trim();
                if (v.Length < 4) return;
                // Evita registrar valores numéricos curtos ou medidas como "80x210"
                if (v.All(ch => char.IsDigit(ch) || ch == '.' || ch == ',' || ch == '-' || ch == ' '))
                {
                    if (v.Count(char.IsDigit) < 6) return;
                }
                valoresSensiveis.Add(v);
            }

            if (!string.IsNullOrWhiteSpace(copia.TituloProjeto))
            {
                RegistrarSensivel(copia.TituloProjeto);
                copia.TituloProjeto = "[OCULTO]";
            }

            void ProcessarParametros(List<ParametroInventario> lista)
            {
                if (lista == null) return;
                foreach (var p in lista)
                {
                    if (p == null || p.Vazio || string.IsNullOrWhiteSpace(p.Valor)) continue;
                    if (EhParametroPessoal(p.Nome))
                    {
                        RegistrarSensivel(p.Valor);
                        p.Valor = "[OCULTO]";
                    }
                }
            }

            ProcessarParametros(copia.ParametrosProjeto);
            foreach (var f in copia.Folhas ?? new List<FolhaInventario>())
            {
                ProcessarParametros(f.ParametrosFolha);
                foreach (var s in f.Selos ?? new List<SeloInventario>())
                {
                    ProcessarParametros(s.ParametrosInstancia);
                    ProcessarParametros(s.ParametrosTipo);
                }
            }

            var termosOrdenados = valoresSensiveis
                .OrderByDescending(v => v.Length)
                .ToList();

            string Mascarar(string texto)
            {
                if (string.IsNullOrEmpty(texto)) return texto;
                var t = texto;
                foreach (var termo in termosOrdenados)
                    t = SubstituirIgnorandoMaiusculas(t, termo, "[OCULTO]");
                t = RegexCpf.Replace(t, "[OCULTO]");
                t = RegexCnpj.Replace(t, "[OCULTO]");
                t = RegexEmail.Replace(t, "[OCULTO]");
                t = RegexCaminhoArquivo.Replace(t, "[OCULTO]");
                return t;
            }

            void MascararParametros(List<ParametroInventario> lista)
            {
                if (lista == null) return;
                foreach (var p in lista)
                {
                    if (p != null && !p.Vazio && !string.IsNullOrEmpty(p.Valor) && p.Valor != "[OCULTO]")
                        p.Valor = Mascarar(p.Valor);
                }
            }

            void MascararLista(List<string> lista)
            {
                if (lista == null) return;
                for (var i = 0; i < lista.Count; i++)
                    lista[i] = Mascarar(lista[i]);
            }

            void MascararConteudo(ConteudoElementosInventario c)
            {
                if (c == null) return;
                var grupos = new[]
                {
                    c.Textos, c.Identificadores, c.Portas, c.Janelas, c.Escadas,
                    c.Ambientes, c.Areas, c.Niveis, c.ImagensEPdfs, c.VinculosDwg,
                    c.VinculosRvt, c.SimbolosAnotacao, c.MarcasVista
                };
                foreach (var g in grupos)
                {
                    if (g?.Exemplos != null) MascararLista(g.Exemplos);
                }
                if (c.Cotas != null)
                {
                    MascararLista(c.Cotas.Exemplos);
                    MascararLista(c.Cotas.ExemplosCotasPonto);
                }
            }

            MascararParametros(copia.ParametrosProjeto);
            foreach (var f in copia.Folhas ?? new List<FolhaInventario>())
            {
                MascararParametros(f.ParametrosFolha);
                foreach (var s in f.Selos ?? new List<SeloInventario>())
                {
                    MascararParametros(s.ParametrosInstancia);
                    MascararParametros(s.ParametrosTipo);
                    MascararLista(s.TextosFixosFamilia);
                }
                foreach (var r in f.Revisoes ?? new List<RevisaoInventario>())
                {
                    if (r != null) r.Descricao = Mascarar(r.Descricao);
                }
                foreach (var t in f.Tabelas ?? new List<TabelaInventario>())
                {
                    if (t == null) continue;
                    foreach (var lin in t.AmostraCabecalho ?? new List<List<string>>()) MascararLista(lin);
                    foreach (var lin in t.AmostraCorpo ?? new List<List<string>>()) MascararLista(lin);
                }
                MascararConteudo(f.ElementosNaFolha);
                foreach (var v in f.Vistas ?? new List<VistaInventario>())
                {
                    if (v == null) continue;
                    MascararConteudo(v.Conteudo);
                }
            }

            copia.Avisos ??= new List<string>();
            var avisoOculto = "Dados pessoais ocultados com [OCULTO]; textos soltos ainda podem conter nomes.";
            if (!copia.Avisos.Contains(avisoOculto))
                copia.Avisos.Add(avisoOculto);

            return copia;
        }

        private static bool EhParametroPessoal(string nome)
        {
            if (string.IsNullOrWhiteSpace(nome)) return false;
            var norm = RemoverAcentos(nome).ToLowerInvariant();
            foreach (var chave in PalavrasChaveParametroPessoal)
            {
                if (norm.Contains(chave)) return true;
            }
            return false;
        }

        private static string RemoverAcentos(string texto)
        {
            var norm = texto.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(norm.Length);
            foreach (var c in norm)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                    sb.Append(c);
            }
            return sb.ToString().Normalize(NormalizationForm.FormC);
        }

        private static string SubstituirIgnorandoMaiusculas(string origem, string antigo, string novo)
        {
            var idx = origem.IndexOf(antigo, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) return origem;
            var sb = new StringBuilder(origem.Length);
            var pos = 0;
            while (idx >= 0)
            {
                sb.Append(origem, pos, idx - pos);
                sb.Append(novo);
                pos = idx + antigo.Length;
                idx = origem.IndexOf(antigo, pos, StringComparison.OrdinalIgnoreCase);
            }
            sb.Append(origem, pos, origem.Length - pos);
            return sb.ToString();
        }

        private static string ValorOuTraco(string s) => string.IsNullOrWhiteSpace(s) ? "—" : s;

        private static string EscaparCelula(string s) =>
            string.IsNullOrEmpty(s) ? "" : s.Replace("|", "\\|").Replace("\r\n", " ").Replace("\n", " ").Replace("\r", " ");

        private static int CompararNatural(string a, string b)
        {
            a ??= "";
            b ??= "";
            var pa = PartesNaturais.Matches(a);
            var pb = PartesNaturais.Matches(b);
            var n = Math.Min(pa.Count, pb.Count);
            for (var i = 0; i < n; i++)
            {
                var sa = pa[i].Value;
                var sb = pb[i].Value;
                if (long.TryParse(sa, NumberStyles.None, CultureInfo.InvariantCulture, out var na) &&
                    long.TryParse(sb, NumberStyles.None, CultureInfo.InvariantCulture, out var nb))
                {
                    var cmpNum = na.CompareTo(nb);
                    if (cmpNum != 0) return cmpNum;
                }
                var cmp = StringComparer.OrdinalIgnoreCase.Compare(sa, sb);
                if (cmp != 0) return cmp;
            }
            return pa.Count.CompareTo(pb.Count);
        }
    }
}
