<script lang="ts">
  import { call, on } from '../api';
  import { t } from '../state.svelte';
  import { live, gb } from '../live.svelte';
  import PageHead from '../lib/PageHead.svelte';
  import Panel from '../lib/Panel.svelte';
  import Switch from '../lib/Switch.svelte';

  // in-use already counts modified pages; the bar splits it so the four parts add up to the total
  const parts = $derived.by(() => {
    const total = live.ramTotal || 1;
    const known = live.standby >= 0;
    const modified = known ? live.modified : 0;
    return [
      { key: 'memInUse', mb: live.ramUsed - modified, color: 'var(--memory)' },
      { key: 'memModified', mb: known ? modified : -1, color: 'var(--warn)' },
      { key: 'memStandby', mb: known ? live.standby : -1, color: 'var(--network)' },
      { key: 'memFree', mb: known ? live.free : -1, color: 'var(--line-strong)' },
    ].map((p) => ({ ...p, pct: p.mb < 0 ? 0 : (100 * p.mb) / total }));
  });

  type Auto = { on: boolean; text: string };
  let auto = $state<Auto>({ on: false, text: '' });
  call<Auto>('mem.auto').then((a) => (auto = a));
  $effect(() => on<Auto>('mem.auto', (a) => (auto = a)));

  let busy = $state('');
  let result = $state<{ text: string; bad: boolean } | null>(null);
  async function act(m: string) {
    busy = m; result = null;
    try { result = { text: await call<string>(m), bad: false }; }
    catch (e) { result = { text: (e as Error).message, bad: true }; }
    finally { busy = ''; }
  }
</script>

<PageHead title={t('memory')}>
  <span class="total num">{gb(live.ramUsed)} / {gb(live.ramTotal)}</span>
</PageHead>

<div class="map">
  <div class="bar" role="img" aria-label={parts.map((p) => `${t(p.key)} ${gb(p.mb)}`).join(', ')}>
    {#each parts as p (p.key)}
      <span style="width: {p.pct}%; background: {p.color}"></span>
    {/each}
  </div>
  <dl>
    {#each parts as p (p.key)}
      <div style="--c: {p.color}">
        <dt>{t(p.key)}</dt>
        <dd class="num">{gb(p.mb)}</dd>
      </div>
    {/each}
  </dl>
</div>

{#if result}<p class="result" class:bad={result.bad}>{result.text}</p>{/if}

<Panel title={t('memStandbyTitle')} body={t('memStandbyBody')}>
  {#snippet action()}
    <button class="btn" disabled={!!busy} onclick={() => act('mem.clear')}>{t('memClear')}</button>
  {/snippet}
</Panel>

<Panel title={t('memTrimTitle')} body={t('memTrimBody')}>
  {#snippet action()}
    <button class="btn" disabled={!!busy} onclick={() => act('mem.trim')}>{t('memClean')}</button>
  {/snippet}
</Panel>

<Panel title={t('memAuto')} body={t('memAutoBody')}>
  {#snippet action()}
    <Switch on={auto.on} label={t('memAuto')} onchange={async () => (auto = await call<Auto>('mem.autoSet', { on: !auto.on }))} />
  {/snippet}
  {#if auto.on}<p class="auto">{auto.text}</p>{/if}
</Panel>

<style>
  .total { font-size: 20px; color: var(--muted); }
  .map { margin-bottom: 20px; padding: 22px 24px; border-radius: var(--r-l); background: var(--panel); border: 1px solid var(--line); }
  .bar { display: flex; height: 28px; border-radius: var(--r-s); overflow: hidden; background: var(--line); gap: 2px; }
  .bar span { transition: width 0.8s var(--ease); min-width: 0; }
  .bar span:first-child { box-shadow: 0 0 18px -2px var(--memory); }
  dl { display: grid; grid-template-columns: repeat(4, 1fr); gap: 16px; margin: 18px 0 0; }
  dl div { padding-inline-start: 12px; border-inline-start: 3px solid var(--c); }
  dt { font-size: 13px; color: var(--muted); }
  dd { margin: 2px 0 0; font-size: 24px; font-weight: 600; }
  .result { margin: 0 0 20px; color: var(--muted); }
  .result.bad { color: var(--bad); }
  .auto { margin: 0; color: var(--muted); font-size: 13px; }
  @media (max-width: 1100px) { dl { grid-template-columns: repeat(2, 1fr); } }
</style>
