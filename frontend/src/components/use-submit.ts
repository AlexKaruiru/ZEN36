"use client";

import { type FormEvent, useState } from "react";
import { toProblem } from "@/lib/api/problem";
import type { ProblemDetails } from "@/lib/api/types";

/** For a form on a page (in a dialog use ActionDialog): busy while it runs, and what the backend said when it refused. */
export function useSubmit() {
  const [busy, setBusy] = useState(false);
  const [problem, setProblem] = useState<ProblemDetails | null>(null);
  const run = (action: () => Promise<void>) => async (event: FormEvent) => {
    event.preventDefault();
    setBusy(true);
    setProblem(null);
    try {
      await action();
    } catch (error) {
      setProblem(toProblem(error));
    }
    setBusy(false);
  };
  return { busy, problem, clear: () => setProblem(null), run };
}
