<script lang="ts">
  import { fade, fly } from 'svelte/transition';
  import { app, init, t } from './state.svelte';
  import Sidebar from './lib/Sidebar.svelte';
  import TitleBar from './lib/TitleBar.svelte';
  import Home from './pages/Home.svelte';
  import Placeholder from './pages/Placeholder.svelte';

  init();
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
          {:else}
            <Placeholder title={t(app.section)} />
          {/if}
        </section>
      {/key}
    </main>
  </div>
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
