/** Only in-app relative redirects are followed (no open redirect). */
export function safeReturnUrl(value: string | null): string {
  return value?.startsWith('/') && !value.startsWith('//') ? value : '/';
}
