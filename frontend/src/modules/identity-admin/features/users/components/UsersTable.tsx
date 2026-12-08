import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import type { UserDto } from '@shared/api/generated/identity/model';
import { Can } from '@shared/auth/permissions';
import { formatDateTime } from '@shared/lib/format';
import { Badge, Button, DataTable, type Column } from '@shared/ui';
import { identityAdminPermissions } from '../../../permissions';
import type { UserStatusAction } from '../api/useUserMutations';
import styles from './UsersTable.module.scss';

export interface UsersTableProps {
  users: readonly UserDto[] | undefined;
  isLoading: boolean;
  empty: ReactNode;
  /** The current time, to tell whether a lockout is still running. */
  now: number;
  onEdit: (user: UserDto) => void;
  onResetPassword: (user: UserDto) => void;
  onStatusAction: (user: UserDto, action: UserStatusAction) => void;
}

const isLocked = (user: UserDto, now: number) => user.lockedUntilUtc !== null && new Date(user.lockedUntilUtc).getTime() > now;

/** Presentational: props in, events out. No API calls. */
export function UsersTable({ users, isLoading, empty, now, onEdit, onResetPassword, onStatusAction }: UsersTableProps) {
  const { t, i18n } = useTranslation('identity-admin');

  const columns: Column<UserDto>[] = [
    {
      key: 'user',
      header: t('users.fields.user'),
      cell: (u) => (
        <div className={styles.user}>
          <span className={styles.name}>{u.displayName}</span>
          <bdi dir="ltr" className={styles.userName}>
            {u.userName}
          </bdi>
        </div>
      ),
    },
    { key: 'email', header: t('users.fields.email'), cell: (u) => <bdi dir="ltr">{u.email}</bdi> },
    {
      key: 'source',
      header: t('users.fields.source'),
      cell: (u) => <Badge tone={u.source === 'External' ? 'info' : 'neutral'}>{t(`users.source.${u.source}`, { defaultValue: u.source })}</Badge>,
    },
    {
      key: 'status',
      header: t('users.fields.status'),
      cell: (u) => (
        <div className={styles.badges}>
          <Badge tone={u.status === 'Active' ? 'success' : 'neutral'}>{t(`users.status.${u.status}`, { defaultValue: u.status })}</Badge>
          {isLocked(u, now) && <Badge tone="danger">{t('users.status.locked')}</Badge>}
          {u.mustChangePassword && <Badge tone="warning">{t('users.status.mustChangePassword')}</Badge>}
        </div>
      ),
    },
    {
      key: 'lastSignIn',
      header: t('users.fields.lastSignIn'),
      cell: (u) => (u.lastSignInAtUtc ? formatDateTime(u.lastSignInAtUtc, i18n.language) : t('users.never')),
    },
    {
      key: 'actions',
      header: t('users.actionsColumn'),
      align: 'end',
      cell: (u) => (
        <div className={styles.actions}>
          <Can permission={identityAdminPermissions.users.manage}>
            <Button size="sm" variant="ghost" onClick={() => onEdit(u)} aria-label={`${t('users.edit')} ${u.userName}`}>
              {t('users.edit')}
            </Button>
            {u.status === 'Active' ? (
              <Button size="sm" variant="ghost" onClick={() => onStatusAction(u, 'disable')} aria-label={`${t('users.disable')} ${u.userName}`}>
                {t('users.disable')}
              </Button>
            ) : (
              <Button size="sm" variant="ghost" onClick={() => onStatusAction(u, 'enable')} aria-label={`${t('users.enable')} ${u.userName}`}>
                {t('users.enable')}
              </Button>
            )}
            {u.source === 'Local' && (
              <Button size="sm" variant="ghost" onClick={() => onResetPassword(u)} aria-label={`${t('users.resetPassword')} ${u.userName}`}>
                {t('users.resetPassword')}
              </Button>
            )}
            {isLocked(u, now) && (
              <Button size="sm" variant="ghost" onClick={() => onStatusAction(u, 'unlock')} aria-label={`${t('users.unlock')} ${u.userName}`}>
                {t('users.unlock')}
              </Button>
            )}
          </Can>
          <Can permission={identityAdminPermissions.sessions.manage}>
            <Link className={styles.link} to={`/identity-admin/sessions?userId=${u.id}`} aria-label={`${t('users.sessions')} ${u.userName}`}>
              {t('users.sessions')}
            </Link>
          </Can>
        </div>
      ),
    },
  ];

  return <DataTable columns={columns} rows={users} getRowId={(u) => u.id} isLoading={isLoading} empty={empty} caption={t('users.title')} />;
}
