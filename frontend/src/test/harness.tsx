import "@testing-library/jest-dom/vitest";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { cleanup, configure, render } from "@testing-library/react";
import type { UserEvent } from "@testing-library/user-event";
import type { ReactNode } from "react";
import { afterEach, beforeEach, vi } from "vitest";

// A busy PC: the whole suite runs many screens at once.
configure({ asyncUtilTimeout: 5000 });

type Answer = unknown | ((query: URLSearchParams, body: unknown) => unknown);

/** A form with files as its fields. */
const bodyOf = (body: BodyInit | null | undefined) =>
  body instanceof FormData ? Object.fromEntries(body) : JSON.parse(String(body ?? "null"));

/**
 * A backend for screen tests: answers by "GET /api/v1/...". An answer with a number in `status` is a refusal, null is
 * "done, nothing to say" (204).
 * calls(): what was asked, in order. sent(key): the body of the last such request.
 */
export function fakeBackend() {
  const backend = vi.fn();
  beforeEach(() => {
    backend.mockReset();
    vi.stubGlobal("fetch", backend);
    // cmdk needs these two; jsdom has neither.
    vi.stubGlobal(
      "ResizeObserver",
      class {
        observe() {}
        unobserve() {}
        disconnect() {}
      },
    );
    Element.prototype.scrollIntoView = () => {};
  });
  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
  });
  const calls = () => backend.mock.calls.map(([url, init]) => `${init?.method ?? "GET"} ${url}`);
  return {
    calls,
    sent: (key: string) => bodyOf(backend.mock.calls[calls().lastIndexOf(key)]?.[1]?.body),
    answers: (routes: Record<string, Answer>) =>
      backend.mockImplementation(async (url: string, init?: RequestInit) => {
        const key = `${init?.method ?? "GET"} ${url.split("?")[0]}`;
        // Every preview asks for it.
        const found = { "GET /api/v1/iam/company": {}, ...routes }[key];
        if (found === undefined) throw new Error(`unexpected ${key}`);
        const sent = init?.body ? bodyOf(init.body) : undefined;
        const body = typeof found === "function" ? found(new URL(url, "http://x").searchParams, sent) : found;
        if (body === null) return new Response(null, { status: 204 });
        if (body instanceof Response) return body; // a file
        return new Response(JSON.stringify(body), {
          status: typeof body.status === "number" ? body.status : 200,
        });
      }),
  };
}

export const show = (what: ReactNode) =>
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      {what}
    </QueryClientProvider>,
  );

/** Chooses in a <Combobox> by typing part of the name. */
export async function pick(user: UserEvent, control: HTMLElement, typed: string) {
  await user.click(control);
  await user.keyboard(`${typed}{Enter}`); // its search box has the focus
}
