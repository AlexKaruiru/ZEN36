import { useSyncExternalStore } from "react";

/** Why calls are refused: the session ended, or another tab of this browser signed in as someone else. */
export type LostReason = "ended" | "other_user";

let reason: LostReason | null = null;
let waiting: (() => void)[] = [];
const listeners = new Set<() => void>();

const change = (next: LostReason | null) => {
  reason = next;
  for (const listener of listeners) listener();
};

/** Shows the sign-in box and waits until the user is back, so a refused call can be made again. */
export function sessionLost(why: LostReason): Promise<void> {
  change(reason === "other_user" ? reason : why);
  return new Promise((resolve) => waiting.push(resolve));
}

export function sessionRestored() {
  const resume = waiting;
  waiting = [];
  change(null);
  for (const go of resume) go();
}

export const useLostSession = () =>
  useSyncExternalStore(
    (listener) => {
      listeners.add(listener);
      return () => listeners.delete(listener);
    },
    () => reason,
    () => null,
  );
