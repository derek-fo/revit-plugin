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
        /// <summary>unifamiliar, multifamiliar, misto ou comercial.</summary>
        public string Uso { get; set; } = "multifamiliar";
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

    public class Recuos
    {
        public double Frente { get; set; }
        public double Fundos { get; set; }
        public double Esquerda { get; set; }
        public double Direita { get; set; }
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
        public double AreaTerreno { get; set; }
        public double ProjecaoPelosRecuos { get; set; }
        public double Projecao { get; set; }
        public double TaxaOcupacao { get; set; }
        public bool LimitadoPelaTaxa { get; set; }
        public double AreaConstruida { get; set; }
        public double Indice { get; set; }
        public bool Elevador { get; set; }
        /// <summary>Recuo de cada lado, só em lote irregular.</summary>
        public List<double> RecuosPorLado { get; set; }
        public List<Volume> Volumes { get; set; } = new List<Volume>();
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
