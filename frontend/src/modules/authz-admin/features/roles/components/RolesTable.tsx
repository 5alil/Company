import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import type { RoleDto } from '@shared/api/generated/authz/model';
import { usePermissions } from '@shared/auth/permissions';
import { Badge, Button, DataTable, type Column } from '@shared/ui';
import { authzAdminPermissions } from '../../../permissions';
import { serviceOf } from '../../../shared/lib/labels';
import { useServiceLabel } from '../../../shared/lib/useServiceLabel';
import styles from './RolesTable.module.scss';

export interface RolesTableProps {
  roles: readonly RoleDto[] | undefined;
  isLoading: boolean;
  empty: ReactNode;
  /** Edit for an ordinary role and a user with Roles.Manage; otherwise view. */
  onOpen: (role: RoleDto) => void;
  onShowUsers: (role: RoleDto) => void;
  onDelete: (role: RoleDto) => void;
}

/** Presentational: props in, events out. No API calls. */
export function RolesTable({ roles, isLoading, empty, onOpen, onShowUsers, onDelete }: RolesTableProps) {
  const { t } = useTranslation('authz-admin');
  const { has } = usePermissions();
  const serviceLabel = useServiceLabel();
  const canManage = has(authzAdminPermissions.roles.manage);

  const columns: Column<RoleDto>[] = [
    {
      key: 'name',
      header: t('roles.fields.name'),
      cell: (r) => (
        <div className={styles.role}>
          <span className={styles.name}>
            {r.name}
            {r.isSystem && <Badge tone="info">{t('common.system')}</Badge>}
          </span>
          {r.description && <span className={styles.description}>{r.description}</span>}
        </div>
      ),
    },
    {
      key: 'permissions',
      header: t('roles.fields.permissions'),
      cell: (r) => (
        <div className={styles.services}>
          <span>{t('roles.permissionCount', { count: r.permissions.length })}</span>
          {[...new Set(r.permissions.map(serviceOf))].sort().map((service) => (
            <Badge key={service}>{serviceLabel(service)}</Badge>
          ))}
        </div>
      ),
    },
    { key: 'users', header: t('roles.fields.users'), width: '7rem', cell: (r) => t('roles.userCount', { count: r.userCount }) },
    {
      key: 'actions',
      header: t('roles.actionsColumn'),
      align: 'end',
      cell: (r) => {
        const editable = canManage && !r.isSystem;
        return (
          <div className={styles.actions}>
            <Button size="sm" variant="ghost" onClick={() => onShowUsers(r)} aria-label={`${t('roles.showUsers')} ${r.name}`}>
              {t('roles.showUsers')}
            </Button>
            <Button
              size="sm"
              variant="ghost"
              onClick={() => onOpen(r)}
              aria-label={`${editable ? t('roles.edit') : t('roles.view')} ${r.name}`}
            >
              {editable ? t('roles.edit') : t('roles.view')}
            </Button>
            {editable && (
              <Button size="sm" variant="ghost" onClick={() => onDelete(r)} aria-label={`${t('roles.delete')} ${r.name}`}>
                {t('roles.delete')}
              </Button>
            )}
          </div>
        );
      },
    },
  ];

  return <DataTable columns={columns} rows={roles} getRowId={(r) => r.id} isLoading={isLoading} empty={empty} caption={t('roles.title')} />;
}
