import type { Cenario, Entrada, Ponto } from './tipos';
import { letra, num } from './formato';

/** Vista da rua. Todos os cenários usam a mesma escala para poderem ser comparados. */
export function Elevacao({ c, entrada, alturaMax }: { c: Cenario; entrada: Entrada; alturaMax: number }) {
  const xs = entrada.poligono?.map((p) => p.x);
  const inicio = xs ? Math.min(...xs) : 0;
  const terreno = xs ? Math.max(...xs) - inicio : entrada.testadas.reduce((a, b) => a + b, 0);
  const margem = terreno * 0.08 + 1;
  const cota = entrada.cotaTerreo ?? 0;
  const topo = alturaMax + Math.max(0, cota) + 1.5;
  const W = terreno + margem * 2;
  const pisos: number[] = [];
  if (c.alturasUsadas && c.alturasUsadas.length === c.pavimentos && c.pavimentos > 0) {
    let soma = 0;
    for (let i = 0; i < c.pavimentos; i++) {
      soma += c.alturasUsadas[i];
      pisos.push(soma);
    }
  } else {
    for (let i = 0; i < c.pavimentos; i++) pisos.push(i === 0 ? c.alturaTerreo : c.alturaTerreo + i * c.alturaTipo);
  }
  const hTerreo = c.alturasUsadas?.[0] ?? c.alturaTerreo;
  const divisas = c.arranjo === 'separados' ? entrada.testadas.slice(0, -1).map((_, i) => entrada.testadas.slice(0, i + 1).reduce((a, b) => a + b, 0)) : [];
  return (
    <svg className={`elevacao r-${c.regime}`} preserveAspectRatio="xMidYMax meet" viewBox={`${inicio - margem} ${-topo} ${W} ${topo + 1.2 + Math.max(0, -cota)}`} aria-hidden="true">
      {c.volumes.slice(0, 1).map((v) => <line key="limite" className="limite" x1={inicio - margem} x2={inicio + terreno + margem} y1={-(v.base + v.altura)} y2={-(v.base + v.altura)} />)}
      {c.volumes.map((v, i) => {
        const h = pisos[pisos.length - 1], b = v.base;
        return (
          <g key={i}>
            <rect className="predio" x={v.x} y={-(b + h)} width={v.largura} height={h} />
            {pisos.slice(0, -1).map((p) => <line key={p} className="piso" x1={v.x} x2={v.x + v.largura} y1={-(b + p)} y2={-(b + p)} />)}
            {c.fachadaAtiva && <rect className="vitrine" x={v.x + 0.5} y={-(b + hTerreo) + 0.7} width={Math.max(0, v.largura - 1)} height={hTerreo - 0.7} />}
          </g>
        );
      })}
      {[inicio, inicio + terreno, ...divisas].map((x) => <line key={x} className="divisa" x1={x} x2={x} y1={0.9} y2={-1.8} />)}
      <line className="chao" x1={inicio - margem} x2={inicio + terreno + margem} y1={0} y2={0} />
    </svg>
  );
}

function Cota({ x1, y1, x2, y2, texto, t }: { x1: number; y1: number; x2: number; y2: number; texto: string; t: number }) {
  const vertical = x1 === x2;
  const cx = (x1 + x2) / 2, cy = (y1 + y2) / 2, k = t * 0.3;
  if (Math.abs(x2 - x1) + Math.abs(y2 - y1) < 0.01) return null;
  return (
    <g className="cota">
      <line x1={x1} y1={y1} x2={x2} y2={y2} />
      <line x1={x1 - k} y1={y1 + k} x2={x1 + k} y2={y1 - k} /><line x1={x2 - k} y1={y2 + k} x2={x2 + k} y2={y2 - k} />
      <text x={vertical ? cx - t * 0.45 : cx} y={vertical ? cy : cy - t * 0.45} fontSize={t} textAnchor="middle"
        transform={vertical ? `rotate(-90 ${cx - t * 0.45} ${cy})` : undefined}>{texto}</text>
    </g>
  );
}

/** Planta do lote com a rua embaixo, recuos e cotas. */
export function Planta({ c, entrada }: { c: Cenario; entrada: Entrada }) {
  if (entrada.poligono) return <PlantaIrregular c={c} entrada={entrada} poligono={entrada.poligono} />;
  const L = entrada.testadas.reduce((a, b) => a + b, 0), P = entrada.profundidade;
  const t = Math.max(L, P) * 0.036, f = t * 2.2;
  const rua = t * 3.2;
  const y = (v: number) => P - v;
  const v0 = c.volumes[0], vn = c.volumes[c.volumes.length - 1];
  let x = 0;
  return (
    <svg className={`planta r-${c.regime}`} viewBox={`${-f * 2.1} ${-f * 1.5} ${L + f * 4} ${P + f * 1.5 + rua + f}`} role="img"
      aria-label={`Planta do lote de ${num(L)} por ${num(P)} metros com a projeção permitida`}>
      <rect className="rua" x={-f * 2.1} y={P + t * 0.6} width={L + f * 4} height={rua} />
      <text className="nomeRua" x={L / 2} y={P + t * 0.6 + rua / 2 + t * 0.35} fontSize={t} textAnchor="middle">Rua de {num(entrada.larguraVia)} m</text>
      {entrada.testadas.map((w, i) => { const r = <rect key={i} className={c.arranjo === 'unificado' ? 'lote unido' : 'lote'} x={x} y={0} width={w} height={P} />; x += w; return r; })}
      <rect className="contorno" x={0} y={0} width={L} height={P} />
      {c.volumes.map((v, i) => <rect key={i} className="projecao" x={v.x} y={y(v.y + v.profundidade)} width={v.largura} height={v.profundidade} />)}
      <Cota t={t} x1={0} x2={L} y1={-f * 0.5} y2={-f * 0.5} texto={num(L)} />
      <Cota t={t} x1={-f * 0.5} x2={-f * 0.5} y1={0} y2={P} texto={num(P)} />
      <Cota t={t} x1={L + f} x2={L + f} y1={y(v0.y)} y2={P} texto={num(c.recuos.frente)} />
      <Cota t={t} x1={L + f} x2={L + f} y1={y(v0.y + v0.profundidade)} y2={y(v0.y)} texto={num(v0.profundidade)} />
      <Cota t={t} x1={L + f} x2={L + f} y1={0} y2={y(v0.y + v0.profundidade)} texto={num(c.recuos.fundos)} />
      <Cota t={t} x1={v0.x} x2={v0.x + v0.largura} y1={y(v0.y) - t * 0.9} y2={y(v0.y) - t * 0.9} texto={num(v0.largura)} />
      {c.recuos.esquerda > 0 && <Cota t={t} x1={0} x2={v0.x} y1={P * 0.5} y2={P * 0.5} texto={num(c.recuos.esquerda)} />}
      {c.recuos.direita > 0 && <Cota t={t} x1={vn.x + vn.largura} x2={L} y1={P * 0.5} y2={P * 0.5} texto={num(c.recuos.direita)} />}
    </svg>
  );
}

/** Planta de um lote irregular. Cada lado tem uma letra, a mesma da lista do formulário. */
function PlantaIrregular({ c, entrada, poligono }: { c: Cenario; entrada: Entrada; poligono: Ponto[] }) {
  const p = poligono.map((q) => ({ x: q.x, y: -q.y })); // na tela, o Y cresce para baixo
  const xs = p.map((q) => q.x), ys = p.map((q) => q.y);
  const [x0, x1, y0, y1] = [Math.min(...xs), Math.max(...xs), Math.min(...ys), Math.max(...ys)];
  const t = Math.max(x1 - x0, y1 - y0) * 0.036, m = t * 3.6;
  const pts = (l: { x: number; y: number }[]) => l.map((q) => `${q.x},${q.y}`).join(' ');
  const lados = p.map((a, i) => {
    const b = p[(i + 1) % p.length], L = Math.hypot(b.x - a.x, b.y - a.y);
    const u = { x: (b.x - a.x) / L, y: (b.y - a.y) / L };
    let angulo = (Math.atan2(u.y, u.x) * 180) / Math.PI;
    if (angulo > 90.01 || angulo <= -90.01) angulo += 180; // texto sempre legível
    return { a, b, L, u, fora: { x: -u.y, y: u.x }, meio: { x: (a.x + b.x) / 2, y: (a.y + b.y) / 2 }, angulo, tipo: entrada.lados?.[i], recuo: c.recuosPorLado?.[i] ?? 0 };
  });
  const texto = (o: { x: number; y: number }, n: { x: number; y: number }, d: number, angulo: number, conteudo: string, classe?: string) => {
    const x = o.x + n.x * d, y = o.y + n.y * d;
    return <text className={classe} x={x} y={y} fontSize={t} textAnchor="middle" dominantBaseline="central" transform={`rotate(${angulo} ${x} ${y})`}>{conteudo}</text>;
  };
  return (
    <svg className={`planta r-${c.regime}`} viewBox={`${x0 - m} ${y0 - m} ${x1 - x0 + m * 2} ${y1 - y0 + m * 2}`} role="img" aria-label="Planta do lote irregular com a projeção permitida">
      {lados.map((l, i) => l.tipo !== 'lateral' && l.tipo !== 'fundos' && (
        <polygon key={i} className="rua" points={pts([0.5, 3.4].flatMap((d, k) => (k ? [l.b, l.a] : [l.a, l.b]).map((q) => ({ x: q.x + l.fora.x * t * d, y: q.y + l.fora.y * t * d }))))} />
      ))}
      <polygon className="contorno folha" points={pts(p)} />
      {c.volumes.map((v, i) => <polygon key={i} className="projecao" points={pts(v.pontos.map((q) => ({ x: q.x, y: -q.y })))} />)}
      {lados.map((l, i) => (
        <g key={i} className="cota">
          {texto(l.meio, l.fora, t * 1.25, l.angulo, `${letra(i)}  ${num(l.L)}`)}
          {l.tipo === 'frente' && i === 0 && texto(l.meio, l.fora, t * 2.6, l.angulo, `Rua de ${num(entrada.larguraVia)} m`, 'nomeRua')}
          {l.recuo > 0 && <line x1={l.meio.x} y1={l.meio.y} x2={l.meio.x - l.fora.x * l.recuo} y2={l.meio.y - l.fora.y * l.recuo} />}
          {l.recuo > 0 && texto({ x: l.meio.x + l.u.x * t * 1.3, y: l.meio.y + l.u.y * t * 1.3 }, l.fora, -l.recuo / 2, l.angulo, num(l.recuo))}
        </g>
      ))}
    </svg>
  );
}
