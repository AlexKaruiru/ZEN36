"use client";

import { createContext, type ReactNode, useContext } from "react";
import { cn } from "@/lib/cn";
import { msg } from "@/lib/i18n/msg";

interface Shown {
  name: string;
  logoUrl: string | null;
}

const BrandContext = createContext<Shown>({ name: msg("app.title"), logoUrl: null });

/** Whose system this is: on the sign-in page, in the menu and on the browser tab. */
export function BrandProvider({ name, logoUrl, children }: Shown & { children: ReactNode }) {
  return <BrandContext value={{ name, logoUrl }}>{children}</BrandContext>;
}

export const useBrand = () => useContext(BrandContext);

/** The logo, or the first letter of the name in the main colour. Beside the name, so it is not read out. */
export function BrandMark({ className }: { className?: string }) {
  const { name, logoUrl } = useBrand();
  if (logoUrl) {
    return (
      // White behind it in dark mode too: most logos are drawn for paper.
      // biome-ignore lint/performance/noImgElement: a small picture of our own server, nothing to resize
      <img
        src={logoUrl}
        alt=""
        className={cn("shrink-0 rounded-md bg-white object-contain p-0.5", className)}
      />
    );
  }
  return (
    <span
      className={cn(
        "flex shrink-0 items-center justify-center rounded-md bg-primary font-bold text-on-primary",
        className,
      )}
      aria-hidden
    >
      {name.slice(0, 1).toUpperCase()}
    </span>
  );
}
