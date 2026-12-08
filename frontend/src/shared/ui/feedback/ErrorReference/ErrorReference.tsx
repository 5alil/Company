import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Button } from '../../primitives/Button';
import { errorReference } from './reference';
import styles from './ErrorReference.module.scss';

export interface ErrorReferenceProps {
  error: unknown;
}

/** "Reference number: 7K3Q-9XMA" with a copy button and a hint. Renders nothing when the error has no reference. */
export function ErrorReference({ error }: ErrorReferenceProps) {
  const { t } = useTranslation();
  const reference = errorReference(error);
  const [copied, setCopied] = useState(false);

  useEffect(() => {
    if (!copied) return;
    const timer = setTimeout(() => setCopied(false), 2000);
    return () => clearTimeout(timer);
  }, [copied]);

  if (!reference) return null;

  const copy = async () => {
    try {
      await navigator.clipboard.writeText(reference);
      setCopied(true);
    } catch {
      // Clipboard refused (permissions, insecure origin): the reference stays on screen and can be selected.
    }
  };

  return (
    <div className={styles.reference}>
      <p className={styles.line}>
        <span>{t('errors.reference')}:</span>
        {/* Always left to right: in Arabic text "7K3Q-9XMA" would otherwise be shown as "9XMA-7K3Q". */}
        <bdi dir="ltr" className={styles.id}>
          {reference}
        </bdi>
        <Button size="sm" aria-label={t('errors.copyReference')} onClick={() => void copy()}>
          <span aria-live="polite">{copied ? t('actions.copied') : t('actions.copy')}</span>
        </Button>
      </p>
      <p className={styles.hint}>{t('errors.referenceHint')}</p>
    </div>
  );
}
