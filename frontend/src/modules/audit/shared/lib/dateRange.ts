/**
 * The date filters are whole days in the user's time zone (`yyyy-mm-dd` from <input type="date">). The API takes
 * instants, so `from` becomes the start of that day and `to` its end, both as ISO 8601 with the offset applied.
 */
export function toRange(from: string | undefined, to: string | undefined): { from?: string; to?: string } {
  return {
    from: from ? startOfDay(from) : undefined,
    to: to ? endOfDay(to) : undefined,
  };
}

const isDate = (value: string) => /^\d{4}-\d{2}-\d{2}$/.test(value);

function startOfDay(day: string) {
  if (!isDate(day)) return undefined;
  const date = new Date(`${day}T00:00:00`);
  return Number.isNaN(date.getTime()) ? undefined : date.toISOString();
}

function endOfDay(day: string) {
  if (!isDate(day)) return undefined;
  const date = new Date(`${day}T23:59:59.999`);
  return Number.isNaN(date.getTime()) ? undefined : date.toISOString();
}
