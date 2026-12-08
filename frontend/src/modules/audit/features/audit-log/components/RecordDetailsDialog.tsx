import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import type { AuditRecordDto } from '@shared/api/generated/audit/model';
import { formatDateTime } from '@shared/lib/format';
import { Button, Dialog } from '@shared/ui';
import { ActionBadge } from '../../../shared/components/ActionBadge';
import { ChangesTable } from '../../../shared/components/ChangesTable';
import { historyPath, sameRequestPath } from '../../../shared/lib/links';
import { useAuditLabels } from '../../../shared/lib/useAuditLabels';
import styles from './RecordDetailsDialog.module.scss';

export interface RecordDetailsDialogProps {
  record: AuditRecordDto | null;
  onClose: () => void;
}

/**
 * One data change: who, when, which record, Property / Old / New, and links to everything done in the same request and
 * to the record's whole history. Presentational.
 */
export function RecordDetailsDialog({ record, onClose }: RecordDetailsDialogProps) {
  const { t, i18n } = useTranslation('audit');
  const labels = useAuditLabels();

  const name = record ? (record.entityLabel ?? record.entityId ?? '') : '';

  return (
    <Dialog
      open={record !== null}
      onClose={onClose}
      size="wide"
      title={record ? t('log.detailsOf', { record: name }) : ''}
      footer={<Button onClick={onClose}>{t('details.close')}</Button>}
    >
      {record && (
        <div className={styles.details}>
          <dl className={styles.facts}>
            <div>
              <dt>{t('details.time')}</dt>
              <dd>
                <time dateTime={record.occurredAtUtc}>{formatDateTime(record.occurredAtUtc, i18n.language)}</time>
              </dd>
            </div>
            <div>
              <dt>{t('details.user')}</dt>
              <dd>
                <bdi>{labels.actor(record.actor)}</bdi>
              </dd>
            </div>
            <div>
              <dt>{t('details.action')}</dt>
              <dd>
                <ActionBadge action={record.action} />
              </dd>
            </div>
            <div>
              <dt>{t('details.service')}</dt>
              <dd>{labels.service(record.service)}</dd>
            </div>
            <div>
              <dt>{t('details.record')}</dt>
              <dd>
                {labels.entityType(record.entityType)} <bdi className={styles.strong}>{record.entityLabel}</bdi>
              </dd>
            </div>
            {record.entityId && (
              <div>
                <dt>{t('details.recordId')}</dt>
                <dd>
                  <bdi dir="ltr" className={styles.code}>
                    {record.entityId}
                  </bdi>
                </dd>
              </div>
            )}
            {record.correlationId && (
              <div>
                <dt>{t('details.correlationId')}</dt>
                <dd>
                  <bdi dir="ltr" className={styles.code}>
                    {record.correlationId}
                  </bdi>
                </dd>
              </div>
            )}
          </dl>

          <div className={styles.links}>
            {record.correlationId && (
              <Link className={styles.link} to={sameRequestPath(record.correlationId)} onClick={onClose}>
                {t('details.sameRequest')}
              </Link>
            )}
            {record.entityId && (
              <Link className={styles.link} to={historyPath(record.service, record.entityType, record.entityId)}>
                {t('details.history')}
              </Link>
            )}
          </div>

          <ChangesTable changes={record.changes} caption={t('changes.title')} />
        </div>
      )}
    </Dialog>
  );
}
