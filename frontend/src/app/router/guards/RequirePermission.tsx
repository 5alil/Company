import type { ReactNode } from 'react';
import { Outlet } from 'react-router';
import { usePermissions, type AnyOfPermissions } from '@shared/auth/permissions';
import { ForbiddenPage } from '../../errors/ForbiddenPage';

/** Shows Forbidden when the user has none of the permissions. Added by the router from a route's `handle.permission`. */
export function RequirePermission({ permission, children }: { permission: AnyOfPermissions; children?: ReactNode }) {
  const { allows } = usePermissions();
  if (!allows(permission)) return <ForbiddenPage />;
  return children ?? <Outlet />;
}
