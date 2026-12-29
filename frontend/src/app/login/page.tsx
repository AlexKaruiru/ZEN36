import type { Metadata } from "next";
import type { DemoAccount } from "@/components/session/sign-in-form";
import { msg } from "@/lib/i18n/msg";
import { matchScreen } from "@/lib/screens";
import { currentSession } from "@/lib/session/current";
import { Login } from "./login";

export const metadata: Metadata = { title: msg("signIn.title") };

/** The users `Zen36.Host seed-demo` makes, one per user level. */
const demoAccounts: DemoAccount[] = [
  { userName: "admin", label: msg("demo.admin") },
  { userName: "accountant", label: msg("demo.accountant") },
  { userName: "approver", label: msg("demo.approver") },
  { userName: "hrofficer", label: msg("demo.hrofficer") },
  { userName: "manager", label: msg("demo.manager") },
  { userName: "member", label: msg("demo.member") },
  { userName: "salesmanager", label: msg("demo.salesmanager") },
  { userName: "sales", label: msg("demo.sales") },
  { userName: "legal", label: msg("demo.legal") },
  { userName: "banking", label: msg("demo.banking") },
  { userName: "school", label: msg("demo.school") },
  { userName: "store", label: msg("demo.store") },
  { userName: "cashier", label: msg("demo.cashier") },
  { userName: "teacher", label: msg("demo.teacher") },
  { userName: "doctor", label: msg("demo.doctor") },
  { userName: "reception", label: msg("demo.reception") },
  { userName: "nurse", label: msg("demo.nurse") },
  { userName: "labtech", label: msg("demo.labtech") },
  { userName: "pharmacist", label: msg("demo.pharmacist") },
  { userName: "viewer", label: msg("demo.viewer") },
];

/** Development, or a demo server that says so. On a customer's site this would advertise accounts and a password. */
const showDemo = process.env.NODE_ENV !== "production" || process.env.ZEN36_DEMO_ACCOUNTS === "true";

/** Only screens of our own app: a link must not send a user elsewhere after signing in. */
const ownScreen = (next: unknown) =>
  typeof next === "string" && matchScreen(next.split("?")[0] ?? "") ? next : "/";

export default async function LoginPage({ searchParams }: { searchParams: Promise<{ next?: string }> }) {
  const session = await currentSession();
  return (
    <Login
      next={ownScreen((await searchParams).next)}
      mustChange={session?.mustChangePassword ?? false}
      demo={showDemo ? { password: "123456", accounts: demoAccounts } : undefined}
    />
  );
}
