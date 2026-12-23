import { readdirSync, readFileSync } from "node:fs";
import { describe, expect, it } from "vitest";
import { msg } from "./i18n/msg";
import {
  isOffered,
  matchScreen,
  menuOf,
  modules,
  type Screen,
  screens,
  searchable,
  toAccess,
} from "./screens";

const manifests = readdirSync("../modules")
  .filter((f) => f.endsWith(".json"))
  .map(
    (f) =>
      JSON.parse(readFileSync(`../modules/${f}`, "utf8")) as {
        code: string;
        permissions: string[];
        menus?: { route: string }[];
      },
  );

describe("the list of screens", () => {
  it("has every address once, and each address leads to its own screen", () => {
    expect(new Set(screens.map((s) => s.path)).size).toBe(screens.length);
    for (const s of screens) expect(matchScreen(s.path)?.screen.path).toBe(s.path);
  });

  it("gives no two screens of a module the same name", () => {
    const names = screens.map((s) => `${s.module}: ${msg(s.title)}`);
    expect(names.filter((n, i) => names.indexOf(n) !== i)).toEqual([]);
  });

  it("asks only for permissions the backend knows, of the screen's own module", () => {
    const known = manifests.flatMap((m) => m.permissions);
    for (const s of screens) {
      for (const p of s.needs ?? []) {
        expect(known, `${s.path} needs ${p}`).toContain(p);
        expect(p.startsWith(`${s.module}.`), `${s.path} needs ${p}`).toBe(true);
      }
    }
  });

  it("knows the same modules and menu addresses as modules/*.json", () => {
    expect(Object.keys(modules).sort()).toEqual(manifests.map((m) => m.code).sort());
    for (const m of manifests)
      for (const { route } of m.menus ?? []) expect(matchScreen(route)?.screen.module, route).toBe(m.code);
  });
});

describe("menuOf", () => {
  const client = (modules: Record<string, string[] | null>) =>
    toAccess(
      Object.entries(modules).map(([code, screens]) => ({ code, name: code, screens })),
      [],
    );
  const screen = (path: string, module: string, section?: Screen["section"], menu = true) =>
    ({ path, module, section, menu, title: "nav.home" }) as Screen;
  const all = [
    screen("/a", "fin", "section.receivables"),
    screen("/b", "fin", "section.payables"),
    screen("/c", "fin", "section.receivables"),
    screen("/hidden", "fin", undefined, false),
    screen("/d", "hr"),
  ];

  it("shows only licensed modules that have screens, with headings kept together", () => {
    const menu = menuOf(client({ fin: null, crm: null }), all);
    expect(menu.map((m) => m.code)).toEqual(["fin"]);
    expect(menu[0]?.sections.map((s) => [s.title, s.screens.map((x) => x.path)])).toEqual([
      ["section.receivables", ["/a", "/c"]],
      ["section.payables", ["/b"]],
    ]);
  });
  it("finds a screen outside the menu only where the list it belongs to is offered", () => {
    const some = [
      screen("/x", "fin"),
      screen("/x/new", "fin", undefined, false),
      screen("/x/:id", "fin", undefined, false),
    ];
    const found = (only: string[] | null) => searchable(client({ fin: only }), some).map((s) => s.path);
    expect(found(null)).toEqual(["/x", "/x/new"]);
    expect(found(["/other"])).toEqual([]);
  });
  it("keeps the client's order of modules and entries, and leaves the rest out", () => {
    const set = client({ hr: null, fin: ["/c", "/b", "/typo"] });
    expect(
      menuOf(set, all).map((m) => [m.code, m.sections.flatMap((s) => s.screens.map((x) => x.path))]),
    ).toEqual([
      ["hr", ["/d"]],
      ["fin", ["/c", "/b"]],
    ]);
    expect(all.filter((s) => isOffered(s, set)).map((s) => s.path)).toEqual(["/b", "/c", "/hidden", "/d"]);
  });
  it("is empty when the backend cannot be reached", () => expect(menuOf(null, all)).toEqual([]));
});
