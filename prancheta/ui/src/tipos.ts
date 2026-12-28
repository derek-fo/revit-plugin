export interface Ponto { x: number; y: number }
export type Lado = 'frente' | 'lateral' | 'fundos' | 'esquina' | 'ruaFundos';
export interface Terreno { marcacao: string; poligono: Ponto[]; lados: Lado[] }
export interface Entrada {
  poligono?: Ponto[]; lados?: Lado[]; marcacao?: string;
  cidade: string; zona: string; testadas: number[]; profundidade: number; larguraVia: number;
  distanciaEixo?: number; cotaTerreo: number; areaTerrenoRI?: number; microrregiao?: string;
  latitude?: number; longitude?: number; localizacao?: string;
  esquina: boolean; atravessaQuarteirao: boolean; aeroporto: boolean; patrimonio: boolean; uso: string;
  alturasPavimentos?: number[]; usarAlturasNiveis?: boolean;
  usarFolgasAlturaToda?: boolean; platibanda?: number;
}
export type Tipo = 'lei' | 'ctpd' | 'confirmar' | 'eiv';
export interface Observacao { tipo: Tipo; texto: string; artigo: string }
export interface Passo { rotulo: string; conta: string; resultado: string; artigo: string }
export interface Volume { x: number; y: number; largura: number; profundidade: number; base: number; altura: number; pontos: Ponto[] }
export interface Cenario {
  id: string; nome: string; regime: string; arranjo: string; fachadaAtiva: boolean; certeza: 'lei' | 'confirmar';
  altura: number; recuos: { frente: number; fundos: number; esquerda: number; direita: number };
  pavimentos: number; alturaTerreo: number; alturaTipo: number; alturasUsadas?: number[]; usouNiveis?: boolean; projecao: number; limitadoPelaTaxa: boolean; avisoTaxaOcupacao?: string;
  areaConstruida: number; indice: number; volumes: Volume[]; recuosPorLado?: number[]; passos: Passo[]; observacoes: Observacao[];
}
export interface Estudo {
  zonaAplicada: string; areaTerreno: number; testada: number; erros: string[]; avisos: Observacao[]; cenarios: Cenario[];
  descartados: { nome: string; motivo: string; artigo: string }[];
}
export interface OpcaoZona { id: string; nome: string; texto: string }
export interface ResultadoLocalizacao {
  ok: boolean; erro: string; latitude?: number; longitude?: number;
  zona: string; zonaTexto: string; naoCalculada: boolean; textoNaoCalculada: string;
  opcoes: OpcaoZona[]; microrregiao: string; microrregiaoNome: string;
  distanciaEixo?: number; aeroporto: boolean; notaAeroporto?: string; patrimonio: boolean;
  patrimonioLista: string[]; avisos: string[];
}
export interface Cidade {
  id: string; nome: string; situacao: string; fonte: string; aviso: string;
  temMapa: boolean; linkMapa?: string;
  zonas: { id: string; nome: string; descricao?: string; faixaEixo?: number }[];
}
export interface EstudoGravadoResumo { regime: string; data: string; versao: string; alturaMaxima: number; balanco?: number }
export interface Niveis { projeto: string; sugerido: string; niveis: { id: string; nome: string; cota: number }[]; cotaTerreoNivel?: number; platibandaNiveis?: number; estudoGravado?: EstudoGravadoResumo }
export interface Inicio { noRevit: boolean; cidades: Cidade[] }
export interface ResultadoOutorga {
  aplica: boolean; motivo: string; comporta: boolean; zonaNome: string; tetoAltura?: number;
  pavimentos: number; pavimentosMinimo: number; pavimentosMaximo: number;
  altura: number; recuoLateralFundos: number; projecao: number; areaConstruida: number;
  caBasico: number; caMaximo: number; indice: number; areaExcedente: number;
  contrapartida?: number; eivObrigatorio: boolean; passos: Passo[]; observacoes: Observacao[];
}
