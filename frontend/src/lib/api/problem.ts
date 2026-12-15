import type { ProblemDetails } from "./types";

/** A failed API call. `problem` is the backend's ProblemDetails (with its stable `code`). */
export class ApiProblem extends Error {
  constructor(
    readonly status: number,
    readonly problem: ProblemDetails,
  ) {
    super(problem.detail ?? problem.title ?? `HTTP ${status}`);
  }
}

export async function readProblem(response: Response): Promise<ApiProblem> {
  const body = (await response.json().catch(() => ({}))) as ProblemDetails;
  return new ApiProblem(response.status, { status: response.status, ...body });
}
