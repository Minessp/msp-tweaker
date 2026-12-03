<script lang="ts">
  import { flip } from 'svelte/animate';
  import { call } from '../api';
  import { t } from '../state.svelte';
  import PageHead from '../lib/PageHead.svelte';
  import Panel from '../lib/Panel.svelte';
  import Switch from '../lib/Switch.svelte';

  type App = { id: string; title: string; why: string; background: boolean; fullName: string | null; family: string | null };
  type Startup = { id: string; name: string; command: string; enabled: boolean };
  let data = $state<{ apps: App[]; startup: Startup[] } | null>(null);
  let error = $state('');
  let busy = $state<Record<string, boolean>>({});

  const load = async () => {
    try { data = await call('debloat.list'); } catch (e) { error = (e as Error).message; }
  };
  load();

  async function change(id: string, m: string, p: unknown) {
    busy[id] = true; error = '';
    try { await call(m, p); } catch (e) { error = (e as Error).message; }
    await load();
    busy[id] = false;
  }
</script>

<PageHead title={t('debloat')} />

{#if error}<p class="error">{error}</p>{/if}

<Panel title={t('debloatApps')} body={t('debloatAppsBody')}>
  {#if data && data.apps.length === 0}<p class="empty">{t('appsEmpty')}</p>{/if}
  {#if data}
    <ul class="table">
      {#each data.apps as a (a.id)}
        <li animate:flip={{ duration: 300 }} class:gone={!a.fullName}>
          <div class="main">
            <span class="title">{a.title}</span>
            <span class="why">{#if a.background}<b>{t('bgApp')}.</b>{' '}{/if}{a.why}</span>
          </div>
          <button class="btn small" class:ghost={!a.fullName} disabled={busy[a.id]}
            onclick={() => change(a.id, 'debloat.app', { id: a.id, fullName: a.fullName, family: a.family })}>
            {t(a.fullName ? 'remove' : 'reinstall')}
          </button>
        </li>
      {/each}
    </ul>
  {/if}
</Panel>

<Panel title={t('debloatStartup')} body={t('debloatStartupBody')}>
  {#if data}
    <ul class="table">
      {#each data.startup as s (s.id)}
        <li animate:flip={{ duration: 300 }} class:gone={!s.enabled}>
          <div class="main">
            <span class="title">{s.name}</span>
            <code class="why">{s.command}</code>
          </div>
          <Switch on={s.enabled} busy={busy[s.id]} label={s.name} onchange={() => change(s.id, 'debloat.startup', { id: s.id })} />
        </li>
      {/each}
    </ul>
  {/if}
</Panel>

<style>
  .error { margin: 0 0 16px; color: var(--bad); user-select: text; }
  .empty { margin: 0; color: var(--muted); }
  .table { list-style: none; margin: 0; padding: 0; border: 1px solid var(--line); border-radius: var(--r-m); overflow: hidden; }
  .table li { display: flex; align-items: center; gap: 16px; min-height: 60px; padding: 8px 16px; }
  .table li + li { border-top: 1px solid var(--line); }
  .main { flex: 1; min-width: 0; display: grid; }
  .title { font-weight: 500; }
  .why { font-size: 13px; color: var(--muted); white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
  .why b { color: var(--warn); font-weight: 500; }
  code.why { font-size: 12px; color: var(--faint); }
  .gone .title { color: var(--muted); }
  .small { height: 32px; padding: 0 14px; font-size: 13px; min-width: 96px; }
</style>
