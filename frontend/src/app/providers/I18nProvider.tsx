import { useEffect, type ReactNode } from 'react';
import { I18nextProvider } from 'react-i18next';
import { directionOf, i18n } from '@shared/i18n/config';

function applyDocumentLanguage(lng: string) {
  document.documentElement.lang = lng;
  document.documentElement.dir = directionOf(lng);
}

/** Arabic / English. Keeps <html lang dir> in sync so CSS logical properties flip the layout. */
export function I18nProvider({ children }: { children: ReactNode }) {
  useEffect(() => {
    applyDocumentLanguage(i18n.language);
    i18n.on('languageChanged', applyDocumentLanguage);
    return () => i18n.off('languageChanged', applyDocumentLanguage);
  }, []);

  return <I18nextProvider i18n={i18n}>{children}</I18nextProvider>;
}
