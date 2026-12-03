<script lang="ts">
  import { call } from '../api';
  import { app, t } from '../state.svelte';
  import PageHead from '../lib/PageHead.svelte';
  import Panel from '../lib/Panel.svelte';

  // all values in 100 ns units, as the kernel reports them (5000 = 0.5 ms)
  type State = { now: number; finest: number; coarsest: number; held: number | null; canChange: boolean; exe: string; warn: boolean; note: string | null };
  let s = $state<State | null>(null);
  let error = $state('');
  let pick = $state(5000);
  const load = async () => {
    try {
      s = await call<State>('timer.state');
      pick = s.held ?? s.finest;
    } catch (e) { error = (e as Error).message; }
  };
  load();

  const ms = (u: number) => (u / 10000).toLocaleString(app.i18n.code, { maximumFractionDigits: 4 });
  const fmt = (u: number) => (u / 10000).toLocaleString(app.i18n.code, { minimumFractionDigits: 3, maximumFractionDigits: 3 }); // the chooser always shows three decimals

  // the slider is logarithmic: 0.5 to 2 ms gets most of the travel, where the choice matters
  const pos = (u: number) => (s ? Math.log(u / s.finest) / Math.log(s.coarsest / s.finest) : 0);
  const fromPos = (p: number) => (s ? Math.round(s.finest * Math.pow(s.coarsest / s.finest, p) / 10) * 10 : 0);
  const clamp = (u: number) => (s ? Math.min(s.coarsest, Math.max(s.finest, u)) : u);
  const presets = $derived(s ? [s.finest, 5020, 5070, 10000, 20000].filter((u, i, a) => u >= s!.finest && a.indexOf(u) === i) : []);

  let busy = $state(false);
  async function hold(units: number | null) {
    busy = true; error = '';
    try { await call('timer.hold', { units }); } catch (e) { error = (e as Error).message; }
    busy = false;
    await load();
  }

  let measuring = $state(false);
  let measured = $state<{ avg: number; max: number; samples: number[]; text: string } | null>(null);
  async function measure() {
    measuring = true;
    try { measured = await call('timer.measure'); } finally { measuring = false; }
    load();
  }
  // chart: 100 calls left to right, height in ms, with the 1 ms target drawn as a line
  const top = $derived(measured ? Math.max(2, Math.ceil(measured.max)) : 2);
</script>

<PageHead title={t('timer')} />

{#if s}
  <div class="read">
    <div class="now">
      <span class="label">{t('timerNow')}</span>
      <span class="big num">{ms(s.now)}<small>ms</small></span>
      {#if s.held !== null}
        <span class="sub">{t('timerHeldNow').replace('{0}', ms(s.held))}{#if s.now < s.held - 5}. {t('timerOther').replace('{0}', ms(s.now))}{/if}</span>
      {/if}
    </div>
    <div class="ends">
      <span><span class="label">{t('timerFinest')}</span> <b class="num">{ms(s.finest)} ms</b></span>
      <span><span class="label">{t('timerDefault')}</span> <b class="num">{ms(s.coarsest)} ms</b></span>
    </div>
  </div>

  <Panel title={t('timerPick')} body={t('timerPickBody')}>
    <div class="pick">
      <div class="presets" role="group" aria-label={t('timerPick')}>
        {#each presets as u (u)}
          <button class:on={pick === u} disabled={!s.canChange || busy} onclick={() => (pick = u)}>{fmt(u)}</button>
        {/each}
      </div>
      <div class="fine">
        <button disabled={!s.canChange || busy || pick <= s.finest} onclick={() => (pick = clamp(pick - 10))} aria-label="−0.001 ms">−</button>
        <span class="value num">{fmt(pick)}<small>ms</small></span>
        <button disabled={!s.canChange || busy || pick >= s.coarsest} onclick={() => (pick = clamp(pick + 10))} aria-label="+0.001 ms">+</button>
      </div>
    </div>
    <input type="range" min="0" max="1" step="0.001" value={pos(pick)} disabled={!s.canChange || busy}
      aria-label={t('timerPick')} style="--p: {pos(pick) * 100}%" oninput={(e) => (pick = clamp(fromPos(+e.currentTarget.value)))} />

    {#if s.note}<p class="note" class:warn={s.warn}>{s.note}</p>{/if}
    {#if error}<p class="note warn">{error}</p>{/if}

    <div class="actions">
      <button class="btn" disabled={!s.canChange || busy || pick === s.held} onclick={() => hold(pick)}>{t('timerKeep').replace('{0}', fmt(pick))}</button>
      {#if s.held !== null}<button class="btn ghost" disabled={!s.canChange || busy} onclick={() => hold(null)}>{t('revert')}</button>{/if}
    </div>

    <p class="hold">{t('timerHoldBody')}</p>
    <p class="dt">{t('dosage')}</p>
    <pre class="mono">schtasks "msp-tweaker timer": "{s.exe}" --timer {pick}
NtSetTimerResolution({pick})</pre>
  </Panel>
{/if}

<Panel title={t('timerTest')} body={t('timerTestBody')}>
  {#snippet action()}
    <button class="btn" disabled={measuring} onclick={measure}>{t('diagRun')}</button>
  {/snippet}
  {#if measuring}<p class="note">{t('measuring')}</p>{/if}
  {#if measured}
    <p class="result">{measured.text}</p>
    <svg class="chart" viewBox="0 0 400 120" preserveAspectRatio="none" aria-hidden="true">
      {#each measured.samples as v, i}
        <rect x={i * 4 + 0.5} width="3" y={120 - (v / top) * 120} height={(v / top) * 120} class:over={v > 1.5} style="--d: {i * 6}ms" />
      {/each}
      <line x1="0" x2="400" y1={120 - 120 / top} y2={120 - 120 / top} />
    </svg>
    <div class="axis num"><span>1–100</span><span>{t('timerDashed')}</span><span>{top} ms</span></div>
  {/if}
</Panel>

<style>
  .read { display: flex; flex-wrap: wrap; align-items: flex-end; justify-content: space-between; gap: 16px; margin-bottom: 20px; padding: 24px 28px; border-radius: var(--r-l); background: var(--panel); border: 1px solid var(--line); }
  .now { display: grid; }
  .label { font-size: 13px; color: var(--muted); }
  .big { font-size: 64px; line-height: 1.05; font-weight: 600; font-stretch: 115%; color: var(--accent); text-shadow: 0 0 36px color-mix(in oklab, var(--accent) 35%, transparent); }
  .big small { font-size: 22px; color: var(--muted); margin-inline-start: 6px; text-shadow: none; }
  .sub { font-size: 13px; color: var(--muted); }
  .ends { display: grid; gap: 4px; font-size: 13px; text-align: end; }

  .pick { display: flex; flex-wrap: wrap; gap: 16px; align-items: center; justify-content: space-between; }
  .presets { display: inline-flex; border: 1px solid var(--line-strong); border-radius: var(--r-m); overflow: hidden; }
  .presets button { height: 36px; padding: 0 14px; font: 500 14px var(--display); font-variant-numeric: tabular-nums; color: var(--muted); transition: background 0.15s, color 0.15s; }
  .presets button + button { border-inline-start: 1px solid var(--line-strong); }
  .presets button:hover:not(:disabled) { background: var(--hover); color: var(--text); }
  .presets button.on { background: var(--accent); color: #0c0e14; }
  :global([data-theme='light']) .presets button.on { color: #fff; }
  .fine { display: flex; align-items: center; gap: 10px; }
  .fine button { width: 36px; height: 36px; border-radius: var(--r-m); border: 1px solid var(--line-strong); font-size: 18px; color: var(--muted); }
  .fine button:hover:not(:disabled) { background: var(--hover); color: var(--text); }
  .value { min-width: 128px; text-align: center; font-size: 30px; font-weight: 600; }
  .value small { font-size: 14px; color: var(--muted); margin-inline-start: 4px; }
  button:disabled { opacity: 0.4; cursor: default; }

  input[type='range'] {
    appearance: none; width: 100%; height: 6px; margin: 22px 0 6px; border-radius: 3px; cursor: pointer;
    background: linear-gradient(90deg, var(--accent) var(--p), var(--line-strong) var(--p));
  }
  :global([dir='rtl']) input[type='range'] { background: linear-gradient(-90deg, var(--accent) var(--p), var(--line-strong) var(--p)); }
  input[type='range']::-webkit-slider-thumb {
    appearance: none; width: 20px; height: 20px; border-radius: 50%; background: var(--text); border: 4px solid var(--accent);
    box-shadow: 0 0 14px -2px var(--accent); transition: transform 0.15s var(--spring);
  }
  input[type='range']:active::-webkit-slider-thumb { transform: scale(1.2); }
  input[type='range']:disabled { opacity: 0.4; cursor: default; }

  .note { margin: 14px 0 0; color: var(--muted); font-size: 13px; }
  .note.warn { color: var(--warn); }
  .actions { display: flex; gap: 8px; margin: 18px 0 20px; }
  .hold { margin: 0 0 14px; color: var(--muted); font-size: 13px; line-height: 1.55; max-width: 78ch; }
  .dt { margin: 0; font-size: 13px; font-weight: 600; color: var(--muted); }
  pre { margin: 4px 0 0; padding: 12px 14px; border-radius: var(--r-m); background: var(--bg); border: 1px solid var(--line); white-space: pre-wrap; word-break: break-all; user-select: text; }

  .result { margin: 0 0 14px; font-weight: 500; }
  .chart { width: 100%; height: 140px; display: block; direction: ltr; }
  rect { fill: var(--accent); transform-origin: bottom; transform-box: fill-box; animation: rise 0.4s var(--ease) both; animation-delay: var(--d); }
  rect.over { fill: var(--warn); }
  line { stroke: var(--text); stroke-dasharray: 4 4; opacity: 0.6; vector-effect: non-scaling-stroke; }
  @keyframes rise { from { transform: scaleY(0); } }
  .axis { display: flex; justify-content: space-between; font-size: 12px; color: var(--faint); direction: ltr; }
</style>
