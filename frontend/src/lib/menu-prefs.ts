import { matchScreen } from "./screens";

/** How this user left the menu. Kept in cookies, so the server already draws it that way. */
export interface MenuPrefs {
  collapsed: boolean;
  /** What was opened (true) or folded (false) by hand: "fin", or "fin/section.payables". */
  open: Record<string, boolean>;
  /** Addresses of pinned screens, in the order they were pinned. */
  favourites: string[];
}

/** Per user: the next one on this computer has their own. */
export function menuCookies(userName: string) {
  const user = userName.replace(/[^a-z0-9._-]/gi, "_");
  return { collapsed: `zen36-menu-${user}`, open: `zen36-open-${user}`, favourites: `zen36-pinned-${user}` };
}

export const maxFavourites = 20;

const list = (value: string | undefined) => (value ?? "").split(",").filter(Boolean);

/** Cookies are outside our control: whatever makes no sense is left out. */
export function readMenuPrefs(userName: string, cookie: (name: string) => string | undefined): MenuPrefs {
  const names = menuCookies(userName);
  const favourites = list(cookie(names.favourites)).filter((path) => matchScreen(path)?.screen.path === path);
  return {
    collapsed: cookie(names.collapsed) === "collapsed",
    open: Object.fromEntries(
      list(cookie(names.open))
        .filter((key) => /^[+-][\w./-]{1,60}$/.test(key))
        .map((key) => [key.slice(1), key.startsWith("+")]),
    ),
    favourites: [...new Set(favourites)].slice(0, maxFavourites),
  };
}

export const writeOpen = (open: MenuPrefs["open"]) =>
  Object.entries(open)
    .map(([key, value]) => (value ? "+" : "-") + key)
    .join(",");
