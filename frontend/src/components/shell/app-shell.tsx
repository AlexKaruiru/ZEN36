import type { ReactNode } from "react";
import { SessionGuard } from "@/components/session/session-guard";
import { TabBar } from "@/components/workspace/tab-bar";
import { WorkspaceProvider, WorkspaceScreens } from "@/components/workspace/workspace";
import { loadAccess } from "@/lib/api/server";
import { msg } from "@/lib/i18n/msg";
import { currentSession } from "@/lib/session/current";
import { menuPrefs } from "@/lib/theme/appearance";
import { MenuProvider } from "./menu-state";
import { MobileMenu, Sidebar } from "./navigation";
import { ScreenSearchProvider } from "./screen-search";
import { UserBar } from "./user-bar";

/** Header, side menu, the open screens as tabs. Modules, order and entries come from the backend. */
export async function AppShell({ children }: { children: ReactNode }) {
  const userName = (await currentSession())?.userName ?? "";
  const loaded = await loadAccess();
  const access = loaded && {
    modules: loaded.modules,
    permissions: loaded.me.permissions,
    branches: loaded.me.branches,
  };
  return (
    <WorkspaceProvider userName={userName} loaded={access}>
      <SessionGuard userName={userName} company={loaded?.me.companyName ?? ""} />
      <MenuProvider prefs={await menuPrefs(userName)}>
        <ScreenSearchProvider>
          <div className="flex min-h-dvh">
            <a
              href="#content"
              className="sr-only z-50 rounded-md bg-primary px-4 py-2 text-on-primary focus:not-sr-only focus:fixed focus:top-2 focus:left-2"
            >
              {msg("nav.skip")}
            </a>
            <Sidebar />
            <div className="flex min-w-0 flex-1 flex-col">
              <header className="sticky top-0 z-30 flex h-14 items-center gap-2 border-line border-b bg-surface px-3 sm:px-6 print:hidden">
                <MobileMenu />
                <UserBar displayName={loaded?.me.displayName ?? userName} />
              </header>
              <TabBar />
              <main id="content" className="mx-auto w-full max-w-7xl flex-1 px-4 py-6 sm:px-6 lg:px-8">
                <WorkspaceScreens>{children}</WorkspaceScreens>
              </main>
            </div>
          </div>
        </ScreenSearchProvider>
      </MenuProvider>
    </WorkspaceProvider>
  );
}
