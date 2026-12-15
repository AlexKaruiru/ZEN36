import type { ProblemDetails } from "@/lib/api/types";

/** The one place API errors are shown. */
export function ProblemMessage({ problem }: { problem: ProblemDetails | null }) {
  if (!problem) return null;
  const fieldErrors = Object.entries(problem.errors ?? {});
  return (
    <div role="alert" className="rounded-md border border-red-200 bg-red-50 p-3 text-sm text-red-800">
      <p className="font-medium">{problem.detail ?? problem.title}</p>
      {fieldErrors.length > 0 && (
        <ul className="mt-1 list-disc pl-5">
          {fieldErrors.map(([field, messages]) => (
            <li key={field}>
              {field}: {messages.join(", ")}
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
