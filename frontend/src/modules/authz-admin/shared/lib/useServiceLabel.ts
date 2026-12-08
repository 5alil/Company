import { useTranslation } from 'react-i18next';

/** Localized name of a service (`Sales` → `المبيعات`); a service without a translation keeps its own name. */
export function useServiceLabel() {
  const { t } = useTranslation('authz-admin');
  return (service: string) => t(`services.${service}`, { defaultValue: service });
}
