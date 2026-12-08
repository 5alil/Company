import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import type { SessionDto } from '@shared/api/generated/identity/model';
import { formatDateTime } from '@shared/lib/format';
import { Badge, Button, DataTable, type Column } from '@shared/ui';
import styles from './SessionsTable.module.scss';

export interface SessionsTableProps {
  sessions: readonly SessionDto[] | undefined;
  isLoading: boolean;
  empty: ReactNode;
  /** Id of the session being ended, if any. */
  pendingId?: string;
  onRevoke: (session: SessionDto) => void;
}

/** A user's sessions. Presentational: props in, events out. */
export function SessionsTable({ sessions, isLoading, empty, pendingId, onRevoke }: SessionsTableProps) {
  const { t, i18n } = useTranslation('identity-admin');

  const columns: Column<SessionDto>[] = [
    {
      key: 'id',
      header: t('sessions.fields.id'),
      cell: (s) => (
        <bdi dir="ltr" className={styles.id} title={s.id}>
          {s.id}
        </bdi>
      ),
    },
    { key: 'client', header: t('sessions.fields.client'), cell: (s) => <bdi dir="ltr">{s.clientId ?? '—'}</bdi> },
    { key: 'createdAt', header: t('sessions.fields.createdAt'), cell: (s) => (s.createdAtUtc ? formatDateTime(s.createdAtUtc, i18n.language) : '—') },
    {
      key: 'status',
      header: t('sessions.fields.status'),
      cell: (s) => <Badge tone={s.status === 'valid' ? 'success' : 'neutral'}>{t(`sessions.status.${s.status}`, { defaultValue: s.status })}</Badge>,
    },
    {
      key: 'actions',
      header: '',
      align: 'end',
      cell: (s) =>
        s.status === 'valid' && (
          <Button size="sm" variant="ghost" isLoading={pendingId === s.id} onClick={() => onRevoke(s)} aria-label={t('sessions.revokeLabel', { id: s.id })}>
            {t('sessions.revoke')}
          </Button>
        ),
    },
  ];

  return <DataTable columns={columns} rows={sessions} getRowId={(s) => s.id} isLoading={isLoading} empty={empty} caption={t('sessions.title')} />;
}
