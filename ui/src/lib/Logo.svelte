<script lang="ts">
  // The PCB-trace "M" from Logo.xaml, recolored to the brand gradient of the new UI
  let { size = 28 }: { size?: number } = $props();
</script>

<svg width={size} height={size} viewBox="0 0 64 64" aria-label="Msp Tweaker">
  <defs>
    <linearGradient id="logo-trace" x1="0" y1="0" x2="1" y2="1">
      <stop offset="0" stop-color="#ff5f1f" />
      <stop offset="1" stop-color="#f0459b" />
    </linearGradient>
  </defs>
  <rect width="64" height="64" rx="14" fill="#141722" />
  <path d="M12 46V20l20 18 20-18v26" fill="none" stroke="url(#logo-trace)" stroke-width="6" stroke-linecap="round" stroke-linejoin="round" />
  <circle cx="12" cy="46" r="3" fill="#141722" stroke="#ff5f1f" stroke-width="4" />
  <circle cx="52" cy="46" r="3" fill="#141722" stroke="#f0459b" stroke-width="4" />
</svg>
