import { useTranslation } from 'react-i18next';
import type { CatalogServiceDto, PermissionDto } from '@shared/api/generated/authz/model';
import { Badge } from '@shared/ui';
import { permissionDescription, permissionName, serviceOf } from '../../../shared/lib/labels';
import { useServiceLabel } from '../../../shared/lib/useServiceLabel';
import styles from './PermissionPicker.module.scss';

export interface PermissionPickerProps {
  catalog: readonly CatalogServiceDto[];
  value: readonly string[];
  /** Codes the role holds already: a deprecated one among them is listed (it can only be removed). */
  held: readonly string[];
  readOnly?: boolean;
  error?: string;
  onChange: (codes: string[]) => void;
}

interface Option {
  code: string;
  permission?: PermissionDto;
}

/**
 * Permissions grouped by service: one section per service (Sales, Inventory, ...), each with its own "select all".
 * Deprecated permissions appear only when the role still holds them. Presentational: props in, events out.
 */
export function PermissionPicker({ catalog, value, held, readOnly, error, onChange }: PermissionPickerProps) {
  const { t, i18n } = useTranslation('authz-admin');
  const serviceLabel = useServiceLabel();
  const selected = new Set(value);

  // Catalog services in name order, plus codes the role holds that the catalog no longer knows at all.
  const known = new Set(catalog.flatMap((s) => s.permissions.map((p) => p.code)));
  const sections = catalog.map((service) => ({
    service: service.service,
    options: service.permissions.filter((p) => !p.isDeprecated || held.includes(p.code)).map<Option>((p) => ({ code: p.code, permission: p })),
  }));
  for (const code of held.filter((c) => !known.has(c))) {
    const service = serviceOf(code);
    const section = sections.find((s) => s.service === service) ?? sections[sections.push({ service, options: [] }) - 1]!;
    section.options.push({ code });
  }

  const toggle = (code: string, checked: boolean) => onChange(checked ? [...value, code] : value.filter((c) => c !== code));
  const selectable = (option: Option) => option.permission !== undefined && !option.permission.isDeprecated;

  return (
    <fieldset className={styles.picker} aria-describedby={error ? 'permission-picker-error' : undefined}>
      <legend className={styles.legend}>{t('roles.pickerLegend')}</legend>
      {!readOnly && <p className={styles.hint}>{t('roles.pickerHint')}</p>}
      {sections
        .filter((section) => section.options.length > 0)
        .map((section) => {
          const label = serviceLabel(section.service);
          const enabled = section.options.filter(selectable);
          const chosen = section.options.filter((o) => selected.has(o.code)).length;
          const allChosen = enabled.length > 0 && enabled.every((o) => selected.has(o.code));
          return (
            <fieldset key={section.service} className={styles.service}>
              <legend className={styles.serviceLegend}>
                <span>{label}</span>
                <span className={styles.count}>{t('roles.selectedCount', { selected: chosen, total: section.options.length })}</span>
              </legend>
              {!readOnly && enabled.length > 1 && (
                <label className={styles.selectAll}>
                  <input
                    type="checkbox"
                    checked={allChosen}
                    onChange={(event) => {
                      const codes = enabled.map((o) => o.code);
                      onChange(event.target.checked ? [...new Set([...value, ...codes])] : value.filter((c) => !codes.includes(c)));
                    }}
                  />
                  {t('roles.selectAll', { service: label })}
                </label>
              )}
              <ul role="list" className={styles.options}>
                {section.options.map((option) => {
                  const checked = selected.has(option.code);
                  const name = option.permission ? permissionName(option.permission, i18n.language) : option.code;
                  const deprecated = !selectable(option);
                  return (
                    <li key={option.code}>
                      <label className={styles.option}>
                        <input
                          type="checkbox"
                          checked={checked}
                          // A deprecated permission can be taken out of the role, not put back.
                          disabled={readOnly || (deprecated && !checked)}
                          onChange={(event) => toggle(option.code, event.target.checked)}
                        />
                        <span className={styles.text}>
                          <span className={styles.name}>
                            {name}
                            {deprecated && <Badge tone="warning">{t('common.deprecated')}</Badge>}
                          </span>
                          <bdi dir="ltr" className={styles.code}>
                            {option.code}
                          </bdi>
                          {deprecated ? (
                            <span className={styles.description}>{t('roles.deprecatedHeld')}</span>
                          ) : (
                            option.permission && <span className={styles.description}>{permissionDescription(option.permission, i18n.language)}</span>
                          )}
                        </span>
                      </label>
                    </li>
                  );
                })}
              </ul>
            </fieldset>
          );
        })}
      {error && (
        <p id="permission-picker-error" className={styles.error} role="alert">
          {error}
        </p>
      )}
    </fieldset>
  );
}
