<script lang="ts">
  import { fade, scale } from 'svelte/transition';
  import { t } from '../state.svelte';
  import { dialog, answer } from './confirm.svelte';
  import Icon from './Icon.svelte';

  let cancel = $state<HTMLButtonElement>();
  // the safe default is to change nothing
  $effect(() => { if (dialog.spec) cancel?.focus(); });
</script>

<svelte:window onkeydown={(e) => { if (dialog.spec && e.key === 'Escape') answer(false); }} />

{#if dialog.spec}
  {@const d = dialog.spec}
  <div class="scrim" transition:fade={{ duration: 150 }} onclick={() => answer(false)} role="presentation"></div>
  <div class="box" class:black={d.risk === 'black'} class:red={d.risk === 'red'} role="alertdialog" aria-modal="true"
    aria-labelledby="dlg-title" transition:scale={{ start: 0.96, duration: 180 }}>
    {#if d.risk}
      <p class="risk"><Icon name="alert" size={18} />{t(d.risk === 'black' ? 'riskBlack' : 'riskRed')}</p>
    {/if}
    <h2 id="dlg-title">{d.title}</h2>
    <p class="body">{d.body}</p>
    {#if d.change}<pre class="mono">{d.change}</pre>{/if}
    <div class="actions">
      <button class="btn ghost" bind:this={cancel} onclick={() => answer(false)}>{t('cancel')}</button>
      <button class="btn" class:danger={d.danger || d.risk === 'black'} onclick={() => answer(true)}>{d.ok}</button>
    </div>
  </div>
{/if}

<style>
  .scrim { position: fixed; inset: 0; z-index: 90; background: rgb(4 5 9 / 0.66); backdrop-filter: blur(3px); }
  .box {
    position: fixed; z-index: 91; inset-inline: 0; top: 50%; margin: -180px auto 0; width: min(520px, calc(100% - 48px));
    padding: 24px; border-radius: var(--r-l);
    background: var(--panel); border: 1px solid var(--line-strong);
    box-shadow: 0 30px 80px -20px rgb(0 0 0 / 0.7);
  }
  .box.red { border-top: 3px solid var(--warn); }
  .box.black { border-top: 3px solid var(--bad); }
  .risk { display: flex; gap: 8px; align-items: center; margin: 0 0 12px; font-size: 13px; font-weight: 500; color: var(--warn); }
  .black .risk { color: var(--bad); }
  h2 { margin: 0 0 8px; font: 600 20px/1.3 var(--display); }
  .body { margin: 0; color: var(--muted); white-space: pre-line; }
  pre {
    margin: 16px 0 0; padding: 12px 14px; border-radius: var(--r-m); background: var(--bg); border: 1px solid var(--line);
    white-space: pre-wrap; word-break: break-word; max-height: 160px; overflow: auto; user-select: text;
  }
  .actions { display: flex; justify-content: flex-end; gap: 8px; margin-top: 24px; }
</style>
