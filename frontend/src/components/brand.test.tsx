// @vitest-environment jsdom
import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { Login } from "@/app/login/login";
import { remember } from "@/lib/remember";
import AppearanceScreen from "@/screens/settings/appearance";
import "@/test/harness";
import { AppearanceProvider } from "./appearance-provider";
import { BrandProvider } from "./brand";

vi.stubGlobal(
  "ResizeObserver",
  class {
    observe() {}
    unobserve() {}
    disconnect() {}
  },
);
beforeEach(() => {
  remember("zen36-skin", null);
});
afterEach(() => document.body.replaceChildren());

it("shows whose system it is on the sign-in page", () => {
  const { container } = render(
    <AppearanceProvider skin="pink" mode="light" companySkin="pink">
      <BrandProvider name="Little Stars" logoUrl="/api/brand/logo?v=1">
        <Login next="/" mustChange={false} />
      </BrandProvider>
    </AppearanceProvider>,
  );
  expect(screen.getAllByText("Little Stars")).toHaveLength(2); // beside the form, and above it on phones
  expect(container.querySelector("img")).toHaveAttribute("src", "/api/brand/logo?v=1");
  expect(container).toHaveTextContent("Runs on ZEN36.");
});

it("lets a user go back to the company's colour", async () => {
  const user = userEvent.setup();
  render(
    <AppearanceProvider skin="pink" mode="light" companySkin="pink">
      <AppearanceScreen />
    </AppearanceProvider>,
  );
  expect(screen.queryByRole("button", { name: "Use the company's colour" })).toBeNull();
  await user.click(screen.getByRole("radio", { name: "Green" }));
  expect(document.cookie).toContain("zen36-skin=green");
  await user.click(screen.getByRole("button", { name: "Use the company's colour" }));
  expect(screen.getByRole("radio", { name: "Pink" })).toBeChecked();
  expect(document.documentElement.dataset.skin).toBe("pink");
  expect(document.cookie).not.toContain("zen36-skin"); // a later change of it shows here too
});
