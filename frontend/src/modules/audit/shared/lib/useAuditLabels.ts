import { useTranslation } from 'react-i18next';
import type { AuditActor } from './types';

/**
 * Localized names of what the backend records as plain strings. A value without a translation (a new service, entity
 * type or event) keeps its recorded name, so the screens never hide data. Property names stay as recorded.
 */
export function useAuditLabels() {
  const { t } = useTranslation('audit');
  return {
    service: (service: string) => t(`services.${service}`, { defaultValue: service }),
    entityType: (entityType: string) => t(`entityTypes.${entityType}`, { defaultValue: entityType }),
    action: (action: string) => t(`actions.${action}`, { defaultValue: action }),
    reason: (reason: string) => t(`reasons.${reason}`, { defaultValue: reason }),
    actor: (actor: AuditActor) => {
      const name = actor.name ?? '';
      if (actor.type === 'System') return t('actor.system', { name });
      if (actor.type === 'Anonymous') return t('actor.anonymous', { name });
      if (actor.type === 'Unknown' || !name) return t('actor.unknown');
      return name;
    },
  };
}
