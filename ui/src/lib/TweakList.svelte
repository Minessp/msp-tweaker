<script lang="ts">
  import { t } from '../state.svelte';
  import { tw, tone, statusKey, canToggle, toggle, impactKey, type Tweak } from '../tweaks.svelte';
  import ImpactMeter from './ImpactMeter.svelte';
  import Icon from './Icon.svelte';
  import Switch from './Switch.svelte';

  let { items, selected, onselect }: { items: Tweak[]; selected: string | null; onselect: (id: string) => void } = $props();

  const groups = $derived.by(() => {
    const map = new Map<string, Tweak[]>();
    for (const tk of items) map.set(tk.group, [...(map.get(tk.group) ?? []), tk]);
    return [...map];
  });
</script>

{#each groups as [name, list] (name)}
  <section>
    <h2>{name}</h2>
    <div class="panel">
      {#each list as tk (tk.id)}
        {@const tn = tone(tk.id)}
        {@const st = tw.states[tk.id]}
        <div class="row {tn}" class:sel={selected === tk.id} role="button" tabindex="0"
          onclick={() => onselect(tk.id)} onkeydown={(e) => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); onselect(tk.id); } }}>
          <div class="main">
            <span class="title">{tk.title}</span>
            <span class="when">{tk.when}</span>
          </div>
          <span class="glyphs">
            <ImpactMeter impact={tk.impact} label={t(impactKey(tk.impact))} />
            {#if tk.stripe !== 'none'}<span class="risk {tk.stripe}" title={t(tk.stripe === 'black' ? 'riskBlack' : 'riskRed')}><Icon name="alert" size={16} /></span>{/if}
            {#if tk.reboot}<span title={t('reboot')}><Icon name="reboot" size={16} /></span>{/if}
          </span>
          <span class="status">{t(statusKey(tk.id))}</span>
          <Switch on={st?.state === true} busy={tw.busy[tk.id]} label={tk.title}
            locked={st?.state === true && !st.backup && !tw.busy[tk.id]}
            disabled={!canToggle(tk.id)} onchange={() => { onselect(tk.id); toggle(tk); }} />
        </div>
      {/each}
    </div>
  </section>
{/each}

<style>
  section + section { margin-top: 28px; }
  h2 { margin: 0 0 10px; font: 600 14px/1.4 var(--sans); color: var(--muted); }
  .panel { background: var(--panel); border: 1px solid var(--line); border-radius: var(--r-l); overflow: hidden; }

  .row {
    position: relative; display: flex; align-items: center; gap: 16px;
    min-height: 64px; padding: 10px 20px; cursor: pointer;
    transition: background 0.15s;
  }
  .row + .row { border-top: 1px solid var(--line); }
  .row:hover { background: var(--hover); }
  .row:focus-visible { outline-offset: -2px; }
  /* a rail on the leading edge marks rows that still need attention */
  .row::before {
    content: ''; position: absolute; inset-inline-start: 0; top: 14px; bottom: 14px; width: 3px; border-radius: 0 3px 3px 0;
    background: transparent; transition: background 0.3s;
  }
  .row.todo::before { background: var(--accent); }
  .row.bad::before { background: var(--bad); }
  .row.warn::before { background: var(--warn); }
  .row.sel { background: color-mix(in oklab, var(--accent) 9%, var(--panel)); }

  .main { flex: 1; min-width: 0; display: grid; }
  .title { font-weight: 500; }
  .when { font-size: 13px; color: var(--muted); white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }

  .glyphs { flex: none; width: 64px; display: flex; align-items: center; gap: 8px; color: var(--faint); }
  .risk.red { color: var(--warn); }
  .risk.black { color: var(--bad); }

  .status { width: 128px; text-align: end; font-size: 13px; color: var(--muted); white-space: nowrap; }
  .todo .status { color: var(--accent); font-weight: 500; }
  .ok .status { color: var(--ok); }
  .na .status, .busy .status { color: var(--faint); }
  .bad .status { color: var(--bad); }
  .warn .status { color: var(--warn); }

  @media (max-width: 1100px) { .status { width: auto; } }
</style>
