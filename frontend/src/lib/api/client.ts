import { readProblem } from "./problem";
import type { JournalEntry, PostJournalRequest } from "./types";

/** Browser calls go only to our own BFF (/api/...), never straight to the backend. */
async function send<T>(method: "POST" | "PUT" | "DELETE", path: string, body: unknown): Promise<T> {
  const response = await fetch(`/api${path}`, {
    method,
    headers: { "content-type": "application/json" },
    body: JSON.stringify(body),
  });
  if (!response.ok) throw await readProblem(response);
  return (await response.json()) as T;
}

export const clientApi = {
  postJournal: (request: PostJournalRequest) => send<JournalEntry>("POST", "/v1/ledger/journals", request),
};
