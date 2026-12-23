import { cookies } from "next/headers";
import type { NextRequest } from "next/server";
import { authCall, backendDown, passOn, type Tokens } from "@/lib/session/backend";
import { isHttps, sessionCookie, sessionCookieOptions, writeSession } from "@/lib/session/cookie";

export async function POST(request: NextRequest) {
  const { userName, password } = (await request.json()) as { userName?: string; password?: string };
  let response: Response;
  try {
    response = await authCall("login", { userName, password });
  } catch {
    return backendDown();
  }
  if (!response.ok) return passOn(response);
  const tokens = (await response.json()) as Tokens;
  const value = writeSession(tokens.accessToken, tokens.refreshToken);
  (await cookies()).set(sessionCookie, value, sessionCookieOptions(isHttps(request)));
  return Response.json({ mustChangePassword: tokens.mustChangePassword });
}
