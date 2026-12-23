import {
  Banknote,
  BarChart3,
  BookOpenText,
  BriefcaseBusiness,
  Building2,
  Files,
  GraduationCap,
  Handshake,
  Home,
  KeyRound,
  Landmark,
  type LucideIcon,
  NotebookPen,
  Package,
  Palette,
  ReceiptText,
  Scale,
  Settings,
  ShoppingCart,
  Stethoscope,
  Store,
  Truck,
  Users,
} from "lucide-react";
import { type ComponentType, type LazyExoticComponent, lazy } from "react";
import type { ModuleEntitlement } from "./api/types";
import type { msg } from "./i18n/msg";
import { plannedScreens } from "./planned-screens";

type MessageId = Parameters<typeof msg>[0];

export interface Screen {
  /** ":name" matches one part of the address, e.g. "/ledger/journals/:id"; read it with useScreenTab().params. */
  path: string;
  title: MessageId;
  /** On its tab; the module's icon when left out. */
  icon?: LucideIcon;
  /** Licence code. The screen is offered only when the backend says the module is on (the backend enforces). */
  module?: string;
  /** Shown in the side menu under its module. */
  menu?: boolean;
  /** Heading above it inside the module's submenu. Screens with the same heading stand together. */
  section?: MessageId;
  /** Other words people look for it by, for the menu search. */
  find?: MessageId;
  /** Permissions that let a user in; any one is enough. The names the backend checks (modules/*.json). */
  needs?: string[];
  /** Not built yet: development only. */
  planned?: boolean;
  component: LazyExoticComponent<ComponentType>;
}

/** Names and icons. Same codes as modules/*.json; which ones a client has, and their order, comes from the backend. */
export const modules: Record<string, { title: MessageId; group: MessageId; icon: LucideIcon }> = {
  fin: { title: "module.fin", group: "group.money", icon: Landmark },
  proc: { title: "module.proc", group: "group.operations", icon: Truck },
  sales: { title: "module.sales", group: "group.operations", icon: ShoppingCart },
  inv: { title: "module.inv", group: "group.operations", icon: Package },
  fa: { title: "module.fa", group: "group.money", icon: Building2 },
  hr: { title: "module.hr", group: "group.people", icon: Users },
  prj: { title: "module.prj", group: "group.operations", icon: BriefcaseBusiness },
  crm: { title: "module.crm", group: "group.people", icon: Handshake },
  pos: { title: "module.pos", group: "group.operations", icon: Store },
  edu: { title: "module.edu", group: "group.industry", icon: GraduationCap },
  hms: { title: "module.hms", group: "group.industry", icon: Stethoscope },
  bnk: { title: "module.bnk", group: "group.industry", icon: Banknote },
  tax: { title: "module.tax", group: "group.money", icon: ReceiptText },
  legal: { title: "module.legal", group: "group.office", icon: Scale },
  edms: { title: "module.edms", group: "group.office", icon: Files },
  rpt: { title: "module.rpt", group: "group.office", icon: BarChart3 },
  core: { title: "module.core", group: "group.system", icon: Settings },
};

export const homePath = "/";

/**
 * EVERY SCREEN OF THE APP. Each opens in its own tab and stays alive while the user works in another. To add one: write
 * the component in src/screens and list it here; the menu, the tabs and the address follow. More exact paths come first.
 */
const built: Screen[] = [
  { path: homePath, title: "nav.home", icon: Home, component: lazy(() => import("@/screens/home")) },
  {
    path: "/ledger/accounts",
    title: "menu.fin.accounts",
    icon: BookOpenText,
    module: "fin",
    menu: true,
    section: "section.general_ledger",
    find: "find.fin.accounts",
    needs: ["fin.accounts.view"],
    component: lazy(() => import("@/screens/ledger/accounts")),
  },
  {
    path: "/ledger/journals/new",
    title: "menu.fin.journals",
    icon: NotebookPen,
    module: "fin",
    menu: true,
    section: "section.general_ledger",
    find: "find.fin.journals",
    needs: ["fin.journals.post"],
    component: lazy(() => import("@/screens/ledger/journal-new")),
  },
  {
    path: "/settings/appearance",
    title: "appearance.title",
    icon: Palette,
    find: "find.appearance",
    component: lazy(() => import("@/screens/settings/appearance")),
  },
  {
    path: "/settings/password",
    title: "password.title",
    icon: KeyRound,
    component: lazy(() => import("@/screens/settings/password")),
  },
];

export const screens = process.env.NODE_ENV === "production" ? built : [...built, ...plannedScreens];

/** The screen at an address, with the values of its ":name" parts; null when there is none. */
export function matchScreen(
  path: string,
  all = screens,
): { screen: Screen; params: Record<string, string> } | null {
  const parts = path.split("/");
  for (const screen of all) {
    const wanted = screen.path.split("/");
    if (wanted.length !== parts.length) continue;
    const params: Record<string, string> = {};
    const fits = wanted.every((w, i) => {
      const part = parts[i] ?? "";
      if (!w.startsWith(":")) return w === part;
      params[w.slice(1)] = part;
      return part !== "";
    });
    if (fits) return { screen, params };
  }
  return null;
}

export const iconOf = (screen: Screen): LucideIcon =>
  screen.icon ?? modules[screen.module ?? ""]?.icon ?? Files;

export interface MenuModule {
  code: string;
  title: MessageId;
  /** Heading above it in a long menu; modules with the same one stand together. */
  group: MessageId;
  icon: LucideIcon;
  sections: { title?: MessageId; screens: Screen[] }[];
}

/** What this user may use here. From the backend; null as a whole when it cannot be reached. */
export interface Access {
  /** The client's modules in menu order -> the only menu entries it sees there, or null for all (Licensing, Menu). */
  modules: ReadonlyMap<string, readonly string[] | null>;
  /** What the user's roles allow. */
  permissions: ReadonlySet<string>;
}

export const toAccess = (modules: ModuleEntitlement[], permissions: string[]): Access => ({
  modules: new Map(modules.map((m) => [m.code, m.screens ?? null])),
  permissions: new Set(permissions),
});

/**
 * May this user open the screen: the client has the module, shows the entry, and a role allows it. Only so nobody walks
 * into a refusal; the backend checks every call. Screens that are never in the menu (one record, say) follow their module.
 */
export function isOffered(screen: Screen, access: Access | null): boolean {
  if (!screen.module) return true;
  if (!access?.modules.has(screen.module)) return false;
  const only = access.modules.get(screen.module);
  if (only && screen.menu && !only.includes(screen.path)) return false;
  return !screen.needs || screen.needs.some((p) => access.permissions.has(p));
}

/** The side menu: the client's modules in its order, each with the screens this user may open, under headings. */
export function menuOf(access: Access | null, all = screens): MenuModule[] {
  return [...(access?.modules ?? [])].flatMap(([code, only]) => {
    const module = modules[code];
    if (!module) return [];
    const offered = all.filter((s) => s.menu && s.module === code && isOffered(s, access));
    if (only) offered.sort((a, b) => only.indexOf(a.path) - only.indexOf(b.path));
    const sections: MenuModule["sections"] = [];
    for (const screen of offered) {
      const section = sections.find((s) => s.title === screen.section);
      if (section) section.screens.push(screen);
      else sections.push({ title: screen.section, screens: [screen] });
    }
    return sections.length > 0 ? [{ code, ...module, sections }] : [];
  });
}

/** With fewer modules than this, headings above them only take room. */
const groupFrom = 7;

/** The modules under their group headings, groups in the order their first module has; one group without heading if few. */
export function groupMenu(menu: MenuModule[]): { title?: MessageId; modules: MenuModule[] }[] {
  if (menu.length < groupFrom) return [{ modules: menu }];
  const titles = [...new Set(menu.map((m) => m.group))];
  return titles.map((title) => ({ title, modules: menu.filter((m) => m.group === title) }));
}
