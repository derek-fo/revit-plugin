import { StrictMode, useEffect, useMemo, useRef, useState } from 'react';
import { createRoot } from 'react-dom/client';
import type { Entrada, Estudo, Inicio, Niveis, Observacao, ResultadoLocalizacao, ResultadoOutorga, Terreno } from './tipos';
import { pedir } from './ponte';
import { ler, m2, num } from './formato';
import { Formulario, type Campos } from './Formulario';
import { Elevacao, Planta } from './Desenhos';
import './estilo.css';

const PADRAO: Campos = { forma: 'retangular', cidade: 'pelotas', zona: '', testadas: [''], profundidade: '', larguraVia: '', distanciaEixo: '', cotaTerreo: '0', areaTerrenoRI: '', microrregiao: '', localizacao: '', uso: 'residencial', esquina: false, atravessaQuarteirao: false, aeroporto: false, patrimonio: false };

const paraNumeroTexto = (v?: number | null) => (v == null || Number.isNaN(v) ? '' : String(v).replace('.', ','));

const paraEntrada = ({ forma, terreno, marcacao, ...c }: Campos): Entrada => ({
  ...c, ...(forma === 'irregular' ? { poligono: [], ...terreno } : { marcacao }), testadas: c.testadas.map(ler), profundidade: ler(c.profundidade), larguraVia: ler(c.larguraVia), cotaTerreo: ler(c.cotaTerreo),
  distanciaEixo: c.distanciaEixo.trim() ? ler(c.distanciaEixo) : undefined,
  areaTerrenoRI: c.areaTerrenoRI.trim() ? ler(c.areaTerrenoRI) : undefined,
  microrregiao: c.microrregiao.trim() || undefined,
});

function entradaParaCampos(e: Entrada, marcacao: string): Campos {
  const irregular = Boolean(e.poligono && e.poligono.length > 0);
  return {
    forma: irregular ? 'irregular' : 'retangular',
    terreno: irregular ? { marcacao, poligono: e.poligono!, lados: e.lados ?? [] } : undefined,
    marcacao: irregular ? undefined : marcacao || undefined,
    cidade: e.cidade || 'pelotas',
    zona: e.zona || '',
    testadas: e.testadas && e.testadas.length > 0 ? e.testadas.map((t) => paraNumeroTexto(t)) : [''],
    profundidade: paraNumeroTexto(e.profundidade),
    larguraVia: paraNumeroTexto(e.larguraVia),
    distanciaEixo: paraNumeroTexto(e.distanciaEixo),
    cotaTerreo: paraNumeroTexto(e.cotaTerreo ?? 0) || '0',
    areaTerrenoRI: paraNumeroTexto(e.areaTerrenoRI),
    microrregiao: e.microrregiao ?? '',
    localizacao: e.localizacao ?? (e.latitude != null && e.longitude != null ? `${e.latitude}, ${e.longitude}` : ''),
    latitude: e.latitude,
    longitude: e.longitude,
    uso: e.uso === 'multifamiliar' ? 'residencial' : (e.uso || 'residencial'),
    esquina: Boolean(e.esquina),
    atravessaQuarteirao: Boolean(e.atravessaQuarteirao),
    aeroporto: Boolean(e.aeroporto),
    patrimonio: Boolean(e.patrimonio),
  };
}

function Lista({ itens }: { itens: Observacao[] }) {
  return <ul>{itens.map((o, i) => <li key={i}>{o.texto}</li>)}</ul>;
}

function App() {
  const [inicio, setInicio] = useState<Inicio>();
  const [campos, setCampos] = useState<Campos>(PADRAO);
  const [tocou, setTocou] = useState(false);
  const [resultado, setResultado] = useState<{ entrada: Entrada; estudo: Estudo }>();
  const [escolhido, setEscolhido] = useState<string>();
  const [falha, setFalha] = useState<string>();
  const [desenho, setDesenho] = useState<{ ocupado: boolean; texto?: string; erro?: boolean }>({ ocupado: false });
  const [marcacao, setMarcacao] = useState<{ ocupado: boolean; erro?: string }>({ ocupado: false });
  const [niveis, setNiveis] = useState<Niveis>();
  const [base, setBase] = useState('');
  const [usarAlturasNiveis, setUsarAlturasNiveis] = useState(true);
  const [alturasDosNiveis, setAlturasDosNiveis] = useState<number[]>([]);
  const [alturasDetalhes, setAlturasDetalhes] = useState<{ nome: string; altura: number }[]>([]);
  const [alturasErro, setAlturasErro] = useState<string>();
  const [usarFolgasAlturaToda, setUsarFolgasAlturaToda] = useState(false);
  const [platibanda, setPlatibanda] = useState('0,75');
  const [locInfo, setLocInfo] = useState<ResultadoLocalizacao>();
  const [outorgaAberta, setOutorgaAberta] = useState(false);
  const [outorgaPav, setOutorgaPav] = useState<number>();
  const [outorgaVt, setOutorgaVt] = useState('');
  const [outorgaRes, setOutorgaRes] = useState<ResultadoOutorga>();
  const pularAutoLoc = useRef(false);
  const ultimoAutoLoc = useRef<{ zona: string; microrregiao: string; distanciaEixo: string }>({ zona: '', microrregiao: '', distanciaEixo: '' });
  const rodada = useRef(0);
  const rodadaAlturas = useRef(0);
  const rodadaLoc = useRef(0);
  const rodadaOut = useRef(0);

  function limparAutoLoc(limparInfo: boolean) {
    if (limparInfo) setLocInfo(undefined);
    setCampos((c) => {
      const ant = ultimoAutoLoc.current;
      const proxZona = c.zona === ant.zona ? '' : c.zona;
      const proxMicro = c.microrregiao === ant.microrregiao ? '' : c.microrregiao;
      const proxDist = c.distanciaEixo === ant.distanciaEixo ? '' : c.distanciaEixo;
      ultimoAutoLoc.current = { zona: '', microrregiao: '', distanciaEixo: '' };
      return { ...c, latitude: undefined, longitude: undefined, aeroporto: false, patrimonio: false, zona: proxZona, microrregiao: proxMicro, distanciaEixo: proxDist };
    });
  }

  useEffect(() => {
    try { localStorage.removeItem('prancheta.viabilidade'); } catch { /* sem armazenamento */ }
    pedir<Inicio>('iniciar').then((i) => {
      setCampos((c) => {
        const cidade = i.cidades.find((x) => x.id === c.cidade) ?? i.cidades[0];
        return { ...c, cidade: cidade.id, zona: cidade.zonas.some((z) => z.id === c.zona) ? c.zona : '' };
      });
      setInicio(i);
    }).catch((e: Error) => setFalha(e.message));
  }, []);

  useEffect(() => {
    if (!inicio) return;
    const cidade = inicio.cidades.find((c) => c.id === campos.cidade);
    if (!cidade?.temMapa || !campos.localizacao.trim()) {
      limparAutoLoc(true);
      return;
    }
    const n = ++rodadaLoc.current;
    const espera = setTimeout(() => {
      pedir<ResultadoLocalizacao>('localizar', { cidade: campos.cidade, texto: campos.localizacao })
        .then((r) => {
          if (n !== rodadaLoc.current) return;
          setLocInfo(r);
          if (pularAutoLoc.current) {
            pularAutoLoc.current = false;
            return;
          }
          if (!r.ok) {
            limparAutoLoc(false);
            return;
          }
          setCampos((c) => {
            const ant = ultimoAutoLoc.current;
            const novaZona = r.naoCalculada ? '' : (r.zona || '');
            const novaMicro = r.microrregiao || '';
            const novaDist = r.distanciaEixo != null ? paraNumeroTexto(r.distanciaEixo) : '';
            const zona = (c.zona === ant.zona || c.zona === '') ? novaZona : c.zona;
            const microrregiao = (c.microrregiao === ant.microrregiao || c.microrregiao === '') ? novaMicro : c.microrregiao;
            const distanciaEixo = (c.distanciaEixo === ant.distanciaEixo || c.distanciaEixo === '') ? novaDist : c.distanciaEixo;
            ultimoAutoLoc.current = {
              zona: zona === novaZona ? novaZona : '',
              microrregiao: microrregiao === novaMicro ? novaMicro : '',
              distanciaEixo: distanciaEixo === novaDist ? novaDist : '',
            };
            return {
              ...c,
              latitude: r.latitude,
              longitude: r.longitude,
              microrregiao,
              distanciaEixo,
              zona,
              aeroporto: r.aeroporto,
              patrimonio: r.patrimonio,
            };
          });
        })
        .catch(() => { /* ignora erro transitório */ });
    }, 250);
    return () => clearTimeout(espera);
  }, [campos.localizacao, campos.cidade, inicio]);

  useEffect(() => {
    if (!inicio?.noRevit || !base) { setAlturasDosNiveis([]); setAlturasDetalhes([]); setAlturasErro(undefined); return; }
    const n = ++rodadaAlturas.current;
    pedir<{ alturas: number[]; detalhes: { nome: string; altura: number }[] }>('alturasNiveis', { baseId: base, cotaTerreo: ler(campos.cotaTerreo) ?? 0 })
      .then((res) => {
        if (n !== rodadaAlturas.current) return;
        setAlturasDosNiveis(res?.alturas ?? []);
        setAlturasDetalhes(res?.detalhes ?? []);
        setAlturasErro(undefined);
      })
      .catch((e: Error) => {
        if (n !== rodadaAlturas.current) return;
        setAlturasErro(e.message || 'Falha ao ler alturas dos níveis.');
      });
  }, [inicio, base, campos.cotaTerreo, niveis]);

  useEffect(() => {
    if (!inicio) return;
    const n = ++rodada.current;
    const espera = setTimeout(() => {
      const entrada = {
        ...paraEntrada(campos),
        usarAlturasNiveis,
        alturasPavimentos: usarAlturasNiveis ? alturasDosNiveis : [],
        usarFolgasAlturaToda,
        platibanda: usarFolgasAlturaToda ? (niveis?.platibandaNiveis ?? ler(platibanda) ?? 0.75) : undefined,
      };
      pedir<Estudo>('calcular', entrada)
        .then((estudo) => { if (n === rodada.current) { setResultado({ entrada, estudo }); setFalha(undefined); } })
        .catch((e: Error) => { if (n === rodada.current) setFalha(e.message); });
    }, 150);
    return () => clearTimeout(espera);
  }, [campos, inicio, usarAlturasNiveis, alturasDosNiveis, usarFolgasAlturaToda, platibanda, niveis]);

  useEffect(() => {
    setOutorgaPav(undefined);
    setDesenho({ ocupado: false });
  }, [campos.cidade, campos.zona, campos.forma, campos.testadas, campos.profundidade, campos.larguraVia, campos.distanciaEixo, campos.terreno, campos.localizacao, campos.cotaTerreo, campos.uso, escolhido]);

  useEffect(() => {
    if (!resultado || resultado.estudo.erros.length > 0) {
      setOutorgaRes(undefined);
      return;
    }
    const n = ++rodadaOut.current;
    const vtNum = outorgaVt.trim() ? ler(outorgaVt) : undefined;
    const espera = setTimeout(() => {
      pedir<ResultadoOutorga>('outorga', { entrada: resultado.entrada, pavimentos: outorgaPav ?? 0, vt: vtNum && vtNum > 0 ? vtNum : undefined })
        .then((r) => { if (n === rodadaOut.current) setOutorgaRes(r); })
        .catch(() => { /* ignora erro transitório */ });
    }, 100);
    return () => clearTimeout(espera);
  }, [resultado, outorgaPav, outorgaVt]);

  // Relê os níveis quando a janela volta a ter foco, porque o projeto aberto pode ter mudado.
  useEffect(() => {
    if (!inicio?.noRevit) return;
    const ler = () => { pedir<Niveis>('niveis').then((n) => {
      setNiveis((ant) => (JSON.stringify(ant) === JSON.stringify(n) ? ant : n));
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
    setTocou(true);
    setMarcacao({ ocupado: true });
    try {
      const terreno = await pedir<Terreno>('marcar');
      setCampos((c) => ({ ...c, terreno, marcacao: undefined }));
      setMarcacao({ ocupado: false });
    } catch (e) { setMarcacao({ ocupado: false, erro: (e as Error).message }); }
  }

  async function continuar() {
    try {
      const r = await pedir<{ entrada: Entrada; cenarioId?: string; marcacao?: string }>('continuar');
      const temCoord = r.entrada.latitude != null && r.entrada.longitude != null;
      ultimoAutoLoc.current = temCoord
        ? {
            zona: r.entrada.zona || '',
            microrregiao: r.entrada.microrregiao ?? '',
            distanciaEixo: paraNumeroTexto(r.entrada.distanciaEixo),
          }
        : { zona: '', microrregiao: '', distanciaEixo: '' };
      if (r.entrada.localizacao || temCoord)
        pularAutoLoc.current = true;
      setCampos(entradaParaCampos(r.entrada, r.marcacao ?? ''));
      setUsarAlturasNiveis(r.entrada.usarAlturasNiveis ?? true);
      setUsarFolgasAlturaToda(Boolean(r.entrada.usarFolgasAlturaToda));
      if (r.entrada.platibanda != null) setPlatibanda(paraNumeroTexto(r.entrada.platibanda));
      setEscolhido(r.cenarioId || undefined);
      setTocou(true);
      setDesenho({ ocupado: false });
    } catch (e) { setFalha((e as Error).message); }
  }

  function abrirMaps() {
    if (inicio?.noRevit) pedir('abrir_maps').catch(() => {});
    else window.open('https://www.google.com/maps/@-31.7654,-52.3376,13z', '_blank');
  }

  async function desenhar() {
    if (!resultado || !cenario) return;
    const jaMarcado = campos.forma === 'irregular' || Boolean(campos.marcacao);
    setDesenho({ ocupado: true, texto: jaMarcado ? 'Desenhando no terreno marcado…' : 'No Revit, clique no canto esquerdo e depois no canto direito da frente do lote, visto da rua.' });
    try {
      const r = await pedir<{ mensagem: string }>('desenhar', { entrada: resultado.entrada, cenarioId: cenario.id, nivel: base });
      setDesenho({ ocupado: false, texto: r.mensagem });
      pedir<Niveis>('niveis').then((n) => setNiveis(n)).catch(() => {});
    } catch (e) { setDesenho({ ocupado: false, texto: (e as Error).message, erro: true }); }
  }

  function atualizarCampos(parcial: Partial<Campos>) {
    setTocou(true);
    setCampos((a) => ({
      ...a,
      ...parcial,
      ...(parcial.localizacao !== undefined && !parcial.localizacao.trim() ? { latitude: undefined, longitude: undefined, aeroporto: false, patrimonio: false } : {}),
      ...(parcial.forma !== undefined && parcial.forma !== a.forma ? { marcacao: undefined } : {}),
    }));
  }

  return (
    <div className="janela">
      <aside><h1>Viabilidade</h1><Formulario campos={campos} mudar={atualizarCampos} cidades={inicio.cidades} marcar={{ noRevit: inicio.noRevit, ...marcacao, iniciar: marcar }} localizacao={locInfo} abrirMaps={abrirMaps} /></aside>
      <main>
        {niveis?.estudoGravado && (
          <div className="continuar">
            <div>
              <strong>Estudo gravado neste projeto:</strong> {niveis.estudoGravado.regime} ({niveis.estudoGravado.data})
            </div>
            <button type="button" className="secundario" onClick={continuar}>Continuar o estudo deste projeto</button>
          </div>
        )}
        {falha && <p className="erro" role="alert">{falha}</p>}
        {estudo && estudo.erros.length > 0 && (tocou
          ? <div className="vazio"><h2>Complete os dados do lote</h2><ul>{estudo.erros.map((e) => <li key={e}>{e}</li>)}</ul></div>
          : <div className="vazio"><h2>Informe a localização e as medidas do lote</h2></div>)}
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
              </div>
              <div className="contas">
                <header>
                  <h2>{cenario.nome}</h2>
                  <p>{cenario.pavimentos} pavimentos, {m2(cenario.areaConstruida)} construídos, índice {num(cenario.indice)}</p>
                  {cenario.avisoTaxaOcupacao && <p className="erro" role="alert">{cenario.avisoTaxaOcupacao}</p>}
                  {inicio.noRevit && (
                    <div className="desenhar">
                      <label className="campo"><span>Nível da calçada</span>
                        <select value={base} disabled={!niveis?.niveis.length} onChange={(e) => { setBase(e.target.value); setDesenho({ ocupado: false }); }}>
                          {!niveis?.niveis.length && <option value="">Abra um projeto no Revit</option>}
                          {niveis?.niveis.map((n) => <option key={n.id} value={n.id}>{n.nome} ({n.cota.toLocaleString('pt-BR', { minimumFractionDigits: 2, maximumFractionDigits: 2 })} m)</option>)}
                        </select>
                        <small>É o zero do estudo. O volume começa no piso acabado do térreo{resultado.entrada.cotaTerreo ? `, ${num(Math.abs(resultado.entrada.cotaTerreo))} m ${resultado.entrada.cotaTerreo > 0 ? 'acima' : 'abaixo'} dele` : ''}.</small>
                        {(() => {
                          const baseNivel = niveis?.niveis.find((n) => n.id === base);
                          if (niveis?.cotaTerreoNivel == null || !baseNivel) return null;
                          const cotaDoNivel = Math.round((niveis.cotaTerreoNivel - baseNivel.cota) * 1000) / 1000;
                          const digitado = resultado.entrada.cotaTerreo ?? 0;
                          if (Math.abs(digitado - cotaDoNivel) <= 0.05 + 1e-4) return null;
                          return (
                            <small className="obs confirmar">
                              {`Piso do térreo digitado (${num(digitado)} m) difere do nível do térreo (${num(cotaDoNivel)} m). `}
                              <button type="button" className="link" onClick={() => setCampos((c) => ({ ...c, cotaTerreo: paraNumeroTexto(cotaDoNivel) }))}>
                                Usar valor do nível
                              </button>
                            </small>
                          );
                        })()}
                        {alturasErro && <small className="erro">{alturasErro}</small>}
                        {(cenario.usouNiveis || alturasDosNiveis.length > 0 || !usarAlturasNiveis) && (
                          <small>
                            {cenario.usouNiveis
                              ? `Alturas (${cenario.alturasUsadas?.map((h, idx) => `${alturasDetalhes[idx]?.nome ?? `${idx + 1}º pav.`}: ${num(h)} m`).join(', ') ?? ''}) — níveis do projeto. `
                              : `Alturas (${cenario.alturasUsadas?.map((h, idx) => `${idx + 1}º pav.: ${num(h)} m`).join(', ') ?? ''}) — padrão de ${num(cenario.alturaTipo)} m. `}
                            {alturasDosNiveis.length > 0 && (
                              <button type="button" className="link" onClick={() => { setUsarAlturasNiveis((v) => !v); setDesenho({ ocupado: false }); }}>
                                {usarAlturasNiveis ? 'Voltar ao padrão' : 'Usar níveis do projeto'}
                              </button>
                            )}
                          </small>
                        )}
                        <label className="check" style={{ marginTop: 6 }}>
                          <input type="checkbox" checked={usarFolgasAlturaToda} onChange={(e) => { setUsarFolgasAlturaToda(e.target.checked); setDesenho({ ocupado: false }); }} />
                          <span>Usar as folgas na altura toda</span>
                        </label>
                        {usarFolgasAlturaToda && (
                          <>
                            {niveis?.platibandaNiveis != null ? (
                              <small>Platibanda descontada: {num(niveis.platibandaNiveis)} m (níveis de cobertura e platibanda).</small>
                            ) : (
                              <label className="campo" style={{ marginTop: 4 }}><span>Platibanda (m)</span>
                                <input type="text" value={platibanda} onChange={(e) => { setPlatibanda(e.target.value); setDesenho({ ocupado: false }); }} />
                              </label>
                            )}
                            <small className="obs confirmar">Folga usada na altura toda: prática já aprovada, mas o CO, art. 18, §4º, trata do térreo. Confirmar com a prefeitura.</small>
                          </>
                        )}
                      </label>
                      <button type="button" className="principal" disabled={desenho.ocupado || !base} onClick={desenhar}>Desenhar no Revit</button>
                    </div>
                  )}
                  {desenho.texto && <p role="status" className={desenho.erro ? 'erro' : 'status'}>{desenho.texto}</p>}
                </header>
                <table><tbody>
                  {cenario.passos.map((p) => <tr key={p.rotulo}><th scope="row">{p.rotulo}{p.conta && <small>{p.conta}</small>}</th><td>{p.resultado}</td></tr>)}
                </tbody></table>
              </div>
            </section>
            {outorgaRes && (!outorgaRes.aplica
              ? <div className="outorga">{outorgaRes.motivo}</div>
              : (
                <details className="outorga" open={outorgaAberta} onToggle={(e) => setOutorgaAberta(e.currentTarget.open)}>
                  <summary>
                    {outorgaRes.tetoAltura != null
                      ? `Outorga: disponível até ${num(outorgaRes.tetoAltura)} m`
                      : 'Outorga: disponível (altura livre)'}
                  </summary>
                  <div className="outorga-corpo">
                    <div className="outorga-controles">
                      <label className="campo"><span>Pavimentos</span>
                        <div className="pav-setas">
                          <button type="button" className="secundario" aria-label="Menos um pavimento" disabled={outorgaRes.pavimentos <= outorgaRes.pavimentosMinimo} onClick={() => setOutorgaPav(Math.max(outorgaRes.pavimentosMinimo, outorgaRes.pavimentos - 1))}>−</button>
                          <input type="number" min={outorgaRes.pavimentosMinimo} max={outorgaRes.pavimentosMaximo} value={outorgaRes.pavimentos}
                            onChange={(e) => { const v = parseInt(e.target.value, 10); if (!Number.isNaN(v)) setOutorgaPav(Math.max(outorgaRes.pavimentosMinimo, Math.min(outorgaRes.pavimentosMaximo, v))); }} />
                          <button type="button" className="secundario" aria-label="Mais um pavimento" disabled={outorgaRes.pavimentos >= outorgaRes.pavimentosMaximo} onClick={() => setOutorgaPav(Math.min(outorgaRes.pavimentosMaximo, outorgaRes.pavimentos + 1))}>+</button>
                        </div>
                        <small>De {outorgaRes.pavimentosMinimo} a {outorgaRes.pavimentosMaximo} pavimentos.</small>
                      </label>
                      <label className="campo"><span>Valor do m² do terreno (R$)</span>
                        <input inputMode="decimal" placeholder="opcional" value={outorgaVt} onChange={(e) => setOutorgaVt(e.target.value)} />
                        <small>Definido pela comissão de avaliação da prefeitura. Opcional.</small>
                      </label>
                    </div>
                    {outorgaRes.observacoes.filter((o) => o.tipo === 'eiv').map((o, i) => (
                      <p key={i} className="outorga-eiv" role="alert">{o.texto}</p>
                    ))}
                    {outorgaRes.comporta && (
                      <table><tbody>
                        {outorgaRes.passos.map((p) => <tr key={p.rotulo}><th scope="row">{p.rotulo}{p.conta && <small>{p.conta}</small>}</th><td>{p.resultado}</td></tr>)}
                        {outorgaRes.contrapartida == null && (
                          <tr><th scope="row">Contrapartida estimada</th><td><small>informe o valor do m² para calcular</small></td></tr>
                        )}
                      </tbody></table>
                    )}
                    <ul className="outorga-obs">
                      {outorgaRes.observacoes.filter((o) => o.tipo !== 'eiv').map((o, i) => (
                        <li key={i}><small>{o.texto}</small></li>
                      ))}
                    </ul>
                  </div>
                </details>
              ))}
            {estudo.descartados.length > 0 && <details><summary>Cenários que não entraram ({estudo.descartados.length})</summary><ul>{estudo.descartados.map((d) => <li key={d.nome}><b>{d.nome}.</b> {d.motivo}</li>)}</ul></details>}
          </>
        )}
        <footer>{cidade.fonte}. {cidade.aviso} A área construída não é área privativa: inclui paredes, circulação e áreas técnicas.</footer>
      </main>
    </div>
  );
}

createRoot(document.getElementById('raiz')!).render(<StrictMode><App /></StrictMode>);
