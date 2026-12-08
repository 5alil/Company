import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import type { AuditRecordDto } from '@shared/api/generated/audit/model';
import { formatDateTime } from '@shared/lib/format';
import { Button, DataTable, type Column } from '@shared/ui';
import { ActionBadge } from '../../../shared/components/ActionBadge';
import { useAuditLabels } from '../../../shared/lib/useAuditLabels';
import styles from './AuditRecordsTable.module.scss';

export interface AuditRecordsTableProps {
  records: readonly AuditRecordDto[] | undefined;
  isLoading: boolean;
  empty: ReactNode;
  onOpen: (record: AuditRecordDto) => void;
}

const SUMMARY_PROPERTIES = 3;

/** Data changes, newest first: time, user, service, action, record, changed properties. Presentational. */
export function AuditRecordsTable({ records, isLoading, empty, onOpen }: AuditRecordsTableProps) {
  const { t, i18n } = useTranslation('audit');
  const labels = useAuditLabels();

  const recordName = (r: AuditRecordDto) => r.entityLabel ?? r.entityId ?? '';

  const columns: Column<AuditRecordDto>[] = [
    {
      key: 'time',
      header: t('log.columns.time'),
      width: '11rem',
      cell: (r) => <time dateTime={r.occurredAtUtc}>{formatDateTime(r.occurredAtUtc, i18n.language)}</time>,
    },
    { key: 'user', header: t('log.columns.user'), cell: (r) => <bdi>{labels.actor(r.actor)}</bdi> },
    { key: 'service', header: t('log.columns.service'), cell: (r) => labels.service(r.service) },
    { key: 'action', header: t('log.columns.action'), cell: (r) => <ActionBadge action={r.action} /> },
    {
      key: 'record',
      header: t('log.columns.record'),
      cell: (r) => (
        <span className={styles.record}>
          <span className={styles.type}>{labels.entityType(r.entityType)}</span>
          <bdi className={styles.label}>{recordName(r)}</bdi>
        </span>
      ),
    },
    {
      key: 'summary',
      header: t('log.columns.summary'),
      cell: (r) => {
        const names = r.changes.map((c) => c.property);
        const more = names.length - SUMMARY_PROPERTIES;
        return (
          <bdi dir="ltr" className={styles.summary}>
            {names.slice(0, SUMMARY_PROPERTIES).join(', ')}
            {more > 0 && ` ${t('log.summaryMore', { count: more })}`}
          </bdi>
        );
      },
    },
    {
      key: 'open',
      header: '',
      align: 'end',
      cell: (r) => (
        <Button size="sm" variant="ghost" onClick={() => onOpen(r)} aria-label={t('log.detailsOf', { record: recordName(r) })}>
          {t('log.details')}
        </Button>
      ),
    },
  ];

  return <DataTable columns={columns} rows={records} getRowId={(r) => r.id} isLoading={isLoading} empty={empty} caption={t('log.title')} />;
}
