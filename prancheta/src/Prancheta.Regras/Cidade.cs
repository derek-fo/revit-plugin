using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Prancheta.Regras
{
    /// <summary>Um número da lei com o artigo de onde ele vem.</summary>
    public class Parametro
    {
        public double Valor { get; set; }
        public string Artigo { get; set; } = "";
    }

    public class RegraBalanco
    {
        public double Divisor { get; set; }
        public string Artigo { get; set; } = "";
    }

    public class RegraElevador
    {
        public int PavimentosHabitacao { get; set; }
        public double DesnivelOutrosUsos { get; set; }
        public string Artigo { get; set; } = "";
    }

    public class RegraOutorga
    {
        public Parametro TestadaMinima { get; set; }
        public Parametro AlturaBasica { get; set; }
        public int PavimentosBasicos { get; set; }
        public Parametro AlturaMaxima { get; set; }
        public int PavimentosMaximos { get; set; }
        public Parametro LimiteEiv { get; set; }
        public string ArtigoFormula { get; set; } = "";
    }

    public class Zona
    {
        public string Id { get; set; } = "";
        public string Nome { get; set; } = "";
        public string Descricao { get; set; } = "";
        public List<string> Regimes { get; set; } = new List<string>();
        public bool FachadaAtiva { get; set; }
        public bool Outorga { get; set; }
        public double? TetoOutorga { get; set; }
        /// <summary>Distância máxima até o eixo da avenida (m). Nulo = não se aplica.</summary>
        public double? FaixaEixo { get; set; }
        public string ZonaForaDaFaixa { get; set; }
    }

    public class Regime
    {
        public string Id { get; set; } = "";
        public string Nome { get; set; } = "";
        public string Artigo { get; set; } = "";
        public double Altura { get; set; }
        public double TaxaOcupacao { get; set; }
        /// <summary>Índice de aproveitamento máximo. Nulo quando a cidade não define.</summary>
        public double? IndiceMaximo { get; set; }
        public double RecuoFrente { get; set; }
        public double RecuoSecundario { get; set; }
        public double RecuoFundos { get; set; }
        /// <summary>k da fórmula R = k × H / 2. Se existir, R vale para laterais, fundos e recuo secundário.</summary>
        public double? FatorRecuo { get; set; }
        public double? TestadaMinima { get; set; }
        public double? ViaMinima { get; set; }
        /// <summary>"permitida", "confirmar" ou "proibida".</summary>
        public string FachadaAtiva { get; set; } = "proibida";
    }

    public class Exigencia
    {
        /// <summary>sempre, recuoFrente, fachadaAtiva, aeroporto ou patrimonio.</summary>
        public string Quando { get; set; } = "sempre";
        public string Tipo { get; set; } = "confirmar";
        public string Texto { get; set; } = "";
        public string Artigo { get; set; } = "";
        public List<string> Zonas { get; set; }
        public List<string> Regimes { get; set; }
    }

    /// <summary>Todas as regras de uma cidade, lidas de um arquivo em /cidades.</summary>
    public class Cidade
    {
        public string Id { get; set; } = "";
        public string Nome { get; set; } = "";
        /// <summary>"validado" ou "rascunho". Rascunho = regras ainda não revisadas por um arquiteto.</summary>
        public string Situacao { get; set; } = "rascunho";
        public string Fonte { get; set; } = "";
        public string Aviso { get; set; } = "";
        public string LinkMapa { get; set; } = "";
        public double AlturaPavimento { get; set; } = 3.0;
        public double AlturaTerreoComercial { get; set; } = 3.8;
        public Parametro FolgaSoleira { get; set; }
        public Parametro FolgaTerreo { get; set; }
        public Parametro ViaFachadaAtiva { get; set; }
        public Parametro Permeabilidade { get; set; }
        public RegraBalanco Balanco { get; set; }
        public RegraElevador Elevador { get; set; }
        public RegraOutorga Outorga { get; set; }
        public List<Zona> Zonas { get; set; } = new List<Zona>();
        public List<Regime> Regimes { get; set; } = new List<Regime>();
        public List<Exigencia> Exigencias { get; set; } = new List<Exigencia>();

        public static Cidade Ler(string json)
        {
            var cidade = JsonSerializer.Deserialize<Cidade>(json, Json.Opcoes);
            cidade.Conferir();
            return cidade;
        }

        public static List<Cidade> LerPasta(string pasta)
        {
            var cidades = new List<Cidade>();
            foreach (var arquivo in Directory.GetFiles(pasta, "*.json")
                .Where(a => !a.EndsWith(".mapa.json", StringComparison.OrdinalIgnoreCase)
                    && !a.EndsWith(".projeto-legal.json", StringComparison.OrdinalIgnoreCase))
                .OrderBy(a => a, StringComparer.Ordinal))
            {
                try { cidades.Add(Ler(File.ReadAllText(arquivo))); }
                catch (Exception e) { throw new InvalidDataException($"Erro no arquivo {Path.GetFileName(arquivo)}: {e.Message}", e); }
            }
            return cidades;
        }

        /// <summary>Recusa um arquivo incompleto, para não calcular com regra faltando.</summary>
        private void Conferir()
        {
            var erros = new List<string>();
            if (string.IsNullOrWhiteSpace(Id)) erros.Add("falta o id da cidade");
            if (Zonas.Count == 0) erros.Add("nenhuma zona");
            if (AlturaPavimento <= 0 || AlturaTerreoComercial <= 0) erros.Add("altura de pavimento inválida");
            if (Balanco != null)
            {
                if (Balanco.Divisor <= 0) erros.Add("balanço: divisor inválido");
                if (string.IsNullOrWhiteSpace(Balanco.Artigo)) erros.Add("balanço: falta o artigo");
            }
            if (Outorga != null)
            {
                if (Outorga.TestadaMinima == null || Outorga.TestadaMinima.Valor <= 0 || string.IsNullOrWhiteSpace(Outorga.TestadaMinima.Artigo)) erros.Add("outorga: testada mínima inválida");
                if (Outorga.AlturaBasica == null || Outorga.AlturaBasica.Valor <= 0 || string.IsNullOrWhiteSpace(Outorga.AlturaBasica.Artigo)) erros.Add("outorga: altura básica inválida");
                if (Outorga.PavimentosBasicos <= 0) erros.Add("outorga: pavimentos básicos inválidos");
                if (Outorga.AlturaMaxima == null || Outorga.AlturaMaxima.Valor <= 0 || string.IsNullOrWhiteSpace(Outorga.AlturaMaxima.Artigo)) erros.Add("outorga: altura máxima inválida");
                if (Outorga.PavimentosMaximos < Outorga.PavimentosBasicos) erros.Add("outorga: pavimentos máximos inválidos");
                if (Outorga.LimiteEiv == null || Outorga.LimiteEiv.Valor <= 0 || string.IsNullOrWhiteSpace(Outorga.LimiteEiv.Artigo)) erros.Add("outorga: limite de EIV inválido");
            }
            foreach (var r in Regimes)
            {
                if (r.Altura <= 0) erros.Add($"regime {r.Id}: falta a altura");
                if (r.TaxaOcupacao <= 0 || r.TaxaOcupacao > 1) erros.Add($"regime {r.Id}: taxa de ocupação deve ficar entre 0 e 1");
                if (string.IsNullOrWhiteSpace(r.Artigo)) erros.Add($"regime {r.Id}: falta o artigo");
                if (!new[] { "permitida", "confirmar", "proibida" }.Contains(r.FachadaAtiva)) erros.Add($"regime {r.Id}: fachadaAtiva inválida");
            }
            foreach (var z in Zonas)
            {
                foreach (var id in z.Regimes.Where(id => Regimes.All(r => r.Id != id))) erros.Add($"zona {z.Id}: regime {id} não existe");
                if (z.FaixaEixo.HasValue && Zonas.All(o => o.Id != z.ZonaForaDaFaixa)) erros.Add($"zona {z.Id}: falta a zona fora da faixa");
                if (z.TetoOutorga.HasValue && z.TetoOutorga.Value <= 0) erros.Add($"zona {z.Id}: teto de outorga inválido");
            }
            var condicoes = new[] { "sempre", "recuoFrente", "fachadaAtiva", "aeroporto", "patrimonio" };
            foreach (var e in Exigencias)
            {
                if (!condicoes.Contains(e.Quando)) erros.Add($"exigência com condição desconhecida: {e.Quando}");
                if (!new[] { "lei", "ctpd", "confirmar" }.Contains(e.Tipo)) erros.Add($"exigência com tipo desconhecido: {e.Tipo}");
            }
            if (erros.Count > 0) throw new InvalidDataException(string.Join("; ", erros));
        }
    }

    public static class Json
    {
        public static readonly JsonSerializerOptions Opcoes = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };
    }
}
