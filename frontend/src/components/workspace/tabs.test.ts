import { describe, expect, it } from "vitest";
import { closeTabs, type OpenTab, openTab, restoreTabs } from "./tabs";

const none: ReadonlySet<string> = new Set();
const opened = (...paths: string[]) =>
  paths.reduce<OpenTab[]>((tabs, p) => openTab(tabs, p, 99, none).tabs, [{ path: "/", used: 0 }]);
const paths = (tabs: OpenTab[]) => tabs.map((t) => t.path);

describe("openTab", () => {
  it("goes back to a screen that is open instead of opening it twice", () =>
    expect(paths(openTab(opened("/a", "/b"), "/a", 9, none).tabs)).toEqual(["/", "/a", "/b"]));

  it("closes the one used longest ago when there are too many", () => {
    const tabs = openTab(opened("/a", "/b", "/c"), "/a", 9, none).tabs; // /b is now the oldest
    const next = openTab(tabs, "/d", 4, none);
    expect([paths(next.tabs), next.closed]).toEqual([["/", "/a", "/c", "/d"], ["/b"]]);
  });

  it("never closes unsaved work or home to make room", () => {
    const next = openTab(opened("/a", "/b"), "/c", 3, new Set(["/a", "/b"]));
    expect([paths(next.tabs), next.closed]).toEqual([["/", "/a", "/b", "/c"], []]);
  });
});

describe("closeTabs", () => {
  it("shows the one used last when the current one closes", () =>
    expect(closeTabs(openTab(opened("/a", "/b", "/c"), "/a", 9, none).tabs, ["/a"], "/a").active).toBe("/c"));
  it("stays where it is when another one closes", () =>
    expect(closeTabs(opened("/a", "/b"), ["/a"], "/b").active).toBe("/b"));
  it("always keeps home", () =>
    expect(paths(closeTabs(opened("/a"), ["/", "/a"], "/a").tabs)).toEqual(["/"]));
});

describe("restoreTabs", () => {
  const known = (p: string) => p !== "/gone";
  it("brings back the earlier tabs, without unknown or repeated ones", () =>
    expect(paths(restoreTabs(opened("/b"), '["/","/a","/b","/gone","/a",7]', known))).toEqual([
      "/",
      "/a",
      "/b",
    ]));
  it.each([null, "not json", "{}"])("ignores unreadable storage: %s", (saved) =>
    expect(paths(restoreTabs(opened("/a"), saved, known))).toEqual(["/", "/a"]),
  );
});
