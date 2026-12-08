import { Badge, type BadgeTone } from '@shared/ui';
import { useAuditLabels } from '../lib/useAuditLabels';

const tones: Record<string, BadgeTone> = {
  Created: 'success',
  Updated: 'info',
  Deleted: 'danger',
  SignInSucceeded: 'success',
  SignInFailed: 'danger',
  UserLockedOut: 'warning',
  PasswordChanged: 'info',
  SessionRevoked: 'neutral',
};

/** What happened, translated and coloured: a data change (`Created`, ...) or a security event (`SignInFailed`, ...). */
export function ActionBadge({ action }: { action: string }) {
  const labels = useAuditLabels();
  return <Badge tone={tones[action] ?? 'neutral'}>{labels.action(action)}</Badge>;
}
