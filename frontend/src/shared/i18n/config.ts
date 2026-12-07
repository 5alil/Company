import i18n, { type Resource } from 'i18next';
import { initReactI18next } from 'react-i18next';
import { env, type Locale } from '@shared/config/env';

/**
 * i18next setup. Translation files: locales/<lang>/<namespace>.json, one namespace per module
 * (`sales.json` → `t('sales:orders.title')`) plus `common.json` for app-wide text.
 * New files are picked up automatically.
 */

export const SUPPORTED_LOCALES = ['ar', 'en'] as const satisfies readonly Locale[];
export const RTL_LOCALES: ReadonlySet<string> = new Set(['ar']);

const files = import.meta.glob<{ default: Record<string, unknown> }>('./locales/*/*.json', { eager: true });

const resources: Resource = {};
for (const [path, module] of Object.entries(files)) {
  const match = /\.\/locales\/([^/]+)\/([^/]+)\.json$/.exec(path);
  if (!match) continue;
  const [, lng, ns] = match as unknown as [string, string, string];
  resources[lng] ??= {};
  resources[lng][ns] = module.default;
}

export const directionOf = (lng: string): 'rtl' | 'ltr' => (RTL_LOCALES.has(lng.split('-')[0] ?? lng) ? 'rtl' : 'ltr');

void i18n.use(initReactI18next).init({
  resources,
  lng: env.defaultLocale,
  fallbackLng: 'en',
  supportedLngs: SUPPORTED_LOCALES,
  ns: Object.keys(resources.en ?? {}),
  defaultNS: 'common',
  interpolation: { escapeValue: false },
  returnNull: false,
});

export { i18n };
