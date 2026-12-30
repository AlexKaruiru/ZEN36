import { type NextRequest, NextResponse } from "next/server";
import { contentPolicy } from "@/lib/content-policy";
import { problem, sessionEnded } from "@/lib/session/backend";
import { isHttps, readSession, sessionCookie, sessionCookieOptions } from "@/lib/session/cookie";
import { renew } from "@/lib/session/renew";

/**
 * Runs before every page and API call: no session, no page. It also renews the session shortly before it ends; only here,
 * because pages cannot set cookies. The backend is still the one that checks each call.
 */
export async function proxy(request: NextRequest): Promise<Response> {
  const { pathname } = request.nextUrl;
  const isApi = pathname.startsWith("/api/");
  const changes = !["GET", "HEAD"].includes(request.method);

  // Another website may not make this browser change anything here (the cookie's SameSite=Lax already says so).
  if (isApi && changes && request.headers.get("sec-fetch-site") === "cross-site") {
    return problem(403, "bff.cross_site", "Requests from other websites are not accepted.");
  }

  let session = readSession(request.cookies.get(sessionCookie)?.value);
  let renewed: string | null = null;
  if (session && session.expires - Date.now() < 30_000) {
    const result = await renew(session.refresh);
    if (result === "ended") {
      session = null;
    } else if (result !== "unreachable") {
      session = result.session;
      renewed = result.cookie;
    }
  }

  const answer = (response: Response) => {
    const out = response instanceof NextResponse ? response : new NextResponse(response.body, response);
    if (renewed) out.cookies.set(sessionCookie, renewed, sessionCookieOptions(isHttps(request)));
    else if (!session && request.cookies.has(sessionCookie)) out.cookies.delete(sessionCookie);
    return out;
  };

  if (isApi) {
    // Signing in and out works without a session, and the sign-in page shows the client's logo.
    if (!session && !pathname.startsWith("/api/auth/") && pathname !== "/api/brand/logo")
      return answer(sessionEnded());
  } else if (pathname === "/login") {
    if (session && !session.mustChangePassword)
      return answer(NextResponse.redirect(new URL("/", request.url)));
  } else if (!session || session.mustChangePassword) {
    const login = new URL("/login", request.url);
    if (pathname !== "/") login.searchParams.set("next", pathname + request.nextUrl.search);
    return answer(NextResponse.redirect(login));
  }

  // The page or API route must see the renewed cookie too, not the one the browser sent.
  if (renewed) request.cookies.set(sessionCookie, renewed);
  if (pathname.startsWith("/api/auth/")) return NextResponse.next({ request: { headers: request.headers } }); // these set the cookie themselves
  if (isApi) return answer(NextResponse.next({ request: { headers: request.headers } }));
  const policy = contentPolicy(btoa(crypto.randomUUID()));
  request.headers.set("content-security-policy", policy);
  const page = answer(NextResponse.next({ request: { headers: request.headers } }));
  page.headers.set("content-security-policy", policy);
  return page;
}

export const config = { matcher: ["/((?!_next/|favicon.ico).*)"] };
