import { createContext, use, type ReactNode } from 'react';

/**
 * Permission checks for show/hide only. The backend is the real authority: hiding a button
 * is UX, not security.
 *
 * Lives in shared (not app/auth) because features need <Can> and modules may not import app.
 * app/providers/AuthProvider fills the context with the current user's permissions.
 */

export type Permission = string;

/**
 * Who may open a page or see a sidebar entry: one permission, or several of which ANY is enough (e.g. View or Manage:
 * who may change customers may also list them, as the API allows). Not to be confused with `<Can>`, where several
 * permissions are ALL required.
 */
export type AnyOfPermissions = Permission | readonly Permission[];

export interface PermissionsValue {
  permissions: ReadonlySet<Permission>;
}

const PermissionsContext = createContext<PermissionsValue>({ permissions: new Set() });

export function PermissionsProvider({ permissions, children }: { permissions: Iterable<Permission>; children: ReactNode }) {
  return <PermissionsContext value={{ permissions: new Set(permissions) }}>{children}</PermissionsContext>;
}

// eslint-disable-next-line react-refresh/only-export-components -- hook belongs with its provider
export function usePermissions() {
  const { permissions } = use(PermissionsContext);
  return {
    permissions,
    has: (permission: Permission) => permissions.has(permission),
    hasAll: (required: readonly Permission[]) => required.every((p) => permissions.has(p)),
    hasAny: (required: readonly Permission[]) => required.some((p) => permissions.has(p)),
    allows: (rule: AnyOfPermissions) =>
      typeof rule === 'string' ? permissions.has(rule) : rule.some((p) => permissions.has(p)),
  };
}

interface CanProps {
  /** One permission, or several that are ALL required. */
  permission: Permission | readonly Permission[];
  fallback?: ReactNode;
  children: ReactNode;
}

/** `<Can permission="Sales.Orders.Approve">…</Can>` */
export function Can({ permission, fallback = null, children }: CanProps) {
  const { hasAll } = usePermissions();
  const required = typeof permission === 'string' ? [permission] : permission;
  return <>{hasAll(required) ? children : fallback}</>;
}
