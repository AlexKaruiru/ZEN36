// @vitest-environment jsdom
import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, expect, it, vi } from "vitest";
import MailScreen from "@/screens/settings/mail";
import { fakeBackend, show } from "@/test/harness";
import { EmailButton } from "./email";

let permissions: string[] = [];
vi.mock("@/components/workspace/workspace", () => ({ useCan: (p: string) => permissions.includes(p) }));
vi.mock("@/lib/documents/pdf", () => ({ toPdf: async () => new Blob(["%PDF-1.7"]) }));
const { answers, sent, calls } = fakeBackend();
beforeEach(() => {
  permissions = ["core.mail.send"];
});

const url = "/api/v1/iam/mail";
const setup = { ready: true, toFolder: false, from: "erp@zen.co.ke", onlyTo: null as string | null };
const mail = {
  id: "m1",
  to: "pay@lakeside.co.ke",
  subject: "Invoice INV-1",
  body: "Dear Lakeside",
  reference: "INV-1",
  fileName: "INV-1.pdf",
  status: "Failed",
  attempts: 1,
  lastError: "Mailbox unknown",
  createdBy: "ann",
  createdAt: "2026-12-28T08:00:00Z",
  sentAt: null,
};
const button = (mark: string | null = null) => (
  <EmailButton
    of={() => ({ title: "Invoice", number: "INV-1", tables: [] })}
    to={async () => "pay@lakeside.co.ke"}
    name="Lakeside"
    mark={mark}
  />
);

it("sends the document as a PDF to the address on record", async () => {
  answers({
    "GET /api/v1/iam/company": { name: "Zen Traders" },
    [`GET ${url}/setup`]: setup,
    [`GET ${url}`]: [{ ...mail, status: "Sent", sentAt: mail.createdAt }],
    [`POST ${url}`]: { ...mail, status: "Queued" },
  });
  show(button());
  const user = userEvent.setup();
  await user.click(screen.getByRole("button", { name: "Email" }));
  expect(await screen.findByRole("textbox", { name: /^To/ })).toHaveValue("pay@lakeside.co.ke");
  expect(screen.getByRole("textbox", { name: /^Subject/ })).toHaveValue("Invoice INV-1 from Zen Traders");
  expect(await screen.findByText(/Already sent to pay@lakeside.co.ke/)).toBeVisible();
  expect(screen.queryByText(/test installation/)).toBeNull();
  await user.click(screen.getByRole("button", { name: "Send email" }));
  await waitFor(() => expect(calls()).toContain(`POST ${url}`));
  const form = sent(`POST ${url}`);
  expect(form).toMatchObject({ to: "pay@lakeside.co.ke", reference: "INV-1" });
  expect(form.body).toBe(
    "Dear Lakeside,\n\nPlease find attached: Invoice INV-1.\n\nKind regards,\nZen Traders",
  );
  expect((form.file as File).name).toBe("INV-1.pdf");
});

it("offers nothing for a paper that does not count, nor to who may not send", () => {
  const { unmount } = show(button("NOT APPROVED"));
  expect(screen.queryByRole("button")).toBeNull();
  unmount();
  permissions = [];
  show(button());
  expect(screen.queryByRole("button")).toBeNull();
});

it("says when mail is not set up, and when it is only a test", async () => {
  answers({ [`GET ${url}/setup`]: { ...setup, ready: false }, [`GET ${url}`]: [] });
  const { unmount } = show(button());
  const user = userEvent.setup();
  await user.click(screen.getByRole("button", { name: "Email" }));
  expect(await screen.findByText(/not set up/)).toBeVisible();
  expect(screen.getByRole("button", { name: "Send email" })).toBeDisabled();
  unmount();
  answers({ [`GET ${url}/setup`]: { ...setup, toFolder: true }, [`GET ${url}`]: [] });
  show(button());
  await user.click(screen.getByRole("button", { name: "Email" }));
  expect(await screen.findByText(/nobody receives it/)).toBeVisible();
});

it("shows why one failed and sends it again", async () => {
  answers({ [`GET ${url}`]: [mail], [`POST ${url}/m1/retry`]: { ...mail, status: "Queued" } });
  show(<MailScreen />);
  const user = userEvent.setup();
  const [row] = await screen.findAllByRole("button", { name: "Invoice INV-1" });
  await user.click(row as HTMLElement);
  expect(await screen.findByText(/Mailbox unknown/)).toBeVisible();
  await user.click(screen.getByRole("button", { name: "Send again" }));
  expect(await screen.findByText(/It goes to pay@lakeside.co.ke/)).toBeVisible();
  await user.click(screen.getByRole("button", { name: "Send again" }));
  await waitFor(() => expect(calls()).toContain(`POST ${url}/m1/retry`));
});
