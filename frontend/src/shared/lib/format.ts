/**
 * Locale-aware formatters. Pass the active i18n language (`i18n.language`).
 * Arabic uses Latin digits (`-u-nu-latn`) so numbers stay consistent with backend data and Excel exports.
 */
const intlLocale = (locale: string) => (locale.startsWith('ar') ? 'ar-SA-u-nu-latn' : 'en-GB');

export function formatDate(value: string | Date, locale: string, options: Intl.DateTimeFormatOptions = { dateStyle: 'medium' }) {
  const date = typeof value === 'string' ? new Date(value) : value;
  if (Number.isNaN(date.getTime())) return '';
  return new Intl.DateTimeFormat(intlLocale(locale), options).format(date);
}

export function formatDateTime(value: string | Date, locale: string) {
  return formatDate(value, locale, { dateStyle: 'medium', timeStyle: 'short' });
}

export function formatMoney(amount: number, currency: string, locale: string) {
  return new Intl.NumberFormat(intlLocale(locale), { style: 'currency', currency }).format(amount);
}

export function formatNumber(value: number, locale: string) {
  return new Intl.NumberFormat(intlLocale(locale)).format(value);
}
