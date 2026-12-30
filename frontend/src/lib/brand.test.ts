import { beforeEach, expect, it, vi } from "vitest";
import { GET as logo } from "@/app/api/brand/logo/route";
import { forgetBrand, loadBrand } from "./brand";

vi.mock("server-only", () => ({}));
const backend = vi.fn();
beforeEach(() => {
  backend.mockReset();
  vi.stubGlobal("fetch", backend);
  delete (globalThis as { zen36Brand?: unknown }).zen36Brand;
});
const png = Buffer.from([0x89, 0x50, 0x4e, 0x47]);
const company = {
  name: "Little Stars",
  logo: `data:image/png;base64,${png.toString("base64")}`,
  colour: "pink",
};

it("asks whose system it is once, and serves the logo as a picture", async () => {
  backend.mockImplementation(async () => Response.json(company));
  const { brand } = await loadBrand();
  expect(brand).toEqual({
    name: "Little Stars",
    colour: "pink",
    logoUrl: expect.stringMatching(/^\/api\/brand\/logo\?v=[0-9a-f]{12}$/),
  });
  const picture = await logo();
  expect(picture.headers.get("content-type")).toBe("image/png");
  expect(Buffer.from(await picture.arrayBuffer())).toEqual(png);
  expect(backend).toHaveBeenCalledTimes(1);
});

it("shows a change at once, and keeps what it knew while the backend is down", async () => {
  backend.mockImplementation(async () => Response.json(company));
  await loadBrand();
  backend.mockImplementation(async () =>
    Response.json({ name: "Little Stars", logo: null, colour: "nonsense" }),
  );
  forgetBrand();
  expect((await loadBrand()).brand).toEqual({ name: "Little Stars", logoUrl: null, colour: null });
  expect((await logo()).status).toBe(404);
  backend.mockRejectedValue(new Error("down"));
  forgetBrand();
  expect((await loadBrand()).brand.name).toBe("Little Stars");
});

it("is ZEN36 when nothing is set up, or the backend never answered", async () => {
  backend.mockRejectedValue(new Error("down"));
  expect((await loadBrand()).brand).toEqual({ name: "ZEN36", logoUrl: null, colour: null });
});
