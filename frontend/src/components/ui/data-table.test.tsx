// @vitest-environment jsdom
import "@testing-library/jest-dom/vitest";
import { cleanup, render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, expect, it } from "vitest";
import { DataTable } from "./data-table";

afterEach(cleanup);

const rows = Array.from({ length: 30 }, (_, i) => ({ id: `r${i + 1}`, code: `C${i + 1}` }));
const table = (list: typeof rows, names: Record<string, string> = {}) => (
  <DataTable
    label="Things"
    columns={[
      { accessorKey: "id", header: "Id", meta: { primary: true } },
      { id: "name", header: "Name", accessorFn: (r) => names[r.code] ?? r.code },
    ]}
    rows={list}
    rowId={(r) => r.id}
    pageSize={10}
  />
);
const shown = () => within(screen.getByRole("table")).getAllByRole("row").length - 1;
const has = (text: string) => within(screen.getByRole("table")).queryByText(text) !== null;

it("shows and finds a name that loads after the rows", async () => {
  const user = userEvent.setup();
  const { rerender } = render(table(rows));
  expect(has("C1")).toBe(true);
  rerender(table(rows, { C1: "Acme" }));
  expect(has("Acme")).toBe(true);
  await user.type(screen.getByRole("searchbox"), "acme");
  expect(shown()).toBe(1);
});

it("keeps the page when the screen draws again, and starts over for a search or another list", async () => {
  const user = userEvent.setup();
  const { rerender } = render(table(rows));
  await user.click(screen.getByRole("button", { name: /next/i }));
  expect(has("r11")).toBe(true);
  rerender(table(rows));
  expect(has("r11")).toBe(true);
  await user.type(screen.getByRole("searchbox"), "r2");
  expect(has("r2")).toBe(true);
  await user.clear(screen.getByRole("searchbox"));
  await user.click(screen.getByRole("button", { name: /next/i }));
  rerender(table(rows.slice(0, 12)));
  expect(has("r1")).toBe(true);
});

it("keeps the buttons in its cells when the screen draws again", () => {
  const withButton = () => (
    <DataTable
      label="Things"
      columns={[{ id: "act", header: "Action", cell: ({ row }) => <button type="button">{row.id}</button> }]}
      rows={rows}
      rowId={(r) => r.id}
    />
  );
  const { rerender } = render(withButton());
  const [before] = screen.getAllByRole("button", { name: "r1" });
  rerender(withButton());
  expect(screen.getAllByRole("button", { name: "r1" })[0]).toBe(before);
});
