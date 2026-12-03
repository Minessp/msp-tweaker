// Stand-in answers for `npm run dev` in a plain browser, so the layout can be worked on without the exe.
import { emit } from './api';

const labels: Record<string, string> = {
  memInUse: "In use",
  memStandby: "Standby (file cache)",
  memModified: "Modified",
  memFree: "Free",
  memClean: "Clean now",
  memClear: "Clean",
  memStandbyTitle: "Clear the standby list",
  memStandbyBody: "Drops cached file pages so free memory goes up. Only helps when free memory is near zero and a game stutters while loading; otherwise Windows hands cache to games on its own and clearing just means reading those files from disk again.",
  memTrimTitle: "Trim background apps",
  memTrimBody: "Asks every process except the one in the foreground to give back the memory it is not using right now. Frees RAM before launching a heavy game; apps you switch back to page their memory in again, with a short hitch.",
  memMap: "Memory map",
  memViewUse: "Use counts",
  memViewPriority: "Standby by priority",
  memViewProcesses: "Processes",
  memViewRanges: "Physical ranges",
  memRefresh: "Read again",
  memScanning: "Reading every page of RAM…",
  memUseBody: "Every page of RAM by what it holds (rows) and the list it sits on (columns). Standby is cache Windows hands out at once; modified has to be written to disk first. File names per page need a kernel driver, so there is no file view.",
  memPriorityBody: "Standby pages by priority. Windows reuses priority 0 first; 5 to 7 hold what it expects you to need again. Repurposed counts pages taken from each priority since boot.",
  memRepurposed: "Repurposed since boot",
  memPriority: "Priority",
  memProcBody: "Working set is the RAM a process holds right now. Private is memory only that process uses; part of it may sit in the page file.",
  memProcess: "Process",
  memWorkingSet: "Working set",
  memPrivate: "Private",
  memPeak: "Peak",
  memRangesBody: "Installed RAM as the firmware maps it into physical addresses. The gaps between ranges are reserved for devices.",
  memStart: "Start",
  memEnd: "End",
  memSize: "Size",
  memTotal: "Total",
  memEmpty: "Empty",
  memEmptyBody: "RAMMap's Empty commands. Each one moves pages from one list to another; none makes a game faster on its own.",
  memRun: "Run",
  memEmptyWs: "Empty all working sets",
  memEmptyWsBody: "Moves every process's pages to standby or modified, the game included. Expect a hitch while they come back.",
  memEmptySystem: "Empty the system working set",
  memEmptySystemBody: "Shrinks the kernel's file cache working set to its minimum; the pages go to standby.",
  memEmptyModified: "Flush the modified list",
  memEmptyModifiedBody: "Writes changed pages to their files or the page file, so they turn into standby.",
  memEmptyStandby0: "Purge priority 0 standby",
  memEmptyStandby0Body: "Drops only the lowest-priority cache, the part Windows would reuse first anyway.",
  memCombine: "Combine identical pages",
  memCombineBody: "Merges pages with the same content into one shared copy. Frees memory when many processes hold the same data; costs a few seconds of CPU.",
  memUse0: "Process private",
  memUse1: "Mapped file",
  memUse2: "Shareable",
  memUse3: "Page table",
  memUse4: "Paged pool",
  memUse5: "Nonpaged pool",
  memUse6: "System PTE",
  memUse7: "Session private",
  memUse8: "Metafile",
  memUse9: "AWE",
  memUse10: "Driver locked",
  memUse11: "Kernel stack",
  memUse12: "Unused",
  memUse13: "Other",
  memList2: "Standby",
  memList4: "Modified no-write",
  memList5: "Bad",
  memList6: "Active",
  memList7: "Transition",
  memAuto: "Clear standby automatically",
  memAutoBody: "Every 5 seconds, clears the standby list when it holds more than 1 GB and free memory is under 1 GB. Runs only while msp-tweaker is open.",
  impMeasured: "Measured gain",
  impMeasuredBody: "The effect was measured; the source is in What it does.",
  impSituational: "Depends on your setup",
  impSituationalBody: "Helps only in the case under When it helps; otherwise it changes nothing.",
  impSmall: "Small gain",
  impSmallBody: "Real but small; you may not feel it in game.",
  impDebated: "Debated",
  impDebatedBody: "Tests disagree, and some measured it worse. Measure in your own game and revert if it gets worse.",
  home: 'Home', system: 'System', games: 'Games', network: 'Network', memory: 'Memory', timer: 'Timer',
  disk: 'Disk', debloat: 'Debloat', theme: 'Switch theme', language: 'Language', minimize: 'Minimize',
  maximize: 'Maximize', close: 'Close', cpu: 'Processor', gpu: 'Graphics', unknown: 'Unknown',
  when: 'When it helps', effect: 'What it does', contra: 'Trade-offs', dosage: 'What changes', reboot: 'Needs reboot',
  rebootNow: 'Reboot now', stRead: 'Reading…', stFailed: 'Failed', stApplying: 'Applying…', stReverting: 'Reverting…', stReboot: 'Reboot pending', stNa: 'Does not apply',
  stApplied: 'Applied', stOptimal: 'Already optimal', stTodo: 'Can improve',
  riskRed: 'Changes a driver setting. Read the trade-offs first.', riskBlack: 'Changes the kernel or security. Apply at your own risk.',
  apply: 'Apply', revert: 'Revert', applyRisk: 'I understand the risk, apply', cancel: 'Cancel',
  stepRestore: 'Create a restore point', stepWrite: 'Back up the original and apply', stepUndo: 'Put the original back',
  stepVerify: 'Read the live state back', stepReboot: 'Takes effect after a reboot',
  pick: 'Pick a tweak to see what it does and exactly what it changes.', canImprove1: '1 tweak can improve this PC',
  canImprove: '{0} tweaks can improve this PC', nothingLeft: 'Nothing left to improve here', applySafe: 'Apply {0} safe tweaks',
  riskyLeft: '{0} more only help in some cases, are debated, or touch drivers and security. Open them one by one and read the trade-offs.',
  cpuLoad: 'Processor load', ramUse: 'Memory in use', done: 'Done',
  gameLooking: 'Looking for the game…', gameMissing: 'Not installed on this PC.', gameAt: 'Installed in ',
};

const tweaks = [
  ['nv-p2', 'NVIDIA driver', 'red', 'CUDA without dropping the memory clock', false],
  ['nv-shader', 'NVIDIA driver', 'none', '10 GB NVIDIA shader cache', false],
  ['timer', 'Processor', 'black', 'Global timer resolution', true],
  ['x3d', 'Processor', 'none', 'Ryzen X3D: games on the V-Cache cores', false],
  ['wifi-scan', 'Network', 'none', 'Wi-Fi without background scans', false],
].map(([id, group, stripe, title, reboot]) => ({
  id, game: false, group, stripe, title, reboot, impact: ['measured', 'situational', 'small', 'debated'][String(title).length % 4],
  when: 'NVIDIA GPU, playing with Discord, a browser, OBS or anything else that uses CUDA open.',
  what: 'The driver setting “CUDA – Force P2 State” is on by default: as soon as any app touches CUDA, the GPU memory drops to the P2 clock.',
  tradeoffs: 'Changes a driver setting that NVIDIA hides from its control panel. The fps gain was not measured.',
  change: 'NVIDIA global profile (NVAPI DRS)\nCUDA_FORCE_P2 0x50166C5E = 0',
}));
const states: Record<string, boolean | null> = { 'nv-p2': false, 'nv-shader': true, timer: false, x3d: null, 'wifi-scan': false };
const wait = (ms: number) => new Promise((r) => setTimeout(r, ms));

let t0 = 0;
setInterval(() => emit('sys.live', { cpu: 20 + 15 * Math.sin(t0++ / 4), ramUsed: 9100, ramTotal: 16300 }), 1000);

export async function mock(method: string, p: any): Promise<unknown> {
  switch (method) {
    case 'app.init':
      return {
        version: 'dev', theme: 'dark',
        languages: [{ code: 'en', name: 'English' }, { code: 'pt', name: 'Português' }, { code: 'ar', name: 'العربية' }],
        i18n: { code: 'en', rtl: false, labels },
      };
    case 'app.lang':
      return { code: p.code, rtl: p.code === 'ar', labels };
    case 'sys.spec':
      return { cpu: 'Intel Core i5-10400F', gpu: 'NVIDIA GeForce GTX 1060 3GB', windows: '26H2, build 26300' };
    case 'tweaks.list':
      return tweaks;
    case 'tweak.state':
      await wait(300 + Math.random() * 900);
      return { state: states[p.id], backup: p.id === 'nv-shader', error: null };
    case 'tweak.run': {
      const step = (s: string, status: string, ms = 0) => emit('tweak.step', { id: p.id, step: s, status, ms });
      const tk = tweaks.find((x) => x.id === p.id)!;
      if (!p.revert && tk.stripe !== 'none') { step('restore', 'run'); await wait(1400); step('restore', 'ok', 1388); }
      step(p.revert ? 'undo' : 'write', 'run'); await wait(500); step(p.revert ? 'undo' : 'write', 'ok', 41);
      step('verify', 'run'); await wait(400);
      states[p.id] = !p.revert;
      step('verify', tk.reboot ? 'reboot' : 'ok', 12);
      return { state: { state: tk.reboot ? false : !p.revert, backup: true, error: null } };
    }
    case 'mem.map': {
      // shape and numbers from a real 16 GB scan
      for (let i = 1; i <= 10; i++) setTimeout(() => emit('mem.map.progress', i / 10), i * 60);
      await new Promise((r) => setTimeout(r, 700));
      const z = (o: Record<number, number>) => [0, 1, 2, 3, 4, 5, 6, 7].map((l) => o[l] ?? 0);
      return {
        pageKb: 4,
        ranges: [{ start: 1, pages: 157 }, { start: 0x9f, pages: 1 }, { start: 0x100, pages: 511690 }, { start: 0x7ec4e, pages: 1 }, { start: 0x100000, pages: 3665920 }],
        counts: [z({ 6: 2101000, 2: 310000, 3: 8000, 7: 2 }), z({ 6: 840000, 2: 188000, 3: 2200 }), z({ 6: 112000, 2: 6900 }), z({ 6: 74455 }),
          z({ 6: 101000, 2: 2600 }), z({ 6: 144735 }), z({ 6: 70104 }), z({}), z({ 6: 51716 }), z({}), z({ 6: 69430 }), z({ 6: 28851 }),
          z({ 0: 25822, 1: 818, 5: 20364 }), z({ 6: 8922 })],
      };
    }
    case 'mem.priorities':
      return { pageKb: 4, standby: [1200, 8400, 61000, 22000, 9000, 290000, 98000, 3300], repurposed: [4100000, 820000, 410000, 90000, 20000, 13000, 1000, 38] };
    case 'mem.processes':
      return ['chrome', 'msedgewebview2', 'claude', 'Discord', 'explorer', 'svchost', 'dwm', 'MsMpEng'].map((name, i) => ({
        pid: 1000 + i * 412, name, workingSet: (900 - i * 105) * 1048576, private: (700 - i * 80) * 1048576, peakWorkingSet: (1200 - i * 110) * 1048576,
      }));
    case 'mem.auto':
      return { on: false, text: '' };
    case 'mem.empty': case 'mem.clear': case 'mem.trim':
      await new Promise((r) => setTimeout(r, 600));
      return 'Done. Standby went from 1.9 GB to 120 MB.';
    case 'game.fortnite':
      return 'C:\Program Files\Epic Games\Fortnite';
    default:
      return null;
  }
}
