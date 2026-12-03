<script lang="ts">
  import { Spring } from 'svelte/motion';

  // 0..100 on a 240-degree arc, with the last minute drawn as a trace underneath
  let { value, label, detail, color, history }:
    { value: number; label: string; detail: string; color: string; history: number[] } = $props();

  const v = new Spring(0, { stiffness: 0.08, damping: 0.5 });
  $effect(() => { v.target = value; });

  const R = 80, C = 2 * Math.PI * R, ARC = C * (240 / 360);
  const dash = $derived(`${(Math.max(0, Math.min(100, v.current)) / 100) * ARC} ${C}`);

  // newest sample on the right edge; the area closes under the first point, not at x = 0
  const W = 220, H = 40, N = 60;
  const pts = $derived(history.slice(-N).map((y, i, a) => [((i + N - a.length) / (N - 1)) * W, H - (y / 100) * H]));
  const trace = $derived(pts.map(([x, y], i) => `${i ? 'L' : 'M'}${x},${y}`).join(''));
  const area = $derived(pts.length > 1 ? `${trace}L${W},${H}L${pts[0][0]},${H}Z` : '');
</script>

<figure style="--c: {color}">
  <svg viewBox="0 0 200 170" class="arc" aria-hidden="true">
    <g transform="rotate(150 100 100)">
      <circle cx="100" cy="100" r={R} class="track" stroke-dasharray="{ARC} {C}" />
      <circle cx="100" cy="100" r={R} class="fill" stroke-dasharray={dash} />
    </g>
  </svg>
  <div class="read">
    <span class="value num">{Math.round(v.current)}<small>%</small></span>
    <span class="label">{label}</span>
    <span class="detail num">{detail}</span>
  </div>
  <svg viewBox="0 0 220 40" class="trace" preserveAspectRatio="none" aria-hidden="true">
    <path d={area} class="area" />
    <path d={trace} class="line" />
  </svg>
</figure>

<style>
  figure { position: relative; margin: 0; display: grid; justify-items: center; }
  .arc { width: 220px; height: 187px; overflow: visible; }
  circle { fill: none; stroke-width: 12; stroke-linecap: round; }
  .track { stroke: var(--line); }
  .fill { stroke: var(--c); filter: drop-shadow(0 0 8px color-mix(in oklab, var(--c) 70%, transparent)); }
  .read { position: absolute; top: 58px; display: grid; justify-items: center; text-align: center; }
  .value { font-size: 52px; font-weight: 600; line-height: 1; font-stretch: 110%; }
  .value small { font-size: 22px; color: var(--muted); margin-inline-start: 2px; }
  .label { margin-top: 6px; font-size: 13px; color: var(--muted); }
  .detail { font-size: 13px; color: var(--faint); }
  .trace { width: 220px; height: 40px; margin-top: -10px; direction: ltr; }
  .line { fill: none; stroke: var(--c); stroke-width: 1.5; vector-effect: non-scaling-stroke; }
  .area { fill: color-mix(in oklab, var(--c) 14%, transparent); }
</style>
