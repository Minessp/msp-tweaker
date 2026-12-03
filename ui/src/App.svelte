<script lang="ts">
  import { fade, fly } from 'svelte/transition';
  import { app, init, t } from './state.svelte';
  import Sidebar from './lib/Sidebar.svelte';
  import TitleBar from './lib/TitleBar.svelte';
  import Home from './pages/Home.svelte';
  import Placeholder from './pages/Placeholder.svelte';
  import Tweaks from './pages/Tweaks.svelte';
  import Network from './pages/Network.svelte';
  import Memory from './pages/Memory.svelte';
  import Timer from './pages/Timer.svelte';
  import Debloat from './pages/Debloat.svelte';
  import Dialog from './lib/Dialog.svelte';
  import { loadTweaks } from './tweaks.svelte';

  init();
  // catalog texts are translated in C#, so they are fetched again when the language changes
  $effect(() => { if (app.ready && app.i18n.code) loadTweaks(); });
</script>

{#if app.ready}
  <div class="shell" style="--accent: var(--{app.section})" in:fade={{ duration: 200 }}>
    <Sidebar />
    <TitleBar />
    <main>
      {#key app.section}
        <section class="page" in:fly={{ y: 12, duration: 320, delay: 60 }} out:fade={{ duration: 90 }}>
          {#if app.section === 'home'}
            <Home />
          {:else if app.section === 'system' || app.section === 'games'}
            <Tweaks game={app.section === 'games'} />
          {:else if app.section === 'network'}
            <Network />
          {:else if app.section === 'memory'}
            <Memory />
          {:else if app.section === 'timer'}
            <Timer />
          {:else if app.section === 'debloat'}
            <Debloat />
          {:else}
            <Placeholder title={t(app.section)} />
          {/if}
        </section>
      {/key}
    </main>
  </div>
  <Dialog />
{/if}

<style>
  .shell {
    height: 100%;
    display: grid;
    grid-template: 'nav bar' auto 'nav main' 1fr / auto 1fr;
  }
  main { grid-area: main; position: relative; overflow: hidden; }
  .page { position: absolute; inset: 0; overflow: auto; padding: 8px 40px 40px; }
  @media (max-width: 1100px) { .page { padding-inline: 24px; } }
</style>
