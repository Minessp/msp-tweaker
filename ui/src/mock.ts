// Stand-in answers for `npm run dev` in a plain browser, so the layout can be worked on without the exe.
import { emit } from './api';

const labels: Record<string, string> = {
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
    case 'game.fortnite':
      return 'C:\Program Files\Epic Games\Fortnite';
    default:
      return null;
  }
}
