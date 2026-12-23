"use client";

import { type FormEvent, useState } from "react";
import { ProblemMessage } from "@/components/problem-message";
import { Button, Field, Input, PasswordInput } from "@/components/ui";
import { sessionApi } from "@/lib/api/client";
import { ApiProblem } from "@/lib/api/problem";
import type { ProblemDetails } from "@/lib/api/types";
import { cn } from "@/lib/cn";
import { msg } from "@/lib/i18n/msg";

/** Runs a form's action, showing that it is busy and what went wrong. */
function useAction() {
  const [busy, setBusy] = useState(false);
  const [problem, setProblem] = useState<ProblemDetails | null>(null);
  const run = (action: () => Promise<void>) => async (event: FormEvent) => {
    event.preventDefault();
    setBusy(true);
    setProblem(null);
    try {
      await action();
    } catch (error) {
      setProblem(error instanceof ApiProblem ? error.problem : { title: msg("backend.down") });
    }
    setBusy(false);
  };
  return { busy, problem, clear: () => setProblem(null), run };
}

/** New password, twice. currentPassword: known already right after signing in with it. */
export function ChangePasswordForm({
  currentPassword,
  onDone,
}: {
  currentPassword?: string;
  onDone: () => void;
}) {
  const [current, setCurrent] = useState(currentPassword ?? "");
  const [next, setNext] = useState("");
  const [again, setAgain] = useState("");
  const { busy, problem, run } = useAction();
  const differs = again !== "" && again !== next;
  const save = run(async () => {
    if (next !== again) return;
    await sessionApi.changePassword(current, next);
    setCurrent("");
    setNext("");
    setAgain("");
    onDone();
  });
  return (
    <form onSubmit={save} className="space-y-4">
      {currentPassword === undefined && (
        <Field label={msg("password.current")} required>
          <PasswordInput
            autoComplete="current-password"
            value={current}
            onChange={(e) => setCurrent(e.target.value)}
          />
        </Field>
      )}
      <Field label={msg("password.new")} required>
        <PasswordInput autoComplete="new-password" value={next} onChange={(e) => setNext(e.target.value)} />
      </Field>
      <Field label={msg("password.again")} required error={differs ? msg("password.differs") : undefined}>
        <PasswordInput autoComplete="new-password" value={again} onChange={(e) => setAgain(e.target.value)} />
      </Field>
      <ProblemMessage problem={problem} />
      <Button type="submit" loading={busy} disabled={differs} className="w-full">
        {msg("password.save")}
      </Button>
    </form>
  );
}

export interface DemoAccount {
  userName: string;
  label: string;
}

interface SignInProps {
  /** Only this user may sign in (the box over an open page). */
  userName?: string;
  /** Signed in already, but the password must be changed first (the page was reloaded in between). */
  mustChange?: boolean;
  /** One click fills the form. Never on a customer's site. */
  demo?: { password: string; accounts: DemoAccount[] };
  onDone: () => void;
}

/** User name and password, then a new password when the account asks for it. */
export function SignInForm({ userName: only, mustChange = false, demo, onDone }: SignInProps) {
  const [userName, setUserName] = useState(only ?? "");
  const [password, setPassword] = useState("");
  const [changing, setChanging] = useState(mustChange);
  const { busy, problem, clear, run } = useAction();

  if (changing) {
    return (
      <div className="space-y-4">
        <p className="text-muted text-sm">{msg("signIn.mustChange")}</p>
        <ChangePasswordForm currentPassword={password || undefined} onDone={onDone} />
      </div>
    );
  }
  const signIn = run(async () => {
    const { mustChangePassword } = await sessionApi.signIn(userName.trim(), password);
    if (mustChangePassword) setChanging(true);
    else onDone();
  });
  return (
    <div className="space-y-6">
      <form onSubmit={signIn} className="space-y-4">
        <Field label={msg("signIn.userName")} required>
          <Input
            name="username"
            autoComplete="username"
            autoCapitalize="none"
            spellCheck={false}
            autoFocus={!only}
            readOnly={Boolean(only)}
            value={userName}
            onChange={(e) => setUserName(e.target.value)}
          />
        </Field>
        <Field label={msg("signIn.password")} required>
          <PasswordInput
            name="password"
            autoComplete="current-password"
            autoFocus={Boolean(only)}
            value={password}
            onChange={(e) => setPassword(e.target.value)}
          />
        </Field>
        <ProblemMessage problem={problem} />
        <Button type="submit" size="lg" loading={busy} className="w-full">
          {msg("signIn.submit")}
        </Button>
      </form>
      {demo && (
        <fieldset>
          <legend className="mb-2 text-muted text-sm">
            {msg("signIn.demo", { password: demo.password })}
          </legend>
          <div className="grid grid-cols-2 gap-2 sm:grid-cols-3">
            {demo.accounts.map((account) => (
              <Button
                key={account.userName}
                variant="secondary"
                size="sm"
                aria-pressed={userName === account.userName}
                className={cn(
                  "justify-start",
                  userName === account.userName && "border-primary bg-primary-soft",
                )}
                onClick={() => {
                  setUserName(account.userName);
                  setPassword(demo.password);
                  clear();
                }}
              >
                <span className="truncate">{account.label}</span>
              </Button>
            ))}
          </div>
        </fieldset>
      )}
    </div>
  );
}
