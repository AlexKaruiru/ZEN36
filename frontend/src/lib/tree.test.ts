import { expect, it } from "vitest";
import { toTree } from "./tree";

it("puts rows under their parents, also when a child comes first, and keeps orphans", () => {
  const rows = [
    { id: "dept", parent: "branch" },
    { id: "hq", parent: null },
    { id: "branch", parent: "hq" },
    { id: "lost", parent: "gone" },
  ];
  const names = (nodes: ReturnType<typeof toTree<(typeof rows)[number]>>): unknown[] =>
    nodes.map((n) => [n.row.id, names(n.children)]);
  expect(
    names(
      toTree(
        rows,
        (r) => r.id,
        (r) => r.parent,
      ),
    ),
  ).toEqual([
    ["hq", [["branch", [["dept", []]]]]],
    ["lost", []],
  ]);
});
