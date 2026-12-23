import { GeistMono } from "geist/font/mono";
import { GeistSans } from "geist/font/sans";
import type { Metadata, Viewport } from "next";
import type { ReactNode } from "react";
import { AppearanceProvider } from "@/components/appearance-provider";
import { Toaster } from "@/components/ui/toaster";
import { msg } from "@/lib/i18n/msg";
import { appearance } from "@/lib/theme/appearance";
import { skinCss, skinProps } from "@/lib/theme/skins";
import "./globals.css";

export const metadata: Metadata = {
  title: { default: msg("app.title"), template: `%s · ${msg("app.title")}` },
  description: msg("app.tagline"),
};

export const viewport: Viewport = { width: "device-width", initialScale: 1 };

export default async function RootLayout({ children }: { children: ReactNode }) {
  const { skin, mode } = await appearance();
  return (
    <html
      lang="en"
      {...skinProps(skin)}
      data-mode={mode}
      className={`${GeistSans.variable} ${GeistMono.variable}`}
    >
      <head>
        <style>{skinCss}</style>
      </head>
      <body>
        <AppearanceProvider skin={skin} mode={mode}>
          {children}
          <Toaster />
        </AppearanceProvider>
      </body>
    </html>
  );
}
