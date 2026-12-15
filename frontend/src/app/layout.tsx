import type { Metadata } from "next";
import type { ReactNode } from "react";
import { AppShell } from "@/components/app-shell";
import { msg } from "@/lib/i18n/msg";
import "./globals.css";

export const metadata: Metadata = { title: msg("app.title"), description: msg("app.tagline") };

export default function RootLayout({ children }: { children: ReactNode }) {
  return (
    <html lang="en">
      <body>
        <AppShell>{children}</AppShell>
      </body>
    </html>
  );
}
