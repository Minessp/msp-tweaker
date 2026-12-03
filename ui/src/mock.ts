// Stand-in answers for `npm run dev` in a plain browser, so the layout can be worked on without the exe.
const labels: Record<string, string> = {
  home: 'Home', system: 'System', games: 'Games', network: 'Network', memory: 'Memory', timer: 'Timer',
  disk: 'Disk', debloat: 'Debloat', theme: 'Switch theme', language: 'Language', minimize: 'Minimize',
  maximize: 'Maximize', close: 'Close',
};

export function mock(method: string, _params: unknown): unknown {
  switch (method) {
    case 'app.init':
      return {
        version: 'dev', theme: 'dark',
        languages: [{ code: 'en', name: 'English' }, { code: 'pt', name: 'Português' }, { code: 'ar', name: 'العربية' }],
        i18n: { code: 'en', rtl: false, labels },
      };
    case 'app.lang':
      return { code: 'en', rtl: false, labels };
    case 'sys.spec':
      return { cpu: 'Intel Core i5-10400F', gpu: 'NVIDIA GeForce GTX 1060 3GB', windows: '26H2, build 26300' };
    case 'win.max':
      return false;
    default:
      return null;
  }
}
