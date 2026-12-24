import { type LostReason, sessionLost } from "../session/lost";
import { readProblem } from "./problem";
import type {
  Account,
  CreateFiscalPeriodRequest,
  Currency,
  FiscalPeriod,
  JournalEntry,
  JournalSummary,
  PostJournalRequest,
  ReverseJournalRequest,
  TaxCode,
} from "./types";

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
    headers: {
      // The browser itself names the type of a form with files, with the mark between its parts.
      ...(init.body instanceof FormData ? {} : { "content-type": "application/json" }),
      "x-zen36-user": openedBy,
    },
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

export const get = async <T>(path: string) => (await (await call(path)).json()) as T;

export async function send<T>(method: "POST" | "PUT" | "DELETE", path: string, body: unknown): Promise<T> {
  const response = await call(path, { method, body: JSON.stringify(body) });
  return (response.status === 204 ? undefined : await response.json()) as T; // 204: done, nothing to say
}

/** Sends files with fields; those without a value are left out. */
export async function upload<T>(
  path: string,
  fields: Record<string, File | string | string[] | null | undefined>,
) {
  const form = new FormData();
  for (const [name, value] of Object.entries(fields)) {
    for (const one of Array.isArray(value) ? value : [value]) if (one) form.append(name, one);
  }
  return (await (await call(path, { method: "POST", body: form })).json()) as T;
}

/** A file of the backend, to show it. */
export const getFile = async (path: string) => (await call(path)).blob();

/** Saves a file of the backend on the user's computer. */
export async function download(path: string, fileName: string): Promise<void> {
  saveBlob(await (await call(path)).blob(), fileName);
}

/** The text of a file of the backend. */
export const getText = async (path: string) => (await call(path)).text();

/** Saves a file made in the browser. */
export function saveBlob(blob: Blob, fileName: string): void {
  const url = URL.createObjectURL(blob);
  const link = document.createElement("a");
  link.href = url;
  link.download = fileName;
  link.click();
  setTimeout(() => URL.revokeObjectURL(url), 60_000); // Safari reads it after the click
}

/** "?a=1&b=2" from the values that are filled in. */
export function query(values: Record<string, string | number | boolean | null | undefined>): string {
  const filled = Object.entries(values).filter(([, v]) => v !== undefined && v !== null && v !== "");
  return filled.length === 0 ? "" : `?${new URLSearchParams(filled.map(([k, v]) => [k, String(v)]))}`;
}

/** How many rows a long list asks for at a time. */
const pageSize = 50;

/** "" = not filtered. */
export interface JournalFilter {
  from: string;
  to: string;
  accountId: string;
  search: string;
}

export const clientApi = {
  pageSize,
  accounts: () => get<Account[]>("/v1/ledger/accounts"),
  postJournal: (request: PostJournalRequest) => send<JournalEntry>("POST", "/v1/ledger/journals", request),
  /** before: the last number already shown. */
  journals: ({ from, to, accountId, search }: JournalFilter, before?: number) =>
    get<JournalSummary[]>(
      `/v1/ledger/journals${query({ from, to, accountId, search, before, take: pageSize })}`,
    ),
  journal: (id: string) => get<JournalEntry>(`/v1/ledger/journals/${id}`),
  reverseJournal: (id: string, request: ReverseJournalRequest) =>
    send<JournalEntry>("POST", `/v1/ledger/journals/${id}/reverse`, request),
  periods: () => get<FiscalPeriod[]>("/v1/ledger/periods"),
  createPeriod: (request: CreateFiscalPeriodRequest) =>
    send<FiscalPeriod>("POST", "/v1/ledger/periods", request),
  closePeriod: (id: string) => send<FiscalPeriod>("POST", `/v1/ledger/periods/${id}/close`, {}),
  reopenPeriod: (id: string) => send<FiscalPeriod>("POST", `/v1/ledger/periods/${id}/reopen`, {}),
  taxCodes: () => get<TaxCode[]>("/v1/ledger/tax-codes"),
  currencies: () => get<Currency[]>("/v1/ledger/currencies"),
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
