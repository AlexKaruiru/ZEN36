import en from "./i18n/en.json";
import { msg } from "./i18n/msg";

type MessageId = Parameters<typeof msg>[0];

/** In a role: every permission of the client's modules, later ones too. */
export const everything = "*";

/**
 * "fin.journals.post" -> area "journals", action "post". A few have no action ("hms.triage": using it at all) or no area
 * ("pos.view": the module as a whole).
 */
export function splitPermission(permission: string) {
  const [module = "", first = "", action] = permission.split(".");
  if (action) return { module, area: first, action };
  return `perm.area.${first}` in en
    ? { module, area: first, action: "use" }
    : { module, area: "general", action: first };
}

// The names come from modules/*.json, so the texts cannot be checked by type; permissions.test.ts checks that all are there.
const text = (id: string) => (id in en ? msg(id as MessageId) : (id.split(".").at(-1) ?? id));
export const areaName = (area: string) => text(`perm.area.${area}`);
export const actionName = (action: string) => text(`perm.${action}`);

export interface PermissionModule {
  code: string;
  permissions: string[];
  areas: { area: string; permissions: string[] }[];
}

/** By module and area; what lets people look comes first. */
export function groupPermissions(permissions: string[]): PermissionModule[] {
  const modules = new Map<string, Map<string, string[]>>();
  for (const permission of permissions) {
    const { module, area } = splitPermission(permission);
    const areas = modules.get(module) ?? new Map<string, string[]>();
    modules.set(module, areas.set(area, [...(areas.get(area) ?? []), permission]));
  }
  const viewFirst = (a: string, b: string) => Number(isView(b)) - Number(isView(a));
  return [...modules].map(([code, areas]) => ({
    code,
    permissions: [...areas.values()].flat(),
    areas: [...areas].map(([area, all]) => ({ area, permissions: all.sort(viewFirst) })),
  }));
}

const isView = (permission: string) => permission.endsWith(".view");

/** For everybody's own leave and clocking: "View" would show them everyone's. */
const standAlone = ["hr.leave.request", "hr.attendance.clock", "hr.attendance.screen"];

/**
 * Ticks or unticks one. Nobody can post journals they cannot see, so an action brings "View" of its area with it, and without
 * "View" the rest of the area goes too.
 */
export function togglePermission(
  chosen: ReadonlySet<string>,
  permission: string,
  area: string[],
): Set<string> {
  const next = new Set(chosen);
  const view = area.find(isView);
  if (!next.delete(permission)) {
    next.add(permission);
    if (view && !standAlone.includes(permission)) next.add(view);
  } else if (permission === view) {
    for (const p of area) if (!standAlone.includes(p)) next.delete(p);
  }
  return next;
}
