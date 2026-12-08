import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import type { UserSummaryDto } from '@shared/api/generated/authz/model';
import { usePermissions } from '@shared/auth/permissions';
import { Badge, Button, DataTable, type Column } from '@shared/ui';
import { authzAdminPermissions } from '../../../permissions';
import styles from './AccessUsersTable.module.scss';

export interface AccessUsersTableProps {
  users: readonly UserSummaryDto[] | undefined;
  isLoading: boolean;
  empty: ReactNode;
  onManage: (user: UserSummaryDto) => void;
}

/** Users with their roles. Presentational: props in, events out. */
export function AccessUsersTable({ users, isLoading, empty, onManage }: AccessUsersTableProps) {
  const { t } = useTranslation('authz-admin');
  const { has } = usePermissions();
  const p = authzAdminPermissions;

  const columns: Column<UserSummaryDto>[] = [
    {
      key: 'user',
      header: t('userRoles.fields.user'),
      cell: (u) => (
        <div className={styles.user}>
          <span className={styles.name}>{u.displayName}</span>
          <bdi dir="ltr" className={styles.userName}>
            {u.userName}
          </bdi>
        </div>
      ),
    },
    { key: 'email', header: t('userRoles.fields.email'), cell: (u) => <bdi dir="ltr">{u.email}</bdi> },
    {
      key: 'status',
      header: t('userRoles.fields.status'),
      cell: (u) => (
        <div className={styles.badges}>
          <Badge tone={u.isActive ? 'success' : 'neutral'}>{u.isActive ? t('common.active') : t('common.disabled')}</Badge>
          <Badge tone={u.isExternal ? 'info' : 'neutral'}>{u.isExternal ? t('common.sso') : t('common.local')}</Badge>
        </div>
      ),
    },
    {
      key: 'roles',
      header: t('userRoles.fields.roles'),
      cell: (u) =>
        u.roles.length === 0 ? (
          <Badge tone="warning">{t('common.noRole')}</Badge>
        ) : (
          <div className={styles.badges}>
            {u.roles.map((r) => (
              <Badge key={r.id} tone="info">
                {r.name}
              </Badge>
            ))}
          </div>
        ),
    },
    {
      key: 'actions',
      header: t('userRoles.actionsColumn'),
      align: 'end',
      cell: (u) => (
        <div className={styles.actions}>
          {has(p.userRoles.manage) && (
            <Button size="sm" variant="ghost" onClick={() => onManage(u)} aria-label={t('userRoles.manageLabel', { name: u.displayName })}>
              {t('userRoles.manage')}
            </Button>
          )}
          {(has(p.roles.view) || has(p.userRoles.manage)) && (
            <Link className={styles.link} to={`/authz-admin/user-permissions?userId=${u.id}`} aria-label={`${t('userRoles.permissions')} ${u.userName}`}>
              {t('userRoles.permissions')}
            </Link>
          )}
        </div>
      ),
    },
  ];

  return <DataTable columns={columns} rows={users} getRowId={(u) => u.id} isLoading={isLoading} empty={empty} caption={t('userRoles.title')} />;
}
