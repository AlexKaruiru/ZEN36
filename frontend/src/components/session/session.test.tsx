// @vitest-environment jsdom
import "@testing-library/jest-dom/vitest";
import { cleanup, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { clientApi } from "@/lib/api/client";
import { sessionRestored } from "@/lib/session/lost";
import { SessionGuard } from "./session-guard";
import { SignInForm } from "./sign-in-form";

vi.mock("@/components/workspace/workspace", () => ({ useWorkspace: () => ({ unsaved: new Set(["/a"]) }) }));

const backend = vi.fn();
const answer = (status: number, body: unknown) => new Response(JSON.stringify(body), { status });
beforeEach(() => {
  backend.mockReset();
  vi.stubGlobal("fetch", backend);
});
afterEach(() => {
  sessionRestored();
  cleanup();
  vi.unstubAllGlobals();
});
const sent = () => backend.mock.calls.map(([url, init]) => [url, init?.method ?? "GET"]);

it("asks for the password when the session ended, then finishes what the user was doing", async () => {
  const user = userEvent.setup();
  backend
    .mockResolvedValueOnce(answer(401, { code: "bff.session_ended" }))
    .mockResolvedValueOnce(
      answer(401, { code: "iam.invalid_credentials", detail: "User name or password is wrong." }),
    )
    .mockResolvedValueOnce(answer(200, { mustChangePassword: false }))
    .mockResolvedValueOnce(answer(201, { number: 7 }));
  render(
    <>
      <input aria-label="half typed" defaultValue="still here" />
      <SessionGuard userName="ann" />
    </>,
  );
  const posting = clientApi.postJournal({ entryDate: "2026-12-23", description: "x", lines: [] });
  expect(await screen.findByRole("dialog")).toHaveTextContent("Sign in again to continue");
  expect(screen.getByLabelText(/User name/)).toHaveAttribute("readonly");

  await user.type(screen.getByLabelText(/^Password/), "wrong");
  await user.click(screen.getByRole("button", { name: "Sign in" }));
  expect(await screen.findByText("User name or password is wrong.")).toBeVisible();
  await user.keyboard("{Escape}"); // there is no way round it
  await user.type(screen.getByLabelText(/^Password/), "right");
  await user.click(screen.getByRole("button", { name: "Sign in" }));

  expect((await posting).number).toBe(7);
  await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  expect(screen.getByLabelText("half typed")).toHaveValue("still here");
  expect(sent()).toEqual([
    ["/api/v1/ledger/journals", "POST"],
    ["/api/auth/login", "POST"],
    ["/api/auth/login", "POST"],
    ["/api/v1/ledger/journals", "POST"],
  ]);
});

it("signs the ended session out before someone else signs in, or the sign-in page would send them back", async () => {
  const user = userEvent.setup();
  backend
    .mockResolvedValueOnce(answer(401, { code: "bff.session_ended" }))
    .mockResolvedValueOnce(new Response(null, { status: 204 }));
  render(<SessionGuard userName="ann" />);
  clientApi.accounts().catch(() => {}); // still waiting when the test ends
  await user.click(await screen.findByRole("button", { name: "Use another account" }));
  await waitFor(() => expect(sent()[1]).toEqual(["/api/auth/logout", "POST"]));
});

it("stops a page opened by someone else", async () => {
  backend.mockResolvedValue(answer(401, { code: "bff.other_user" }));
  render(<SessionGuard userName="ann" />);
  clientApi.accounts().catch(() => {}); // still waiting when the test ends
  expect(await screen.findByRole("dialog")).toHaveTextContent("Someone else signed in");
  expect(backend.mock.calls[0]?.[1].headers["x-zen36-user"]).toBe("ann");
});

it("asks for a new password at a first sign-in, and wants it twice the same", async () => {
  const user = userEvent.setup();
  const done = vi.fn();
  backend
    .mockResolvedValueOnce(answer(200, { mustChangePassword: true }))
    .mockResolvedValueOnce(new Response(null, { status: 204 }));
  render(<SignInForm onDone={done} />);
  await user.type(screen.getByLabelText(/User name/), " Ann ");
  await user.type(screen.getByLabelText(/^Password/), "First-pass-1");
  await user.click(screen.getByRole("button", { name: "Sign in" }));

  await user.type(await screen.findByLabelText(/^New password\*/), "Second-pass-2");
  await user.type(screen.getByLabelText(/New password again/), "Second-pass-");
  expect(screen.getByRole("button", { name: "Save new password" })).toBeDisabled();
  await user.type(screen.getByLabelText(/New password again/), "2");
  await user.click(screen.getByRole("button", { name: "Save new password" }));
  await waitFor(() => expect(done).toHaveBeenCalled());
  expect(JSON.parse(backend.mock.calls[0]?.[1].body)).toEqual({ userName: "Ann", password: "First-pass-1" });
  expect(JSON.parse(backend.mock.calls[1]?.[1].body)).toEqual({
    currentPassword: "First-pass-1",
    newPassword: "Second-pass-2",
  });
});
