<script lang="ts">
  // on = the tweak is in place; locked = optimal already, but there is no original to revert to
  let { on, busy = false, disabled = false, locked = false, label, onchange }:
    { on: boolean; busy?: boolean; disabled?: boolean; locked?: boolean; label: string; onchange: () => void } = $props();
</script>

<button class="sw" class:on class:busy class:locked role="switch" aria-checked={on} aria-label={label}
  disabled={disabled || busy || locked} onclick={(e) => { e.stopPropagation(); onchange(); }}>
  <span class="knob"></span>
</button>

<style>
  .sw {
    position: relative; flex: none; width: 44px; height: 24px; border-radius: 12px;
    background: var(--line-strong); transition: background 0.2s, box-shadow 0.3s;
  }
  .knob {
    position: absolute; top: 3px; inset-inline-start: 3px; width: 18px; height: 18px; border-radius: 50%;
    background: var(--text); transition: transform 0.35s var(--spring), background 0.2s;
  }
  :global([data-theme='light']) .knob { background: #fff; box-shadow: 0 1px 3px rgb(0 0 0 / 0.25); }
  .sw.on { background: var(--accent); box-shadow: 0 0 16px -2px color-mix(in oklab, var(--accent) 75%, transparent); }
  .sw.on .knob { transform: translateX(20px); background: #fff; }
  :global([dir='rtl']) .sw.on .knob { transform: translateX(-20px); }
  .sw.locked { background: var(--line-strong); box-shadow: none; cursor: default; }
  .sw.locked .knob { background: var(--muted); }
  .sw:disabled:not(.locked):not(.busy) { opacity: 0.35; cursor: default; }
  /* reading or writing: the track runs a light sweep instead of a spinner */
  .sw.busy { cursor: progress; overflow: hidden; }
  .sw.busy::after {
    content: ''; position: absolute; inset: 0;
    background: linear-gradient(90deg, transparent, color-mix(in oklab, var(--accent) 60%, transparent), transparent);
    animation: sweep 1s linear infinite;
  }
  @keyframes sweep { from { transform: translateX(-100%); } to { transform: translateX(100%); } }
</style>
