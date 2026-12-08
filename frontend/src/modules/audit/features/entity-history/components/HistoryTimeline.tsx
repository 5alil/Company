import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import type { AuditRecordDto } from '@shared/api/generated/audit/model';
import { formatDateTime } from '@shared/lib/format';
import { ActionBadge } from '../../../shared/components/ActionBadge';
import { ChangesTable } from '../../../shared/components/ChangesTable';
import { sameRequestPath } from '../../../shared/lib/links';
import { useAuditLabels } from '../../../shared/lib/useAuditLabels';
import styles from './HistoryTimeline.module.scss';

export interface HistoryTimelineProps {
  records: readonly AuditRecordDto[];
}

/** The life of one record, oldest step first: what happened, when, by whom, and what changed. Presentational. */
export function HistoryTimeline({ records }: HistoryTimelineProps) {
  const { t, i18n } = useTranslation('audit');
  const labels = useAuditLabels();

  return (
    <ol className={styles.timeline}>
      {records.map((record) => {
        const details = Object.entries(record.details).filter(([, value]) => value !== null && value !== '');
        return (
          <li key={record.id} className={styles.step}>
            <article className={styles.card} aria-label={`${labels.action(record.action)} ${formatDateTime(record.occurredAtUtc, i18n.language)}`}>
              <header className={styles.header}>
                <ActionBadge action={record.action} />
                <time dateTime={record.occurredAtUtc} className={styles.time}>
                  {formatDateTime(record.occurredAtUtc, i18n.language)}
                </time>
                <span className={styles.actor}>
                  {t('history.by', { name: labels.actor(record.actor) })}
                </span>
                {record.correlationId && record.category === 'DataChange' && (
                  <Link className={styles.link} to={sameRequestPath(record.correlationId)}>
                    {t('history.sameRequest')}
                  </Link>
                )}
              </header>
              {record.category === 'DataChange' ? (
                <ChangesTable changes={record.changes} caption={t('changes.title')} />
              ) : (
                details.length > 0 && (
                  <dl className={styles.details}>
                    {details.map(([key, value]) => (
                      <div key={key}>
                        <dt>{key}</dt>
                        <dd>
                          <bdi dir="auto">{key === 'reason' && value ? labels.reason(value) : value}</bdi>
                        </dd>
                      </div>
                    ))}
                  </dl>
                )
              )}
            </article>
          </li>
        );
      })}
    </ol>
  );
}
