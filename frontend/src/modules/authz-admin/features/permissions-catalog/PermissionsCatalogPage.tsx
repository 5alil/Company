import { useTranslation } from 'react-i18next';
import { EmptyState, LoadError, Skeleton } from '@shared/ui';
import { useCatalogQuery } from './api/useCatalogQuery';
import { ServiceCatalog } from './components/ServiceCatalog';
import styles from './PermissionsCatalogPage.module.scss';

/** Read-only: every service and the permissions it declares, deprecated ones marked, last manifest time per service. */
export function PermissionsCatalogPage() {
  const { t } = useTranslation('authz-admin');
  const catalogQuery = useCatalogQuery();

  return (
    <div className={styles.page}>
      <header>
        <h1>{t('catalog.title')}</h1>
        <p className={styles.subtitle}>{t('catalog.subtitle')}</p>
      </header>

      {catalogQuery.isError ? (
        <LoadError error={catalogQuery.error} title={t('catalog.loadFailed')} onRetry={() => void catalogQuery.refetch()} />
      ) : catalogQuery.isPending ? (
        <Skeleton />
      ) : catalogQuery.data.length === 0 ? (
        <EmptyState title={t('catalog.empty')} />
      ) : (
        catalogQuery.data.map((service) => <ServiceCatalog key={service.service} service={service} />)
      )}
    </div>
  );
}
