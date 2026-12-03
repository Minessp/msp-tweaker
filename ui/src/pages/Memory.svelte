<script lang="ts">
  import { call, on } from '../api';
  import { app, t } from '../state.svelte';
  import { live, gb } from '../live.svelte';
  import PageHead from '../lib/PageHead.svelte';
  import Panel from '../lib/Panel.svelte';
  import Switch from '../lib/Switch.svelte';

  // in-use already counts modified pages; the bar splits it so the four parts add up to the total
  const parts = $derived.by(() => {
    const total = live.ramTotal || 1;
    const known = live.standby >= 0;
    const modified = known ? live.modified : 0;
    return [
      { key: 'memInUse', mb: live.ramUsed - modified, color: 'var(--memory)' },
      { key: 'memModified', mb: known ? modified : -1, color: 'var(--warn)' },
      { key: 'memStandby', mb: known ? live.standby : -1, color: 'var(--network)' },
      { key: 'memFree', mb: known ? live.free : -1, color: 'var(--line-strong)' },
    ].map((p) => ({ ...p, pct: p.mb < 0 ? 0 : (100 * p.mb) / total }));
  });

  // ---- RAMMap views
  type MapData = { pageKb: number; ranges: { start: number; pages: number }[]; counts: number[][] };
  type Prio = { standby: number[]; repurposed: number[]; pageKb: number };
  type Proc = { pid: number; name: string; workingSet: number; private: number; peakWorkingSet: number };
  type View = 'use' | 'priority' | 'processes' | 'ranges';
  const views: [View, string][] = [['use', 'memViewUse'], ['priority', 'memViewPriority'], ['processes', 'memViewProcesses'], ['ranges', 'memViewRanges']];
  let view = $state<View>('use');
  let map = $state<MapData | null>(null);
  let prio = $state<Prio | null>(null);
  let procs = $state<Proc[] | null>(null);
  let loading = $state(false);
  let progress = $state(0);
  let viewError = $state('');
  $effect(() => on<number>('mem.map.progress', (p) => (progress = p)));

  async function read(v: View) {
    view = v; loading = true; progress = 0; viewError = '';
    try {
      if (v === 'use' || v === 'ranges') map = await call<MapData>('mem.map');
      else if (v === 'priority') prio = await call<Prio>('mem.priorities');
      else procs = await call<Proc[]>('mem.processes');
    } catch (e) { viewError = (e as Error).message; }
    loading = false;
  }
  const show = (v: View) => {
    const have = v === 'use' || v === 'ranges' ? map : v === 'priority' ? prio : procs;
    if (have) view = v; else read(v);
  };
  read('use');

  const num = (n: number, digits = 0) => n.toLocaleString(app.i18n.code, { maximumFractionDigits: digits });
  // a few pages round to 0 MB; show them as under 1 so a non-empty cell never reads as empty
  const mb = (pages: number, kb: number) => (pages > 0 && pages * kb < 512 ? '<1' : num((pages * kb) / 1024));

  // columns in RAMMap's order; list ids from MMLISTS (0 zeroed, 1 free, 2 standby, 3 modified, 4 no-write, 5 bad, 6 active, 7 transition)
  const lists = [
    { id: 6, key: 'memList6', color: 'var(--memory)' },
    { id: 2, key: 'memList2', color: 'var(--network)' },
    { id: 3, key: 'memModified', color: 'var(--warn)' },
    { id: 4, key: 'memList4', color: 'color-mix(in oklab, var(--warn) 55%, var(--panel))' },
    { id: 7, key: 'memList7', color: 'var(--faint)' },
    { id: 1, key: 'memFree', color: 'var(--line-strong)' }, // zeroed pages are added here: both are free to hand out
    { id: 5, key: 'memList5', color: 'var(--bad)' },
  ];
  const rows = $derived.by(() => {
    if (!map) return [];
    const r = map.counts.map((c, use) => ({ use, c: c.map((v, l) => (l === 1 ? v + c[0] : v)), total: c.reduce((a, b) => a + b, 0) })).filter((x) => x.total > 0);
    return r.sort((a, b) => (a.use === 12 ? 1 : b.use === 12 ? -1 : b.total - a.total));
  });
  const biggest = $derived(Math.max(1, ...rows.map((r) => r.total)));
  const colTotals = $derived(lists.map((l) => rows.reduce((a, r) => a + r.c[l.id], 0)));

  const prioMax = $derived(prio ? Math.max(1, ...prio.standby) : 1);
  const procMax = $derived(procs?.length ? procs[0].workingSet : 1);
  const mbBytes = (b: number) => num(b / 1048576);

  // ranges on one linear address axis; the gaps are device memory
  const addrEnd = $derived(map ? Math.max(...map.ranges.map((r) => r.start + r.pages)) : 1);
  const size = (kb: number) => (kb < 1024 ? `${num(kb)} KB` : `${num(kb / 1024, 1)} MB`);
  const hex = (pfn: number) => '0x' + (pfn * 4096).toString(16).toUpperCase().padStart(9, '0');

  // ---- Empty
  type Auto = { on: boolean; text: string };
  let auto = $state<Auto>({ on: false, text: '' });
  call<Auto>('mem.auto').then((a) => (auto = a));
  $effect(() => on<Auto>('mem.auto', (a) => (auto = a)));

  const commands: { id: string; title: string; body: string; method: string; what?: string }[] = [
    { id: 'trim', title: 'memTrimTitle', body: 'memTrimBody', method: 'mem.trim' },
    { id: 'standby', title: 'memStandbyTitle', body: 'memStandbyBody', method: 'mem.clear' },
    { id: 'standby0', title: 'memEmptyStandby0', body: 'memEmptyStandby0Body', method: 'mem.empty', what: 'standby0' },
    { id: 'modified', title: 'memEmptyModified', body: 'memEmptyModifiedBody', method: 'mem.empty', what: 'modified' },
    { id: 'system', title: 'memEmptySystem', body: 'memEmptySystemBody', method: 'mem.empty', what: 'system' },
    { id: 'ws', title: 'memEmptyWs', body: 'memEmptyWsBody', method: 'mem.empty', what: 'ws' },
    { id: 'combine', title: 'memCombine', body: 'memCombineBody', method: 'mem.empty', what: 'combine' },
  ];
  let busy = $state('');
  let results = $state<Record<string, { text: string; bad: boolean }>>({});
  async function run(c: (typeof commands)[number]) {
    busy = c.id; delete results[c.id];
    try { results[c.id] = { text: await call<string>(c.method, c.what ? { what: c.what } : undefined), bad: false }; }
    catch (e) { results[c.id] = { text: (e as Error).message, bad: true }; }
    busy = '';
    // the views are snapshots; re-read the open one so the change shows
    if (view !== 'processes' || procs) read(view);
  }
</script>

<PageHead title={t('memory')}>
  <span class="total num">{gb(live.ramUsed)} / {gb(live.ramTotal)}</span>
</PageHead>

<div class="map">
  <div class="bar" role="img" aria-label={parts.map((p) => `${t(p.key)} ${gb(p.mb)}`).join(', ')}>
    {#each parts as p (p.key)}
      <span style="width: {p.pct}%; background: {p.color}"></span>
    {/each}
  </div>
  <dl>
    {#each parts as p (p.key)}
      <div style="--c: {p.color}">
        <dt>{t(p.key)}</dt>
        <dd class="num">{gb(p.mb)}</dd>
      </div>
    {/each}
  </dl>
</div>

<Panel title={t('memMap')}>
  {#snippet action()}
    <button class="btn ghost small" disabled={loading} onclick={() => read(view)}>{t('memRefresh')}</button>
  {/snippet}
  <div class="tabs" role="tablist" aria-label={t('memMap')}>
    {#each views as [v, key] (v)}
      <button role="tab" aria-selected={view === v} class:on={view === v} onclick={() => show(v)}>{t(key)}</button>
    {/each}
  </div>

  {#if loading && (view === 'use' || view === 'ranges')}
    <div class="scan" aria-live="polite">
      <span>{t('memScanning')}</span>
      <div class="track"><span style="width: {progress * 100}%"></span></div>
    </div>
  {/if}
  {#if viewError}<p class="err">{viewError}</p>{/if}

  {#if view === 'use' && map && !loading}
    <p class="body">{t('memUseBody')}</p>
    <div class="scroll">
      <table class="use num">
        <thead>
          <tr>
            <th class="name"></th><th>{t('memTotal')}</th>
            {#each lists as l (l.id)}<th><i style="background: {l.color}"></i>{t(l.key)}</th>{/each}
          </tr>
        </thead>
        <tbody>
          {#each rows as r, i (r.use)}
            <tr style="--d: {i * 30}ms">
              <th class="name">
                <span>{t('memUse' + r.use)}</span>
                <span class="stack" style="width: {(100 * r.total) / biggest}%">
                  {#each lists as l (l.id)}{#if r.c[l.id]}<span style="flex: {r.c[l.id]}; background: {l.color}"></span>{/if}{/each}
                </span>
              </th>
              <td class="strong">{mb(r.total, map.pageKb)}</td>
              {#each lists as l (l.id)}<td class:zero={!r.c[l.id]}>{r.c[l.id] ? mb(r.c[l.id], map.pageKb) : '–'}</td>{/each}
            </tr>
          {/each}
        </tbody>
        <tfoot>
          <tr>
            <th class="name">{t('memTotal')}</th>
            <td class="strong">{mb(colTotals.reduce((a, b) => a + b, 0), map.pageKb)}</td>
            {#each colTotals as c, i (i)}<td class:zero={!c}>{c ? mb(c, map.pageKb) : '–'}</td>{/each}
          </tr>
        </tfoot>
      </table>
    </div>
    <p class="unit">MB</p>
  {/if}

  {#if view === 'priority' && prio && !loading}
    <p class="body">{t('memPriorityBody')}</p>
    <div class="prio">
      {#each prio.standby as s, i (i)}
        <div class="col">
          <span class="v num">{mb(s, prio.pageKb)}<small>MB</small></span>
          <div class="well"><span style="height: {(100 * s) / prioMax}%; --d: {i * 40}ms"></span></div>
          <span class="p num">{i}</span>
          <span class="rep num" title={t('memRepurposed')}>{mb(prio.repurposed[i], prio.pageKb)} MB</span>
        </div>
      {/each}
    </div>
    <div class="legend"><span>{t('memPriority')}</span><span>{t('memRepurposed')}</span></div>
  {/if}

  {#if view === 'processes' && procs && !loading}
    <p class="body">{t('memProcBody')}</p>
    <div class="scroll tall">
      <table class="procs num">
        <thead><tr><th class="name">{t('memProcess')}</th><th>{t('memWorkingSet')}</th><th>{t('memPrivate')}</th><th>{t('memPeak')}</th></tr></thead>
        <tbody>
          {#each procs.slice(0, 60) as p (p.pid)}
            <tr>
              <th class="name">
                <span>{p.name} <small>{p.pid}</small></span>
                <span class="stack" style="width: {(100 * p.workingSet) / procMax}%"><span style="flex: 1; background: var(--memory)"></span></span>
              </th>
              <td class="strong">{mbBytes(p.workingSet)}</td><td>{mbBytes(p.private)}</td><td>{mbBytes(p.peakWorkingSet)}</td>
            </tr>
          {/each}
        </tbody>
      </table>
    </div>
    <p class="unit">MB</p>
  {/if}

  {#if view === 'ranges' && map && !loading}
    <p class="body">{t('memRangesBody')}</p>
    <div class="axis" aria-hidden="true">
      {#each map.ranges as r, i (i)}
        <span style="inset-inline-start: {(100 * r.start) / addrEnd}%; width: max(2px, {(100 * r.pages) / addrEnd}%)"></span>
      {/each}
    </div>
    <table class="ranges num">
      <thead><tr><th>{t('memStart')}</th><th>{t('memEnd')}</th><th>{t('memSize')}</th></tr></thead>
      <tbody>
        {#each map.ranges as r, i (i)}
          <tr><td class="mono">{hex(r.start)}</td><td class="mono">{hex(r.start + r.pages)}</td><td>{size(r.pages * map.pageKb)}</td></tr>
        {/each}
      </tbody>
    </table>
  {/if}
</Panel>

<Panel title={t('memEmpty')} body={t('memEmptyBody')}>
  <ul class="cmds">
    {#each commands as c (c.id)}
      <li>
        <div class="main">
          <span class="title">{t(c.title)}</span>
          <span class="why">{t(c.body)}</span>
          {#if results[c.id]}<span class="res" class:bad={results[c.id].bad}>{results[c.id].text}</span>{/if}
        </div>
        <button class="btn small" class:running={busy === c.id} disabled={!!busy} onclick={() => run(c)}>{t('memRun')}</button>
      </li>
    {/each}
  </ul>
</Panel>

<Panel title={t('memAuto')} body={t('memAutoBody')}>
  {#snippet action()}
    <Switch on={auto.on} label={t('memAuto')} onchange={async () => (auto = await call<Auto>('mem.autoSet', { on: !auto.on }))} />
  {/snippet}
  {#if auto.on}<p class="auto">{auto.text}</p>{/if}
</Panel>

<style>
  .total { font-size: 20px; color: var(--muted); }
  .map { margin-bottom: 20px; padding: 22px 24px; border-radius: var(--r-l); background: var(--panel); border: 1px solid var(--line); }
  .bar { display: flex; height: 28px; border-radius: var(--r-s); overflow: hidden; background: var(--line); gap: 2px; }
  .bar span { transition: width 0.8s var(--ease); min-width: 0; }
  .bar span:first-child { box-shadow: 0 0 18px -2px var(--memory); }
  dl { display: grid; grid-template-columns: repeat(4, 1fr); gap: 16px; margin: 18px 0 0; }
  dl div { padding-inline-start: 12px; border-inline-start: 3px solid var(--c); }
  dt { font-size: 13px; color: var(--muted); }
  dd { margin: 2px 0 0; font-size: 24px; font-weight: 600; }
  .auto { margin: 0; color: var(--muted); font-size: 13px; }
  .small { height: 32px; padding: 0 14px; font-size: 13px; min-width: 88px; }

  .tabs { display: flex; flex-wrap: wrap; gap: 4px; margin-bottom: 16px; border-bottom: 1px solid var(--line); }
  .tabs button { position: relative; height: 38px; padding: 0 14px; font-size: 14px; color: var(--muted); transition: color 0.15s; }
  .tabs button:hover { color: var(--text); }
  .tabs button::after { content: ''; position: absolute; inset-inline: 10px; bottom: -1px; height: 2px; border-radius: 2px; background: var(--accent); transform: scaleX(0); transition: transform 0.25s var(--ease); }
  .tabs button.on { color: var(--text); font-weight: 500; }
  .tabs button.on::after { transform: scaleX(1); box-shadow: 0 0 12px var(--accent); }

  .scan { display: grid; gap: 8px; padding: 18px 0; color: var(--muted); font-size: 13px; }
  .track { height: 6px; border-radius: 3px; background: var(--line); overflow: hidden; }
  .track span { display: block; height: 100%; background: var(--accent); box-shadow: 0 0 12px var(--accent); transition: width 0.15s linear; }
  .err { margin: 0; color: var(--bad); user-select: text; }
  .body { margin: 0 0 14px; color: var(--muted); font-size: 13px; line-height: 1.55; max-width: 90ch; }
  .unit { margin: 6px 0 0; font-size: 12px; color: var(--faint); text-align: end; }

  .scroll { overflow-x: auto; border: 1px solid var(--line); border-radius: var(--r-m); }
  .scroll.tall { max-height: 520px; overflow-y: auto; }
  table { width: 100%; border-collapse: collapse; font-size: 13px; font-variant-numeric: tabular-nums; }
  th, td { padding: 8px 10px; text-align: end; white-space: nowrap; }
  thead th { white-space: normal; vertical-align: bottom; line-height: 1.3; position: sticky; top: 0; z-index: 1; background: var(--raised); font-weight: 500; color: var(--muted); }
  thead th i { display: inline-block; width: 8px; height: 8px; margin-inline-end: 6px; border-radius: 2px; vertical-align: 1px; }
  tbody tr + tr td, tbody tr + tr th { border-top: 1px solid var(--line); }
  tfoot td, tfoot th { border-top: 1px solid var(--line-strong); font-weight: 600; }
  th.name { text-align: start; font-weight: 500; min-width: 170px; }
  th.name > span:first-child { display: block; }
  th.name small { color: var(--faint); font-weight: 400; margin-inline-start: 4px; }
  td.strong { color: var(--text); font-weight: 600; }
  td { color: var(--muted); }
  td.zero { color: var(--faint); }
  tbody tr { animation: row 0.35s var(--ease) both; animation-delay: var(--d, 0ms); }
  @keyframes row { from { opacity: 0; transform: translateY(4px); } }
  .stack { display: flex; height: 4px; margin-top: 5px; border-radius: 2px; overflow: hidden; gap: 1px; min-width: 2px; }

  .prio { display: grid; grid-template-columns: repeat(8, 1fr); gap: 10px; }
  .col { display: grid; justify-items: center; gap: 6px; }
  .col .v { font-size: 13px; color: var(--text); font-weight: 600; white-space: nowrap; }
  .col .v small { margin-inline-start: 3px; font-weight: 400; color: var(--faint); font-size: 11px; }
  .well { width: 100%; max-width: 56px; height: 180px; display: flex; align-items: flex-end; border-radius: var(--r-s); background: var(--line); overflow: hidden; }
  .well span { width: 100%; background: linear-gradient(to top, var(--network), color-mix(in oklab, var(--network) 60%, var(--memory))); transform-origin: bottom; animation: grow 0.6s var(--spring) both; animation-delay: var(--d); }
  @keyframes grow { from { transform: scaleY(0); } }
  .col .p { font-size: 16px; font-weight: 600; }
  .col .rep { font-size: 12px; color: var(--faint); }
  .legend { display: flex; justify-content: space-between; margin-top: 8px; font-size: 12px; color: var(--faint); }

  .axis { position: relative; height: 22px; margin-bottom: 14px; border-radius: var(--r-s); background: repeating-linear-gradient(135deg, var(--line) 0 4px, transparent 4px 8px); direction: ltr; }
  .axis span { position: absolute; top: 0; bottom: 0; background: var(--accent); border-radius: 2px; box-shadow: 0 0 10px -2px var(--accent); }
  .ranges th, .ranges td { text-align: start; }
  .ranges thead th { background: none; }
  .mono { font-family: var(--mono); font-size: 12px; direction: ltr; unicode-bidi: isolate; }

  .cmds { list-style: none; margin: 0; padding: 0; border: 1px solid var(--line); border-radius: var(--r-m); overflow: hidden; }
  .cmds li { display: flex; align-items: center; gap: 16px; min-height: 64px; padding: 10px 16px; }
  .cmds li + li { border-top: 1px solid var(--line); }
  .main { flex: 1; min-width: 0; display: grid; gap: 2px; }
  .title { font-weight: 500; }
  .why { font-size: 13px; color: var(--muted); }
  .res { font-size: 13px; color: var(--ok); animation: row 0.3s var(--ease); }
  .res.bad { color: var(--bad); user-select: text; }
  .btn.running { animation: pulse 1s ease-in-out infinite; }
  @keyframes pulse { 50% { opacity: 0.55; } }

  @media (max-width: 1100px) { dl { grid-template-columns: repeat(2, 1fr); } .prio { gap: 6px; } }
  @media (prefers-reduced-motion: reduce) { tbody tr, .well span, .res, .btn.running { animation: none; } }
</style>
