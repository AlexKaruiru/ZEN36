// @vitest-environment jsdom
import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { expect, it, vi } from "vitest";
import { show } from "@/test/harness";
import { ScreenBoundary } from "./screen-boundary";

let broken = true;
function Bad() {
  if (broken) throw new Error("boom");
  return <p>Working</p>;
}

it("keeps a broken screen inside its own tab, and tries it again", async () => {
  const silent = vi.spyOn(console, "error").mockImplementation(() => {});
  show(
    <>
      <ScreenBoundary>
        <Bad />
      </ScreenBoundary>
      <p>Another tab</p>
    </>,
  );
  expect(screen.getByRole("alert")).toHaveTextContent("This screen stopped working");
  expect(screen.getByText("Another tab")).toBeVisible();
  broken = false;
  await userEvent.click(screen.getByRole("button", { name: "Try again" }));
  expect(screen.getByText("Working")).toBeVisible();
  silent.mockRestore();
});
