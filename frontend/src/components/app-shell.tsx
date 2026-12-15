import Link from "next/link";
import type { ReactNode } from "react";
import { licensedModules } from "@/lib/api/server";
import { msg } from "@/lib/i18n/msg";
import { moduleMenus } from "@/lib/modules";

/** Sidebar built from the licence the backend reports. Hiding a menu is cosmetic: the backend enforces. */
export async function AppShell({ children }: { children: ReactNode }) {
  const licensed = await licensedModules();

  return (
    <div className="flex min-h-screen">
      <aside className="w-60 shrink-0 border-r border-slate-200 bg-white p-4">
        <Link href="/" className="mb-6 block text-xl font-semibold text-brand-700">
          {msg("app.title")}
        </Link>
        {licensed === null && <p className="text-sm text-red-700">{msg("backend.down")}</p>}
        <nav className="space-y-5">
          {Object.entries(moduleMenus)
            .filter(([code]) => licensed?.has(code))
            .map(([code, menu]) => (
              <div key={code}>
                <p className="mb-1 text-xs font-medium uppercase tracking-wide text-slate-500">{msg(menu.title)}</p>
                <ul className="space-y-1">
                  {menu.items.map((item) => (
                    <li key={item.href}>
                      <Link
                        href={item.href}
                        className="block rounded px-2 py-1 text-sm hover:bg-brand-50 hover:text-brand-700"
                      >
                        {msg(item.label)}
                      </Link>
                    </li>
                  ))}
                </ul>
              </div>
            ))}
        </nav>
      </aside>
      <main className="flex-1 p-8">{children}</main>
    </div>
  );
}
