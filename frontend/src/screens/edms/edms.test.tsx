// @vitest-environment jsdom
import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { beforeEach, expect, it, vi } from "vitest";
import { typeToShow } from "@/components/documents/stored-file";
import type { StoredDocument } from "@/lib/api/edms/documents";
import { formatSize } from "@/lib/format";
import { fakeBackend, pick, show } from "@/test/harness";
import DocumentScreen from "./document";
import DocumentsScreen from "./documents";

const open = vi.fn();
let permissions: string[] = [];
vi.mock("@/components/workspace/workspace", () => ({
  useWorkspace: () => ({ open, userName: "ann" }),
  useScreenTab: () => ({ params: { id: "x1" }, setTitle: () => {}, setUnsaved: () => {} }),
  useCan: (p: string) => permissions.includes(p),
  ScreenLink: (props: { href: string; children: ReactNode }) => <a {...props}>{props.children}</a>,
}));
const { answers, calls, sent } = fakeBackend();
/** Each row is there twice: in the table, and as a card for phones. */
const inTable = async (name: string) => within(await screen.findByRole("table", { name }));

const root = "/api/v1/edms/documents";
const version = {
  versionNo: 1,
  fileName: "notes.txt",
  contentType: "text/html", // what the file claims does not count
  sizeBytes: 1536,
  sha256: "x",
  comment: null,
  createdBy: "ann",
  createdAt: "2026-12-01T08:00:00Z",
};
const lease: StoredDocument = {
  id: "x1",
  number: "DOC-1",
  title: "Office lease",
  folderId: "f2",
  category: "Lease",
  tags: ["signed"],
  retainUntil: null,
  legalHold: false,
  archivedAt: null,
  currentVersion: 2,
  createdBy: "ann",
  createdAt: "2026-12-01T08:00:00Z",
  versions: [{ ...version, versionNo: 2, fileName: "lease.docx" }, version],
  links: [
    { id: "l1", module: "legal", recordType: "legal.contract", recordId: "c1" },
    { id: "l2", module: "proc", recordType: "proc.order", recordId: "PO-7" },
  ],
};
const folders = [
  { id: "f1", parentId: null, name: "Legal", path: "/Legal" },
  { id: "f2", parentId: "f1", name: "Leases", path: "/Legal/Leases" },
];
const base = {
  "GET /api/v1/edms/folders": folders,
  [`GET ${root}`]: [lease],
  [`GET ${root}/x1`]: lease,
};

beforeEach(() => {
  open.mockClear();
  permissions = ["edms.documents.view", "edms.documents.upload", "edms.documents.manage", "edms.legal_hold"];
});

it("finds documents by folder and text, on the server", async () => {
  answers(base);
  show(<DocumentsScreen />);
  const user = userEvent.setup();
  await user.click(await screen.findByRole("button", { name: "Leases" }));
  await waitFor(() => expect(calls()).toContain(`GET ${root}?folderId=f2`));
  await user.type(screen.getByRole("searchbox"), "lea");
  await waitFor(() => expect(calls()).toContain(`GET ${root}?folderId=f2&text=lea`));
  expect(calls()).not.toContain(`GET ${root}?folderId=f2&text=l`); // waits for the typing to stop
  await user.click(screen.getByRole("checkbox", { name: "Archived ones too" }));
  await waitFor(() => expect(calls()).toContain(`GET ${root}?folderId=f2&text=lea&includeArchived=true`));
  await user.click((await inTable("Documents")).getByRole("button", { name: "Office lease" }));
  expect(open).toHaveBeenCalledWith("/edms/documents/x1");
});

it("uploads a dropped file into the open folder, with its tags", async () => {
  answers({ ...base, [`POST ${root}`]: { ...lease, id: "d2" } });
  show(<DocumentsScreen />);
  const user = userEvent.setup();
  await user.click(await screen.findByRole("button", { name: "Leases" }));
  await user.click(screen.getByRole("button", { name: "Upload" }));
  const dialog = within(screen.getByRole("dialog"));
  expect(dialog.getByRole("button", { name: "Upload" })).toBeDisabled();
  const file = new File(["x"], "Shop lease.pdf", { type: "application/pdf" });
  fireEvent.drop(dialog.getByText("or drop it here"), { dataTransfer: { files: [file] } });
  const title = dialog.getByLabelText(/^Title/);
  expect(title).toHaveValue("Shop lease");
  await user.clear(title);
  await user.type(title, "Lease of the shop");
  await user.upload(dialog.getByLabelText(/^File/), new File(["y"], "Other.pdf"));
  expect(title).toHaveValue("Lease of the shop"); // typed: another file does not change it
  await user.type(dialog.getByLabelText(/^Tags/), "shop, , signed");
  await user.click(dialog.getByRole("button", { name: "Upload" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/edms/documents/d2"));
  const form = sent(`POST ${root}`);
  expect(form).toMatchObject({ title: "Lease of the shop", folderId: "f2", tags: "signed" });
  expect(form.file.name).toBe("Other.pdf");
  expect(form).not.toHaveProperty("retainUntil");
});

it("adds a folder inside another", async () => {
  answers({ ...base, "POST /api/v1/edms/folders": folders[1] });
  show(<DocumentsScreen />);
  const user = userEvent.setup();
  await user.click(await screen.findByRole("button", { name: "New folder" }));
  const dialog = within(screen.getByRole("dialog"));
  await user.type(dialog.getByLabelText(/^Name/), "Permits");
  await pick(user, dialog.getByRole("combobox", { name: /^Inside/ }), "/Legal/Le");
  await user.click(dialog.getByRole("button", { name: "Add folder" }));
  await waitFor(() => expect(sent("POST /api/v1/edms/folders")).toEqual({ name: "Permits", parentId: "f2" }));
});

it("shows a text as text, offers no view of what the browser cannot show, and links to records", async () => {
  answers({ ...base, [`GET ${root}/x1/content`]: () => new Response("<b>First draft</b>") });
  show(<DocumentScreen />);
  const user = userEvent.setup();
  await user.click((await inTable("Versions")).getByRole("button", { name: "View notes.txt" }));
  expect(await screen.findByText("<b>First draft</b>")).toBeVisible();
  expect(calls()).toContain(`GET ${root}/x1/content?version=1`);
  await user.keyboard("{Escape}");
  expect(screen.queryByRole("button", { name: "View lease.docx" })).toBeNull();
  expect((await inTable("Versions")).getByRole("button", { name: "Download lease.docx" })).toBeVisible();
  expect((await inTable("Attached to")).getByRole("link", { name: "Contract" })).toHaveAttribute(
    "href",
    "/legal/contracts/c1",
  );
  expect((await inTable("Attached to")).getByText("proc.order PO-7")).toBeVisible();
});

it("changes the details, adds a version and moves the keep-until date", async () => {
  answers({
    ...base,
    [`PUT ${root}/x1`]: lease,
    [`POST ${root}/x1/versions`]: { ...lease, currentVersion: 3 },
    [`POST ${root}/x1/retention`]: lease,
  });
  show(<DocumentScreen />);
  const user = userEvent.setup();
  const closed = () => waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  await user.click(await screen.findByRole("button", { name: "Edit" }));
  let dialog = within(screen.getByRole("dialog"));
  await user.type(dialog.getByLabelText(/^Tags/), ", 2027");
  await user.click(dialog.getByRole("button", { name: "Save document" }));
  await waitFor(() =>
    expect(sent(`PUT ${root}/x1`)).toEqual({
      title: "Office lease",
      folderId: "f2",
      category: "Lease",
      tags: ["signed", "2027"],
    }),
  );
  await closed();
  await user.click(screen.getByRole("button", { name: "New version" }));
  dialog = within(screen.getByRole("dialog"));
  await user.upload(dialog.getByLabelText(/^File/), new File(["z"], "signed.pdf"));
  await user.type(dialog.getByLabelText(/^Comment/), "Signed copy");
  await user.click(dialog.getByRole("button", { name: "Upload" }));
  await waitFor(() => expect(sent(`POST ${root}/x1/versions`)).toMatchObject({ comment: "Signed copy" }));
  await closed();
  await user.click(screen.getByRole("button", { name: "Keep until" }));
  dialog = within(screen.getByRole("dialog"));
  fireEvent.change(dialog.getByLabelText(/^Keep until/), { target: { value: "2099-12-31" } });
  await user.click(dialog.getByRole("button", { name: "Save date" }));
  await waitFor(() => expect(sent(`POST ${root}/x1/retention`)).toEqual({ retainUntil: "2099-12-31" }));
});

it("offers no archiving under legal hold, and nothing to change once archived", async () => {
  answers({
    ...base,
    [`GET ${root}/x1`]: { ...lease, legalHold: true },
    [`POST ${root}/x1/legal-hold`]: lease,
  });
  const { unmount } = show(<DocumentScreen />);
  const user = userEvent.setup();
  await user.click(await screen.findByRole("button", { name: "Lift legal hold" }));
  expect(calls()).toContain(`GET ${root}/x1`);
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Lift legal hold" }));
  await waitFor(() => expect(sent(`POST ${root}/x1/legal-hold`)).toEqual({ hold: false }));
  await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  expect(screen.queryByRole("button", { name: "Archive" })).toBeNull();
  unmount();

  answers({ ...base, [`GET ${root}/x1`]: { ...lease, archivedAt: "2026-12-02T08:00:00Z" } });
  show(<DocumentScreen />);
  await screen.findByText("Office lease");
  for (const name of ["Edit", "New version", "Legal hold", "Keep until", "Archive"]) {
    expect(screen.queryByRole("button", { name })).toBeNull();
  }
  expect((await inTable("Versions")).getByRole("button", { name: "Download lease.docx" })).toBeVisible();
});

it("never shows a web page or drawing someone uploaded", () => {
  expect(typeToShow("Scan.PDF")).toBe("application/pdf");
  for (const name of ["page.html", "logo.svg", "pdf", "pdf.xhtml"]) {
    expect(typeToShow(name)).toBe(name === "pdf" ? "application/pdf" : undefined);
  }
  expect([formatSize(900), formatSize(1536), formatSize(5 * 1024 * 1024)]).toEqual([
    "900 B",
    "1.5 KB",
    "5 MB",
  ]);
});
