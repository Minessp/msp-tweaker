<script lang="ts">
  import { t } from '../state.svelte';
  import type { Step, StepId } from '../tweaks.svelte';
  import Icon from './Icon.svelte';

  let { steps, revert }: { steps: Step[]; revert: boolean } = $props();

  const labels: Record<StepId, string> = { restore: 'stepRestore', write: 'stepWrite', undo: 'stepUndo', verify: 'stepVerify' };

  // steps that have not reported yet are drawn as pending, so the whole path is visible from the start
  const rows = $derived.by(() => {
    const plan: StepId[] = revert ? ['undo', 'verify'] : ['write', 'verify'];
    const seen = steps.map((s) => s.step);
    const all = [...seen, ...plan.filter((p) => !seen.includes(p))];
    const failed = steps.some((s) => s.status === 'fail');
    return all.map((id): Omit<Step, 'status'> & { status: Step['status'] | 'pending' } =>
      steps.find((s) => s.step === id) ?? { step: id, status: failed ? 'skip' : 'pending', ms: 0 });
  });
</script>

<ol class="tl">
  {#each rows as s, i (s.step)}
    <li class={s.status} style="--i: {i}">
      <span class="node">
        {#if s.status === 'ok'}<Icon name="check" size={14} />
        {:else if s.status === 'fail'}<Icon name="close" size={14} />
        {:else if s.status === 'reboot'}<Icon name="reboot" size={14} />
        {/if}
      </span>
      <div class="text">
        <span class="label">{t(s.status === 'reboot' ? 'stepReboot' : labels[s.step])}</span>
        {#if s.status === 'ok' || s.status === 'fail' || s.status === 'reboot'}
          <span class="ms num">{s.ms < 1 ? '<1' : s.ms} ms</span>
        {/if}
        {#if s.msg}<p class="msg">{s.msg}</p>{/if}
      </div>
    </li>
  {/each}
</ol>

<style>
  .tl { list-style: none; margin: 0; padding: 0; display: grid; }
  li { position: relative; display: grid; grid-template-columns: 24px 1fr; gap: 14px; padding-bottom: 18px; }
  li:last-child { padding-bottom: 0; }

  /* connector: grey track, filled with the accent once the step above it is done */
  li:not(:last-child)::before, li:not(:last-child)::after {
    content: ''; position: absolute; inset-inline-start: 11px; top: 26px; bottom: 2px; width: 2px; border-radius: 2px;
  }
  li:not(:last-child)::before { background: var(--line-strong); }
  li:not(:last-child)::after {
    background: var(--accent); transform-origin: top; transform: scaleY(0); transition: transform 0.45s var(--ease);
  }
  li.ok:not(:last-child)::after, li.skip:not(:last-child)::after { transform: scaleY(1); }
  li.skip:not(:last-child)::after { background: var(--line-strong); }

  .node {
    width: 24px; height: 24px; border-radius: 50%; display: grid; place-items: center;
    border: 2px solid var(--line-strong); color: var(--bg); background: var(--panel);
    transition: background 0.25s, border-color 0.25s;
  }
  .run .node {
    border-color: transparent;
    background:
      linear-gradient(var(--panel), var(--panel)) padding-box,
      conic-gradient(var(--accent), transparent 70%) border-box;
    animation: spin 0.8s linear infinite;
  }
  .ok .node { background: var(--accent); border-color: var(--accent); animation: pop 0.4s var(--spring); box-shadow: 0 0 12px -2px var(--accent); }
  .fail .node { background: var(--bad); border-color: var(--bad); animation: pop 0.4s var(--spring); color: #fff; }
  .reboot .node { background: var(--warn); border-color: var(--warn); animation: pop 0.4s var(--spring); }
  .skip .node { border-style: dashed; }
  @keyframes spin { to { transform: rotate(1turn); } }
  @keyframes pop { from { transform: scale(0.5); } }

  .text { display: flex; flex-wrap: wrap; align-items: baseline; gap: 0 10px; min-height: 24px; padding-top: 2px; }
  .label { font-weight: 500; color: var(--muted); transition: color 0.2s; }
  .run .label, .ok .label { color: var(--text); }
  .fail .label { color: var(--bad); }
  .reboot .label { color: var(--warn); }
  .skip .label { color: var(--faint); text-decoration: line-through; }
  .ms { margin-inline-start: auto; font-size: 13px; color: var(--faint); animation: fadein 0.3s both; }
  .msg { flex-basis: 100%; margin: 4px 0 0; font-size: 13px; color: var(--muted); user-select: text; }
  @keyframes fadein { from { opacity: 0; } }
</style>
