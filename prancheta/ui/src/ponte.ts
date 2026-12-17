// Ponte com o C#. Dentro do Revit usa o WebView2; no navegador usa o servidor de prévia.
interface WebView { postMessage(m: unknown): void; addEventListener(t: 'message', f: (e: { data: string }) => void): void }
const webview = (window as unknown as { chrome?: { webview?: WebView } }).chrome?.webview;
const espera = new Map<number, { ok(d: unknown): void; erro(e: Error): void }>();
let proximo = 1;

function receber(texto: string) {
  const r = JSON.parse(texto) as { id: number; ok: boolean; dados?: unknown; erro?: string };
  const p = espera.get(r.id);
  if (!p) return;
  espera.delete(r.id);
  if (r.ok) p.ok(r.dados); else p.erro(new Error(r.erro ?? 'Erro desconhecido'));
}
webview?.addEventListener('message', (e) => receber(e.data));

export function pedir<T>(tipo: string, dados: unknown = {}): Promise<T> {
  const id = proximo++;
  const corpo = JSON.stringify({ id, tipo, dados });
  return new Promise<T>((ok, erro) => {
    espera.set(id, { ok: ok as (d: unknown) => void, erro });
    if (webview) webview.postMessage(corpo);
    else fetch('/api', { method: 'POST', body: corpo }).then((r) => r.text()).then(receber)
      .catch(() => { espera.delete(id); erro(new Error('O servidor de prévia não respondeu. Rode "dotnet run" na pasta previa.')); });
  });
}
