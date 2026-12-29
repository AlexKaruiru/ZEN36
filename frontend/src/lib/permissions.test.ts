import { readdirSync, readFileSync } from "node:fs";
import { expect, it } from "vitest";
import en from "./i18n/en.json";
import { groupPermissions, splitPermission, togglePermission } from "./permissions";
import { modules } from "./screens";
import { makePassword } from "./temporary-password";

const folder = "../modules/";
const manifests = readdirSync(folder)
  .filter((f) => f.endsWith(".json"))
  .map((f) => JSON.parse(readFileSync(folder + f, "utf8")) as { code: string; permissions: string[] });

it("has a readable name for every permission of every module", () => {
  const missing = manifests
    .flatMap((m) => m.permissions)
    .flatMap((p) => {
      const { area, action } = splitPermission(p);
      return [`perm.area.${area}`, `perm.${action}`];
    })
    .filter((id) => !(id in en));
  expect([...new Set(missing)]).toEqual([]);
  expect(manifests.map((m) => m.code).filter((c) => !modules[c])).toEqual([]);
});

it("gives no two permissions of a module the same name", () => {
  const names = manifests.flatMap((m) =>
    m.permissions.map((p) => {
      const { module, area, action } = splitPermission(p);
      return `${module} ${area} ${action}`;
    }),
  );
  expect(new Set(names).size).toBe(names.length);
});

it("groups by module and area, looking first", () => {
  const [fin, hms] = groupPermissions([
    "fin.ar.edit",
    "fin.ar.view",
    "fin.bank.view",
    "hms.lab",
    "hms.lab.verify",
  ]);
  expect(fin?.areas).toEqual([
    { area: "ar", permissions: ["fin.ar.view", "fin.ar.edit"] },
    { area: "bank", permissions: ["fin.bank.view"] },
  ]);
  expect(hms?.areas).toEqual([{ area: "lab", permissions: ["hms.lab", "hms.lab.verify"] }]);
});

it("brings View along with an action, and takes the actions away with it", () => {
  const area = ["fin.ar.view", "fin.ar.edit", "fin.ar.approve"];
  const edit = togglePermission(new Set(["pos.view"]), "fin.ar.edit", area);
  expect([...edit].sort()).toEqual(["fin.ar.edit", "fin.ar.view", "pos.view"]);
  expect([...togglePermission(edit, "fin.ar.edit", area)].sort()).toEqual(["fin.ar.view", "pos.view"]);
  expect([...togglePermission(edit, "fin.ar.view", area)]).toEqual(["pos.view"]);
});

it("lets people ask for their own leave without seeing everyone's", () => {
  const area = ["hr.leave.view", "hr.leave.request", "hr.leave.manage"];
  const own = togglePermission(new Set(), "hr.leave.request", area);
  expect([...own]).toEqual(["hr.leave.request"]);
  const manager = togglePermission(own, "hr.leave.manage", area);
  expect(manager).toContain("hr.leave.view");
  expect([...togglePermission(manager, "hr.leave.view", area)]).toEqual(["hr.leave.request"]);
});

it("makes temporary passwords that fit every rule and differ", () => {
  const made = Array.from({ length: 50 }, makePassword);
  expect(new Set(made).size).toBe(50);
  for (const p of made) expect(p).toMatch(/^([A-Z][a-z][2-9][a-z]-?){3}$/);
  expect(made[0]).toHaveLength(14);
});
