<script lang="ts">
  // signal bars: how sure the gain is. Debated draws the bars hollow in the warning color.
  let { impact, label = '' }: { impact: string; label?: string } = $props();
  const lit = $derived(({ measured: 3, situational: 2, small: 1, debated: 1 } as Record<string, number>)[impact] ?? 0);
</script>

<svg class="meter {impact}" width="16" height="14" viewBox="0 0 16 14" role="img" aria-label={label}>
  <title>{label}</title>
  {#each [0, 1, 2] as i}
    <rect x={i * 6} y={10 - i * 5} width="4" height={4 + i * 5} rx="1" class:on={i < lit} />
  {/each}
</svg>

<style>
  .meter { flex: none; }
  rect { fill: var(--line-strong); }
  rect.on { fill: var(--muted); }
  .measured rect.on { fill: var(--ok); }
  .debated rect { fill: none; stroke: var(--warn); stroke-width: 1; }
  .debated rect.on { fill: var(--warn); }
</style>
