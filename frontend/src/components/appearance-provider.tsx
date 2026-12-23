"use client";

import { createContext, type ReactNode, useContext, useMemo, useState } from "react";
import { remember } from "@/lib/remember";
import { type Mode, modeCookie, type Skin, skinCookie, skinProps } from "@/lib/theme/skins";

interface Appearance {
  skin: Skin;
  mode: Mode;
  setSkin: (skin: Skin) => void;
  setMode: (mode: Mode) => void;
}

const AppearanceContext = createContext<Appearance | null>(null);

/** Changes the skin or mode at once (attributes on <html>) and remembers it for a year on this device. */
export function AppearanceProvider({
  skin,
  mode,
  children,
}: {
  skin: Skin;
  mode: Mode;
  children: ReactNode;
}) {
  const [current, setCurrent] = useState({ skin, mode });
  const value = useMemo<Appearance>(
    () => ({
      ...current,
      setSkin: (next) => {
        const root = document.documentElement;
        const look = skinProps(next);
        root.dataset.skin = look["data-skin"];
        for (const name of ["--skin-h", "--skin-c"] as const) {
          root.style.removeProperty(name);
          if (look.style) root.style.setProperty(name, String(look.style[name]));
        }
        remember(skinCookie, next);
        setCurrent((c) => ({ ...c, skin: next }));
      },
      setMode: (next) => {
        document.documentElement.dataset.mode = next;
        remember(modeCookie, next);
        setCurrent((c) => ({ ...c, mode: next }));
      },
    }),
    [current],
  );
  return <AppearanceContext value={value}>{children}</AppearanceContext>;
}

export function useAppearance(): Appearance {
  const value = useContext(AppearanceContext);
  if (!value) throw new Error("useAppearance needs <AppearanceProvider>");
  return value;
}
