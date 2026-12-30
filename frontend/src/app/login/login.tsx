"use client";

import { Blocks, History, ShieldCheck } from "lucide-react";
import { BrandMark, useBrand } from "@/components/brand";
import { type DemoAccount, SignInForm } from "@/components/session/sign-in-form";
import { AppearanceMenu } from "@/components/shell/appearance-menu";
import { msg } from "@/lib/i18n/msg";

const points = [
  { icon: Blocks, title: msg("signIn.point1"), text: msg("signIn.point1Text") },
  { icon: ShieldCheck, title: msg("signIn.point2"), text: msg("signIn.point2Text") },
  { icon: History, title: msg("signIn.point3"), text: msg("signIn.point3Text") },
];

function Brand() {
  return (
    <p className="flex min-w-0 items-center gap-3 font-semibold text-xl tracking-tight">
      <BrandMark className="size-9 text-base" />
      <span className="truncate">{useBrand().name}</span>
    </p>
  );
}

interface LoginProps {
  next: string;
  mustChange: boolean;
  demo?: { password: string; accounts: DemoAccount[] };
}

/** The form, beside a panel in the customer's colour that is dark in both modes. Phones show only the form. */
export function Login({ next, mustChange, demo }: LoginProps) {
  const { name } = useBrand();
  return (
    <div className="grid min-h-dvh lg:grid-cols-[5fr_6fr]">
      <aside
        data-mode="dark"
        className="hidden flex-col justify-between bg-[radial-gradient(ellipse_at_top_left,var(--primary-soft),var(--canvas)_70%)] p-12 text-ink lg:flex"
      >
        <Brand />
        <div className="max-w-md">
          <p className="text-balance font-semibold text-3xl leading-tight tracking-tight xl:text-4xl">
            {msg("signIn.promise")}
          </p>
          <ul className="mt-10 space-y-6">
            {points.map(({ icon: Icon, title, text }) => (
              <li key={title} className="flex gap-4">
                <Icon className="mt-0.5 size-5 shrink-0 text-primary" aria-hidden />
                <div>
                  <p className="font-medium">{title}</p>
                  <p className="text-muted text-sm">{text}</p>
                </div>
              </li>
            ))}
          </ul>
        </div>
        <p className="text-muted text-sm">
          {msg("signIn.closing")}
          {name !== msg("app.title") && ` ${msg("signIn.runsOn")}`}
        </p>
      </aside>

      <div className="flex flex-col">
        <header className="flex h-16 items-center justify-between px-4 sm:px-8 lg:justify-end">
          <div className="min-w-0 lg:hidden">
            <Brand />
          </div>
          <AppearanceMenu />
        </header>
        <main className="flex flex-1 items-center justify-center px-5 py-8 sm:px-8">
          <div className="w-full max-w-sm">
            <h1 className="mb-6 font-semibold text-2xl tracking-tight">
              {msg(mustChange ? "password.title" : "signIn.heading")}
            </h1>
            {/* A full load, so nothing of an earlier user stays in memory. */}
            <SignInForm mustChange={mustChange} demo={demo} onDone={() => window.location.assign(next)} />
          </div>
        </main>
      </div>
    </div>
  );
}
