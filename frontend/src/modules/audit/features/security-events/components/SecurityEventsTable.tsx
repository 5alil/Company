import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import type { AuditRecordDto } from '@shared/api/generated/audit/model';
import { formatDateTime } from '@shared/lib/format';
import { DataTable, type Column } from '@shared/ui';
import { ActionBadge } from '../../../shared/components/ActionBadge';
import { useAuditLabels } from '../../../shared/lib/useAuditLabels';
import styles from './SecurityEventsTable.module.scss';

export interface SecurityEventsTableProps {
  events: readonly AuditRecordDto[] | undefined;
  isLoading: boolean;
  empty: ReactNode;
}

/** Sign-ins, failed sign-ins with their reason, lockouts, password changes, ended sessions. Presentational. */
export function SecurityEventsTable({ events, isLoading, empty }: SecurityEventsTableProps) {
  const { t, i18n } = useTranslation('audit');
  const labels = useAuditLabels();

  /** Everything recorded with the event except the reason (its own column) and the attempted user name (the user column). */
  const details = (e: AuditRecordDto): string[] => {
    const d = e.details;
    const lines: string[] = [];
    if (d.lockedUntilUtc) lines.push(t('security.lockedUntil', { time: formatDateTime(d.lockedUntilUtc, i18n.language) }));
    if (d.method) lines.push(t('security.method', { method: t(`security.methods.${d.method}`, { defaultValue: d.method }) }));
    if (d.byAdministrator === 'true') lines.push(t('security.byAdministrator'));
    if (d.byAdministrator === 'false') lines.push(t('security.byUser'));
    if (d.sessionId) lines.push(t('security.session', { id: d.sessionId }));
    return lines;
  };

  const columns: Column<AuditRecordDto>[] = [
    {
      key: 'time',
      header: t('security.columns.time'),
      width: '11rem',
      cell: (e) => <time dateTime={e.occurredAtUtc}>{formatDateTime(e.occurredAtUtc, i18n.language)}</time>,
    },
    { key: 'event', header: t('security.columns.event'), cell: (e) => <ActionBadge action={e.action} /> },
    {
      key: 'user',
      header: t('security.columns.user'),
      cell: (e) => (
        <span className={styles.user}>
          <bdi dir="ltr" className={styles.userName}>
            {e.entityLabel ?? e.details.userName ?? '—'}
          </bdi>
          {e.actor.type === 'Anonymous' && <span className={styles.muted}>{labels.actor(e.actor)}</span>}
        </span>
      ),
    },
    { key: 'reason', header: t('security.columns.reason'), cell: (e) => (e.details.reason ? labels.reason(e.details.reason) : <span className={styles.muted}>—</span>) },
    {
      key: 'details',
      header: t('security.columns.details'),
      cell: (e) => (
        <ul role="list" className={styles.details}>
          {details(e).map((line) => (
            <li key={line}>
              <bdi>{line}</bdi>
            </li>
          ))}
        </ul>
      ),
    },
  ];

  return <DataTable columns={columns} rows={events} getRowId={(e) => e.id} isLoading={isLoading} empty={empty} caption={t('security.title')} />;
}
