import "server-only";
import { readProblem } from "./problem";
import type { Account, ModuleEntitlement } from "./types";

/** Server-side calls (server components). Same backend the BFF proxies to; never exposed to the browser. */
const baseUrl = () => process.env.ZEN36_API_URL ?? "http://localhost:5080";

async function get<T>(path: string): Promise<T> {
  const response = await fetch(`${baseUrl()}${path}`, { cache: "no-store" });
  if (!response.ok) throw await readProblem(response);
  return (await response.json()) as T;
}

export const serverApi = {
  modules: () => get<ModuleEntitlement[]>("/api/v1/system/modules"),
  accounts: () => get<Account[]>("/api/v1/ledger/accounts"),
};

/** Licensed module codes, or null when the backend can't be reached. */
export async function licensedModules(): Promise<Set<string> | null> {
  try {
    return new Set((await serverApi.modules()).map((m) => m.code));
  } catch {
    return null;
  }
}
