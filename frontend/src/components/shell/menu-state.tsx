"use client";

import { createContext, type ReactNode, useCallback, useContext, useMemo, useState } from "react";
import { toast } from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import { msg } from "@/lib/i18n/msg";
import { type MenuPrefs, maxFavourites, menuCookies, writeOpen } from "@/lib/menu-prefs";
import { remember } from "@/lib/remember";
import { isOffered, type MenuModule, matchScreen, type Screen } from "@/lib/screens";

/** Modules with more screens than this start with their sections folded. */
const foldFrom = 10;

export const sectionKey = (module: string, section?: string) => `${module}/${section ?? ""}`;

interface MenuState {
  collapsed: boolean;
  setCollapsed: (collapsed: boolean) => void;
  isModuleOpen: (module: MenuModule) => boolean;
  isSectionOpen: (module: MenuModule, section?: string) => boolean;
  setOpen: (key: string, open: boolean) => void;
  foldAll: (modules: MenuModule[]) => void;
  favourites: Screen[];
  isFavourite: (path: string) => boolean;
  toggleFavourite: (path: string) => void;
}

const MenuContext = createContext<MenuState | null>(null);

export function useMenu(): MenuState {
  const value = useContext(MenuContext);
  if (!value) throw new Error("useMenu needs <MenuProvider>");
  return value;
}

/** What is open, folded and pinned; shared by the side menu, the icon strip and the phone drawer. */
export function MenuProvider({ prefs, children }: { prefs: MenuPrefs; children: ReactNode }) {
  const { active, access, userName } = useWorkspace();
  const names = useMemo(() => menuCookies(userName), [userName]);
  const [collapsed, setCollapsedState] = useState(prefs.collapsed);
  const [pinned, setPinned] = useState(prefs.favourites);

  // Going to a screen opens the module and section it is in; the user may fold them again.
  const place = (path: string | null) => {
    const screen = path ? matchScreen(path)?.screen : undefined;
    if (!screen?.module || !screen.menu) return {};
    return { [screen.module]: true, [sectionKey(screen.module, screen.section)]: true };
  };
  const [state, setState] = useState(() => ({ open: { ...prefs.open, ...place(active) }, seen: active }));
  if (state.seen !== active) setState({ open: { ...state.open, ...place(active) }, seen: active });
  const { open } = state;

  const setCollapsed = useCallback(
    (next: boolean) => {
      setCollapsedState(next);
      remember(names.collapsed, next ? "collapsed" : "full");
    },
    [names],
  );

  const value = useMemo<MenuState>(() => {
    const change = (next: Record<string, boolean>) => {
      setState((s) => ({ ...s, open: next }));
      remember(names.open, writeOpen(next));
    };
    return {
      collapsed,
      setCollapsed,
      isModuleOpen: (m) => open[m.code] ?? false,
      isSectionOpen: (m, section) =>
        open[sectionKey(m.code, section)] ?? m.sections.reduce((n, s) => n + s.screens.length, 0) <= foldFrom,
      setOpen: (key, isOpen) => change({ ...open, [key]: isOpen }),
      foldAll: (modules) => change(Object.fromEntries(modules.map((m) => [m.code, false]))),
      favourites: pinned.flatMap((path) => {
        const screen = matchScreen(path)?.screen;
        return screen && isOffered(screen, access) ? [screen] : [];
      }),
      isFavourite: (path) => pinned.includes(path),
      toggleFavourite: (path) => {
        const has = pinned.includes(path);
        if (!has && pinned.length >= maxFavourites) {
          toast.info(msg("menu.favouritesFull", { max: maxFavourites }));
          return;
        }
        const next = has ? pinned.filter((p) => p !== path) : [...pinned, path];
        setPinned(next);
        remember(names.favourites, next.join(","));
      },
    };
  }, [collapsed, setCollapsed, open, pinned, access, names]);

  return <MenuContext value={value}>{children}</MenuContext>;
}
