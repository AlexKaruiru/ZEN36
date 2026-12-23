import "server-only";
import { cookies } from "next/headers";
import { readSession, sessionCookie } from "./cookie";

/** The session of this request (src/proxy.ts has already renewed it). */
export const currentSession = async () => readSession((await cookies()).get(sessionCookie)?.value);
