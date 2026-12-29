// @vitest-environment jsdom
import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { beforeEach, expect, it, vi } from "vitest";
import { fakeBackend, show } from "@/test/harness";
import ClientScreen from "./client";
import NewClientScreen from "./client-new";
import { withNeeds, withoutIt } from "./modules";

const open = vi.fn();
const tab = { setTitle: () => {}, setUnsaved: () => {}, params: { id: "c1" } };
vi.mock("@/components/workspace/workspace", () => ({
  useWorkspace: () => ({ open, userName: "ann" }),
  useScreenTab: () => tab,
  useCan: () => true,
  ScreenLink: (props: { href: string; children: ReactNode }) => <a {...props}>{props.children}</a>,
}));
const { answers, sent } = fakeBackend();
beforeEach(() => {
  open.mockReset();
});

const C = "/api/v1/clients";
const sold = [
  { code: "fin", name: "Finance", needs: [] },
  { code: "inv", name: "Inventory", needs: ["fin"] },
  { code: "proc", name: "Procurement", needs: ["fin", "inv"] },
  { code: "edu", name: "Education", needs: ["fin"] },
];
const options = { [`GET ${C}/options`]: { modules: sold, timeZones: ["Africa/Kampala", "Africa/Nairobi"] } };

it("ticks what a module needs, and unticks what cannot do without it", () => {
  expect(withNeeds(["edu"], "proc", sold)).toEqual(["edu", "fin", "inv", "proc"]);
  expect(withoutIt(["edu", "fin", "inv", "proc"], "inv", sold)).toEqual(["edu", "fin"]);
  expect(withoutIt(["edu", "fin", "inv", "proc"], "fin", sold)).toEqual([]);
});

it("saves a half-filled form, and says what is missing at the end", async () => {
  const user = userEvent.setup();
  answers({ ...options, [`POST ${C}`]: { id: "c1", name: "Mwanga Academy" } });
  show(<NewClientScreen />);
  await user.type(await screen.findByLabelText(/^Name/), "Mwanga Academy");
  await user.type(screen.getByLabelText(/^Code/), "mwanga");
  await user.selectOptions(screen.getByLabelText("Kind of organisation"), "School");
  await user.click(screen.getByRole("button", { name: "Next" }));
  await user.selectOptions(screen.getByLabelText("Server"), "Java");
  await user.click(screen.getByRole("button", { name: /Check and save/ }));
  await user.click(screen.getByRole("button", { name: "Registered name" })); // missing: goes to its step
  await user.type(screen.getByLabelText("Registered name"), "Mwanga Academy Ltd");
  await user.click(screen.getByRole("button", { name: "Save and finish later" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/clients/c1"));
  expect(sent(`POST ${C}`)).toMatchObject({
    code: "MWANGA",
    name: "Mwanga Academy",
    setup: {
      legalName: "Mwanga Academy Ltd",
      stack: "Java",
      timeZone: "Africa/Nairobi",
      modules: ["edu", "fin", "hr", "tax", "rpt"],
      hosting: null,
    },
  });
});

it("changes a client by its version, and shows the settings file and the history", async () => {
  const user = userEvent.setup();
  const setup = { modules: ["fin"], noApprovalIn: [], timeZone: "Africa/Nairobi", stack: "DotNet" };
  const client = {
    id: "c1",
    code: "MWANGA",
    name: "Mwanga Academy",
    stage: "Preparing",
    version: 2,
    setup,
    missing: [] as string[],
    versions: [
      {
        number: 2,
        note: "They moved",
        savedBy: "bob",
        savedAt: "2026-12-29T08:00:00Z",
        changes: [{ field: "timeZone", from: "Africa/Kampala", to: "Africa/Nairobi" }],
      },
      { number: 1, note: null, savedBy: "ann", savedAt: "2026-12-28T08:00:00Z", changes: [] },
    ],
  };
  answers({
    ...options,
    [`GET ${C}/c1`]: client,
    [`GET ${C}/c1/settings`]: { fileName: "appsettings.json", content: '{ "a": 1 }', toDo: ["database"] },
    [`PUT ${C}/c1`]: { ...client, version: 3 },
  });
  show(<ClientScreen />);
  await user.click(await screen.findByRole("tab", { name: "Settings for the installation" }));
  expect(await screen.findByText('{ "a": 1 }')).toBeInTheDocument();
  expect(screen.getByText("Make the database and its login")).toBeInTheDocument();
  await user.click(screen.getByRole("tab", { name: "History" }));
  expect(screen.getByText("Time zone: Africa/Kampala → Africa/Nairobi")).toBeInTheDocument();

  await user.click(screen.getByRole("button", { name: "Edit" }));
  await user.click(await screen.findByRole("button", { name: /Check and save/ }));
  await user.selectOptions(screen.getByLabelText("Stage"), "Ready");
  await user.type(screen.getByLabelText("What changed and why"), "Signed");
  await user.click(screen.getByRole("button", { name: "Save" }));
  await waitFor(() =>
    expect(sent(`PUT ${C}/c1`)).toMatchObject({ version: 2, stage: "Ready", note: "Signed", setup }),
  );
});
