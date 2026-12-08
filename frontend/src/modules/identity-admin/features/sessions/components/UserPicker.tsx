import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import type { UserDto } from '@shared/api/generated/identity/model';
import { Button, DataTable, Input, type Column } from '@shared/ui';
import styles from './UserPicker.module.scss';

export interface UserPickerProps {
  search: string;
  onSearchChange: (value: string) => void;
  users: readonly UserDto[] | undefined;
  isLoading: boolean;
  empty: ReactNode;
  onPick: (user: UserDto) => void;
}

/** Search box + matching users, each with "Show sessions". Presentational. */
export function UserPicker({ search, onSearchChange, users, isLoading, empty, onPick }: UserPickerProps) {
  const { t } = useTranslation('identity-admin');

  const columns: Column<UserDto>[] = [
    { key: 'name', header: t('users.fields.displayName'), cell: (u) => u.displayName },
    { key: 'userName', header: t('users.fields.userName'), cell: (u) => <bdi dir="ltr">{u.userName}</bdi> },
    { key: 'email', header: t('users.fields.email'), cell: (u) => <bdi dir="ltr">{u.email}</bdi> },
    {
      key: 'pick',
      header: '',
      align: 'end',
      cell: (u) => (
        <Button size="sm" onClick={() => onPick(u)} aria-label={t('sessions.showFor', { name: u.displayName })}>
          {t('sessions.show')}
        </Button>
      ),
    },
  ];

  return (
    <section className={styles.picker}>
      <h2 className={styles.title}>{t('sessions.pickUser')}</h2>
      <Input
        type="search"
        className={styles.search}
        value={search}
        placeholder={t('sessions.searchPlaceholder')}
        aria-label={t('sessions.searchLabel')}
        onChange={(event) => onSearchChange(event.target.value)}
      />
      <DataTable columns={columns} rows={users} getRowId={(u) => u.id} isLoading={isLoading} empty={empty} skeletonRows={3} />
    </section>
  );
}
