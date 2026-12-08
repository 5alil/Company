import { useId, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Button, Field, Input, Spinner } from '@shared/ui';
import type { AuditUserOption } from '../lib/types';
import styles from './UserFilter.module.scss';

export interface UserFilterProps {
  /** The chosen user, or null for anyone. */
  selected: { id: string; name: string } | null;
  search: string;
  onSearchChange: (value: string) => void;
  /** Matches of `search`; undefined while nothing has been looked up. */
  users: readonly AuditUserOption[] | undefined;
  isLoading: boolean;
  onSelect: (user: AuditUserOption) => void;
  onClear: () => void;
}

/** The "who" filter: type to find a user, pick one; the chosen user shows as a removable chip. Presentational. */
export function UserFilter({ selected, search, onSearchChange, users, isLoading, onSelect, onClear }: UserFilterProps) {
  const { t } = useTranslation('audit');
  const listId = useId();
  const [open, setOpen] = useState(false);

  const pick = (user: AuditUserOption) => {
    setOpen(false);
    onSelect(user);
  };

  if (selected) {
    return (
      <Field label={t('filters.user')}>
        {(field) => (
          <div className={styles.chip}>
            <output id={field.id} className={styles.chipName}>
              <bdi>{selected.name}</bdi>
            </output>
            <Button size="sm" variant="ghost" onClick={onClear} aria-label={t('filters.removeUser', { name: selected.name })}>
              ×
            </Button>
          </div>
        )}
      </Field>
    );
  }

  const showList = open && search.trim().length > 0;

  return (
    <Field label={t('filters.user')}>
      {(field) => (
        <div className={styles.picker}>
          <Input
            {...field}
            type="search"
            role="combobox"
            aria-expanded={showList}
            aria-controls={listId}
            aria-autocomplete="list"
            autoComplete="off"
            value={search}
            placeholder={t('filters.userPlaceholder')}
            onChange={(event) => {
              onSearchChange(event.target.value);
              setOpen(true);
            }}
            onFocus={() => setOpen(true)}
            onBlur={() => setOpen(false)}
            onKeyDown={(event) => {
              if (event.key === 'Escape') setOpen(false);
              if (event.key === 'Enter' && users?.length === 1 && users[0]) {
                event.preventDefault();
                pick(users[0]);
              }
            }}
          />
          {showList && (
            <ul id={listId} role="listbox" aria-label={t('filters.userMatches')} className={styles.list}>
              {isLoading && !users && (
                <li className={styles.status}>
                  <Spinner size="sm" />
                </li>
              )}
              {users?.length === 0 && <li className={styles.status}>{t('filters.noUsers')}</li>}
              {users?.map((user) => (
                <li
                  key={user.id}
                  role="option"
                  aria-selected={false}
                  className={styles.option}
                  // Keep the input focused so its blur does not close the list before the click lands.
                  onMouseDown={(event) => event.preventDefault()}
                  onClick={() => pick(user)}
                >
                  <span>{user.displayName}</span>
                  <bdi dir="ltr" className={styles.userName}>
                    {user.userName}
                  </bdi>
                </li>
              ))}
            </ul>
          )}
        </div>
      )}
    </Field>
  );
}
