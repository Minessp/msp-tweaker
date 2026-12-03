import { call, type I18n, type Init, type Language } from './api';

export type SectionId = 'home' | 'system' | 'games' | 'network' | 'memory' | 'timer' | 'disk' | 'debloat';

export const sections: SectionId[] = ['home', 'system', 'games', 'network', 'memory', 'timer', 'disk', 'debloat'];

export const app = $state({
  ready: false,
  version: '',
  theme: 'dark' as 'dark' | 'light',
  languages: [] as Language[],
  i18n: { code: 'en', rtl: false, labels: {} } as I18n,
  section: (sections.find((s) => '#' + s === location.hash) ?? 'home') as SectionId,
});

export const t = (key: string) => app.i18n.labels[key] ?? key;

function applyI18n(i: I18n) {
  app.i18n = i;
  document.documentElement.lang = i.code;
  document.documentElement.dir = i.rtl ? 'rtl' : 'ltr';
}

export async function init() {
  const r = await call<Init>('app.init');
  app.version = r.version;
  app.languages = r.languages;
  setTheme(r.theme, false);
  applyI18n(r.i18n);
  app.ready = true;
}

export async function setLanguage(code: string) {
  applyI18n(await call<I18n>('app.lang', { code }));
}

export function setTheme(theme: 'dark' | 'light', save = true) {
  app.theme = theme;
  document.documentElement.dataset.theme = theme;
  if (save) call('app.theme', { theme });
}
