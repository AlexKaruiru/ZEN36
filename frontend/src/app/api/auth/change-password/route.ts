import { cookies } from "next/headers";
import type { NextRequest } from "next/server";
import { authCall, backendDown, passOn, sessionEnded, type Tokens } from "@/lib/session/backend";
import {
  isHttps,
  readSession,
  sessionCookie,
  sessionCookieOptions,
  writeSession,
} from "@/lib/session/cookie";

/** A password change ends every session of the user, this one too: sign in again with the new password straight away. */
export async function POST(request: NextRequest) {
  const jar = await cookies();
  const session = readSession(jar.get(sessionCookie)?.value);
  if (!session) return sessionEnded();
  const { currentPassword, newPassword } = (await request.json()) as Record<string, string | undefined>;
  try {
    const changed = await authCall("change-password", { currentPassword, newPassword }, session.access);
    if (!changed.ok) return passOn(changed);
    const login = await authCall("login", { userName: session.userName, password: newPassword });
    if (!login.ok) {
      jar.delete(sessionCookie);
      return passOn(login);
    }
    const tokens = (await login.json()) as Tokens;
    const value = writeSession(tokens.accessToken, tokens.refreshToken);
    jar.set(sessionCookie, value, sessionCookieOptions(isHttps(request)));
    return new Response(null, { status: 204 });
  } catch {
    return backendDown();
  }
}
