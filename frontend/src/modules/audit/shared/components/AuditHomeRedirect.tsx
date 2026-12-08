import { Navigate } from 'react-router';
import { usePermissions, type Permission } from '@shared/auth/permissions';

export interface AuditHomeRedirectProps {
  /** Screens in order of preference, each with the permission that opens it. */
  screens: readonly { path: string; permission: Permission }[];
}

/** `/audit` opens the first audit screen the user may see (the audit log, or only the security events). */
export function AuditHomeRedirect({ screens }: AuditHomeRedirectProps) {
  const { has } = usePermissions();
  const target = screens.find((screen) => has(screen.permission)) ?? screens[0];
  return <Navigate to={target?.path ?? '/'} replace />;
}
