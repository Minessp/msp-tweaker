<script lang="ts">
  import { app, sections, t } from '../state.svelte';
  import Icon from './Icon.svelte';
  import Logo from './Logo.svelte';
</script>

<nav>
  <div class="brand drag">
    <Logo size={28} />
    <span class="name">Msp Tweaker</span>
  </div>

  <ul>
    {#each sections as id (id)}
      <li>
        <button class:active={app.section === id} style="--c: var(--{id})" title={t(id)}
          aria-current={app.section === id ? 'page' : undefined} onclick={() => (app.section = id)}>
          <span class="icon"><Icon name={id} /></span>
          <span class="label">{t(id)}</span>
        </button>
      </li>
    {/each}
  </ul>

  <span class="version num">v{app.version}</span>
</nav>

<style>
  nav {
    grid-area: nav;
    display: flex; flex-direction: column;
    width: 232px; padding: 0 12px 16px;
    border-inline-end: 1px solid var(--line);
    transition: width 0.25s var(--ease);
  }
  .brand { display: flex; align-items: center; gap: 12px; height: 64px; padding-inline: 8px; }
  .drag { app-region: drag; -webkit-app-region: drag; }
  .name { font: 600 17px/1 var(--display); font-stretch: 105%; letter-spacing: 0.01em; white-space: nowrap; }

  ul { list-style: none; margin: 8px 0 0; padding: 0; display: grid; gap: 2px; }
  li button {
    position: relative;
    display: flex; align-items: center; gap: 14px; width: 100%;
    height: 44px; padding-inline: 12px; border-radius: var(--r-m);
    color: var(--muted); font-weight: 500; white-space: nowrap;
    transition: background 0.18s, color 0.18s;
  }
  li button:hover { background: var(--hover); color: var(--text); }
  .icon { display: grid; place-items: center; transition: color 0.18s, filter 0.25s; }
  li button:hover .icon { color: var(--c); }

  /* active section: its own color, the bar slides in, the icon is lit */
  li button.active { color: var(--text); background: color-mix(in oklab, var(--c) 12%, transparent); }
  li button.active .icon { color: var(--c); filter: drop-shadow(0 0 6px color-mix(in oklab, var(--c) 80%, transparent)); }
  li button::before {
    content: ''; position: absolute; inset-inline-start: -12px; top: 10px; bottom: 10px; width: 3px;
    border-radius: 0 3px 3px 0; background: var(--c);
    transform: scaleY(0); transition: transform 0.3s var(--spring);
  }
  li button.active::before { transform: scaleY(1); box-shadow: 0 0 12px var(--c); }

  .version { margin-top: auto; padding-inline: 12px; color: var(--faint); font-size: 12px; }

  /* narrow window: icon rail */
  @media (max-width: 1100px) {
    nav { width: 68px; padding-inline: 10px; }
    .name, .label, .version { display: none; }
    .brand { justify-content: center; padding: 0; }
    li button { justify-content: center; padding: 0; }
    li button::before { inset-inline-start: -10px; }
  }
</style>
