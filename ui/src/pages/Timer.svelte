<script lang="ts">
  import { call } from '../api';
  import { t } from '../state.svelte';
  import PageHead from '../lib/PageHead.svelte';
  import Panel from '../lib/Panel.svelte';

  type State = { now: number; finest: number; coarsest: number; held: boolean; canToggle: boolean; change: string; warn: boolean; note: string | null };
  let s = $state<State | null>(null);
  let error = $state('');
  const load = async () => {
    try { s = await call<State>('timer.state'); } catch (e) { error = (e as Error).message; }
  };
  load();

  let busy = $state(false);
  async function hold() {
    busy = true; error = '';
    try { await call('timer.hold'); } catch (e) { error = (e as Error).message; }
    busy = false;
    load();
  }

  let measuring = $state(false);
  let measured = $state<{ avg: number; max: number; text: string } | null>(null);
  async function measure() {
    measuring = true;
    measured = await call('timer.measure');
    measuring = false;
    load();
  }
  const ms = (v: number) => v.toFixed(3).replace(/0+$/, '').replace(/\.$/, '');
</script>

<PageHead title={t('timer')} />

{#if s}
  <div class="read">
    <div class="now">
      <span class="label">{t('timerNow')}</span>
      <span class="big num">{ms(s.now)}<small>ms</small></span>
    </div>
    <div class="scale" aria-hidden="true">
      <!-- position of the current value between the finest and the Windows default -->
      <span class="mark" style="inset-inline-start: {(100 * (s.now - s.finest)) / (s.coarsest - s.finest || 1)}%"></span>
    </div>
    <div class="ends">
      <span><span class="label">{t('timerFinest')}</span> <b class="num">{ms(s.finest)} ms</b></span>
      <span><span class="label">{t('timerDefault')}</span> <b class="num">{ms(s.coarsest)} ms</b></span>
    </div>
  </div>

  <Panel title={t('timerHold')} body={t('timerHoldBody')}>
    {#snippet action()}
      <button class="btn" class:ghost={s?.held} disabled={busy || !s?.canToggle} onclick={hold}>{t(s?.held ? 'revert' : 'apply')}</button>
    {/snippet}
    {#if s.note}<p class="note" class:warn={s.warn}>{s.note}</p>{/if}
    {#if error}<p class="note warn">{error}</p>{/if}
    <p class="dt">{t('dosage')}</p>
    <pre class="mono">{s.change}</pre>
  </Panel>
{/if}

<Panel title={t('timerTest')} body={t('timerTestBody')}>
  {#snippet action()}
    <button class="btn" disabled={measuring} onclick={measure}>{t('diagRun')}</button>
  {/snippet}
  {#if measuring}<p class="note">{t('measuring')}</p>{:else if measured}<p class="result">{measured.text}</p>{/if}
</Panel>

<style>
  .read { margin-bottom: 20px; padding: 24px 28px; border-radius: var(--r-l); background: var(--panel); border: 1px solid var(--line); }
  .now { display: grid; }
  .label { font-size: 13px; color: var(--muted); }
  .big { font-size: 64px; line-height: 1; font-weight: 600; font-stretch: 115%; color: var(--accent); text-shadow: 0 0 36px color-mix(in oklab, var(--accent) 35%, transparent); }
  .big small { font-size: 22px; color: var(--muted); margin-inline-start: 6px; text-shadow: none; }
  .scale { position: relative; height: 6px; margin: 22px 0 10px; border-radius: 3px; background: linear-gradient(90deg, var(--accent), var(--line-strong)); }
  :global([dir='rtl']) .scale { background: linear-gradient(-90deg, var(--accent), var(--line-strong)); }
  .mark { position: absolute; top: -5px; width: 16px; height: 16px; margin-inline-start: -8px; border-radius: 50%; background: var(--text); border: 3px solid var(--accent); transition: inset-inline-start 0.6s var(--spring); }
  .ends { display: flex; justify-content: space-between; font-size: 13px; }
  .note { margin: 0 0 12px; color: var(--muted); font-size: 13px; }
  .note.warn { color: var(--warn); }
  .dt { margin: 0; font-size: 13px; font-weight: 600; color: var(--muted); }
  pre { margin: 4px 0 0; padding: 12px 14px; border-radius: var(--r-m); background: var(--bg); border: 1px solid var(--line); white-space: pre-wrap; word-break: break-all; user-select: text; }
  .result { margin: 0; font-weight: 500; }
</style>
