import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useSearchParams } from 'react-router';
import { usePermissions } from '@shared/auth/permissions';
import { useDebounce } from '@shared/hooks/useDebounce';
import { Alert, Badge, Button, EmptyState, LoadError, Skeleton } from '@shared/ui';
import { authzAdminPermissions } from '../../permissions';
import { useCatalogQuery } from '../permissions-catalog';
import { useAccessUsersQuery, useUserAccessQuery } from '../user-roles';
import { AccessUserPicker } from './components/AccessUserPicker';
import { EffectivePermissions } from './components/EffectivePermissions';
import styles from './UserPermissionsPage.module.scss';

/**
 * Read-only: a user's effective permissions (`?userId=`), per service, with the roles that grant each one. There are
 * no direct user permissions (decision D8), so nothing here is editable: access changes through roles.
 */
export function UserPermissionsPage() {
  const { t } = useTranslation('authz-admin');
  const { hasAny } = usePermissions();
  const [searchParams, setSearchParams] = useSearchParams();
  const userId = searchParams.get('userId');
  const [search, setSearch] = useState('');
  const debouncedSearch = useDebounce(search.trim(), 300);

  const usersQuery = useAccessUsersQuery({ search: debouncedSearch || undefined, page: 1, pageSize: 10 }, { enabled: userId === null });
  const accessQuery = useUserAccessQuery(userId);
  // Names come from the catalog when the user may read it; otherwise the codes are shown alone.
  const catalogQuery = useCatalogQuery({ enabled: hasAny([authzAdminPermissions.catalog.view, authzAdminPermissions.roles.manage]) });
  const access = accessQuery.data;

  return (
    <div className={styles.page}>
      <header>
        <h1>{t('userPermissions.title')}</h1>
        <p className={styles.subtitle}>{t('userPermissions.subtitle')}</p>
      </header>

      {userId === null ? (
        usersQuery.isError ? (
          <LoadError error={usersQuery.error} title={t('userPermissions.usersLoadFailed')} onRetry={() => void usersQuery.refetch()} />
        ) : (
          <AccessUserPicker
            search={search}
            onSearchChange={setSearch}
            users={usersQuery.data?.items}
            isLoading={usersQuery.isPending}
            empty={<EmptyState title={t('userPermissions.noUsers')} />}
            onPick={(user) => setSearchParams({ userId: user.id })}
          />
        )
      ) : accessQuery.isError ? (
        <LoadError error={accessQuery.error} title={t('userPermissions.loadFailed')} onRetry={() => void accessQuery.refetch()} />
      ) : !access ? (
        <Skeleton />
      ) : (
        <section className={styles.user} aria-label={access.displayName}>
          <div className={styles.userHeader}>
            <h2 className={styles.userTitle}>
              {access.displayName}{' '}
              <bdi dir="ltr" className={styles.userName}>
                {access.userName}
              </bdi>
            </h2>
            <Button onClick={() => setSearchParams({})}>{t('userPermissions.changeUser')}</Button>
          </div>
          <div className={styles.roles}>
            <span className={styles.label}>{t('userPermissions.roles')}</span>
            {access.roles.length === 0 ? (
              <Badge tone="warning">{t('userPermissions.noRoles')}</Badge>
            ) : (
              access.roles.map((r) => (
                <Badge key={r.id} tone="info">
                  {r.name}
                </Badge>
              ))
            )}
          </div>
          {!access.isActive && <Alert tone="warning" title={t('userPermissions.disabledNote')} />}
          <EffectivePermissions permissions={access.effectivePermissions} catalog={catalogQuery.data} />
        </section>
      )}
    </div>
  );
}
