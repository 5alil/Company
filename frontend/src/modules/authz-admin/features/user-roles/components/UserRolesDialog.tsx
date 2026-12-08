import { useState, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import type { RoleDto, UserAccessDto } from '@shared/api/generated/authz/model';
import { formatDate } from '@shared/lib/format';
import { Badge, Button, Dialog, Select, Skeleton } from '@shared/ui';
import styles from './UserRolesDialog.module.scss';

export interface UserRolesDialogProps {
  /** Display name of the user, or null when closed. */
  userName: string | null;
  access: UserAccessDto | undefined;
  roles: readonly RoleDto[] | undefined;
  /** Role being assigned or removed. */
  pendingRoleId?: string;
  /** Load or save failure. */
  error?: ReactNode;
  onAssign: (roleId: string) => void;
  onRemove: (roleId: string) => void;
  onClose: () => void;
}

/** A user's roles: remove one, or assign another. Presentational: props in, events out. */
export function UserRolesDialog({ userName, access, roles, pendingRoleId, error, onAssign, onRemove, onClose }: UserRolesDialogProps) {
  const { t, i18n } = useTranslation('authz-admin');
  const [roleId, setRoleId] = useState('');
  const held = new Set(access?.roles.map((r) => r.id));
  const available = (roles ?? []).filter((r) => !held.has(r.id));

  return (
    <Dialog
      open={userName !== null}
      onClose={onClose}
      title={t('userRoles.dialogTitle', { name: userName ?? '' })}
      footer={<Button onClick={onClose}>{t('common:actions.close')}</Button>}
    >
      <div className={styles.body}>
        {error}
        <section>
          <h3 className={styles.heading}>{t('userRoles.current')}</h3>
          {!access ? (
            <Skeleton />
          ) : access.roles.length === 0 ? (
            <p className={styles.muted}>{t('userRoles.none')}</p>
          ) : (
            <ul role="list" className={styles.roles}>
              {access.roles.map((r) => (
                <li key={r.id} className={styles.role}>
                  <span className={styles.roleName}>
                    {r.name}
                    {r.isSystem && <Badge tone="info">{t('common.system')}</Badge>}
                    <span className={styles.muted}>{t('userRoles.assignedAt', { date: formatDate(r.assignedAtUtc, i18n.language) })}</span>
                  </span>
                  <Button
                    size="sm"
                    variant="ghost"
                    isLoading={pendingRoleId === r.id}
                    onClick={() => onRemove(r.id)}
                    aria-label={t('userRoles.removeLabel', { role: r.name })}
                  >
                    {t('userRoles.remove')}
                  </Button>
                </li>
              ))}
            </ul>
          )}
        </section>

        {access && roles && (
          <form
            className={styles.assign}
            onSubmit={(event) => {
              event.preventDefault();
              if (!roleId) return;
              onAssign(roleId);
              setRoleId('');
            }}
          >
            {available.length === 0 ? (
              <p className={styles.muted}>{t('userRoles.allAssigned')}</p>
            ) : (
              <>
                <Select
                  aria-label={t('userRoles.addLabel')}
                  className={styles.select}
                  value={roleId}
                  placeholder={t('userRoles.addPlaceholder')}
                  options={available.map((r) => ({ value: r.id, label: r.name }))}
                  onChange={(event) => setRoleId(event.target.value)}
                />
                <Button type="submit" variant="primary" disabled={!roleId} isLoading={pendingRoleId !== undefined && !held.has(pendingRoleId)}>
                  {t('userRoles.assign')}
                </Button>
              </>
            )}
          </form>
        )}
      </div>
    </Dialog>
  );
}
