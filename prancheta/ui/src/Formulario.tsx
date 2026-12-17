import type { Cidade, Lado, Terreno } from './tipos';
import { letra, num } from './formato';

/** Os campos ficam como texto para aceitar vírgula e digitação incompleta. */
export interface Campos {
  forma: 'retangular' | 'irregular'; terreno?: Terreno;
  cidade: string; zona: string; testadas: string[]; profundidade: string; larguraVia: string; distanciaEixo: string; cotaTerreo: string;
  uso: string; esquina: boolean; atravessaQuarteirao: boolean; aeroporto: boolean; patrimonio: boolean;
}

function Medida({ rotulo, valor, mudar, ajuda }: { rotulo: string; valor: string; mudar(v: string): void; ajuda?: string }) {
  return (
    <label className="campo"><span>{rotulo}</span>
      <span className="medida"><input inputMode="decimal" value={valor} onChange={(e) => mudar(e.target.value)} /><i>m</i></span>
      {ajuda && <small>{ajuda}</small>}
    </label>
  );
}

const LADOS: [Lado, string][] = [['frente', 'Frente'], ['lateral', 'Lateral'], ['fundos', 'Fundos'], ['esquina', 'Rua da esquina'], ['ruaFundos', 'Rua dos fundos']];

export interface Marcar { noRevit: boolean; ocupado: boolean; erro?: string; iniciar(): void }

function Irregular({ terreno, mudar, marcar }: { terreno?: Terreno; mudar(t: Terreno): void; marcar: Marcar }) {
  const p = terreno?.poligono ?? [];
  const lado = (i: number) => Math.hypot(p[(i + 1) % p.length].x - p[i].x, p[(i + 1) % p.length].y - p[i].y);
  const area = p.reduce((s, a, i) => { const b = p[(i + 1) % p.length]; return s + a.x * b.y - b.x * a.y; }, 0) / 2;
  return (
    <div className="campo">
      <p className="passos">Comece pela <b>frente do terreno</b>: canto esquerdo, depois o direito, visto da rua. Siga contornando os outros cantos e aperte <b>Esc</b> no último.</p>
      {marcar.noRevit
        ? <button type="button" className={terreno ? 'leve' : 'principal'} disabled={marcar.ocupado} onClick={marcar.iniciar}>{terreno ? 'Marcar de novo' : 'Marcar terreno no Revit'}</button>
        : <small>A marcação só funciona dentro do Revit.</small>}
      {marcar.ocupado && <p role="status" className="status">Marque os cantos na planta do Revit.</p>}
      {marcar.erro && <p role="alert" className="erro">{marcar.erro}</p>}
      {terreno && p.length > 2 && (
        <>
          <p className="area">Área marcada: <b>{num(area)} m²</b></p>
          <table className="lados"><tbody>
            {p.map((_, i) => (
              <tr key={i}><th scope="row">{letra(i)}</th><td>{num(lado(i))} m</td>
                <td><select aria-label={`Tipo do lado ${letra(i)}`} value={terreno.lados[i]} onChange={(e) => mudar({ ...terreno, lados: terreno.lados.map((l, j) => (j === i ? (e.target.value as Lado) : l)) })}>
                  {LADOS.map(([v, n]) => <option key={v} value={v}>{n}</option>)}
                </select></td></tr>
            ))}
          </tbody></table>
        </>
      )}
    </div>
  );
}

const OPCOES: [keyof Pick<Campos, 'esquina' | 'atravessaQuarteirao' | 'aeroporto' | 'patrimonio'>, string][] = [
  ['esquina', 'Esquina, com a segunda rua à direita'],
  ['atravessaQuarteirao', 'Atravessa o quarteirão'],
  ['aeroporto', 'Perto do aeroporto'],
  ['patrimonio', 'Imóvel ou vizinho inventariado'],
];

export function Formulario({ campos, mudar, cidades, marcar }: { campos: Campos; mudar(c: Partial<Campos>): void; cidades: Cidade[]; marcar: Marcar }) {
  const cidade = cidades.find((c) => c.id === campos.cidade) ?? cidades[0];
  const zona = cidade.zonas.find((z) => z.id === campos.zona);
  const irregular = campos.forma === 'irregular';
  const trocar = (i: number, v: string) => mudar({ testadas: campos.testadas.map((t, j) => (j === i ? v : t)) });
  return (
    <form className="formulario" onSubmit={(e) => e.preventDefault()}>
      <label className="campo"><span>Cidade</span>
        <select value={cidade.id} onChange={(e) => mudar({ cidade: e.target.value, zona: cidades.find((c) => c.id === e.target.value)!.zonas[0].id })}>
          {cidades.map((c) => <option key={c.id} value={c.id}>{c.nome}</option>)}
        </select>
      </label>
      {cidade.situacao !== 'validado' && <p className="rascunho">Regras em rascunho. Um arquiteto ainda precisa conferir este arquivo com a lei.</p>}
      <label className="campo"><span>Zona de altura</span>
        <select value={campos.zona} onChange={(e) => mudar({ zona: e.target.value })}>
          {cidade.zonas.map((z) => <option key={z.id} value={z.id}>{z.nome}</option>)}
        </select>
      </label>
      {zona?.faixaEixo && <Medida rotulo="Distância até o eixo da avenida" valor={campos.distanciaEixo} mudar={(v) => mudar({ distanciaEixo: v })} ajuda={`A regra vale até ${zona.faixaEixo} m ou um quarteirão.`} />}
      <fieldset className="campo forma"><legend>Forma do terreno</legend>
        <label><input type="radio" name="forma" checked={!irregular} onChange={() => mudar({ forma: 'retangular' })} />Retangular</label>
        <label><input type="radio" name="forma" checked={irregular} onChange={() => mudar({ forma: 'irregular' })} />Irregular</label>
      </fieldset>
      {irregular ? <Irregular terreno={campos.terreno} mudar={(terreno) => mudar({ terreno })} marcar={marcar} /> : (
      <fieldset className="campo"><legend>Testada de cada lote</legend>
        {campos.testadas.map((t, i) => (
          <div className="lote-linha" key={i}>
            <span className="medida"><input aria-label={`Testada do lote ${i + 1}`} inputMode="decimal" value={t} onChange={(e) => trocar(i, e.target.value)} /><i>m</i></span>
            {campos.testadas.length > 1 && <button type="button" className="leve" aria-label={`Remover lote ${i + 1}`} onClick={() => mudar({ testadas: campos.testadas.filter((_, j) => j !== i) })}>Remover</button>}
          </div>
        ))}
        <button type="button" className="leve" onClick={() => mudar({ testadas: [...campos.testadas, campos.testadas[campos.testadas.length - 1]] })}>Adicionar lote vizinho</button>
      </fieldset>)}
      <div className="par">
        {!irregular && <Medida rotulo="Profundidade" valor={campos.profundidade} mudar={(v) => mudar({ profundidade: v })} />}
        <Medida rotulo="Largura da rua" valor={campos.larguraVia} mudar={(v) => mudar({ larguraVia: v })} />
      </div>
      <small className="nota">Rua medida de muro a muro.</small>
      <Medida rotulo="Piso acabado do térreo" valor={campos.cotaTerreo} mudar={(v) => mudar({ cotaTerreo: v })} ajuda="Altura em relação à calçada, que é o zero. Use sinal negativo se ficar abaixo." />
      <label className="campo"><span>Uso</span>
        <select value={campos.uso} onChange={(e) => mudar({ uso: e.target.value })}>
          <option value="unifamiliar">Casa</option><option value="multifamiliar">Apartamentos</option>
          <option value="misto">Misto, com comércio no térreo</option><option value="comercial">Comercial</option>
        </select>
      </label>
      <div className="opcoes">
        {OPCOES.filter(([k]) => !irregular || (k !== 'esquina' && k !== 'atravessaQuarteirao')).map(([k, texto]) => <label key={k}><input type="checkbox" checked={campos[k]} onChange={(e) => mudar({ [k]: e.target.checked })} />{texto}</label>)}
      </div>
    </form>
  );
}
