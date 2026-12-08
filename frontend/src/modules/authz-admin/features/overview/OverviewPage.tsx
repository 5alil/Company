import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import type { OverviewServiceDto } from '@shared/api/generated/authz/model';
import { usePermissions } from '@shared/auth/permissions';
import { formatDateTime } from '@shared/lib/format';
import { Alert, Badge, DataTable, LoadError, Skeleton, type Column } from '@shared/ui';
import { authzAdminPermissions as p } from '../../permissions';
import { useServiceLabel } from '../../shared/lib/useServiceLabel';
import { useOverviewQuery } from './api/useOverviewQuery';
import { StatCard } from './components/StatCard';
import styles from './OverviewPage.module.scss';

/** Owned by the Identity admin screens; only used to link there. */
const USERS_VIEW = ['Identity.Users.View', 'Identity.Users.Manage'];

/** Admin home: users, roles, services; users waiting for a role; services whose manifest has not arrived. */
export function OverviewPage() {
  const { t, i18n } = useTranslation('authz-admin');
  const { has, hasAny } = usePermissions();
  const serviceLabel = useServiceLabel();
  const overviewQuery = useOverviewQuery();
  const data = overviewQuery.data;
  const canAssign = has(p.userRoles.manage);

  const columns: Column<OverviewServiceDto>[] = [
    { key: 'service', header: t('overview.fields.service'), cell: (s) => serviceLabel(s.service) },
    { key: 'permissions', header: t('overview.fields.permissions'), cell: (s) => s.permissionCount },
    { key: 'deprecated', header: t('overview.fields.deprecated'), cell: (s) => (s.deprecatedCount > 0 ? <Badge tone="warning">{s.deprecatedCount}</Badge> : 0) },
    { key: 'lastManifest', header: t('overview.fields.lastManifest'), cell: (s) => formatDateTime(s.lastManifestReceivedAtUtc, i18n.language) },
  ];

  return (
    <div className={styles.page}>
      <header>
        <h1>{t('overview.title')}</h1>
        <p className={styles.subtitle}>{t('overview.subtitle')}</p>
      </header>

      {overviewQuery.isError ? (
        <LoadError error={overviewQuery.error} title={t('overview.loadFailed')} onRetry={() => void overviewQuery.refetch()} />
      ) : !data ? (
        <Skeleton height="6rem" />
      ) : (
        <>
          <div className={styles.stats}>
            <StatCard label={t('overview.users')} value={data.userCount} to={hasAny(USERS_VIEW) ? '/identity-admin/users' : undefined} />
            <StatCard label={t('overview.roles')} value={data.roleCount} to={has(p.roles.view) ? '/authz-admin/roles' : undefined} />
            <StatCard label={t('overview.services')} value={data.serviceCount} to="/authz-admin/permissions-catalog" />
            <StatCard
              label={t('overview.usersWithoutRole')}
              value={data.usersWithoutRoleCount}
              tone={data.usersWithoutRoleCount > 0 ? 'warning' : 'neutral'}
              to={canAssign ? '/authz-admin/user-roles?withoutRoles=true' : undefined}
            />
          </div>

          {data.missingServices.length > 0 ? (
            <Alert tone="warning" title={t('overview.missingTitle', { services: data.missingServices.map(serviceLabel).join(i18n.language.startsWith('ar') ? '، ' : ', ') })}>
              {t('overview.missingBody')}
            </Alert>
          ) : (
            <Alert tone="success" title={t('overview.allReceived')} />
          )}

          <section className={styles.section} aria-labelledby="overview-waiting">
            <h2 id="overview-waiting" className={styles.title}>
              {t('overview.waitingTitle')}
            </h2>
            {data.usersWithoutRoleCount === 0 ? (
              <p className={styles.muted}>{t('overview.waitingNone')}</p>
            ) : (
              <>
                <p className={styles.muted}>{t('overview.waitingBody')}</p>
                <ul role="list" className={styles.waiting}>
                  {data.usersWithoutRole.map((u) => (
                    <li key={u.id} className={styles.user}>
                      <span className={styles.name}>{u.displayName}</span>
                      <bdi dir="ltr" className={styles.userName}>
                        {u.userName}
                      </bdi>
                      {u.isExternal && <Badge tone="info">{t('common.sso')}</Badge>}
                      {!u.isActive && <Badge>{t('common.disabled')}</Badge>}
                    </li>
                  ))}
                </ul>
                {data.usersWithoutRoleCount > data.usersWithoutRole.length && (
                  <p className={styles.muted}>{t('overview.waitingMore', { count: data.usersWithoutRoleCount - data.usersWithoutRole.length })}</p>
                )}
                {canAssign && (
                  <Link className={styles.link} to="/authz-admin/user-roles?withoutRoles=true">
                    {t('overview.assignRoles')}
                  </Link>
                )}
              </>
            )}
          </section>

          <section className={styles.section} aria-labelledby="overview-services">
            <h2 id="overview-services" className={styles.title}>
              {t('overview.servicesTitle')}
            </h2>
            <DataTable columns={columns} rows={data.services} getRowId={(s) => s.service} caption={t('overview.servicesTitle')} />
          </section>
        </>
      )}
    </div>
  );
}
