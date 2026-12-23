/** The backend's sign-in calls, made by our server only. */
export const backendUrl = () => process.env.ZEN36_API_URL ?? "http://localhost:5080";

export interface Tokens {
  accessToken: string;
  refreshToken: string;
  mustChangePassword: boolean;
}

export const authCall = (path: string, body: unknown, access?: string) =>
  fetch(`${backendUrl()}/api/v1/iam/auth/${path}`, {
    method: "POST",
    headers: { "content-type": "application/json", ...(access && { authorization: `Bearer ${access}` }) },
    body: JSON.stringify(body),
    cache: "no-store",
  });

export const problem = (status: number, code: string, detail: string) =>
  Response.json(
    { title: detail, detail, status, code },
    { status, headers: { "content-type": "application/problem+json" } },
  );

export const sessionEnded = () => problem(401, "bff.session_ended", "Your session has ended. Sign in again.");

export const backendDown = () =>
  problem(502, "bff.backend_unavailable", "The server can't be reached. Try again in a moment.");

/** The backend's own answer, passed on. */
export const passOn = async (response: Response) =>
  new Response(await response.text(), {
    status: response.status,
    headers: { "content-type": response.headers.get("content-type") ?? "application/problem+json" },
  });
