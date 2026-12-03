import { call, on } from './api';
import { confirm } from './lib/confirm.svelte';
import { t } from './state.svelte';

export type Tweak = {
  id: string; game: boolean; group: string; stripe: 'none' | 'red' | 'black';
  title: string; when: string; what: string; tradeoffs: string; change: string; reboot: boolean;
  impact: 'measured' | 'situational' | 'small' | 'debated';
};
export type TState = { state: boolean | null; backup: boolean; error?: string | null };
export type StepId = 'restore' | 'write' | 'undo' | 'verify';
export type Step = { step: StepId; status: 'run' | 'ok' | 'fail' | 'skip' | 'reboot'; ms: number; msg?: string };
export type Tone = 'busy' | 'bad' | 'warn' | 'na' | 'ok' | 'todo';

export const tw = $state({
  list: [] as Tweak[],
  states: {} as Record<string, TState | undefined>,
  busy: {} as Record<string, boolean>,
  reboot: {} as Record<string, boolean>,
  failed: {} as Record<string, string | undefined>,
  steps: {} as Record<string, Step[]>,
  reverting: {} as Record<string, boolean>, // what the last action on each tweak was, for the timeline
  selected: { system: null as string | null, games: null as string | null },
});

on<Step & { id: string }>('tweak.step', ({ id, ...s }) => {
  const list = (tw.steps[id] ??= []);
  const i = list.findIndex((x) => x.step === s.step);
  if (i >= 0) list[i] = s;
  else list.push(s);
});

let statesRead = false;

/// Texts come translated from C#, so the list is fetched again on every language change.
export async function loadTweaks() {
  tw.list = await call<Tweak[]>('tweaks.list');
  if (statesRead) return;
  statesRead = true;
  for (const t of tw.list) readState(t.id);
}

async function readState(id: string) {
  tw.busy[id] = true;
  try { tw.states[id] = await call<TState>('tweak.state', { id }); }
  finally { tw.busy[id] = false; }
}

export type RunResult = { restoreFailed?: string; error?: string };

export async function run(t: Tweak, revert: boolean, skipRestorePoint = false): Promise<RunResult> {
  tw.busy[t.id] = true;
  tw.failed[t.id] = undefined;
  if (!skipRestorePoint) tw.steps[t.id] = [];
  tw.reverting[t.id] = revert;
  try {
    const r = await call<RunResult & { state?: TState }>('tweak.run', { id: t.id, revert, skipRestorePoint });
    if (r.state) tw.states[t.id] = r.state;
    if (r.error) tw.failed[t.id] = r.error;
    else if (!r.restoreFailed && t.reboot) tw.reboot[t.id] = true;
    return r;
  } catch (e) {
    tw.failed[t.id] = (e as Error).message;
    return { error: (e as Error).message };
  } finally {
    tw.busy[t.id] = false;
  }
}

export function tone(id: string): Tone {
  const s = tw.states[id];
  if (tw.busy[id] || !s) return 'busy';
  if (tw.failed[id] || s.error) return 'bad';
  if (tw.reboot[id]) return 'warn';
  if (s.state === null) return 'na';
  return s.state ? 'ok' : 'todo';
}

/// Label key for the status text next to each tweak.
export function statusKey(id: string): string {
  const s = tw.states[id];
  switch (tone(id)) {
    case 'busy': return !s ? 'stRead' : tw.reverting[id] ? 'stReverting' : 'stApplying';
    case 'bad': return 'stFailed';
    case 'warn': return 'stReboot';
    case 'na': return 'stNa';
    case 'ok': return s?.backup ? 'stApplied' : 'stOptimal';
    default: return 'stTodo';
  }
}

/// Off can always be applied; on can only be switched off when this app holds the original.
export function canToggle(id: string) {
  const s = tw.states[id];
  // a reboot-only change keeps reading the old value until restart; applying again would do nothing
  return !tw.busy[id] && !tw.reboot[id] && !!s && s.state !== null && (s.state === false || s.backup);
}

/// Switch or button: revert when on, otherwise confirm risky ones, then apply.
export async function toggle(tk: Tweak) {
  const on = tw.states[tk.id]?.state === true;
  if (on) return run(tk, true);
  if (tk.stripe !== 'none') {
    const ok = await confirm({
      risk: tk.stripe, title: tk.title, body: `${t('contra')}: ${tk.tradeoffs}`, change: tk.change,
      ok: t(tk.stripe === 'black' ? 'applyRisk' : 'apply'),
    });
    if (!ok) return;
  }
  const r = await run(tk, false);
  if (r.restoreFailed === undefined) return r;
  const go = await confirm({ title: t('noRestore'), body: `${t('noRestoreBody')}${r.restoreFailed}\n\n${t('noRestoreNote')}`, ok: t('noRestoreGo') });
  if (go) return run(tk, false, true);
}

export async function reboot() {
  if (await confirm({ title: t('rebootAsk'), body: t('rebootBody'), ok: t('rebootNow') })) call('sys.reboot');
}

export const impactKey = (i: string) => 'imp' + i[0].toUpperCase() + i.slice(1);
