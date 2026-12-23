import type { UseQueryResult } from "@tanstack/react-query";
import type { ReactNode } from "react";
import { ApiProblem } from "@/lib/api/problem";
import { msg } from "@/lib/i18n/msg";
import { ProblemMessage } from "./problem-message";
import { Button, Skeleton } from "./ui";

/** Loading, failed (with a retry) or the data: the same on every screen. Old data stays on show while it refreshes. */
export function QueryState<T>({
  query,
  children,
}: {
  query: UseQueryResult<T>;
  children: (data: T) => ReactNode;
}) {
  if (query.data !== undefined) return children(query.data);
  if (query.isPending) return <Skeleton className="h-64 w-full" />;
  return (
    <div className="space-y-3">
      <ProblemMessage
        problem={query.error instanceof ApiProblem ? query.error.problem : { title: msg("backend.down") }}
      />
      <Button variant="secondary" onClick={() => query.refetch()} loading={query.isFetching}>
        {msg("common.retry")}
      </Button>
    </div>
  );
}
