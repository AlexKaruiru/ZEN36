"use client";

import { usePathname, useRouter } from "next/navigation";
import {
  Activity,
  type AnchorHTMLAttributes,
  createContext,
  type FormEvent,
  type MouseEvent,
  type ReactNode,
  Suspense,
  startTransition,
  useCallback,
  useContext,
  useEffect,
  useLayoutEffect,
  useMemo,
  useRef,
  useState,
} from "react";
import { Alert, Button, Card, ConfirmDialog, EmptyState, Skeleton, toast } from "@/components/ui";
import type { ModuleEntitlement } from "@/lib/api/types";
import { msg } from "@/lib/i18n/msg";
import { type Access, homePath, isOffered, matchScreen, toAccess } from "@/lib/screens";
import { closeTabs, type OpenTab, openTab, restoreTabs, tabLimit } from "./tabs";

interface Workspace {
  tabs: OpenTab[];
  /** Address of the tab on show; null on a page outside the workspace. */
  active: string | null;
  /** Addresses of tabs with work that is not saved. */
  unsaved: ReadonlySet<string>;
  userName: string;
  /** What the user may use; null when the backend cannot be reached. */
  access: Access | null;
  open: (path: string) => void;
  /** Asks first when any of them has unsaved work. */
  close: (paths: string[]) => void;
  /** Signing out was confirmed: the browser need not ask about unsaved work again. */
  leaveWithoutAsking: () => void;
}

const WorkspaceContext = createContext<Workspace | null>(null);

export function useWorkspace(): Workspace {
  const value = useContext(WorkspaceContext);
  if (!value) throw new Error("useWorkspace needs <WorkspaceProvider>");
  return value;
}

interface ScreenTab {
  path: string;
  params: Record<string, string>;
  /**
   * Typing in a <form> marks the tab as unsaved by itself. Call setUnsaved(false) after a save SUCCEEDED (not on submit:
   * a refused save must stay marked), and setUnsaved(true) for edits made outside a form.
   */
  setUnsaved: (unsaved: boolean) => void;
  close: () => void;
}

const ScreenTabContext = createContext<ScreenTab | null>(null);

/** For a screen: its own tab. */
export function useScreenTab(): ScreenTab {
  const value = useContext(ScreenTabContext);
  if (!value) throw new Error("useScreenTab is for screens shown in a tab");
  return value;
}

const titleOf = (path: string) => {
  const match = matchScreen(path);
  return match ? msg(match.screen.title) : path;
};

interface WorkspaceProviderProps {
  userName: string;
  /** From the backend; null when it cannot be reached. */
  loaded: { modules: ModuleEntitlement[]; permissions: string[] } | null;
  children: ReactNode;
}

export function WorkspaceProvider({ userName, loaded, children }: WorkspaceProviderProps) {
  const storageKey = `zen36-tabs-${userName}`; // the next user on this browser starts with their own tabs
  const path = usePathname();
  const active = matchScreen(path) ? path : null;
  const [state, setState] = useState<{ tabs: OpenTab[]; seen: string | null; evicted: string[] }>({
    tabs: [{ path: homePath, used: 0 }],
    seen: null,
    evicted: [],
  });
  const [unsaved, setUnsavedTabs] = useState<ReadonlySet<string>>(new Set());
  const [asking, setAsking] = useState<string[]>([]);
  const leaving = useRef(false);

  // The address decides which tab shows (menu, link, Back button, typed address). Done while rendering, not in an
  // effect, so the new tab is there in the same paint.
  if (active !== state.seen) {
    const phone = typeof window !== "undefined" && !window.matchMedia("(min-width: 48rem)").matches;
    const next =
      active === null
        ? { tabs: state.tabs, closed: [] }
        : openTab(state.tabs, active, phone ? tabLimit.phone : tabLimit.wide, unsaved);
    setState({ tabs: next.tabs, seen: active, evicted: next.closed });
  }

  useEffect(() => {
    if (state.evicted.length === 0) return;
    toast.info(msg("tabs.closedOldest", { titles: state.evicted.map(titleOf).join(", ") }));
  }, [state.evicted]);

  // A reload keeps the list of open tabs; what was typed in them is gone (the browser asks before that).
  const [restored, setRestored] = useState(false);
  useEffect(() => {
    setState((s) => ({
      ...s,
      tabs: restoreTabs(s.tabs, sessionStorage.getItem(storageKey), (p) => matchScreen(p) !== null),
    }));
    setRestored(true);
  }, [storageKey]);
  useEffect(() => {
    if (restored) sessionStorage.setItem(storageKey, JSON.stringify(state.tabs.map((t) => t.path)));
  }, [restored, state.tabs, storageKey]);

  useEffect(() => {
    if (unsaved.size === 0) return;
    const ask = (event: BeforeUnloadEvent) => !leaving.current && event.preventDefault();
    window.addEventListener("beforeunload", ask);
    return () => window.removeEventListener("beforeunload", ask);
  }, [unsaved]);

  useEffect(() => {
    if (active) document.title = `${titleOf(active)} · ${msg("app.title")}`;
  }, [active]);

  const leaveWithoutAsking = useCallback(() => {
    leaving.current = true;
  }, []);

  const setUnsaved = useCallback((tab: string, value: boolean) => {
    setUnsavedTabs((all) => {
      if (all.has(tab) === value) return all;
      const next = new Set(all);
      if (value) next.add(tab);
      else next.delete(tab);
      return next;
    });
  }, []);

  const open = useCallback((to: string) => {
    // Next.js follows pushState: usePathname changes without asking the server for anything.
    if (to !== window.location.pathname) window.history.pushState(null, "", to);
  }, []);

  const closeNow = (paths: string[]) => {
    const next = closeTabs(state.tabs, paths, active ?? homePath);
    setAsking([]);
    // Next.js changes the address in a transition: do the same here, so the closed screen and the next one swap at once.
    startTransition(() => {
      setState((s) => ({ ...s, tabs: next.tabs }));
      setUnsavedTabs((all) => new Set([...all].filter((p) => !paths.includes(p))));
    });
    if (active !== null && next.active !== active) window.history.replaceState(null, "", next.active);
  };
  const close = (paths: string[]) => (paths.some((p) => unsaved.has(p)) ? setAsking(paths) : closeNow(paths));

  const access = useMemo(() => loaded && toAccess(loaded.modules, loaded.permissions), [loaded]);
  const atRisk = asking.filter((p) => unsaved.has(p)).map(titleOf);

  return (
    <WorkspaceContext
      value={{ tabs: state.tabs, active, unsaved, userName, access, open, close, leaveWithoutAsking }}
    >
      <SetUnsavedContext value={setUnsaved}>{children}</SetUnsavedContext>
      <ConfirmDialog
        open={asking.length > 0}
        onOpenChange={() => setAsking([])}
        title={msg("tabs.unsavedTitle")}
        description={msg("tabs.unsavedBody", { titles: atRisk.join(", ") })}
        confirmLabel={msg("tabs.closeAnyway")}
        danger
        onConfirm={() => closeNow(asking)}
      />
    </WorkspaceContext>
  );
}

const SetUnsavedContext = createContext<(tab: string, unsaved: boolean) => void>(() => {});

/** Every open screen. Those not on show are hidden but alive, so what was typed in them stays. */
export function WorkspaceScreens({ children }: { children: ReactNode }) {
  const { tabs, active } = useWorkspace();
  const scroll = useRef(new Map<string, number>());

  useEffect(() => {
    const remember = () => active && scroll.current.set(active, window.scrollY);
    window.addEventListener("scroll", remember, { passive: true });
    return () => window.removeEventListener("scroll", remember);
  }, [active]);
  useEffect(() => {
    for (const path of scroll.current.keys()) {
      if (!tabs.some((t) => t.path === path)) scroll.current.delete(path); // opened again, it starts at the top
    }
  }, [tabs]);
  useLayoutEffect(() => {
    if (active) window.scrollTo({ top: scroll.current.get(active) ?? 0, behavior: "instant" });
  }, [active]);

  return (
    <>
      {tabs.map((tab) => (
        <Activity key={tab.path} mode={tab.path === active ? "visible" : "hidden"} name={tab.path}>
          <TabPanel path={tab.path} />
        </Activity>
      ))}
      {active === null && children}
    </>
  );
}

export const tabId = (path: string) => `tab${path.replaceAll("/", "-")}`;
export const panelId = (path: string) => `panel${path.replaceAll("/", "-")}`;

function TabPanel({ path }: { path: string }) {
  const { access, close } = useWorkspace();
  const report = useContext(SetUnsavedContext);
  const match = matchScreen(path);
  const tab = useMemo<ScreenTab>(
    () => ({
      path,
      params: matchScreen(path)?.params ?? {},
      setUnsaved: (value) => report(path, value),
      close: () => close([path]),
    }),
    [path, report, close],
  );
  if (!match) return null;
  const { component: Component } = match.screen;

  // Search and filter forms opt out with data-unsaved-ignore.
  const typed = (event: FormEvent) => {
    const form = (event.target as Element).closest("form");
    if (form && !form.closest("[data-unsaved-ignore]")) report(path, true);
  };

  return (
    <div role="tabpanel" id={panelId(path)} aria-labelledby={tabId(path)} onInput={typed} onChange={typed}>
      {!isOffered(match.screen, access) ? (
        access ? (
          <Card>
            <EmptyState title={msg("module.denied.title")} description={msg("module.denied.body")} />
          </Card>
        ) : (
          <BackendDown />
        )
      ) : (
        <ScreenTabContext value={tab}>
          <Suspense fallback={<Skeleton className="h-64 w-full" />}>
            <Component />
          </Suspense>
        </ScreenTabContext>
      )}
    </div>
  );
}

export function BackendDown() {
  const router = useRouter();
  return (
    <Alert tone="danger">
      <p>{msg("backend.down")}</p>
      <Button variant="secondary" size="sm" onClick={() => router.refresh()}>
        {msg("common.retry")}
      </Button>
    </Alert>
  );
}

/** A link to a screen: opens or shows its tab at once. Ctrl-click and middle-click still open a browser tab. */
export function ScreenLink({
  href,
  onClick,
  ...props
}: AnchorHTMLAttributes<HTMLAnchorElement> & { href: string }) {
  const { open } = useWorkspace();
  const go = (event: MouseEvent<HTMLAnchorElement>) => {
    onClick?.(event);
    if (event.defaultPrevented || event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey)
      return;
    event.preventDefault();
    open(href);
  };
  return <a href={href} onClick={go} {...props} />;
}
