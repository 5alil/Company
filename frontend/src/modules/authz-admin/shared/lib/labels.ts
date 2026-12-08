/**
 * Display helpers shared by the authz-admin features. Structural types (module-shared code does not import the
 * generated client): every catalog permission has both names.
 */

export interface LocalizedPermissionNames {
  displayNameEn: string;
  displayNameAr: string;
  descriptionEn?: string | null;
  descriptionAr?: string | null;
}

const isArabic = (language: string) => language.startsWith('ar');

export const permissionName = (permission: LocalizedPermissionNames, language: string) =>
  isArabic(language) ? permission.displayNameAr || permission.displayNameEn : permission.displayNameEn;

export const permissionDescription = (permission: LocalizedPermissionNames, language: string) =>
  (isArabic(language) ? permission.descriptionAr || permission.descriptionEn : permission.descriptionEn) ?? '';

/** `Sales.Customers.View` → `Sales`: the service that declares a permission. */
export const serviceOf = (code: string) => code.split('.')[0] ?? code;

/** Groups items by service, services in name order; items keep their order. */
export function groupByService<T>(items: readonly T[], serviceOfItem: (item: T) => string): { service: string; items: T[] }[] {
  const groups = new Map<string, T[]>();
  for (const item of items) {
    const service = serviceOfItem(item);
    groups.set(service, [...(groups.get(service) ?? []), item]);
  }
  return [...groups.entries()].sort(([a], [b]) => a.localeCompare(b)).map(([service, grouped]) => ({ service, items: grouped }));
}
