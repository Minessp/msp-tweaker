<script lang="ts">
  import { call, type Spec } from '../api';
  import { t } from '../state.svelte';
  import PageHead from '../lib/PageHead.svelte';
  import Icon from '../lib/Icon.svelte';

  const spec = call<Spec>('sys.spec');
</script>

<PageHead title={t('home')} />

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
  .spec {
    display: grid; grid-template-columns: repeat(auto-fit, minmax(240px, 1fr));
    background: var(--panel); border: 1px solid var(--line); border-radius: var(--r-l);
  }
  .item { display: flex; gap: 14px; align-items: center; padding: 18px 22px; }
  .item + .item { border-inline-start: 1px solid var(--line); }
  .icon { color: var(--accent); }
  .label { color: var(--muted); font-size: 13px; }
  .value { font: 600 16px/1.3 var(--display); font-stretch: 95%; }
</style>
