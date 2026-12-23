import { cookies } from "next/headers";
import { authCall } from "@/lib/session/backend";
import { readSession, sessionCookie } from "@/lib/session/cookie";

export async function POST() {
  const jar = await cookies();
  const session = readSession(jar.get(sessionCookie)?.value);
  jar.delete(sessionCookie);
  // Signed out here either way; if the backend cannot be reached the session there ends by itself.
  if (session) await authCall("logout", { refreshToken: session.refresh }, session.access).catch(() => null);
  return new Response(null, { status: 204 });
}
