// Client side of Bridge.cs: call(method, params) returns a promise; on(event, fn) receives pushed data.
type WebView = {
  postMessage(message: string): void;
  addEventListener(type: 'message', fn: (e: MessageEvent<string>) => void): void;
};

const webview: WebView | undefined = (window as any).chrome?.webview;
const pending = new Map<number, { resolve: (v: any) => void; reject: (e: Error) => void }>();
const listeners = new Map<string, Set<(d: any) => void>>();
let seq = 0;

webview?.addEventListener('message', (e) => {
  const msg = JSON.parse(e.data);
  if ('ev' in msg) {
    listeners.get(msg.ev)?.forEach((fn) => fn(msg.d));
    return;
  }
  const p = pending.get(msg.id);
  if (!p) return;
  pending.delete(msg.id);
  if ('e' in msg) p.reject(new Error(msg.e));
  else p.resolve(msg.r);
});

export function call<T = unknown>(method: string, params?: unknown): Promise<T> {
  if (!webview) return import('./mock').then((m) => m.mock(method, params) as T);
  const id = ++seq;
  return new Promise<T>((resolve, reject) => {
    pending.set(id, { resolve, reject });
    webview.postMessage(JSON.stringify({ id, m: method, p: params ?? {} }));
  });
}

/// Used by the browser mock to fake pushed events.
export function emit(event: string, data: unknown) {
  listeners.get(event)?.forEach((fn) => fn(data));
}

export function on<T = unknown>(event: string, fn: (data: T) => void): () => void {
  let set = listeners.get(event);
  if (!set) listeners.set(event, (set = new Set()));
  set.add(fn);
  return () => set!.delete(fn);
}

export const inApp = !!webview;

export type Language = { code: string; name: string };
export type I18n = { code: string; rtl: boolean; labels: Record<string, string> };
export type Init = { version: string; theme: 'dark' | 'light'; languages: Language[]; i18n: I18n };
export type Spec = { cpu: string | null; gpu: string | null; windows: string };
