import { GeistMono } from "geist/font/mono";
import { GeistSans } from "geist/font/sans";
import type { Metadata, Viewport } from "next";
import type { ReactNode } from "react";
import { AppearanceProvider } from "@/components/appearance-provider";
import { BrandProvider } from "@/components/brand";
import { Toaster } from "@/components/ui/toaster";
import { loadBrand } from "@/lib/brand";
import { msg } from "@/lib/i18n/msg";
import { appearance } from "@/lib/theme/appearance";
import { skinCss, skinProps } from "@/lib/theme/skins";
import "./globals.css";

export async function generateMetadata(): Promise<Metadata> {
  const { name, logoUrl } = (await loadBrand()).brand;
  return {
    title: { default: name, template: `%s · ${name}` },
    description: msg("app.tagline"),
    icons: logoUrl ?? undefined,
  };
}

export const viewport: Viewport = { width: "device-width", initialScale: 1 };

export default async function RootLayout({ children }: { children: ReactNode }) {
  const { name, logoUrl, colour } = (await loadBrand()).brand;
  const { skin, mode } = await appearance(colour);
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
        <AppearanceProvider skin={skin} mode={mode} companySkin={colour}>
          <BrandProvider name={name} logoUrl={logoUrl}>
            {children}
          </BrandProvider>
          <Toaster />
        </AppearanceProvider>
      </body>
    </html>
  );
}
