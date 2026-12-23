import { type LostReason, sessionLost } from "../session/lost";
import { readProblem } from "./problem";
import type { Account, JournalEntry, PostJournalRequest } from "./types";

let openedBy = "";

/** Who this page was opened by; sent with every call (see the BFF route). */
export const setPageUser = (userName: string) => {
  openedBy = userName;
};

/**
 * Browser calls go only to our own BFF (/api/...), never straight to the backend. When the session has ended, the user
 * signs in again in a box over the page and the call is then made once more: a 401 means nothing was done.
 */
async function call(path: string, init: RequestInit = {}): Promise<Response> {
  const response = await fetch(`/api${path}`, {
    ...init,
    headers: { "content-type": "application/json", "x-zen36-user": openedBy },
  });
  if (response.status === 401) {
    const { problem } = await readProblem(response);
    const reason: LostReason = problem.code === "bff.other_user" ? "other_user" : "ended";
    await sessionLost(reason);
    return call(path, init);
  }
  if (!response.ok) throw await readProblem(response);
  return response;
}

const get = async <T>(path: string) => (await (await call(path)).json()) as T;

const send = async <T>(method: "POST" | "PUT" | "DELETE", path: string, body: unknown) =>
  (await (await call(path, { method, body: JSON.stringify(body) })).json()) as T;

export const clientApi = {
  accounts: () => get<Account[]>("/v1/ledger/accounts"),
  postJournal: (request: PostJournalRequest) => send<JournalEntry>("POST", "/v1/ledger/journals", request),
};

/** Sign-in calls: a 401 here is an answer (wrong password), not a lost session. */
async function auth(path: string, body: unknown = {}) {
  const response = await fetch(`/api/auth/${path}`, {
    method: "POST",
    headers: { "content-type": "application/json" },
    body: JSON.stringify(body),
  });
  if (!response.ok) throw await readProblem(response);
  return response;
}

export const sessionApi = {
  signIn: async (userName: string, password: string) =>
    (await (await auth("login", { userName, password })).json()) as { mustChangePassword: boolean },
  changePassword: (currentPassword: string, newPassword: string) =>
    auth("change-password", { currentPassword, newPassword }),
  signOut: () => auth("logout"),
};
