/**
 * Returns `path` only if it is a same-origin relative path; otherwise `fallback`.
 * Prevents open redirects through `?returnUrl=` / OAuth `state`.
 */
export function safeRedirectPath(path: string | null | undefined, fallback = '/'): string {
  if (!path || !path.startsWith('/') || path.startsWith('//') || path.startsWith('/\\')) return fallback;
  return path;
}
