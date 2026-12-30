import { NextRequest } from "next/server";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { readSession, sessionCookie, writeSession } from "./lib/session/cookie";
import { proxy } from "./proxy";

const b64 = (value: unknown) => Buffer.from(JSON.stringify(value)).toString("base64url");
const jwt = (claims: object) => `${b64({ alg: "RS256" })}.${b64({ name: "ann", ...claims })}.c2lnbmF0dXJl`;
const inSeconds = (s: number) => Math.floor(Date.now() / 1000) + s;
const cookie = (seconds: number, refresh = "r1", claims = {}) =>
  writeSession(jwt({ exp: inSeconds(seconds), ...claims }), refresh);

const visit = (
  path: string,
  session?: string,
  init: { method?: string; headers?: Record<string, string> } = {},
) =>
  proxy(
    new NextRequest(`http://zen.test${path}`, {
      ...init,
      headers: { ...init.headers, ...(session && { cookie: `${sessionCookie}=${session}` }) },
    }),
  );
const setCookie = (r: Response) => r.headers.get("set-cookie") ?? "";

const backend = vi.fn();
beforeEach(() => {
  backend.mockReset();
  vi.stubGlobal("fetch", backend);
});
afterEach(() => vi.unstubAllGlobals());
const renewsTo = (refresh: string) =>
  backend.mockImplementation(async () =>
    Response.json({
      accessToken: jwt({ exp: inSeconds(900) }),
      refreshToken: refresh,
      mustChangePassword: false,
    }),
  );

it("keeps an administrator's token in one cookie, unchanged", () => {
  const permission = Array.from({ length: 200 }, (_, i) => `module${i % 17}.records${i}.approve`);
  const token = jwt({ exp: 1, permission });
  expect(token.length).toBeGreaterThan(4096);
  const value = writeSession(token, "refresh");
  expect(value.length).toBeLessThan(3900);
  expect(readSession(value)).toMatchObject({
    access: token,
    refresh: "refresh",
    userName: "ann",
    expires: 1000,
  });
});

it.each([undefined, "", "a.b.c.d", "r.h.!!!.s"])("sees a damaged cookie as no session: %s", (value) =>
  expect(readSession(value)).toBeNull(),
);

it("sends a visitor to the sign-in page and back, and refuses their API calls", async () => {
  const page = await visit("/ledger/accounts");
  expect(page.headers.get("location")).toBe("http://zen.test/login?next=%2Fledger%2Faccounts");
  const api = await visit("/api/v1/ledger/accounts");
  expect([api.status, ((await api.json()) as { code: string }).code]).toEqual([401, "bff.session_ended"]);
  expect((await visit("/login")).status).toBe(200);
});

it("keeps signed-in users off the sign-in page, except to change a password they must change", async () => {
  expect((await visit("/login", cookie(900))).headers.get("location")).toBe("http://zen.test/");
  const must = cookie(900, "r1", { pwd_change: true });
  expect((await visit("/login", must)).status).toBe(200);
  expect((await visit("/ledger/accounts", must)).headers.get("location")).toContain("/login");
});

it("renews once for requests sent together, and for one that comes just after with the old cookie", async () => {
  renewsTo("r2");
  const old = cookie(5, "race");
  const first = await Promise.all([visit("/api/v1/a", old), visit("/api/v1/b", old), visit("/", old)]);
  const late = await visit("/api/v1/c", old);
  expect(backend).toHaveBeenCalledTimes(1);
  for (const r of [...first, late]) {
    expect(setCookie(r)).toMatch(new RegExp(`${sessionCookie}=r2\\..*HttpOnly`));
    // The route behind it gets the new token, not the one that is about to end.
    expect(r.headers.get("x-middleware-request-cookie")).toContain(`${sessionCookie}=r2.`);
  }
});

it("ends the session when the backend refuses, but not when it does not answer", async () => {
  backend.mockResolvedValueOnce(new Response("{}", { status: 401 }));
  const ended = await visit("/api/v1/a", cookie(-5, "gone"));
  expect(ended.status).toBe(401);
  expect(setCookie(ended)).toMatch(new RegExp(`${sessionCookie}=;`));

  backend.mockRejectedValue(new Error("down"));
  const down = await visit("/api/v1/a", cookie(-5, "down"));
  expect([down.status, setCookie(down)]).toEqual([200, ""]);
});

it("marks the cookie secure on HTTPS, also behind a proxy", async () => {
  renewsTo("r3");
  expect(setCookie(await visit("/", cookie(5, "http")))).not.toMatch(/Secure/i);
  const https = await visit("/", cookie(5, "https"), { headers: { "x-forwarded-proto": "https" } });
  expect(setCookie(https)).toMatch(/Secure/i);
});

it("refuses changes sent from another website", async () => {
  const headers = { "sec-fetch-site": "cross-site" };
  expect((await visit("/api/auth/logout", cookie(900), { method: "POST", headers })).status).toBe(403);
  expect((await visit("/api/v1/ledger/journals", cookie(900), { method: "POST", headers })).status).toBe(403);
});

it("lets a page run only its own scripts, with a new number each time, and no site show it in a frame", async () => {
  const policies = await Promise.all(
    [0, 1].map(async () => (await visit("/", cookie(900))).headers.get("content-security-policy") ?? ""),
  );
  expect(policies[0]).toMatch(/script-src 'self' 'nonce-[\w+/=]+' 'strict-dynamic';/);
  expect(policies[0]).toContain("frame-ancestors 'none'");
  expect(policies[0]).not.toBe(policies[1]);
  expect((await visit("/api/v1/iam/me", cookie(900))).headers.has("content-security-policy")).toBe(false);
});

it("lets a visitor who has not signed in see the client's logo, and nothing else behind it", async () => {
  expect((await visit("/api/brand/logo?v=1")).status).toBe(200);
  expect((await visit("/api/brand/other")).status).toBe(401);
});
