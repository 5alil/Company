/** Joins class names, skipping falsy values: `cx(styles.button, isActive && styles.active)`. */
export function cx(...classes: Array<string | false | null | undefined>): string {
  return classes.filter(Boolean).join(' ');
}
