import { useTranslation } from 'react-i18next';
import type { CatalogServiceDto, PermissionDto } from '@shared/api/generated/authz/model';
import { formatDate, formatDateTime } from '@shared/lib/format';
import { Badge, DataTable, type Column } from '@shared/ui';
import { permissionDescription, permissionName } from '../../../shared/lib/labels';
import { useServiceLabel } from '../../../shared/lib/useServiceLabel';
import styles from './ServiceCatalog.module.scss';

/** One service of the catalog: its manifest and its permissions. Presentational. */
export function ServiceCatalog({ service }: { service: CatalogServiceDto }) {
  const { t, i18n } = useTranslation('authz-admin');
  const serviceLabel = useServiceLabel();
  const headingId = `catalog-${service.service}`;

  const columns: Column<PermissionDto>[] = [
    { key: 'code', header: t('catalog.fields.code'), width: '18rem', cell: (p) => <bdi dir="ltr" className={styles.code}>{p.code}</bdi> },
    { key: 'name', header: t('catalog.fields.name'), cell: (p) => permissionName(p, i18n.language) },
    { key: 'description', header: t('catalog.fields.description'), cell: (p) => permissionDescription(p, i18n.language) },
    {
      key: 'status',
      header: t('catalog.fields.status'),
      cell: (p) =>
        p.isDeprecated ? (
          <Badge tone="warning">
            {p.deprecatedAtUtc ? t('catalog.deprecatedSince', { date: formatDate(p.deprecatedAtUtc, i18n.language) }) : t('common.deprecated')}
          </Badge>
        ) : (
          <Badge tone="success">{t('common.active')}</Badge>
        ),
    },
  ];

  return (
    <section className={styles.service} aria-labelledby={headingId}>
      <header className={styles.header}>
        <h2 id={headingId} className={styles.title}>
          {serviceLabel(service.service)}
        </h2>
        <p className={styles.meta}>
          <span>{t('catalog.permissionCount', { count: service.permissions.length })}</span>
          <span>{t('catalog.lastManifest', { time: formatDateTime(service.lastManifestReceivedAtUtc, i18n.language) })}</span>
          <bdi dir="ltr" className={styles.version}>
            {t('catalog.version', { version: service.manifestVersion.slice(0, 12) })}
          </bdi>
        </p>
      </header>
      <DataTable columns={columns} rows={service.permissions} getRowId={(p) => p.code} caption={serviceLabel(service.service)} />
    </section>
  );
}
