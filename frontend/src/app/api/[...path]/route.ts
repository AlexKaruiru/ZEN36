import type { NextRequest } from "next/server";

/**
 * BFF proxy: the browser calls /api/v1/..., this forwards to the backend (.NET or Java, same contract).
 * Only /api/v1/* is forwarded, so this is never an open proxy. Auth headers are added here later.
 */
const baseUrl = () => process.env.ZEN36_API_URL ?? "http://localhost:5080";
const forwardedHeaders = ["content-type", "accept", "accept-language"];

async function proxy(request: NextRequest, context: { params: Promise<{ path: string[] }> }) {
  const { path } = await context.params;
  if (path[0] !== "v1") {
    return Response.json({ title: "Not found", status: 404 }, { status: 404 });
  }

  const target = `${baseUrl()}/api/${path.map(encodeURIComponent).join("/")}${request.nextUrl.search}`;
  const headers = new Headers();
  for (const name of forwardedHeaders) {
    const value = request.headers.get(name);
    if (value) headers.set(name, value);
  }

  try {
    const response = await fetch(target, {
      method: request.method,
      headers,
      body: ["GET", "HEAD"].includes(request.method) ? undefined : await request.text(),
      cache: "no-store",
    });
    return new Response(response.body, {
      status: response.status,
      headers: { "content-type": response.headers.get("content-type") ?? "application/json" },
    });
  } catch {
    return Response.json(
      { title: "Backend unavailable", status: 502, code: "bff.backend_unavailable" },
      { status: 502, headers: { "content-type": "application/problem+json" } },
    );
  }
}

export { proxy as GET, proxy as POST, proxy as PUT, proxy as PATCH, proxy as DELETE };
