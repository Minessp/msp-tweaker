<script lang="ts">
  import { t } from '../state.svelte';
  import { tw, tone, statusKey, canToggle, toggle, reboot, impactKey, type Tweak } from '../tweaks.svelte';
  import ImpactMeter from './ImpactMeter.svelte';
  import Icon from './Icon.svelte';
  import Timeline from './Timeline.svelte';

  let { tk }: { tk: Tweak } = $props();

  const st = $derived(tw.states[tk.id]);
  const on = $derived(st?.state === true);
  const steps = $derived(tw.steps[tk.id]);
</script>

<article>
  <header>
    <span class="status {tone(tk.id)}">{t(statusKey(tk.id))}</span>
    <h2>{tk.title}</h2>
    <p class="impact {tk.impact}"><ImpactMeter impact={tk.impact} /><b>{t(impactKey(tk.impact))}.</b> {t(impactKey(tk.impact) + 'Body')}</p>
    {#if tk.stripe !== 'none'}
      <p class="risk {tk.stripe}"><Icon name="alert" size={16} />{t(tk.stripe === 'black' ? 'riskBlack' : 'riskRed')}</p>
    {/if}
  </header>

  <div class="act">
    <button class="btn" class:ghost={on} disabled={!canToggle(tk.id)} onclick={() => toggle(tk)}>
      {#if on && !st?.backup}<Icon name="lock" size={16} />{/if}
      {t(on ? 'revert' : tk.stripe === 'black' ? 'applyRisk' : 'apply')}
    </button>
    {#if tk.reboot}<span class="meta"><Icon name="reboot" size={16} />{t('reboot')}</span>{/if}
  </div>

  {#if steps}
    <div class="steps">
      <Timeline {steps} revert={!!tw.reverting[tk.id]} />
      {#if tw.reboot[tk.id] && !tw.busy[tk.id]}
        <button class="btn ghost small" onclick={reboot}><Icon name="reboot" size={16} />{t('rebootNow')}</button>
      {/if}
    </div>
  {/if}

  {#if tw.failed[tk.id] || st?.error}<p class="error">{tw.failed[tk.id] ?? st?.error}</p>{/if}

  <dl>
    <dt>{t('when')}</dt><dd>{tk.when}</dd>
    <dt>{t('effect')}</dt><dd>{tk.what}</dd>
    <dt>{t('contra')}</dt><dd>{tk.tradeoffs}</dd>
    <dt>{t('dosage')}</dt><dd><pre class="mono">{tk.change}</pre></dd>
  </dl>
</article>

<style>
  article { display: grid; gap: 20px; }
  header { display: grid; gap: 6px; }
  h2 { margin: 0; font: 600 22px/1.25 var(--display); font-stretch: 104%; }
  .status { font-size: 13px; color: var(--muted); }
  .status.todo { color: var(--accent); }
  .status.ok { color: var(--ok); }
  .status.bad { color: var(--bad); }
  .status.warn { color: var(--warn); }
  .impact { display: flex; gap: 8px; align-items: baseline; margin: 6px 0 0; font-size: 13px; color: var(--muted); }
  .impact b { color: var(--text); font-weight: 600; white-space: nowrap; }
  .impact.debated b { color: var(--warn); }
  .risk { display: flex; gap: 8px; align-items: flex-start; margin: 6px 0 0; font-size: 13px; color: var(--warn); }
  .risk.black { color: var(--bad); }
  .risk :global(svg) { flex: none; margin-top: 2px; }

  .act { display: flex; align-items: center; gap: 16px; }
  .meta { display: flex; align-items: center; gap: 6px; font-size: 13px; color: var(--muted); }

  .steps {
    display: grid; gap: 16px; padding: 18px; border-radius: var(--r-m);
    background: var(--bg); border: 1px solid var(--line);
    animation: open 0.3s var(--ease);
  }
  @keyframes open { from { opacity: 0; transform: translateY(-6px); } }
  .small { justify-self: start; height: 32px; padding: 0 12px; font-size: 13px; }

  .error { margin: 0; color: var(--bad); font-size: 13px; user-select: text; }

  dl { margin: 0; display: grid; gap: 4px; }
  dt { font-size: 13px; font-weight: 600; color: var(--muted); }
  dt:not(:first-child) { margin-top: 14px; }
  dd { margin: 0; line-height: 1.6; user-select: text; }
  pre {
    margin: 4px 0 0; padding: 12px 14px; border-radius: var(--r-m); background: var(--bg); border: 1px solid var(--line);
    white-space: pre-wrap; word-break: break-word;
  }
</style>
