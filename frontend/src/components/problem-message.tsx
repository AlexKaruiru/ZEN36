import type { ProblemDetails } from "@/lib/api/types";
import { Alert } from "./ui/alert";

/** The one place API errors are shown. */
export function ProblemMessage({ problem }: { problem: ProblemDetails | null }) {
  if (!problem) return null;
  const fieldErrors = Object.entries(problem.errors ?? {});
  return (
    <Alert tone="danger" title={problem.detail ?? problem.title}>
      {fieldErrors.length > 0 && (
        <ul className="list-disc pl-4">
          {fieldErrors.map(([field, messages]) => (
            <li key={field}>
              {field}: {messages.join(", ")}
            </li>
          ))}
        </ul>
      )}
    </Alert>
  );
}
