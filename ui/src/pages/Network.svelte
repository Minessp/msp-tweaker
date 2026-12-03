<script lang="ts">
  import { flip } from 'svelte/animate';
  import { call, on } from '../api';
  import { t } from '../state.svelte';
  import PageHead from '../lib/PageHead.svelte';
  import Panel from '../lib/Panel.svelte';

  type Country = { code: string; name: string };
  type Game = { name: string; note: string };
  type Ping = { name: string; avg: number; jitter: number; lost: number; sent: number; text: string };
  type DnsServer = { name: string; ips: string[]; inUse: boolean; ms: number | null; text: string | null };
  type DnsList = { current: string; canRevert: boolean; servers: DnsServer[] };
  type Diag = { lan: Ping | null; lanMissing: string | null; wan: Ping; bad: boolean; verdict: string };

  let countries = $state<Country[]>([]);
  let games = $state<Game[]>([]);
  let country = $state('');
  let game = $state('');
  call<{ country: string; countries: Country[]; games: Game[] }>('net.init').then((r) => {
    countries = r.countries; games = r.games; country = r.country; game = r.games[0]?.name ?? '';
  });
  const note = $derived(games.find((g) => g.name === game)?.note ?? '');

  // ---- game ping: regions appear as "measuring" and fill in as each one reports
  let regions = $state<string[]>([]);
  let rows = $state<Record<string, Ping>>({});
  let pinging = $state(false);
  let pingError = $state('');
  $effect(() => on<string[]>('net.ping.start', (r) => { regions = r; }));
  $effect(() => on<Ping>('net.ping.row', (p) => { rows[p.name] = p; }));

  const rank = (p?: Ping) => (!p ? Infinity - 1 : p.lost === p.sent ? Infinity : p.avg);
  const ordered = $derived([...regions].sort((a, b) => (pinging ? 0 : rank(rows[a]) - rank(rows[b]))));
  const best = $derived(pinging ? '' : ordered.find((r) => rows[r] && rows[r].lost < rows[r].sent) ?? '');
  const scale = $derived(Math.max(60, ...Object.values(rows).filter((p) => p.lost < p.sent).map((p) => p.avg)));

  async function runPing() {
    pinging = true; pingError = ''; regions = []; rows = {};
    try { await call('net.ping', { game }); }
    catch (e) { pingError = (e as Error).message; }
    finally { pinging = false; }
  }

  function setCountry(code: string) {
    country = code;
    regions = []; rows = {}; // other country, other nearest regions
    call('net.country', { code }).then(loadDns);
  }

  // ---- DNS
  let dns = $state<DnsList | null>(null);
  let dnsBusy = $state(false);
  let dnsError = $state('');
  let dnsLive = $state<Record<string, string>>({});
  const loadDns = async () => { dns = await call<DnsList>('dns.list'); };
  loadDns();
  $effect(() => on<{ ip: string; text: string }>('dns.row', (r) => { dnsLive[r.ip] = r.text; }));

  async function benchDns() {
    if (!dns) return;
    dnsBusy = true; dnsLive = {};
    await call('dns.bench', { ips: dns.servers.map((s) => s.ips[0]) });
    await loadDns();
    dnsBusy = false;
  }
  async function dnsChange(m: string, p?: unknown) {
    dnsError = '';
    try { await call(m, p); } catch (e) { dnsError = (e as Error).message; }
    loadDns();
  }

  // ---- connection test
  let diag = $state<Diag | null>(null);
  let diagBusy = $state(false);
  async function runDiag() {
    diagBusy = true; diag = null;
    try { diag = await call<Diag>('net.diag'); } finally { diagBusy = false; }
  }
</script>

<PageHead title={t('network')} />

<Panel title={t('gamePing')} body={note}>
  {#snippet action()}
    <select bind:value={game} aria-label={t('games')} disabled={pinging}>
      {#each games as g (g.name)}<option value={g.name}>{g.name}</option>{/each}
    </select>
    <select value={country} aria-label={t('country')} disabled={pinging} onchange={(e) => setCountry(e.currentTarget.value)}>
      {#each countries as c (c.code)}<option value={c.code}>{c.name}</option>{/each}
    </select>
    <button class="btn" disabled={pinging || !game} onclick={runPing}>{t('diagRun')}</button>
  {/snippet}

  {#if pingError}<p class="error">{pingError}</p>{/if}
  {#if regions.length}
    <ul class="bars">
      {#each ordered as r (r)}
        {@const p = rows[r]}
        <li animate:flip={{ duration: 400 }} class:best={r === best} class:dead={p && p.lost === p.sent}>
          <span class="name">{r}</span>
          <span class="track">
            {#if p && p.lost < p.sent}<span class="fill" style="width: {(100 * p.avg) / scale}%"></span>
            {:else if !p}<span class="scan"></span>{/if}
          </span>
          <span class="val">
            {#if p}{#if p.lost < p.sent}<b class="num">{Math.round(p.avg)}</b> ms{/if}<small>{p.text}</small>{:else}<small>{t('measuring')}</small>{/if}
          </span>
        </li>
      {/each}
    </ul>
  {/if}
</Panel>

<Panel title={t('dns')} body={t('dnsBody')}>
  {#snippet action()}
    {#if dns?.canRevert}<button class="btn ghost" onclick={() => dnsChange('dns.revert')}>{t('dnsRevert')}</button>{/if}
    <button class="btn" disabled={dnsBusy || !dns} onclick={benchDns}>{t('diagRun')}</button>
  {/snippet}

  {#if dns}
    <p class="current">{t('inUseNow')}<code>{dns.current}</code></p>
    {#if dnsError}<p class="error">{dnsError}</p>{/if}
    <ul class="table">
      {#each dns.servers as s (s.ips[0])}
        <li animate:flip={{ duration: 400 }} class:inuse={s.inUse}>
          <span class="name">{s.name}<code>{s.ips.join('  ')}</code></span>
          <span class="res num">{dnsBusy ? (dnsLive[s.ips[0]] ?? t('measuring')) : (s.text ?? '')}</span>
          {#if s.inUse}<span class="tag">{t('inUse')}</span>
          {:else}<button class="btn ghost small" onclick={() => dnsChange('dns.use', { ips: s.ips })}>{t('use')}</button>{/if}
        </li>
      {/each}
    </ul>
  {/if}
</Panel>

<Panel title={t('diag')} body={t('diagBody')}>
  {#snippet action()}
    <button class="btn" disabled={diagBusy} onclick={runDiag}>{t('diagRun')}</button>
  {/snippet}
  {#if diagBusy || diag}
    <div class="diag">
      <div><span class="label">{t('diagLan')}</span><span class="value">{diagBusy ? t('measuring') : diag?.lan?.text ?? diag?.lanMissing}</span></div>
      <div><span class="label">{t('diagWan')}</span><span class="value">{diagBusy ? t('measuring') : diag?.wan.text}</span></div>
    </div>
    {#if diag}<p class="verdict" class:bad={diag.bad}>{diag.verdict}</p>{/if}
  {/if}
</Panel>

<style>
  select {
    height: 38px; padding: 0 10px; border-radius: var(--r-m); max-width: 220px;
    background: var(--raised); color: var(--text); border: 1px solid var(--line-strong); font: inherit;
  }
  .error { margin: 0 0 12px; color: var(--bad); font-size: 13px; user-select: text; }

  .bars { list-style: none; margin: 0; padding: 0; display: grid; gap: 4px; }
  .bars li { display: grid; grid-template-columns: minmax(140px, 220px) 1fr minmax(200px, auto); gap: 18px; align-items: center; padding: 8px 10px; border-radius: var(--r-s); }
  .bars li.best { background: color-mix(in oklab, var(--accent) 10%, transparent); }
  .bars .name { font-weight: 500; }
  .track { position: relative; height: 8px; border-radius: 4px; background: var(--line); overflow: hidden; }
  .fill { position: absolute; inset-block: 0; inset-inline-start: 0; border-radius: 4px; background: var(--accent); animation: grow 0.6s var(--ease); }
  .best .fill { box-shadow: 0 0 12px var(--accent); }
  .dead .name { color: var(--faint); }
  @keyframes grow { from { width: 0; } }
  .scan { position: absolute; inset: 0; width: 30%; background: linear-gradient(90deg, transparent, color-mix(in oklab, var(--accent) 70%, transparent), transparent); animation: scan 1.1s linear infinite; }
  @keyframes scan { from { transform: translateX(-100%); } to { transform: translateX(340%); } }
  :global([dir='rtl']) .scan { animation-direction: reverse; }
  .val { display: flex; align-items: baseline; gap: 6px; color: var(--muted); font-size: 13px; }
  .val b { font-size: 20px; color: var(--text); font-weight: 600; }
  .best .val b { color: var(--accent); }
  .val small { font-size: 12px; color: var(--faint); margin-inline-start: 6px; }

  .current { margin: 0 0 12px; font-size: 13px; color: var(--muted); }
  .current code { color: var(--text); margin-inline-start: 4px; }
  .table { list-style: none; margin: 0; padding: 0; border: 1px solid var(--line); border-radius: var(--r-m); overflow: hidden; }
  .table li { display: flex; align-items: center; gap: 16px; min-height: 52px; padding: 6px 16px; }
  .table li + li { border-top: 1px solid var(--line); }
  .table li.inuse { background: color-mix(in oklab, var(--accent) 8%, transparent); }
  .table .name { flex: 1; display: grid; font-weight: 500; }
  .table .name code { font-weight: 400; color: var(--faint); }
  .res { font-size: 14px; color: var(--muted); }
  .tag { font-size: 13px; color: var(--accent); font-weight: 500; min-width: 64px; text-align: end; }
  .small { height: 30px; padding: 0 12px; font-size: 13px; min-width: 64px; }

  .diag { display: grid; grid-template-columns: 1fr 1fr; gap: 1px; background: var(--line); border: 1px solid var(--line); border-radius: var(--r-m); overflow: hidden; }
  .diag > div { display: grid; gap: 2px; padding: 14px 16px; background: var(--panel); }
  .diag .label { font-size: 13px; color: var(--muted); }
  .diag .value { font-weight: 500; }
  .verdict { margin: 14px 0 0; color: var(--muted); }
  .verdict.bad { color: var(--warn); }

  @media (max-width: 1100px) {
    .bars li { grid-template-columns: 140px 1fr; }
    .val { grid-column: 1 / -1; }
  }
</style>
