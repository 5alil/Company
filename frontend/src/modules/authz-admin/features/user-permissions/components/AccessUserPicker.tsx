import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import type { UserSummaryDto } from '@shared/api/generated/authz/model';
import { Button, DataTable, Input, type Column } from '@shared/ui';
import styles from './AccessUserPicker.module.scss';

export interface AccessUserPickerProps {
  search: string;
  onSearchChange: (value: string) => void;
  users: readonly UserSummaryDto[] | undefined;
  isLoading: boolean;
  empty: ReactNode;
  onPick: (user: UserSummaryDto) => void;
}

/** Search box + matching users, each with "Show permissions". Presentational. */
export function AccessUserPicker({ search, onSearchChange, users, isLoading, empty, onPick }: AccessUserPickerProps) {
  const { t } = useTranslation('authz-admin');

  const columns: Column<UserSummaryDto>[] = [
    { key: 'name', header: t('userRoles.fields.user'), cell: (u) => u.displayName },
    { key: 'userName', header: t('userRoles.fields.userName'), cell: (u) => <bdi dir="ltr">{u.userName}</bdi> },
    { key: 'roles', header: t('userRoles.fields.roles'), cell: (u) => u.roles.map((r) => r.name).join(', ') || t('common.noRole') },
    {
      key: 'pick',
      header: '',
      align: 'end',
      cell: (u) => (
        <Button size="sm" onClick={() => onPick(u)} aria-label={t('userPermissions.showFor', { name: u.displayName })}>
          {t('userPermissions.show')}
        </Button>
      ),
    },
  ];

  return (
    <section className={styles.picker}>
      <Input
        type="search"
        className={styles.search}
        value={search}
        placeholder={t('userPermissions.searchPlaceholder')}
        aria-label={t('userPermissions.searchLabel')}
        onChange={(event) => onSearchChange(event.target.value)}
      />
      <DataTable columns={columns} rows={users} getRowId={(u) => u.id} isLoading={isLoading} empty={empty} skeletonRows={3} />
    </section>
  );
}
