/** Accepts only an in-app path, so a crafted login link cannot send the user to another site. */
export function safeReturnTo(raw: string | null): string {
  // Control characters: browsers drop tabs and newlines from URLs, turning "/\t/host" into "//host".
  if (raw === null || !raw.startsWith('/') || raw.startsWith('//') || raw.startsWith('/\\') || /\p{Cc}/u.test(raw)) {
    return '/';
  }

  return raw;
}
