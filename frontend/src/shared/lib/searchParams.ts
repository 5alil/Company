import type { z } from 'zod';

/**
 * Parses URLSearchParams with a Zod object schema. Invalid or missing values fall back to the
 * schema defaults, so a hand-edited URL never breaks a page.
 */
export function parseSearchParams<TSchema extends z.ZodType<Record<string, unknown>>>(
  params: URLSearchParams,
  schema: TSchema,
): z.output<TSchema> {
  const raw = Object.fromEntries(params.entries());
  const result = schema.safeParse(raw);
  if (result.success) return result.data;
  return schema.parse({});
}

/** Serializes a flat object back to URLSearchParams, dropping empty values and values equal to their defaults. */
export function toSearchParams(values: Record<string, unknown>, defaults: Record<string, unknown> = {}): URLSearchParams {
  const params = new URLSearchParams();
  for (const [key, value] of Object.entries(values)) {
    if (value === undefined || value === null || value === '' || value === defaults[key]) continue;
    params.set(key, String(value));
  }
  return params;
}
