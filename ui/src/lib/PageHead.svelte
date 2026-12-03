<script lang="ts">
  import type { Snippet } from 'svelte';
  let { title, children }: { title: string; children?: Snippet } = $props();
</script>

<div class="head">
  <h1>{title}</h1>
  {#if children}<div class="side">{@render children()}</div>{/if}
</div>

<style>
  .head { display: flex; align-items: flex-end; gap: 24px; min-height: 64px; margin-bottom: 24px; }
  h1 {
    margin: 0;
    font: 600 34px/1.1 var(--display);
    font-stretch: 112%;
    letter-spacing: -0.01em;
  }
  /* the section color runs under the title and fades out: identifies the page without a label */
  h1::after {
    content: ''; display: block; height: 3px; width: 72px; margin-top: 10px; border-radius: 3px;
    background: linear-gradient(90deg, var(--accent), transparent);
    animation: grow 0.6s var(--ease) both 0.1s;
  }
  :global([dir='rtl']) h1::after { background: linear-gradient(-90deg, var(--accent), transparent); }
  @keyframes grow { from { width: 0; } }
  .side { margin-inline-start: auto; }
</style>
