import { on } from './api';

type Sample = { cpu: number; ramUsed: number; ramTotal: number; standby: number; modified: number; free: number };

/// One sample per second from C#, with the last minute kept for the traces; -1 = unknown without the privilege.
export const live = $state({
  cpu: 0, ramUsed: 0, ramTotal: 0, standby: -1, modified: -1, free: -1,
  cpuHist: [] as number[], ramHist: [] as number[],
});

on<Sample>('sys.live', (d) => {
  Object.assign(live, d);
  live.cpuHist = [...live.cpuHist.slice(-59), d.cpu];
  live.ramHist = [...live.ramHist.slice(-59), d.ramTotal ? (100 * d.ramUsed) / d.ramTotal : 0];
});

export const gb = (mb: number) => (mb < 0 ? '—' : mb >= 1024 ? `${(mb / 1024).toFixed(1)} GB` : `${mb} MB`);
