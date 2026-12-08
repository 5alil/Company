import { useTranslation } from 'react-i18next';
import { Link, useParams } from 'react-router';
import { Alert, EmptyState, LoadError, Skeleton } from '@shared/ui';
import { useAuditLabels } from '../../shared/lib/useAuditLabels';
import { HISTORY_LIMIT, useEntityHistoryQuery } from './api/useEntityHistoryQuery';
import { HistoryTimeline } from './components/HistoryTimeline';
import styles from './EntityHistoryPage.module.scss';

/**
 * `/audit/history/:service/:entityType/:entityId`: every recorded step of one record, oldest first. Business screens
 * (Customers, Warehouses) link here; the record may already be deleted, its history stays.
 */
export function EntityHistoryPage() {
  const { t } = useTranslation('audit');
  const labels = useAuditLabels();
  const { service = '', entityType = '', entityId = '' } = useParams();
  const historyQuery = useEntityHistoryQuery(service, entityType, entityId);

  const records = historyQuery.data;
  // The newest label names the record (a renamed customer shows its current name).
  const label = records?.findLast((r) => r.entityLabel)?.entityLabel ?? '';
  const logLink = `/audit/log?${new URLSearchParams({ service, entityType, entityId }).toString()}`;

  return (
    <div className={styles.page}>
      <header className={styles.header}>
        <div>
          <h1>
            {t('history.heading', { type: labels.entityType(entityType) })}
            {label && (
              <>
                {' '}
                <bdi>{label}</bdi>
              </>
            )}
          </h1>
          <p className={styles.subtitle}>
            <bdi>{t('history.subtitle', { service: labels.service(service), id: entityId })}</bdi>
          </p>
        </div>
        <Link className={styles.link} to={logLink}>
          {t('history.showInLog')}
        </Link>
      </header>

      {historyQuery.isError ? (
        <LoadError error={historyQuery.error} title={t('history.loadFailed')} onRetry={() => void historyQuery.refetch()} />
      ) : historyQuery.isPending ? (
        <div className={styles.loading} aria-busy>
          <Skeleton />
          <Skeleton />
          <Skeleton />
        </div>
      ) : records && records.length === 0 ? (
        <EmptyState title={t('history.empty')} />
      ) : (
        <>
          <p className={styles.subtitle}>{t('history.oldestFirst')}</p>
          {records && records.length >= HISTORY_LIMIT && <Alert tone="info" title={t('history.limit', { count: HISTORY_LIMIT })} />}
          {records && <HistoryTimeline records={records} />}
        </>
      )}
    </div>
  );
}
