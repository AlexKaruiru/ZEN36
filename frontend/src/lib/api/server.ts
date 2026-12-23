import "server-only";
import { backendUrl } from "../session/backend";
import { currentSession } from "../session/current";
import { readProblem } from "./problem";
import type { Me, ModuleEntitlement } from "./types";

/** Server-side calls (server components), as the signed-in user. Same backend the BFF forwards to. */
async function get<T>(path: string): Promise<T> {
  const session = await currentSession();
  const response = await fetch(`${backendUrl()}${path}`, {
    cache: "no-store",
    headers: session ? { authorization: `Bearer ${session.access}` } : undefined,
  });
  if (!response.ok) throw await readProblem(response);
  return (await response.json()) as T;
}

/** The user and the client's modules in menu order; null when the backend can't be reached. */
export async function loadAccess(): Promise<{ me: Me; modules: ModuleEntitlement[] } | null> {
  try {
    const [me, modules] = await Promise.all([
      get<Me>("/api/v1/iam/me"),
      get<ModuleEntitlement[]>("/api/v1/system/modules"),
    ]);
    return { me, modules };
  } catch {
    return null;
  }
}
