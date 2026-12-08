import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import type { AuditRecordDto } from '@shared/api/generated/audit/model';
import { useDebounce } from '@shared/hooks/useDebounce';
import { Alert, Button, EmptyState, LoadError, type SelectOption } from '@shared/ui';
import { UserFilter } from '../../shared/components/UserFilter';
import { toRange } from '../../shared/lib/dateRange';
import { useAuditLabels } from '../../shared/lib/useAuditLabels';
import { useUrlFilters } from '../../shared/lib/useUrlFilters';
import { useAuditFacetsQuery, useAuditRecordsQuery, useAuditUsersQuery } from './api/useAuditLogApi';
import { AuditLogFilters } from './components/AuditLogFilters';
import { AuditRecordsTable } from './components/AuditRecordsTable';
import { RecordDetailsDialog } from './components/RecordDetailsDialog';
import styles from './AuditLogPage.module.scss';

const FILTER_KEYS = ['from', 'to', 'service', 'entityType', 'entityId', 'action', 'actorId', 'actorName', 'text', 'correlationId'] as const;

/**
 * Data changes of every service, newest first, with filters kept in the URL. `?correlationId=` shows everything done
 * in one request and `?service=&entityType=&entityId=` the changes of one record (links from the details panel).
 */
export function AuditLogPage() {
  const { t } = useTranslation('audit');
  const labels = useAuditLabels();
  const { values, update, clear, isFiltered } = useUrlFilters(FILTER_KEYS);
  const [userSearch, setUserSearch] = useState('');
  const [opened, setOpened] = useState<AuditRecordDto | null>(null);
  const text = useDebounce(values.text.trim(), 300);
  const debouncedUserSearch = useDebounce(userSearch.trim(), 300);

  const recordsQuery = useAuditRecordsQuery({
    category: 'DataChange',
    service: values.service || undefined,
    entityType: values.entityType || undefined,
    entityId: values.entityId || undefined,
    action: values.action || undefined,
    actorId: values.actorId || undefined,
    correlationId: values.correlationId || undefined,
    text: text || undefined,
    ...toRange(values.from, values.to),
  });
  const facetsQuery = useAuditFacetsQuery();
  const usersQuery = useAuditUsersQuery(debouncedUserSearch);

  const facets = facetsQuery.data;
  const serviceOptions: SelectOption[] = (facets?.services ?? []).map((s) => ({ value: s.service, label: labels.service(s.service) }));
  // Record types of the chosen service, or of every service.
  const entityTypeOptions: SelectOption[] = [
    ...new Set((facets?.services ?? []).filter((s) => !values.service || s.service === values.service).flatMap((s) => s.entityTypes)),
  ]
    .sort()
    .map((type) => ({ value: type, label: labels.entityType(type) }));
  const actionOptions: SelectOption[] = (facets?.actions ?? [])
    .filter((a) => a.category === 'DataChange')
    .map((a) => ({ value: a.action, label: labels.action(a.action) }));

  const records = useMemo(() => recordsQuery.data?.pages.flatMap((page) => page.items), [recordsQuery.data]);
  const scoped = values.correlationId || values.entityId;

  return (
    <div className={styles.page}>
      <header>
        <h1>{t('log.title')}</h1>
        <p className={styles.subtitle}>{t('log.subtitle')}</p>
      </header>

      {scoped && (
        <Alert
          tone="info"
          title={values.correlationId ? t('log.sameRequestTitle') : t('log.entityTitle')}
          action={<Button onClick={() => update({ correlationId: '', entityId: '' })}>{t('log.showAll')}</Button>}
        >
          {values.correlationId ? t('details.correlationId') : t('details.record')}:{' '}
          <bdi dir="ltr" className={styles.code}>
            {values.correlationId || `${values.service}/${values.entityType}/${values.entityId}`}
          </bdi>
        </Alert>
      )}

      <AuditLogFilters
        values={values}
        // The API searches the last 7 days only when neither dates nor a request id are given.
        showDefaultRange={!values.from && !values.to && !values.correlationId}
        serviceOptions={serviceOptions}
        entityTypeOptions={entityTypeOptions}
        actionOptions={actionOptions}
        canClear={isFiltered}
        onChange={update}
        onClear={() => {
          setUserSearch('');
          clear();
        }}
        userFilter={
          <UserFilter
            selected={values.actorId ? { id: values.actorId, name: values.actorName || values.actorId } : null}
            search={userSearch}
            onSearchChange={setUserSearch}
            users={debouncedUserSearch ? usersQuery.data : undefined}
            isLoading={usersQuery.isFetching}
            onSelect={(user) => {
              setUserSearch('');
              update({ actorId: user.id, actorName: user.displayName });
            }}
            onClear={() => update({ actorId: '', actorName: '' })}
          />
        }
      />

      {recordsQuery.isError ? (
        <LoadError error={recordsQuery.error} title={t('log.loadFailed')} onRetry={() => void recordsQuery.refetch()} />
      ) : (
        <>
          <AuditRecordsTable records={records} isLoading={recordsQuery.isPending} empty={<EmptyState title={t('log.empty')} />} onOpen={setOpened} />
          {recordsQuery.hasNextPage && (
            <div className={styles.more}>
              <Button isLoading={recordsQuery.isFetchingNextPage} onClick={() => void recordsQuery.fetchNextPage()}>
                {t('log.loadMore')}
              </Button>
            </div>
          )}
        </>
      )}

      <RecordDetailsDialog record={opened} onClose={() => setOpened(null)} />
    </div>
  );
}
