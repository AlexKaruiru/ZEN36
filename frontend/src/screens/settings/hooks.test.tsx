// @vitest-environment jsdom
import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { customersImport, itemsImport } from "@/screens/import/kinds";
import { fakeBackend, show } from "@/test/harness";
import HookScreen from "./apps/hook";
import NewHookScreen from "./apps/hook-new";
import { bestRecords, placesIn } from "./apps/sample";

const open = vi.fn();
const tab = { setTitle: () => {}, setUnsaved: () => {}, params: { id: "a1", hookId: "h1" } };
vi.mock("@/components/workspace/workspace", () => ({
  useWorkspace: () => ({ open, userName: "ann" }),
  useScreenTab: () => tab,
  useCan: () => true,
}));
const { answers, sent, calls } = fakeBackend();
beforeEach(() => open.mockReset());

const A = "/api/v1/iam/apps/a1";
const app = { id: "a1", name: "Web shop", permissions: ["fin.ar.edit"] };
const targets = [
  { code: "customers", permission: "fin.ar.edit", fields: [] },
  { code: "items", permission: "inv.setup.edit", fields: [] },
];
const hook = {
  id: "h1",
  name: "New customers",
  target: "customers",
  rowsAt: "data",
  fields: [{ field: "code", from: "id", value: null }],
  isActive: true,
  address: "/api/v1/hooks/h1",
  refused: 1,
  createdBy: "ann",
  createdAt: "2026-12-30T08:00:00Z",
};
const refused = {
  id: "d1",
  receivedAt: "2026-12-30T09:00:00Z",
  status: "Refused",
  rows: 1,
  problems: [{ row: 1, code: "ledger.account_not_found", message: "Account 1200 was not found." }],
  tries: 1,
  handledBy: null,
  handledAt: null,
};

describe("an example of another system", () => {
  it("is read by the names people use, wherever the records are", () => {
    const shop = {
      event: "customer.created",
      id: "evt_1",
      data: [
        {
          customer_id: "C9",
          customerName: "Mara",
          contact: { emailAddress: "a@example.com" },
          currency: "KES",
        },
      ],
    };
    expect(bestRecords(customersImport, shop)).toEqual({
      path: "data",
      fields: {
        code: "customer_id",
        name: "customerName",
        currencyCode: "currency",
        email: "contact.emailAddress",
      },
    });
    expect(bestRecords(itemsImport, [{ sku: "A1", title: "Tea", unit: "box" }])).toMatchObject({
      path: "",
      fields: { code: "sku", unit: "unit" },
    });
    expect(bestRecords(customersImport, "hello")).toBeNull();
  });

  it("shows every single value, of a list the first line", () => {
    expect(placesIn({ a: { b: 1 }, lines: [{ sku: "X" }, { sku: "Y" }], gone: null })).toEqual([
      { path: "a.b", example: "1" },
      { path: "lines.0.sku", example: "X" },
    ]);
  });
});

it("makes a webhook from an example, tries it and saves it", async () => {
  answers({
    [`GET ${A}`]: app,
    "GET /api/v1/iam/import-targets": targets,
    [`POST ${A}/hooks/try`]: { rows: [{ code: "C9", name: "Mara", currencyCode: "KES" }], problems: [] },
    [`POST ${A}/hooks`]: hook,
  });
  const user = userEvent.setup();
  show(<NewHookScreen />);
  const list = await screen.findByLabelText(/List to fill/);
  await waitFor(() => expect(within(list).getAllByRole("option")).toHaveLength(2)); // not items: the role may not
  await user.selectOptions(list, "customers");
  await user.type(screen.getByLabelText(/^Name\s*\*?$/), "New customers");
  const example = '{"data":[{"id":"C9","customer_name":"Mara"}]}';
  fireEvent.change(screen.getByLabelText(/Example of what it sends/), { target: { value: example } });
  expect(screen.getByLabelText(/Place of the records/)).toHaveValue("data");
  expect(screen.getByLabelText("Place of Name")).toHaveValue("customer_name");
  await user.type(screen.getByLabelText("Place of Code"), "id");
  await user.type(screen.getByLabelText("Fixed value of Currency"), "KES");

  await user.click(screen.getByRole("button", { name: "Try the example" }));
  expect(await screen.findByText(/1 records would be saved/)).toBeVisible();
  const fields = [
    { field: "code", from: "id", value: null },
    { field: "name", from: "customer_name", value: null },
    { field: "currencyCode", from: null, value: "KES" },
  ];
  expect(sent(`POST ${A}/hooks/try`)).toEqual({
    target: "customers",
    rowsAt: "data",
    fields,
    sample: example,
  });

  await user.click(screen.getByRole("button", { name: "Save webhook" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/settings/apps/a1/hooks/h1"));
  expect(sent(`POST ${A}/hooks`)).toEqual({
    name: "New customers",
    target: "customers",
    rowsAt: "data",
    fields,
    isActive: true,
  });
});

it("shows a refused message and tries it again after the cause is gone", async () => {
  let now = refused;
  answers({
    [`GET ${A}`]: app,
    [`GET ${A}/hooks`]: [hook],
    [`GET ${A}/hooks/h1/deliveries`]: () => [now],
    [`GET ${A}/hooks/h1/deliveries/d1`]: { delivery: refused, body: '{"id":"C9"}' },
    [`POST ${A}/hooks/h1/deliveries/d1/retry`]: () => {
      now = { ...refused, status: "Saved", problems: [] };
      return now;
    },
  });
  const user = userEvent.setup();
  show(<HookScreen />);
  expect(await screen.findByText("/api/v1/hooks/h1")).toBeVisible();
  expect((await screen.findAllByText("Refused")).length).toBeGreaterThan(0);
  const table = screen.getByRole("table", { name: "What came in" });
  await user.click(within(table).getAllByRole("button", { name: /2026/ })[0] as HTMLElement);
  const dialog = await screen.findByRole("dialog");
  expect(within(dialog).getByText(/Account 1200 was not found/)).toBeVisible();
  expect(await within(dialog).findByText('{"id":"C9"}')).toBeVisible();
  await user.click(within(dialog).getByRole("button", { name: "Try again" }));
  expect(await within(dialog).findByText(/All records are in the list/)).toBeVisible();
  expect(within(dialog).queryByRole("button", { name: "Try again" })).toBeNull();
  expect(calls()).toContain(`POST ${A}/hooks/h1/deliveries/d1/retry`);
});
