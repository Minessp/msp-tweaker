<script lang="ts">
  import { fly } from 'svelte/transition';
  import { call, on } from '../api';
  import { app, t, setLanguage, setTheme } from '../state.svelte';
  import Icon from './Icon.svelte';

  let maximized = $state(false);
  let langOpen = $state(false);
  $effect(() => on<boolean>('win.state', (m) => (maximized = m)));

  const current = $derived(app.languages.find((l) => l.code === app.i18n.code));
</script>

<svelte:window onclick={() => (langOpen = false)} />

<header>
  <div class="drag"></div>

  <div class="tools">
    <div class="lang">
      <button class="tool" title={t('language')} onclick={(e) => { e.stopPropagation(); langOpen = !langOpen; }}>
        <Icon name="globe" size={16} />
        <span>{current?.name ?? ''}</span>
      </button>
      {#if langOpen}
        <ul class="menu" transition:fly={{ y: -6, duration: 160 }}>
          {#each app.languages as l (l.code)}
            <li>
              <button class:on={l.code === app.i18n.code} onclick={() => setLanguage(l.code)} lang={l.code}>
                {l.name}
                {#if l.code === app.i18n.code}<Icon name="check" size={16} />{/if}
              </button>
            </li>
          {/each}
        </ul>
      {/if}
    </div>
    <button class="tool" title={t('theme')} onclick={() => setTheme(app.theme === 'dark' ? 'light' : 'dark')}>
      <Icon name={app.theme === 'dark' ? 'sun' : 'moon'} size={16} />
    </button>
  </div>

  <div class="caption">
    <button title={t('minimize')} onclick={() => call('win.min')}><Icon name="min" size={16} /></button>
    <button title={t('maximize')} onclick={async () => (maximized = await call<boolean>('win.max'))}>
      <Icon name={maximized ? 'restore' : 'max'} size={16} />
    </button>
    <button class="close" title={t('close')} onclick={() => call('win.close')}><Icon name="close" size={16} /></button>
  </div>
</header>

<style>
  header {
    grid-area: bar;
    display: flex;
    align-items: center;
    height: 44px;
  }
  .drag { flex: 1; align-self: stretch; app-region: drag; -webkit-app-region: drag; }
  .tools, .caption { display: flex; align-items: center; }
  .tools { gap: 4px; padding-inline-end: 8px; }
  .tool {
    display: flex; align-items: center; gap: 8px;
    height: 32px; padding: 0 10px; border-radius: var(--r-s);
    color: var(--muted); font-size: 13px;
    transition: background 0.15s, color 0.15s;
  }
  .tool:hover { background: var(--hover); color: var(--text); }

  .lang { position: relative; }
  .menu {
    position: absolute; inset-inline-end: 0; top: 38px; z-index: 50;
    list-style: none; margin: 0; padding: 6px; min-width: 190px;
    background: var(--raised); border: 1px solid var(--line-strong); border-radius: var(--r-m);
    box-shadow: 0 16px 40px -12px rgb(0 0 0 / 0.6);
  }
  .menu button {
    display: flex; justify-content: space-between; align-items: center; width: 100%;
    padding: 7px 10px; border-radius: var(--r-s); text-align: start;
  }
  .menu button:hover { background: var(--hover); }
  .menu button.on { color: var(--accent); }

  .caption button {
    width: 46px; height: 44px; display: grid; place-items: center; color: var(--muted);
    transition: background 0.12s, color 0.12s;
  }
  .caption button:hover { background: var(--hover); color: var(--text); }
  .caption .close:hover { background: #e81123; color: #fff; }
</style>
