<script lang="ts">
  import { call, on, type Spec } from '../api';
  import { app, t } from '../state.svelte';
  import { tw, tone, run, type Tweak } from '../tweaks.svelte';
  import PageHead from '../lib/PageHead.svelte';
  import Gauge from '../lib/Gauge.svelte';
  import Icon from '../lib/Icon.svelte';

  const spec = call<Spec>('sys.spec');

  type Live = { cpu: number; ramUsed: number; ramTotal: number };
  let live = $state<Live>({ cpu: 0, ramUsed: 0, ramTotal: 0 });
  let cpuHist = $state<number[]>([]), ramHist = $state<number[]>([]);
  const ramPct = $derived(live.ramTotal ? (100 * live.ramUsed) / live.ramTotal : 0);
  $effect(() => on<Live>('sys.live', (d) => {
    live = d;
    cpuHist = [...cpuHist.slice(-59), d.cpu];
    ramHist = [...ramHist.slice(-59), d.ramTotal ? (100 * d.ramUsed) / d.ramTotal : 0];
  }));
  const gb = (mb: number) => (mb / 1024).toFixed(1);

  // safe = no driver, kernel or security change; those stay one-by-one with their own confirmation
  const todo = $derived(tw.list.filter((x) => tone(x.id) === 'todo'));
  const safe = $derived(todo.filter((x) => x.stripe === 'none'));
  const risky = $derived(todo.length - safe.length);

  let batch = $state<Tweak[]>([]);
  let current = $state<string | null>(null);
  let finished = $state<Record<string, boolean>>({});
  async function applySafe() {
    batch = [...safe];
    finished = {};
    for (const tk of batch) {
      current = tk.id;
      await run(tk, false);
      finished[tk.id] = true;
    }
    current = null;
  }
  const mark = (id: string) => (current === id ? 'run' : tw.failed[id] ? 'fail' : finished[id] ? 'ok' : 'pending');
</script>

<PageHead title={t('home')} />

<div class="hero">
  <div class="gauges">
    <Gauge value={live.cpu} label={t('cpuLoad')} detail="" color="var(--system)" history={cpuHist} />
    <Gauge value={ramPct} label={t('ramUse')} detail="{gb(live.ramUsed)} / {gb(live.ramTotal)} GB" color="var(--memory)" history={ramHist} />
  </div>

  <div class="improve">
    {#if batch.length}
      <ol class="batch">
        {#each batch as tk (tk.id)}
          <li class={mark(tk.id)}><span class="node">{#if mark(tk.id) === 'ok'}<Icon name="check" size={12} />{/if}</span>{tk.title}</li>
        {/each}
      </ol>
      {#if !current}
        <button class="btn ghost" onclick={() => (batch = [])}>{t('done')}</button>
      {/if}
    {:else}
      <p class="what">{todo.length === 0 ? t('nothingLeft') : todo.length === 1 ? t('canImprove1') : t('canImprove').replace('{0}', String(todo.length))}</p>
      {#if safe.length}
        <button class="btn" onclick={applySafe}>{t('applySafe').replace('{0}', String(safe.length))}</button>
      {/if}
      {#if risky}
        <p class="note">{t('riskyLeft').replace('{0}', String(risky))}
          <button class="link" onclick={() => (app.section = 'system')}>{t('system')}</button></p>
      {/if}
    {/if}
  </div>
</div>

{#await spec then s}
  <div class="spec">
    {#each [['system', t('cpu'), s.cpu], ['games', t('gpu'), s.gpu], ['home', 'Windows', s.windows]] as [icon, label, value]}
      <div class="item">
        <span class="icon"><Icon name={icon ?? ''} /></span>
        <div>
          <div class="label">{label}</div>
          <div class="value">{value ?? t('unknown')}</div>
        </div>
      </div>
    {/each}
  </div>
{/await}

<style>
  .hero {
    display: grid; grid-template-columns: auto minmax(280px, 1fr); gap: 40px; align-items: center;
    padding: 28px 36px; margin-bottom: 24px; border-radius: var(--r-l);
    background:
      radial-gradient(120% 140% at 0% 0%, color-mix(in oklab, var(--system) 10%, transparent), transparent 55%),
      var(--panel);
    border: 1px solid var(--line);
  }
  .gauges { display: flex; gap: 24px; }

  .improve { display: grid; gap: 10px; justify-items: start; padding-inline-start: 40px; border-inline-start: 1px solid var(--line); }
  .what { margin: 0 0 8px; font: 600 26px/1.2 var(--display); font-stretch: 108%; max-width: 18ch; }
  .note { margin: 6px 0 0; font-size: 13px; color: var(--muted); max-width: 46ch; }
  .link { color: var(--accent); font-weight: 500; text-decoration: underline; text-underline-offset: 3px; }

  .batch { list-style: none; margin: 0; padding: 0; display: grid; gap: 8px; max-height: 260px; overflow: auto; width: 100%; }
  .batch li { display: flex; align-items: center; gap: 10px; font-size: 14px; color: var(--muted); }
  .batch .node { flex: none; width: 18px; height: 18px; border-radius: 50%; border: 2px solid var(--line-strong); display: grid; place-items: center; color: var(--bg); }
  .batch .run { color: var(--text); }
  .batch .run .node { border-color: var(--accent); border-top-color: transparent; animation: spin 0.8s linear infinite; }
  .batch .ok { color: var(--text); }
  .batch .ok .node { background: var(--accent); border-color: var(--accent); animation: pop 0.35s var(--spring); }
  .batch .fail { color: var(--bad); }
  .batch .fail .node { background: var(--bad); border-color: var(--bad); }
  @keyframes spin { to { transform: rotate(1turn); } }
  @keyframes pop { from { transform: scale(0.4); } }

  .spec {
    display: grid; grid-template-columns: repeat(auto-fit, minmax(240px, 1fr));
    background: var(--panel); border: 1px solid var(--line); border-radius: var(--r-l);
  }
  .item { display: flex; gap: 14px; align-items: center; padding: 18px 22px; }
  .item + .item { border-inline-start: 1px solid var(--line); }
  .icon { color: var(--accent); }
  .label { color: var(--muted); font-size: 13px; }
  .value { font: 600 16px/1.3 var(--display); font-stretch: 95%; }

  @media (max-width: 1100px) {
    .hero { grid-template-columns: 1fr; }
    .improve { padding-inline-start: 0; border-inline-start: 0; padding-top: 24px; border-top: 1px solid var(--line); }
  }
</style>
