<script lang="ts">
  import { call, on } from '../api';
  import { app, t } from '../state.svelte';
  import { confirm } from '../lib/confirm.svelte';
  import { squarify, type Rect } from '../lib/treemap';
  import PageHead from '../lib/PageHead.svelte';
  import Panel from '../lib/Panel.svelte';
  import Icon from '../lib/Icon.svelte';

  type Drive = { root: string; label: string; format: string; total: number; free: number };
  type Node = { id: number; name: string; size: number; files: number; dir: boolean; ext: string | null; kids: Node[] | null };
  type Summary = { root: string; method: 'mft' | 'walk'; ms: number; rootId: number; size: number; files: number };
  type Ext = { ext: string; size: number; count: number };

  let drives = $state<Drive[]>([]);
  let summary = $state<Summary | null>(null);
  let view = $state<{ path: { id: number; name: string }[]; node: Node } | null>(null);
  let exts = $state<Ext[]>([]);
  let scanning = $state('');
  let progress = $state({ done: 0, total: 0, method: '' });
  let error = $state('');
  let selected = $state<{ node: Node; path: string } | null>(null);

  call<Drive[]>('disk.drives').then((d) => (drives = d));
  $effect(() => on<typeof progress>('disk.progress', (p) => (progress = p)));

  const num = (n: number, d = 0) => n.toLocaleString(app.i18n.code, { maximumFractionDigits: d });
  function bytes(b: number) {
    const u = ['B', 'KB', 'MB', 'GB', 'TB'];
    let i = 0;
    while (b >= 1024 && i < u.length - 1) { b /= 1024; i++; }
    return `${num(b, b < 10 && i > 0 ? 1 : 0)} ${u[i]}`;
  }

  async function scan(root: string) {
    scanning = root; error = ''; selected = null; progress = { done: 0, total: 0, method: '' };
    try {
      const s = await call<Summary | null>('disk.scan', { root });
      if (s) {
        summary = s;
        await open(s.rootId);
        exts = await call<Ext[]>('disk.exts');
      }
    } catch (e) { error = (e as Error).message; }
    scanning = '';
  }

  async function open(id: number) {
    try {
      view = await call('disk.tree', { id });
      selected = null;
    } catch (e) { error = (e as Error).message; }
  }

  // the largest types get the vivid colors, in rank order; the long tail shares one grey
  const palette = ['#f0459b', '#22d3ee', '#a78bfa', '#c6f432', '#ffb020', '#ff5f1f', '#34d399', '#60a5fa', '#fb7185', '#facc15', '#2dd4bf', '#e879f9'];
  const extColor = $derived(new Map(exts.slice(0, palette.length).map((e, i) => [e.ext, palette[i]])));
  const colorOf = (n: Node) => (n.id < 0 ? '#2a2e3f' : n.dir ? '#3a3f55' : (extColor.get(n.ext ?? '') ?? '#545a72'));

  // ---- treemap
  let canvas = $state<HTMLCanvasElement>();
  let box = $state({ w: 0, h: 0 });
  type Tile = Rect & { node: Node; chain: string[]; top: Node };
  let tiles: Tile[] = [];
  let hover = $state<{ x: number; y: number; tile: Tile } | null>(null);

  function shade(hex: string, k: number) {
    const n = parseInt(hex.slice(1), 16);
    const f = (c: number) => Math.round(k > 0 ? c + (255 - c) * k : c * (1 + k));
    return `rgb(${f(n >> 16)},${f((n >> 8) & 255)},${f(n & 255)})`;
  }

  function layout(n: Node, r: Rect, chain: string[], top: Node | null, out: Tile[]) {
    if (r.w < 1 || r.h < 1) return;
    const kids = n.kids?.filter((k) => k.size > 0);
    if (kids?.length && r.w > 4 && r.h > 4) {
      // a 1 px gutter outlines each folder, which is all the structure the eye needs
      const inner = { x: r.x + 1, y: r.y + 1, w: r.w - 2, h: r.h - 2 };
      squarify(kids.map((k) => k.size), inner).forEach((q, i) => layout(kids[i], q, [...chain, kids[i].name], top ?? kids[i], out));
    } else out.push({ ...r, node: n, chain, top: top ?? n });
  }

  $effect(() => {
    if (!canvas || !view || box.w === 0) return;
    const dpr = window.devicePixelRatio || 1;
    canvas.width = Math.round(box.w * dpr);
    canvas.height = Math.round(box.h * dpr);
    const ctx = canvas.getContext('2d')!;
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    ctx.fillStyle = getComputedStyle(canvas).getPropertyValue('--bg').trim() || '#0c0e14';
    ctx.fillRect(0, 0, box.w, box.h);
    tiles = [];
    layout(view.node, { x: 0, y: 0, w: box.w, h: box.h }, [], null, tiles);
    for (const tl of tiles) {
      const c = colorOf(tl.node);
      // cushion: light from the top-left corner, as in WinDirStat
      const g = ctx.createLinearGradient(tl.x, tl.y, tl.x + tl.w, tl.y + tl.h);
      g.addColorStop(0, shade(c, 0.35));
      g.addColorStop(0.55, c);
      g.addColorStop(1, shade(c, -0.45));
      ctx.fillStyle = g;
      ctx.fillRect(tl.x, tl.y, Math.max(tl.w - 0.5, 0.5), Math.max(tl.h - 0.5, 0.5));
    }
    const sel = selected && tiles.find((tl) => tl.node === selected!.node);
    if (sel) {
      ctx.strokeStyle = '#fff';
      ctx.lineWidth = 2;
      ctx.strokeRect(sel.x + 1, sel.y + 1, sel.w - 2, sel.h - 2);
    }
  });

  const tileAt = (e: MouseEvent) => {
    const r = canvas!.getBoundingClientRect();
    const x = e.clientX - r.left, y = e.clientY - r.top;
    const tile = tiles.find((tl) => x >= tl.x && x < tl.x + tl.w && y >= tl.y && y < tl.y + tl.h);
    return tile ? { x, y, tile } : null;
  };
  const pathOf = (chain: string[]) => [...view!.path.map((p) => p.name), ...chain].join('\\').replace(/\\\\+/g, '\\');
  function pick(n: Node, chain: string[]) {
    if (n.id >= 0) selected = { node: n, path: pathOf(chain) };
  }
  const opensTo = (tl: Tile) => (tl.top.dir && tl.top.id >= 0 ? tl.top.id : null);

  async function recycle() {
    if (!selected) return;
    const s = selected;
    const ok = await confirm({ title: t('diskDeleteAsk'), body: `${s.path}\n\n${t('diskDeleteBody').replace('{0}', bytes(s.node.size))}`, ok: t('diskDelete'), danger: true });
    if (!ok) return;
    try {
      summary = await call<Summary>('disk.delete', { id: s.node.id });
      await open(view!.path[view!.path.length - 1].id);
      exts = await call<Ext[]>('disk.exts');
    } catch (e) { error = (e as Error).message; }
  }

  const share = (n: Node) => (view && view.node.size ? (100 * n.size) / view.node.size : 0);
  const extTotal = $derived(exts.reduce((a, e) => a + e.size, 0) || 1);
</script>

<PageHead title={t('disk')} />

<div class="drives">
  {#each drives as d (d.root)}
    {@const used = d.total - d.free}
    <button class="drive" class:on={summary?.root === d.root} disabled={!!scanning} onclick={() => scan(d.root)}>
      <span class="letter">{d.root.replace('\\', '')}</span>
      <span class="meta">
        <span class="label">{d.label || d.format}</span>
        <span class="track"><span style="width: {(100 * used) / d.total}%"></span></span>
        <span class="free num">{t('diskFree').replace('{0}', bytes(d.free)).replace('{1}', bytes(d.total))}</span>
      </span>
    </button>
  {/each}
</div>

{#if scanning}
  <div class="scanning" aria-live="polite">
    <div class="line">
      <span>{t(progress.method === 'walk' ? 'diskWalking' : 'diskReadingMft')} <b class="num">{scanning}</b></span>
      <span class="num">{progress.total ? t('diskRecords').replace('{0}', num(progress.done)).replace('{1}', num(progress.total)) : t('diskItems').replace('{0}', num(progress.done))}</span>
      <button class="btn ghost small" onclick={() => call('disk.cancel')}>{t('diskStop')}</button>
    </div>
    <div class="bar" class:indeterminate={!progress.total}><span style="width: {progress.total ? (100 * progress.done) / progress.total : 30}%"></span></div>
  </div>
{/if}
{#if error}<p class="error">{error}</p>{/if}

{#if !summary && !scanning}
  <p class="empty">{t('diskPick')}</p>
{/if}

{#if summary && view && !scanning}
  <p class="summary">
    {t('diskDone').replace('{0}', bytes(summary.size)).replace('{1}', num(summary.files)).replace('{2}', num(summary.ms / 1000, 1))}
    <span>{t(summary.method === 'mft' ? 'diskMethodMft' : 'diskMethodWalk')}</span>
  </p>

  <div class="grid">
    <Panel title={t('diskContents')}>
      <nav class="crumbs" aria-label={t('diskContents')}>
        {#each view.path as p, i (p.id)}
          {#if i > 0}<Icon name="chevron" size={14} />{/if}
          <button class:here={i === view.path.length - 1} onclick={() => open(p.id)}>{p.name}</button>
        {/each}
      </nav>
      <ul class="list">
        {#each view.node.kids ?? [] as k (k.id + k.name)}
          <li class:sel={selected?.node === k}>
            <button onclick={() => (k.dir && k.id >= 0 ? open(k.id) : pick(k, [k.name]))}>
              <span class="nm">
                <span class="sw" style="background: {colorOf(k)}">{#if k.dir}<Icon name="folder" size={12} />{/if}</span>
                <span class="text">{k.name}</span>
              </span>
              <span class="pct"><span style="width: {share(k)}%"></span></span>
              <span class="sz num">{bytes(k.size)}</span>
              <span class="fl num">{k.dir ? num(k.files) : ''}</span>
            </button>
          </li>
        {/each}
      </ul>
    </Panel>

    <Panel title={t('diskTypes')}>
      <ul class="exts">
        {#each exts as e (e.ext)}
          <li>
            <span class="sw" style="background: {extColor.get(e.ext) ?? '#545a72'}"></span>
            <span class="text">{e.ext ? '.' + e.ext : t('diskNoExt')}</span>
            <span class="sz num">{bytes(e.size)}</span>
            <span class="share num">{num((100 * e.size) / extTotal, 1)}%</span>
          </li>
        {/each}
      </ul>
    </Panel>
  </div>

  <div class="map">
    <div class="sel">
      {#if selected}
        <code>{selected.path}</code>
        <span class="num">{bytes(selected.node.size)}</span>
        <button class="btn ghost small" onclick={() => call('disk.open', { id: selected!.node.id })}>{t('diskShow')}</button>
        <button class="btn small danger" onclick={recycle}>{t('diskDelete')}</button>
      {:else}
        <span class="hint">{t('diskHint')}</span>
      {/if}
    </div>
    <div class="canvas" bind:clientWidth={box.w} bind:clientHeight={box.h}>
      <canvas bind:this={canvas} style="width: {box.w}px; height: {box.h}px" aria-label={t('disk')}
        onmousemove={(e) => (hover = tileAt(e))} onmouseleave={() => (hover = null)}
        onclick={(e) => { const h = tileAt(e); if (h) pick(h.tile.node, h.tile.chain); }}
        ondblclick={(e) => { const h = tileAt(e); const id = h && opensTo(h.tile); if (id !== null && id !== undefined) open(id); }}></canvas>
      {#if hover}
        <div class="tip" style="left: {Math.min(hover.x + 14, box.w - 260)}px; top: {Math.min(hover.y + 14, box.h - 56)}px">
          <b>{hover.tile.node.name}</b>
          <span class="num">{bytes(hover.tile.node.size)}</span>
          {#if hover.tile.chain.length > 1}<small>{hover.tile.chain.slice(0, -1).join('\\')}</small>{/if}
        </div>
      {/if}
    </div>
  </div>
{/if}

<style>
  .drives { display: flex; flex-wrap: wrap; gap: 12px; margin-bottom: 20px; }
  .drive { display: flex; align-items: center; gap: 14px; min-width: 240px; padding: 14px 18px; border-radius: var(--r-l); background: var(--panel); border: 1px solid var(--line); text-align: start; transition: border-color 0.2s, background 0.2s; }
  .drive:hover:not(:disabled) { border-color: var(--line-strong); background: var(--raised); }
  .drive.on { border-color: var(--accent); box-shadow: 0 0 0 1px var(--accent), 0 0 24px -8px var(--accent); }
  .drive:disabled { opacity: 0.6; cursor: default; }
  .letter { font: 600 28px/1 var(--display); font-stretch: 115%; color: var(--accent); direction: ltr; unicode-bidi: isolate; }
  .meta { display: grid; gap: 5px; flex: 1; }
  .label { font-weight: 500; }
  .track { height: 4px; border-radius: 2px; background: var(--line); overflow: hidden; }
  .track span { display: block; height: 100%; background: var(--accent); }
  .free { font-size: 12px; color: var(--muted); }

  .scanning { margin-bottom: 20px; padding: 18px 22px; border-radius: var(--r-l); background: var(--panel); border: 1px solid var(--line); }
  .line { display: flex; align-items: center; gap: 16px; margin-bottom: 12px; font-size: 14px; }
  .line > span:first-child { flex: 1; }
  .line .num { color: var(--muted); font-size: 13px; }
  .bar { height: 8px; border-radius: 4px; background: var(--line); overflow: hidden; }
  .bar span { display: block; height: 100%; border-radius: 4px; background: var(--accent); box-shadow: 0 0 14px var(--accent); transition: width 0.15s linear; }
  .bar.indeterminate span { animation: sweep 1.2s var(--ease) infinite; }
  @keyframes sweep { from { transform: translateX(-100%); } to { transform: translateX(340%); } }
  .error { color: var(--bad); user-select: text; }
  .empty { color: var(--muted); }
  .summary { margin: 0 0 16px; font-weight: 500; }
  .summary span { display: block; margin-top: 2px; font-size: 13px; font-weight: 400; color: var(--muted); }
  .small { height: 32px; padding: 0 14px; font-size: 13px; }
  .btn.danger { background: var(--bad); }

  .grid { display: grid; grid-template-columns: minmax(0, 3fr) minmax(0, 2fr); gap: 20px; }
  .grid :global(.panel) { margin: 0; }
  .crumbs { display: flex; flex-wrap: wrap; align-items: center; gap: 2px; margin-bottom: 10px; color: var(--faint); }
  .crumbs button { padding: 2px 6px; border-radius: var(--r-s); color: var(--muted); font-size: 13px; }
  .crumbs button:hover { color: var(--text); background: var(--hover); }
  .crumbs button.here { color: var(--text); font-weight: 600; }

  ul { list-style: none; margin: 0; padding: 0; max-height: 360px; overflow-y: auto; }
  .list li button { display: grid; grid-template-columns: minmax(0, 1fr) 90px 84px 72px; align-items: center; gap: 12px; width: 100%; padding: 7px 8px; border-radius: var(--r-s); text-align: start; font-size: 13px; }
  .list li button:hover { background: var(--hover); }
  .list li.sel button { background: color-mix(in oklab, var(--accent) 14%, transparent); }
  .nm { display: flex; align-items: center; gap: 8px; min-width: 0; }
  .sw { flex: none; display: grid; place-items: center; width: 18px; height: 18px; border-radius: 4px; color: #0c0e14; }
  .text { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
  .pct { height: 6px; border-radius: 3px; background: var(--line); overflow: hidden; }
  .pct span { display: block; height: 100%; background: var(--accent); }
  .sz { text-align: end; font-weight: 500; }
  .fl, .share { text-align: end; color: var(--faint); font-size: 12px; }
  .exts li { display: grid; grid-template-columns: 18px minmax(0, 1fr) 84px 56px; align-items: center; gap: 10px; padding: 6px 8px; font-size: 13px; }
  .exts .sw { width: 12px; height: 12px; border-radius: 3px; }

  .map { margin-top: 20px; padding: 16px; border-radius: var(--r-l); background: var(--panel); border: 1px solid var(--line); }
  .sel { display: flex; align-items: center; gap: 12px; min-height: 36px; margin-bottom: 12px; }
  .sel code { flex: 1; min-width: 0; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; font: 12px var(--mono); direction: ltr; unicode-bidi: isolate; user-select: text; }
  .hint { color: var(--muted); font-size: 13px; }
  .canvas { position: relative; height: clamp(320px, 52vh, 640px); border-radius: var(--r-m); overflow: hidden; background: var(--bg); direction: ltr; }
  canvas { display: block; cursor: pointer; }
  .tip { position: absolute; display: grid; gap: 1px; max-width: 260px; padding: 8px 10px; border-radius: var(--r-s); background: color-mix(in oklab, var(--raised) 92%, transparent); border: 1px solid var(--line-strong); font-size: 13px; pointer-events: none; box-shadow: 0 8px 24px -8px #000; }
  .tip b { font-weight: 600; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
  .tip small { color: var(--faint); overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }

  @media (max-width: 1200px) { .grid { grid-template-columns: 1fr; } }
  @media (prefers-reduced-motion: reduce) { .bar.indeterminate span { animation: none; } }
</style>
