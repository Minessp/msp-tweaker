<script lang="ts">
  import type { Snippet } from 'svelte';
  // a titled block of a tool page: title and plain description on the left, its action on the right
  let { title, body, action, children }: { title: string; body?: string; action?: Snippet; children?: Snippet } = $props();
</script>

<section class="panel">
  <header>
    <div class="text">
      <h2>{title}</h2>
      {#if body}<p>{body}</p>{/if}
    </div>
    {#if action}<div class="action">{@render action()}</div>{/if}
  </header>
  {#if children}<div class="content">{@render children()}</div>{/if}
</section>

<style>
  .panel { padding: 22px 24px; border-radius: var(--r-l); background: var(--panel); border: 1px solid var(--line); }
  .panel + :global(.panel) { margin-top: 20px; }
  header { display: flex; flex-wrap: wrap; gap: 16px 24px; align-items: flex-start; }
  .text { flex: 1; min-width: 280px; }
  h2 { margin: 0; font: 600 18px/1.3 var(--display); font-stretch: 104%; }
  p { margin: 6px 0 0; color: var(--muted); font-size: 13px; line-height: 1.55; max-width: 78ch; }
  .action { flex: none; display: flex; gap: 8px; align-items: center; }
  .content { margin-top: 18px; }
</style>
