import type { ReactNode } from "react";
import { licensedModules } from "@/lib/api/server";
import { msg } from "@/lib/i18n/msg";

/** Wrap a module's pages: shows "not available" instead of making calls that would 404. */
export async function ModuleGuard({ code, children }: { code: string; children: ReactNode }) {
  const licensed = await licensedModules();
  if (licensed === null) return <p className="text-red-700">{msg("backend.down")}</p>;
  if (!licensed.has(code)) {
    return (
      <div className="max-w-md rounded-lg border border-slate-200 bg-white p-6">
        <h1 className="text-lg font-semibold">{msg("module.denied.title")}</h1>
        <p className="mt-2 text-sm text-slate-600">{msg("module.denied.body")}</p>
      </div>
    );
  }
  return children;
}
