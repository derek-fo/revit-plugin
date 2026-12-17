import { StrictMode, useEffect, useMemo, useRef, useState } from 'react';
import { createRoot } from 'react-dom/client';
import type { Entrada, Estudo, Inicio, Niveis, Observacao, Terreno, Tipo } from './tipos';
import { pedir } from './ponte';
import { ler, m2, num } from './formato';
import { Formulario, type Campos } from './Formulario';
import { Elevacao, Planta } from './Desenhos';
import './estilo.css';

const CHAVE = 'prancheta.viabilidade';
const PADRAO: Campos = { forma: 'retangular', cidade: 'pelotas', zona: 'geral', testadas: ['15'], profundidade: '30', larguraVia: '16', distanciaEixo: '', cotaTerreo: '0', uso: 'multifamiliar', esquina: false, atravessaQuarteirao: false, aeroporto: false, patrimonio: false };
const GRUPOS: [Tipo, string][] = [['lei', 'A lei garante ou exige'], ['ctpd', 'Depende de análise da prefeitura'], ['confirmar', 'Falta confirmar']];

function lembrar(): Campos { try { return { ...PADRAO, ...JSON.parse(localStorage.getItem(CHAVE) ?? '{}') }; } catch { return PADRAO; } }
const paraEntrada = ({ forma, terreno, ...c }: Campos): Entrada => ({
  ...c, ...(forma === 'irregular' ? { poligono: [], ...terreno } : {}), testadas: c.testadas.map(ler), profundidade: ler(c.profundidade), larguraVia: ler(c.larguraVia), cotaTerreo: ler(c.cotaTerreo),
  distanciaEixo: c.distanciaEixo.trim() ? ler(c.distanciaEixo) : undefined,
});

function Lista({ itens }: { itens: Observacao[] }) {
  return <ul>{itens.map((o, i) => <li key={i}>{o.texto} {o.artigo && <cite>{o.artigo}</cite>}</li>)}</ul>;
}

function App() {
  const [inicio, setInicio] = useState<Inicio>();
  const [campos, setCampos] = useState(lembrar);
  const [resultado, setResultado] = useState<{ entrada: Entrada; estudo: Estudo }>();
  const [escolhido, setEscolhido] = useState<string>();
  const [falha, setFalha] = useState<string>();
  const [desenho, setDesenho] = useState<{ ocupado: boolean; texto?: string; erro?: boolean }>({ ocupado: false });
  const [marcacao, setMarcacao] = useState<{ ocupado: boolean; erro?: string }>({ ocupado: false });
  const [niveis, setNiveis] = useState<Niveis>();
  const [base, setBase] = useState('');
  const rodada = useRef(0);

  useEffect(() => {
    pedir<Inicio>('iniciar').then((i) => {
      // O que foi lembrado pode ser de uma cidade ou zona que não existe mais.
      setCampos((c) => {
        const cidade = i.cidades.find((x) => x.id === c.cidade) ?? i.cidades[0];
        return { ...c, cidade: cidade.id, zona: cidade.zonas.some((z) => z.id === c.zona) ? c.zona : cidade.zonas[0].id };
      });
      setInicio(i);
    }).catch((e: Error) => setFalha(e.message));
  }, []);

  useEffect(() => {
    if (!inicio) return;
    try { localStorage.setItem(CHAVE, JSON.stringify(campos)); } catch { /* sem armazenamento */ }
    const n = ++rodada.current;
    const espera = setTimeout(() => {
      const entrada = paraEntrada(campos);
      pedir<Estudo>('calcular', entrada)
        .then((estudo) => { if (n === rodada.current) { setResultado({ entrada, estudo }); setFalha(undefined); setDesenho({ ocupado: false }); } })
        .catch((e: Error) => { if (n === rodada.current) setFalha(e.message); });
    }, 150);
    return () => clearTimeout(espera);
  }, [campos, inicio]);

  // Relê os níveis quando a janela volta a ter foco, porque o projeto aberto pode ter mudado.
  useEffect(() => {
    if (!inicio?.noRevit) return;
    const ler = () => { pedir<Niveis>('niveis').then((n) => {
      setNiveis(n);
      setBase((b) => (n.niveis.some((x) => x.id === b) ? b : n.sugerido));
    }).catch(() => { /* o Revit está ocupado: tenta de novo no próximo foco */ }); };
    ler();
    window.addEventListener('focus', ler);
    return () => window.removeEventListener('focus', ler);
  }, [inicio]);

  const estudo = resultado?.estudo;
  const cenario = useMemo(() => estudo?.cenarios.find((c) => c.id === escolhido) ?? estudo?.cenarios[0], [estudo, escolhido]);
  if (!inicio) return <p className="carregando">{falha ?? 'Carregando as regras…'}</p>;
  const cidade = inicio.cidades.find((c) => c.id === campos.cidade) ?? inicio.cidades[0];

  async function marcar() {
    setMarcacao({ ocupado: true });
    try {
      const terreno = await pedir<Terreno>('marcar');
      setCampos((c) => ({ ...c, terreno }));
      setMarcacao({ ocupado: false });
    } catch (e) { setMarcacao({ ocupado: false, erro: (e as Error).message }); }
  }

  async function desenhar() {
    if (!resultado || !cenario) return;
    setDesenho({ ocupado: true, texto: campos.forma === 'irregular' ? 'Desenhando no terreno marcado…' : 'No Revit, clique no canto esquerdo e depois no canto direito da frente do lote, visto da rua.' });
    try {
      const r = await pedir<{ mensagem: string }>('desenhar', { entrada: resultado.entrada, cenarioId: cenario.id, nivel: base });
      setDesenho({ ocupado: false, texto: r.mensagem });
    } catch (e) { setDesenho({ ocupado: false, texto: (e as Error).message, erro: true }); }
  }

  return (
    <div className="janela">
      <aside><h1>Viabilidade</h1><Formulario campos={campos} mudar={(c) => setCampos((a) => ({ ...a, ...c }))} cidades={inicio.cidades} marcar={{ noRevit: inicio.noRevit, ...marcacao, iniciar: marcar }} /></aside>
      <main>
        {falha && <p className="erro" role="alert">{falha}</p>}
        {estudo && estudo.erros.length > 0 && <div className="vazio"><h2>Complete os dados do lote</h2><ul>{estudo.erros.map((e) => <li key={e}>{e}</li>)}</ul></div>}
        {estudo && estudo.erros.length === 0 && !cenario && <div className="vazio"><h2>Nenhum cenário cabe neste lote</h2><ul>{estudo.descartados.map((d) => <li key={d.nome}>{d.nome}: {d.motivo}</li>)}</ul></div>}
        {resultado && estudo && cenario && (
          <>
            {estudo.avisos.length > 0 && <div className="avisos"><Lista itens={estudo.avisos} /></div>}
            <section className="cenarios" aria-label="Cenários">
              {estudo.cenarios.map((c) => (
                <button key={c.id} type="button" aria-pressed={c.id === cenario.id} onClick={() => { setEscolhido(c.id); setDesenho({ ocupado: false }); }}>
                  <Elevacao c={c} entrada={resultado.entrada} alturaMax={Math.max(...estudo.cenarios.map((x) => x.altura))} />
                  <strong>{m2(c.areaConstruida)}</strong>
                  <span>{c.nome}</span>
                  <span className={c.certeza}>{c.certeza === 'confirmar' ? 'A confirmar na prefeitura' : c.arranjo === 'unificado' ? 'Exige unificar os lotes' : 'Pelo texto da lei'}</span>
                </button>
              ))}
            </section>
            <section className="detalhe">
              <div className="desenho">
                <Planta c={cenario} entrada={resultado.entrada} />
                {cenario.limitadoPelaTaxa && <p>O prédio pode ocupar até {m2(cenario.projecao)} da área colorida, por causa da taxa de ocupação.</p>}
              </div>
              <div className="contas">
                <header>
                  <h2>{cenario.nome}</h2>
                  <p>{cenario.pavimentos} pavimentos, {m2(cenario.areaConstruida)} construídos, índice {num(cenario.indice)}</p>
                  {inicio.noRevit && (
                    <div className="desenhar">
                      <label className="campo"><span>Nível da calçada</span>
                        <select value={base} disabled={!niveis?.niveis.length} onChange={(e) => setBase(e.target.value)}>
                          {!niveis?.niveis.length && <option value="">Abra um projeto no Revit</option>}
                          {niveis?.niveis.map((n) => <option key={n.id} value={n.id}>{n.nome} ({n.cota.toLocaleString('pt-BR', { minimumFractionDigits: 2, maximumFractionDigits: 2 })} m)</option>)}
                        </select>
                        <small>É o zero do estudo. O volume começa no piso acabado do térreo{resultado.entrada.cotaTerreo ? `, ${num(Math.abs(resultado.entrada.cotaTerreo))} m ${resultado.entrada.cotaTerreo > 0 ? 'acima' : 'abaixo'} dele` : ''}.</small>
                      </label>
                      <button type="button" className="principal" disabled={desenho.ocupado || !base} onClick={desenhar}>Desenhar no Revit</button>
                    </div>
                  )}
                  {desenho.texto && <p role="status" className={desenho.erro ? 'erro' : 'status'}>{desenho.texto}</p>}
                </header>
                <table><tbody>
                  {cenario.passos.map((p) => <tr key={p.rotulo}><th scope="row">{p.rotulo}{p.conta && <small>{p.conta}</small>}</th><td>{p.resultado}</td><td><cite>{p.artigo}</cite></td></tr>)}
                </tbody></table>
              </div>
            </section>
            <section className="pendencias">
              {GRUPOS.map(([tipo, titulo]) => { const itens = cenario.observacoes.filter((o) => o.tipo === tipo); return itens.length > 0 && <div key={tipo} className={tipo}><h3>{titulo}</h3><Lista itens={itens} /></div>; })}
            </section>
            {estudo.descartados.length > 0 && <details><summary>Cenários que não entraram ({estudo.descartados.length})</summary><ul>{estudo.descartados.map((d) => <li key={d.nome}><b>{d.nome}.</b> {d.motivo} <cite>{d.artigo}</cite></li>)}</ul></details>}
          </>
        )}
        <footer>{cidade.fonte}. {cidade.aviso} A área construída não é área privativa: inclui paredes, circulação e áreas técnicas.</footer>
      </main>
    </div>
  );
}

createRoot(document.getElementById('raiz')!).render(<StrictMode><App /></StrictMode>);
