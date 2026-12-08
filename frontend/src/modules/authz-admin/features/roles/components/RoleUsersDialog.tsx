import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import type { UserSummaryDto } from '@shared/api/generated/authz/model';
import { Badge, Button, DataTable, Dialog, EmptyState, type Column } from '@shared/ui';

export interface RoleUsersDialogProps {
  /** The role's name, or null when closed. */
  roleName: string | null;
  users: readonly UserSummaryDto[] | undefined;
  isLoading: boolean;
  /** Load failure, rendered instead of the list. */
  error?: ReactNode;
  onClose: () => void;
}

/** The users who hold a role. Presentational. */
export function RoleUsersDialog({ roleName, users, isLoading, error, onClose }: RoleUsersDialogProps) {
  const { t } = useTranslation('authz-admin');

  const columns: Column<UserSummaryDto>[] = [
    { key: 'name', header: t('userRoles.fields.user'), cell: (u) => u.displayName },
    { key: 'userName', header: t('userRoles.fields.userName'), cell: (u) => <bdi dir="ltr">{u.userName}</bdi> },
    {
      key: 'status',
      header: t('userRoles.fields.status'),
      cell: (u) => (
        <>
          <Badge tone={u.isActive ? 'success' : 'neutral'}>{u.isActive ? t('common.active') : t('common.disabled')}</Badge>{' '}
          {u.isExternal && <Badge tone="info">{t('common.sso')}</Badge>}
        </>
      ),
    },
  ];

  return (
    <Dialog
      open={roleName !== null}
      onClose={onClose}
      title={t('roles.usersTitle', { name: roleName ?? '' })}
      footer={<Button onClick={onClose}>{t('common:actions.close')}</Button>}
    >
      {error ?? (
        <DataTable
          columns={columns}
          rows={users}
          getRowId={(u) => u.id}
          isLoading={isLoading}
          skeletonRows={3}
          empty={<EmptyState title={t('roles.usersEmpty')} />}
        />
      )}
    </Dialog>
  );
}
