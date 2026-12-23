// @vitest-environment jsdom
import { render, screen } from "@testing-library/react";
import { expect, it } from "vitest";
import { Facts } from "./facts";

it("leaves out facts without a value, also those switched off with &&", () => {
  render(
    <Facts
      items={[
        { label: "Zero", value: 0 },
        { label: "Off", value: false },
        { label: "Empty", value: "" },
        { label: "Missing", value: null },
      ]}
    />,
  );
  expect(screen.getAllByRole("term").map((t) => t.textContent)).toEqual(["Zero"]);
});
