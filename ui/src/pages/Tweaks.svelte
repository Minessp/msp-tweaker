<script lang="ts">
  import { fly } from 'svelte/transition';
  import { call } from '../api';
  import { app, t } from '../state.svelte';
  import { tw, tone } from '../tweaks.svelte';
  import PageHead from '../lib/PageHead.svelte';
  import TweakList from '../lib/TweakList.svelte';
  import TweakDetail from '../lib/TweakDetail.svelte';
  import Icon from '../lib/Icon.svelte';

  let { game }: { game: boolean } = $props();
  const key = $derived(game ? 'games' : 'system');

  const items = $derived(tw.list.filter((x) => x.game === game));
  const selected = $derived(tw.selected[key]);
  const tk = $derived(items.find((x) => x.id === selected));
  const open = $derived(items.filter((x) => tone(x.id) === 'todo').length);
  const reading = $derived(items.some((x) => tone(x.id) === 'busy' && !tw.states[x.id]));

  // the exe sits in <install>\FortniteGame\Binaries\Win64; C# returns the install folder
  const gamePath = game ? call<string | null>('game.fortnite') : null;
</script>

<PageHead title={t(key)}>
  <span class="summary" class:todo={open > 0}>
    {reading ? t('stRead') : open === 0 ? t('nothingLeft') : open === 1 ? t('canImprove1') : t('canImprove').replace('{0}', String(open))}
  </span>
</PageHead>

{#if gamePath}
  <div class="game">
    <span class="gname">Fortnite</span>
    {#await gamePath}
      <span class="path">{t('gameLooking')}</span>
    {:then p}
      <span class="path">{#if p}{t('gameAt')}<code>{p}</code>{:else}{t('gameMissing')}{/if}</span>
    {/await}
  </div>
{/if}

<div class="layout" class:has={!!tk}>
  <div class="list">
    <TweakList {items} {selected} onselect={(id) => (tw.selected[key] = id)} />
  </div>

  <aside class="detail">
    {#if tk}
      {#key tk.id}
        <div in:fly={{ x: app.i18n.rtl ? -10 : 10, duration: 220 }}>
          <button class="close" title={t('close')} onclick={() => (tw.selected[key] = null)}><Icon name="close" size={18} /></button>
          <TweakDetail {tk} />
        </div>
      {/key}
    {:else}
      <p class="pick">{t('pick')}</p>
    {/if}
  </aside>
</div>

<style>
  .summary { font-size: 14px; color: var(--muted); }
  .summary.todo { color: var(--accent); font-weight: 500; }

  .game {
    display: flex; align-items: baseline; gap: 16px; flex-wrap: wrap;
    margin: -8px 0 24px; padding: 16px 20px; border-radius: var(--r-l);
    background: linear-gradient(100deg, color-mix(in oklab, var(--accent) 16%, var(--panel)), var(--panel) 60%);
    border: 1px solid var(--line);
  }
  .gname { font: 700 22px/1 var(--display); font-stretch: 118%; }
  .path { color: var(--muted); font-size: 13px; }
  .path code { color: var(--text); user-select: text; }

  .layout { display: grid; grid-template-columns: minmax(0, 1fr) 400px; gap: 28px; align-items: start; }
  .detail {
    position: sticky; top: 0; max-height: calc(100vh - 140px); overflow: auto;
    padding: 24px; border-radius: var(--r-l); background: var(--panel); border: 1px solid var(--line);
  }
  .close { display: none; }
  .pick { margin: 0; color: var(--muted); }

  /* narrower windows: the detail becomes a drawer over the list */
  @media (max-width: 1199px) {
    .layout { grid-template-columns: 1fr; }
    .detail {
      position: fixed; z-index: 40; top: 44px; bottom: 0; inset-inline-end: 0; width: min(420px, 92vw); max-height: none;
      border-radius: 0; border-width: 0; border-inline-start: 1px solid var(--line-strong);
      box-shadow: -24px 0 60px -20px rgb(0 0 0 / 0.6);
      transform: translateX(105%); transition: transform 0.3s var(--ease);
    }
    :global([dir='rtl']) .detail { transform: translateX(-105%); }
    .layout.has .detail { transform: none; }
    .close { display: grid; place-items: center; float: inline-end; width: 32px; height: 32px; border-radius: var(--r-s); color: var(--muted); }
    .close:hover { background: var(--hover); color: var(--text); }
    .pick { display: none; }
  }
</style>
