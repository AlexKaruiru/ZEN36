import Link from "next/link";
import { licensedModules } from "@/lib/api/server";
import { msg } from "@/lib/i18n/msg";
import { moduleMenus } from "@/lib/modules";

export const dynamic = "force-dynamic";

export default async function HomePage() {
  const licensed = await licensedModules();
  const modules = Object.entries(moduleMenus).filter(([code]) => licensed?.has(code));

  return (
    <div>
      <h1 className="text-2xl font-semibold">{msg("app.title")}</h1>
      <p className="mt-1 text-slate-600">{msg("app.tagline")}</p>
      {licensed === null && <p className="mt-4 text-red-700">{msg("backend.down")}</p>}
      <div className="mt-6 grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        {modules.map(([code, menu]) => (
          <Link
            key={code}
            href={menu.items[0]?.href ?? "/"}
            className="rounded-lg border border-slate-200 bg-white p-5 shadow-sm hover:border-brand-600"
          >
            <p className="font-medium">{msg(menu.title)}</p>
            <p className="mt-1 text-sm text-slate-500">{menu.items.map((i) => msg(i.label)).join(" · ")}</p>
          </Link>
        ))}
      </div>
    </div>
  );
}
