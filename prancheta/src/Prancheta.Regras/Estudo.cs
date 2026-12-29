using System.Collections.Generic;

namespace Prancheta.Regras
{
    /// <summary>O que o usuário informa. Medidas em metros.</summary>
    public class Entrada
    {
        public string Cidade { get; set; } = "pelotas";
        public string Zona { get; set; } = "geral";
        /// <summary>Testada de cada lote, da esquerda para a direita, visto da rua.</summary>
        public List<double> Testadas { get; set; } = new List<double>();
        public double Profundidade { get; set; }
        /// <summary>Largura total da via, de muro a muro.</summary>
        public double LarguraVia { get; set; }
        /// <summary>Distância do lote ao eixo da avenida. Só para zonas com faixa.</summary>
        public double? DistanciaEixo { get; set; }
        /// <summary>A esquina é sempre o lado direito, visto da rua.</summary>
        public bool Esquina { get; set; }
        public bool AtravessaQuarteirao { get; set; }
        /// <summary>Contorno de um lote irregular. Quando existe, substitui testadas, profundidade, esquina e quarteirão.</summary>
        public List<Ponto> Poligono { get; set; }
        /// <summary>Tipo de cada lado do polígono: frente, lateral, fundos, esquina ou ruaFundos.</summary>
        public List<string> Lados { get; set; }
        /// <summary>Identifica a marcação feita no Revit, para desenhar no mesmo lugar.</summary>
        public string Marcacao { get; set; }
        /// <summary>Piso acabado do térreo em relação à calçada, que é o zero. Negativo quando fica abaixo.</summary>
        public double CotaTerreo { get; set; }
        public bool Aeroporto { get; set; }
        public bool Patrimonio { get; set; }
        /// <summary>Área do terreno conforme a matrícula (R.I.), em m². Vai para o quadro de áreas.</summary>
        public double? AreaTerrenoRI { get; set; }
        /// <summary>Microrregião do lote (texto livre, ex.: XX.0.0).</summary>
        public string Microrregiao { get; set; }
        /// <summary>Coordenada ou texto de localização informado pelo usuário.</summary>
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
        public string Localizacao { get; set; }
        /// <summary>residencial, unifamiliar, multifamiliar, misto, misto_geral ou comercial.</summary>
        public string Uso { get; set; } = "residencial";
        /// <summary>Alturas piso a piso (m) lidas dos níveis do projeto acima do térreo. Vazio = usa altura padrão.</summary>
        public List<double> AlturasPavimentos { get; set; } = new List<double>();
        /// <summary>Escolha do usuário: true/null = níveis do projeto, false = padrão de 3,00 m.</summary>
        public bool? UsarAlturasNiveis { get; set; }
        /// <summary>Quando verdadeiro, aplica as folgas legais na altura total (descontando a platibanda) na contagem de pavimentos.</summary>
        public bool UsarFolgasAlturaToda { get; set; }
        /// <summary>Altura da platibanda (m) descontada quando UsarFolgasAlturaToda está ligada. Padrão 0,75 m.</summary>
        public double? Platibanda { get; set; }

        /// <summary>Nome padronizado do uso para o quadro de áreas (Residencial, Comercial ou Misto).</summary>
        public static string NomeUso(string uso) => uso switch
        {
            "comercial" => "Comercial",
            "misto" or "misto_geral" => "Misto",
            _ => "Residencial"
        };
    }

    public class Observacao
    {
        /// <summary>lei, ctpd ou confirmar.</summary>
        public string Tipo { get; set; }
        public string Texto { get; set; }
        public string Artigo { get; set; }
    }

    /// <summary>Uma linha da conta: o que é, quanto deu, como deu e de onde vem.</summary>
    public class Passo
    {
        public string Rotulo { get; set; }
        public string Conta { get; set; }
        public string Resultado { get; set; }
        public string Artigo { get; set; }
    }

    /// <summary>Caixa da envoltória. X ao longo da rua, Y para dentro do lote, origem no canto esquerdo da frente.</summary>
    public class Volume
    {
        public double X { get; set; }
        public double Y { get; set; }
        public double Largura { get; set; }
        public double Profundidade { get; set; }
        /// <summary>Cota da base do volume em relação à calçada: o piso acabado do térreo.</summary>
        public double Base { get; set; }
        /// <summary>Altura do volume a partir da base.</summary>
        public double Altura { get; set; }
        /// <summary>Contorno real. X, Y, Largura e Profundidade são a caixa em volta dele.</summary>
        public List<Ponto> Pontos { get; set; } = new List<Ponto>();
    }

    /// <summary>Bloco de um pavimento da envoltória, usado para modelar cada pavimento separado no Revit.</summary>
    public class Bloco
    {
        public string Nome { get; set; } = "";
        public double Base { get; set; }
        public double Altura { get; set; }
        public List<Ponto> Pontos { get; set; } = new List<Ponto>();
    }

    public class Recuos
    {
        public double Frente { get; set; }
        public double Fundos { get; set; }
        public double Esquerda { get; set; }
        public double Direita { get; set; }
    }

    /// <summary>Uma folga legal somada à altura do regime (ex.: térreo 10%, soleira 5%).</summary>
    public class FolgaAltura
    {
        public string Nome { get; set; } = "";
        public double Percentual { get; set; }
        public double Valor { get; set; }
        public string Artigo { get; set; } = "";
    }

    /// <summary>Altura máxima do regime e suas folgas legais, com a conta pronta para o quadro.</summary>
    public class LimiteAltura
    {
        public double Regime { get; set; }
        public string ArtigoRegime { get; set; } = "";
        public List<FolgaAltura> Folgas { get; set; } = new List<FolgaAltura>();
        public double Maxima { get; set; }
        public string Conta { get; set; } = "";
        public string Artigos { get; set; } = "";
    }

    /// <summary>Balanço máximo sobre o logradouro (L / divisor).</summary>
    public class LimiteBalanco
    {
        public double LarguraVia { get; set; }
        public double Divisor { get; set; }
        public double Valor { get; set; }
        public string Conta { get; set; } = "";
        public string Artigo { get; set; } = "";
    }

    /// <summary>Todos os limites legais do cenário, no formato que o quadro de áreas lê.</summary>
    public class Limites
    {
        public string Zona { get; set; } = "";
        public string RegimeId { get; set; } = "";
        public string RegimeNome { get; set; } = "";
        public string RegimeArtigo { get; set; } = "";
        public string Uso { get; set; } = "";
        public double TaxaOcupacaoMaxima { get; set; }
        public string TaxaOcupacaoArtigo { get; set; } = "";
        public double? IndiceMaximo { get; set; }
        public double? PermeabilidadeMinima { get; set; }
        public string PermeabilidadeArtigo { get; set; } = "";
        public LimiteAltura Altura { get; set; } = new LimiteAltura();
        public double RecuoFrente { get; set; }
        public string RecuoFrenteArtigo { get; set; } = "";
        public double RecuoLateral { get; set; }
        public double RecuoFundos { get; set; }
        public string RecuoLateralFundosConta { get; set; } = "";
        public string RecuoLateralFundosArtigo { get; set; } = "";
        public LimiteBalanco Balanco { get; set; }
    }

    public class Cenario
    {
        public string Id { get; set; }
        public string Nome { get; set; }
        public string Regime { get; set; }
        /// <summary>unico, separados ou unificado.</summary>
        public string Arranjo { get; set; }
        public bool FachadaAtiva { get; set; }
        /// <summary>"lei" quando decorre direto do texto; "confirmar" quando depende de interpretação da prefeitura.</summary>
        public string Certeza { get; set; }
        public double Altura { get; set; }
        public double AlturaFisicaMaxima { get; set; }
        public Recuos Recuos { get; set; }
        public int Pavimentos { get; set; }
        public double AlturaTerreo { get; set; }
        public double AlturaTipo { get; set; }
        public List<double> AlturasUsadas { get; set; } = new List<double>();
        public bool UsouNiveis { get; set; }
        public double AreaTerreno { get; set; }
        public double ProjecaoPelosRecuos { get; set; }
        public double Projecao { get; set; }
        public double TaxaOcupacao { get; set; }
        public bool LimitadoPelaTaxa { get; set; }
        /// <summary>Mensagem pronta quando a projeção pelos recuos ultrapassa a taxa de ocupação.</summary>
        public string AvisoTaxaOcupacao { get; set; }
        public double AreaConstruida { get; set; }
        public double Indice { get; set; }
        public bool Elevador { get; set; }
        /// <summary>Limites legais consolidados para o quadro de áreas.</summary>
        public Limites Limites { get; set; }
        /// <summary>Recuo de cada lado, só em lote irregular.</summary>
        public List<double> RecuosPorLado { get; set; }
        public List<Volume> Volumes { get; set; } = new List<Volume>();
        public List<Bloco> Blocos { get; set; } = new List<Bloco>();
        /// <summary>Altura em relação à calçada para desenhar o contorno da altura máxima, se sobrar mais de 5 cm.</summary>
        public double? AlturaContornoMaximo { get; set; }
        public List<Passo> Passos { get; set; } = new List<Passo>();
        public List<Observacao> Observacoes { get; set; } = new List<Observacao>();
    }

    public class Descartado
    {
        public string Nome { get; set; }
        public string Motivo { get; set; }
        public string Artigo { get; set; }
    }

    public class Estudo
    {
        public string Cidade { get; set; }
        public string ZonaAplicada { get; set; }
        public double AreaTerreno { get; set; }
        public double Testada { get; set; }
        public List<string> Erros { get; set; } = new List<string>();
        public List<Observacao> Avisos { get; set; } = new List<Observacao>();
        public List<Cenario> Cenarios { get; set; } = new List<Cenario>();
        public List<Descartado> Descartados { get; set; } = new List<Descartado>();
    }
}
