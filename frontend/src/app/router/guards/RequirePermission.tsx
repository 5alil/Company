import type { ReactNode } from 'react';
import { Outlet } from 'react-router';
import { usePermissions, type Permission } from '@shared/auth/permissions';
import { ForbiddenPage } from '../../errors/ForbiddenPage';

/** Shows Forbidden when the user lacks the permission. Added by the router from a route's `handle.permission`. */
export function RequirePermission({ permission, children }: { permission: Permission; children?: ReactNode }) {
  const { has } = usePermissions();
  if (!has(permission)) return <ForbiddenPage />;
  return children ?? <Outlet />;
}
