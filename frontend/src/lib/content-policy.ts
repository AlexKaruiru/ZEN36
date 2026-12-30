/**
 * What a page may load and run (Content-Security-Policy): only our own scripts, marked with a number made for this one
 * page, so text that finds its way into a page can never run as a script. Next.js reads the number from the request.
 */
export function contentPolicy(nonce: string, development = process.env.NODE_ENV === "development"): string {
  return [
    "default-src 'self'",
    `script-src 'self' 'nonce-${nonce}' 'strict-dynamic'${development ? " 'unsafe-eval'" : ""}`,
    "style-src 'self' 'unsafe-inline'", // the skins and measured widths
    "img-src 'self' data: blob:",
    "font-src 'self' data:",
    "connect-src 'self'",
    "worker-src 'self' blob:",
    "frame-src 'self' blob:", // previews of papers and files
    "object-src 'self' blob:", // the browser's PDF viewer inside a preview
    "base-uri 'self'",
    "form-action 'self'",
    "frame-ancestors 'none'", // no other site may show our pages inside its own
  ].join("; ");
}
