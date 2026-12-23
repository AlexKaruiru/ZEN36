import { authCall, type Tokens } from "./backend";
import { readSession, type Session, writeSession } from "./cookie";

/** The renewed cookie; "ended" when the backend refuses (sign in again); "unreachable" when it did not answer. */
export type Renewal = { cookie: string; session: Session } | "ended" | "unreachable";

const recent = new Map<string, Promise<Renewal>>();

/**
 * Swaps the refresh token for new tokens. The backend allows each one once: a second use looks like theft and ends the
 * session. A page sends several requests at the same moment, and some still carry the old cookie just after; all of them
 * get the answer of the first. (Several frontend servers need sticky sessions for this.)
 */
export function renew(refresh: string): Promise<Renewal> {
  const known = recent.get(refresh);
  if (known) return known;
  const answer = ask(refresh);
  recent.set(refresh, answer);
  answer.then((result) => {
    if (result === "unreachable") recent.delete(refresh);
    else setTimeout(() => recent.delete(refresh), 60_000).unref?.();
  });
  return answer;
}

async function ask(refreshToken: string): Promise<Renewal> {
  try {
    const response = await authCall("refresh", { refreshToken });
    if (response.status === 401) return "ended";
    if (!response.ok) return "unreachable";
    const tokens = (await response.json()) as Tokens;
    const cookie = writeSession(tokens.accessToken, tokens.refreshToken);
    const session = readSession(cookie);
    return session ? { cookie, session } : "ended";
  } catch {
    return "unreachable";
  }
}
