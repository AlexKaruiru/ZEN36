import type { NextRequest } from "next/server";
import { forgetBrand } from "@/lib/brand";
import { backendDown, backendUrl, problem, sessionEnded } from "@/lib/session/backend";
import { readSession, sessionCookie } from "@/lib/session/cookie";

/**
 * BFF: the browser calls /api/v1/..., this forwards to the backend (.NET or Java, same contract) as the signed-in user.
 * Only /api/v1/* is forwarded, so this is never an open proxy. The access token is added here and stays on the server.
 */
const forwardedHeaders = ["content-type", "accept", "accept-language"];
const returnedHeaders = ["content-type", "content-disposition"];
/** What changes the name, logo or colour on every page. */
const companyPaths = /^v1\/iam\/(company|org-units)\b/;

async function forward(request: NextRequest, context: { params: Promise<{ path: string[] }> }) {
  const { path } = await context.params;
  if (path[0] !== "v1") return problem(404, "bff.not_found", "Not found.");

  const session = readSession(request.cookies.get(sessionCookie)?.value);
  if (!session) return sessionEnded();
  // Tabs of one browser share the session. A page opened by someone else must not go on under the new user's name.
  const openedBy = request.headers.get("x-zen36-user");
  if (openedBy && openedBy !== session.userName) {
    return problem(401, "bff.other_user", `${session.userName} has signed in on this browser.`);
  }

  const headers = new Headers({ authorization: `Bearer ${session.access}` });
  for (const name of forwardedHeaders) {
    const value = request.headers.get(name);
    if (value) headers.set(name, value);
  }
  const target = `${backendUrl()}/api/${path.map(encodeURIComponent).join("/")}${request.nextUrl.search}`;
  const hasBody = !["GET", "HEAD"].includes(request.method);
  try {
    const response = await fetch(target, {
      method: request.method,
      headers,
      body: hasBody ? await request.arrayBuffer() : undefined,
      cache: "no-store",
    });
    if (hasBody && response.ok && companyPaths.test(path.join("/"))) forgetBrand();
    const back = new Headers();
    for (const name of returnedHeaders) {
      const value = response.headers.get(name);
      if (value) back.set(name, value);
    }
    return new Response(response.body, { status: response.status, headers: back });
  } catch {
    return backendDown();
  }
}

export { forward as GET, forward as POST, forward as PUT, forward as PATCH, forward as DELETE };
