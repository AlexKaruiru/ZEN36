import { deflateRawSync, inflateRawSync } from "node:zlib";

/** The signed-in session as the server keeps it. Neither token is ever given to code in the browser. */
export interface Session {
  access: string;
  refresh: string;
  userName: string;
  /** When the access token ends, in milliseconds. */
  expires: number;
  mustChangePassword: boolean;
}

export const sessionCookie = "zen36-session";

/** No end date: closing the browser signs out, which matters on shared computers. */
export const sessionCookieOptions = (secure: boolean) =>
  ({ httpOnly: true, sameSite: "lax", path: "/", secure }) as const;

/** HTTPS, also behind a proxy that ends it. On plain HTTP a "secure" cookie would be dropped and nobody could sign in. */
export const isHttps = (request: { headers: Headers; nextUrl: { protocol: string } }) =>
  (request.headers.get("x-forwarded-proto")?.split(",")[0]?.trim() ?? request.nextUrl.protocol).startsWith(
    "https",
  );

/**
 * A token names every permission, so an administrator's is longer than the 4096 characters a cookie may have. The names
 * repeat a lot: packed, it is about a third.
 */
export function writeSession(access: string, refresh: string): string {
  const [head, body, signature] = access.split(".");
  if (!head || !body || !signature) throw new Error("The backend sent an access token that is not a JWT.");
  const packed = deflateRawSync(Buffer.from(body, "base64url")).toString("base64url");
  const value = [refresh, head, packed, signature].join(".");
  if (value.length > 3900) throw new Error("The session does not fit in a cookie: too many permissions.");
  return value;
}

/** Null when the cookie is missing or damaged. The backend checks the signature on every call; this only unpacks. */
export function readSession(value: string | undefined): Session | null {
  const [refresh, head, packed, signature] = (value ?? "").split(".");
  if (!refresh || !head || !packed || !signature) return null;
  try {
    const body = inflateRawSync(Buffer.from(packed, "base64url"), { maxOutputLength: 65_536 });
    const claims = JSON.parse(body.toString("utf8")) as {
      name?: unknown;
      exp?: unknown;
      pwd_change?: unknown;
    };
    if (typeof claims.name !== "string" || typeof claims.exp !== "number") return null;
    return {
      access: [head, body.toString("base64url"), signature].join("."),
      refresh,
      userName: claims.name,
      expires: claims.exp * 1000,
      mustChangePassword: claims.pwd_change === true,
    };
  } catch {
    return null;
  }
}
