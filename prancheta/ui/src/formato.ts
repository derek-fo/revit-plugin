export const num = (v: number, casas = 2) => v.toLocaleString('pt-BR', { maximumFractionDigits: casas });
export const m2 = (v: number) => `${num(Math.round(v), 0)} m²`;
/** Aceita vírgula ou ponto. Devolve 0 quando o texto não é um número. */
export const ler = (t: string) => { const v = Number(t.trim().replace(',', '.')); return Number.isFinite(v) ? v : 0; };
/** Nome de cada lado do terreno: A, B, C... */
export const letra = (i: number) => String.fromCharCode(65 + (i % 26)) + (i >= 26 ? Math.floor(i / 26) : '');
