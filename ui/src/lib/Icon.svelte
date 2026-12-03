<script lang="ts">
  // 24px stroke icons drawn for this app; currentColor so they follow text and accent color
  const paths: Record<string, string> = {
    home: 'M4 11l8-7 8 7M6 9.5V20h4.5v-5h3v5H18V9.5',
    system: 'M8 8h8v8H8zM10 4v4M14 4v4M10 16v4M14 16v4M4 10h4M4 14h4M16 10h4M16 14h4',
    games: 'M7 9h10a4 4 0 0 1 3.9 4.9l-.6 2.6a2 2 0 0 1-3.5.8L15 15H9l-1.8 2.3a2 2 0 0 1-3.5-.8l-.6-2.6A4 4 0 0 1 7 9zM8 11v3M6.5 12.5h3M15.5 12h.01M17.5 13.5h.01',
    network: 'M5 19a10 10 0 0 1 0-14M8 16a6 6 0 0 1 0-8M19 5a10 10 0 0 1 0 14M16 8a6 6 0 0 1 0 8M12 12h.01',
    memory: 'M3 8h18v8H3zM7 16v3M11 16v3M15 16v3M19 16v3M7 11v2M11 11v2M15 11v2',
    timer: 'M12 22a8 8 0 1 0 0-16 8 8 0 0 0 0 16zM12 10v4l2.5 2M10 2h4M19 6l1.5-1.5',
    disk: 'M12 3a9 9 0 1 0 9 9h-9zM15 2.5A9 9 0 0 1 21.5 9H15z',
    debloat: 'M4 7h16M9 7V4h6v3M6 7l1 13h10l1-13M10 11v5M14 11v5',
    sun: 'M12 16a4 4 0 1 0 0-8 4 4 0 0 0 0 8zM12 2v2M12 20v2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M2 12h2M20 12h2M4.9 19.1l1.4-1.4M17.7 6.3l1.4-1.4',
    moon: 'M20 14.5A8 8 0 0 1 9.5 4a8 8 0 1 0 10.5 10.5z',
    globe: 'M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18zM3 12h18M12 3c2.5 2.7 3.8 5.7 3.8 9s-1.3 6.3-3.8 9c-2.5-2.7-3.8-5.7-3.8-9S9.5 5.7 12 3z',
    min: 'M6 12h12',
    max: 'M6.5 6.5h11v11h-11z',
    restore: 'M8.5 8.5h9v9h-9zM6.5 15.5v-9h9',
    close: 'M6.5 6.5l11 11M17.5 6.5l-11 11',
    check: 'M5 12.5l4.5 4.5L19 7.5',
    chevron: 'M9 6l6 6-6 6',
    alert: 'M12 4l9 16H3zM12 10v4M12 17h.01',
    reboot: 'M4 12a8 8 0 1 0 2.4-5.7M4 4v4h4',
    lock: 'M7 11V8a5 5 0 0 1 10 0v3M6 11h12v9H6z',
    folder: 'M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z',
  };
  let { name, size = 20 }: { name: string; size?: number } = $props();
</script>

<svg width={size} height={size} viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7"
  stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
  <path d={paths[name]} />
</svg>
