/** Keeps a preference on this device for a year, in a cookie so the server draws the next page with it already applied. */
export function remember(name: string, value: string) {
  // biome-ignore lint/suspicious/noDocumentCookie: a plain preference the server reads on the next request
  document.cookie = `${name}=${encodeURIComponent(value)}; path=/; max-age=31536000; samesite=lax`;
}
