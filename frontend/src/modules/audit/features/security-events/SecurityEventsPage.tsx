import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useDebounce } from '@shared/hooks/useDebounce';
import { Button, EmptyState, LoadError, type SelectOption } from '@shared/ui';
import { UserFilter } from '../../shared/components/UserFilter';
import { toRange } from '../../shared/lib/dateRange';
import { useAuditLabels } from '../../shared/lib/useAuditLabels';
import { useUrlFilters } from '../../shared/lib/useUrlFilters';
import { useSecurityEventsQuery, useSecurityFacetsQuery, useSecurityUsersQuery } from './api/useSecurityEventsApi';
import { SecurityEventsFilters } from './components/SecurityEventsFilters';
import { SecurityEventsTable } from './components/SecurityEventsTable';
import styles from './SecurityEventsPage.module.scss';

const FILTER_KEYS = ['from', 'to', 'action', 'userId', 'userName'] as const;

/** The five security events from Identity, newest first. The user filter is the user the event is about. */
export function SecurityEventsPage() {
  const { t } = useTranslation('audit');
  const labels = useAuditLabels();
  const { values, update, clear, isFiltered } = useUrlFilters(FILTER_KEYS);
  const [userSearch, setUserSearch] = useState('');
  const debouncedUserSearch = useDebounce(userSearch.trim(), 300);

  const eventsQuery = useSecurityEventsQuery({
    action: values.action || undefined,
    entityId: values.userId || undefined,
    ...toRange(values.from, values.to),
  });
  const facetsQuery = useSecurityFacetsQuery();
  const usersQuery = useSecurityUsersQuery(debouncedUserSearch);

  const eventOptions: SelectOption[] = (facetsQuery.data?.actions ?? [])
    .filter((a) => a.category === 'Security')
    .map((a) => ({ value: a.action, label: labels.action(a.action) }));
  const events = useMemo(() => eventsQuery.data?.pages.flatMap((page) => page.items), [eventsQuery.data]);

  return (
    <div className={styles.page}>
      <header>
        <h1>{t('security.title')}</h1>
        <p className={styles.subtitle}>{t('security.subtitle')}</p>
      </header>

      <SecurityEventsFilters
        values={values}
        eventOptions={eventOptions}
        canClear={isFiltered}
        onChange={update}
        onClear={() => {
          setUserSearch('');
          clear();
        }}
        userFilter={
          <UserFilter
            selected={values.userId ? { id: values.userId, name: values.userName || values.userId } : null}
            search={userSearch}
            onSearchChange={setUserSearch}
            users={debouncedUserSearch ? usersQuery.data : undefined}
            isLoading={usersQuery.isFetching}
            onSelect={(user) => {
              setUserSearch('');
              update({ userId: user.id, userName: user.userName });
            }}
            onClear={() => update({ userId: '', userName: '' })}
          />
        }
      />

      {eventsQuery.isError ? (
        <LoadError error={eventsQuery.error} title={t('security.loadFailed')} onRetry={() => void eventsQuery.refetch()} />
      ) : (
        <>
          <SecurityEventsTable events={events} isLoading={eventsQuery.isPending} empty={<EmptyState title={t('security.empty')} />} />
          {eventsQuery.hasNextPage && (
            <div className={styles.more}>
              <Button isLoading={eventsQuery.isFetchingNextPage} onClick={() => void eventsQuery.fetchNextPage()}>
                {t('log.loadMore')}
              </Button>
            </div>
          )}
        </>
      )}
    </div>
  );
}
