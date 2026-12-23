import { homePath } from "@/lib/screens";

/** An open screen. Its address is its identity: the same address is never open twice. */
export interface OpenTab {
  path: string;
  /** Higher = used more recently. */
  used: number;
}

/** Every open tab stays loaded, so there is a limit; phones have less memory. */
export const tabLimit = { wide: 12, phone: 6 };

const mostRecent = (tabs: OpenTab[]) => Math.max(0, ...tabs.map((t) => t.used));

/**
 * Opens a screen, or goes back to it when it is open already. Over the limit, the tab used longest ago closes; never the
 * home tab or one with unsaved changes (then the limit is passed rather than work lost).
 */
export function openTab(tabs: OpenTab[], path: string, limit: number, unsaved: ReadonlySet<string>) {
  const used = mostRecent(tabs) + 1;
  if (tabs.some((t) => t.path === path)) {
    return { tabs: tabs.map((t) => (t.path === path ? { path, used } : t)), closed: [] as string[] };
  }
  let next = [...tabs, { path, used }];
  const closed: string[] = [];
  while (next.length > limit) {
    const free = next.filter((t) => t.path !== homePath && t.path !== path && !unsaved.has(t.path));
    if (free.length === 0) break;
    const oldest = free.reduce((a, b) => (a.used <= b.used ? a : b));
    closed.push(oldest.path);
    next = next.filter((t) => t !== oldest);
  }
  return { tabs: next, closed };
}

/** Closes tabs (the home tab stays) and says which one to show: the current one, else the one used last. */
export function closeTabs(tabs: OpenTab[], paths: readonly string[], active: string) {
  const left = tabs.filter((t) => t.path === homePath || !paths.includes(t.path));
  if (left.some((t) => t.path === active)) return { tabs: left, active };
  return { tabs: left, active: left.reduce((a, b) => (a.used >= b.used ? a : b)).path };
}

/** The tabs of before a reload, put behind the ones open now; anything unreadable or unknown is left out. */
export function restoreTabs(
  tabs: OpenTab[],
  saved: string | null,
  known: (path: string) => boolean,
): OpenTab[] {
  let paths: unknown;
  try {
    paths = JSON.parse(saved ?? "[]");
  } catch {
    return tabs;
  }
  if (!Array.isArray(paths)) return tabs;
  const valid = [...new Set(paths)].filter((p): p is string => typeof p === "string" && known(p));
  const byPath = new Map(tabs.map((t) => [t.path, t]));
  return [
    ...(byPath.has(homePath) ? [byPath.get(homePath) as OpenTab] : []),
    ...valid.filter((p) => p !== homePath).map((path) => byPath.get(path) ?? { path, used: 0 }),
    ...tabs.filter((t) => t.path !== homePath && !valid.includes(t.path)),
  ];
}
