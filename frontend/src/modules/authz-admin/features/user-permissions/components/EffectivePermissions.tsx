import { useTranslation } from 'react-i18next';
import type { CatalogServiceDto, EffectivePermissionDto } from '@shared/api/generated/authz/model';
import { Badge, DataTable, EmptyState, type Column } from '@shared/ui';
import { groupByService, permissionName, serviceOf } from '../../../shared/lib/labels';
import { useServiceLabel } from '../../../shared/lib/useServiceLabel';
import styles from './EffectivePermissions.module.scss';

export interface EffectivePermissionsProps {
  permissions: readonly EffectivePermissionDto[];
  /** For the permissions' names; without it (no Catalog.View) the codes are shown alone. */
  catalog: readonly CatalogServiceDto[] | undefined;
}

/** A user's effective permissions, one section per service, each with the roles that grant it. Read-only. */
export function EffectivePermissions({ permissions, catalog }: EffectivePermissionsProps) {
  const { t, i18n } = useTranslation('authz-admin');
  const serviceLabel = useServiceLabel();
  const byCode = new Map(catalog?.flatMap((s) => s.permissions.map((p) => [p.code, p] as const)));

  if (permissions.length === 0) return <EmptyState title={t('userPermissions.empty')} />;

  const columns: Column<EffectivePermissionDto>[] = [
    {
      key: 'permission',
      header: t('userPermissions.fields.permission'),
      cell: (p) => {
        const known = byCode.get(p.code);
        return (
          <div className={styles.permission}>
            {known && <span className={styles.name}>{permissionName(known, i18n.language)}</span>}
            <bdi dir="ltr" className={styles.code}>
              {p.code}
            </bdi>
          </div>
        );
      },
    },
    {
      key: 'grantedBy',
      header: t('userPermissions.fields.grantedBy'),
      cell: (p) => (
        <div className={styles.roles}>
          {p.grantedBy.map((r) => (
            <Badge key={r.id} tone="info">
              {r.name}
            </Badge>
          ))}
        </div>
      ),
    },
  ];

  return (
    <>
      {groupByService(permissions, (p) => serviceOf(p.code)).map((group) => (
        <section key={group.service} className={styles.service} aria-label={serviceLabel(group.service)}>
          <h3 className={styles.title}>{serviceLabel(group.service)}</h3>
          <DataTable columns={columns} rows={group.items} getRowId={(p) => p.code} caption={serviceLabel(group.service)} />
        </section>
      ))}
    </>
  );
}
