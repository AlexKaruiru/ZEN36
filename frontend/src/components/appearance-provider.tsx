"use client";

import { createContext, type ReactNode, useContext, useMemo, useState } from "react";
import { remember } from "@/lib/remember";
import { type Mode, modeCookie, type Skin, skinCookie, skinProps } from "@/lib/theme/skins";

interface Appearance {
  skin: Skin;
  mode: Mode;
  /** The colour of the company, for everyone who has not picked their own. */
  companySkin: Skin | null;
  setSkin: (skin: Skin) => void;
  /** Forgets the own pick, so that a later change of the company's colour shows here too. */
  followCompany: () => void;
  setMode: (mode: Mode) => void;
}

const AppearanceContext = createContext<Appearance | null>(null);

/** Changes the skin or mode at once (attributes on <html>) and remembers it for a year on this device. */
export function AppearanceProvider({
  skin,
  mode,
  companySkin = null,
  children,
}: {
  skin: Skin;
  mode: Mode;
  companySkin?: Skin | null;
  children: ReactNode;
}) {
  // Only what was picked since this page came: the rest follows the server, which knows the cookies.
  const [picked, setPicked] = useState<{ skin?: Skin; mode?: Mode }>({});
  const value = useMemo<Appearance>(() => {
    const setSkin = (next: Skin) => {
      const root = document.documentElement;
      const look = skinProps(next);
      root.dataset.skin = look["data-skin"];
      for (const name of ["--skin-h", "--skin-c"] as const) {
        root.style.removeProperty(name);
        if (look.style) root.style.setProperty(name, String(look.style[name]));
      }
      remember(skinCookie, next);
      setPicked((p) => ({ ...p, skin: next }));
    };
    return {
      skin,
      mode,
      ...picked,
      companySkin,
      setSkin,
      followCompany: () => {
        if (companySkin) setSkin(companySkin);
        remember(skinCookie, null);
      },
      setMode: (next) => {
        document.documentElement.dataset.mode = next;
        remember(modeCookie, next);
        setPicked((p) => ({ ...p, mode: next }));
      },
    };
  }, [skin, mode, companySkin, picked]);
  return <AppearanceContext value={value}>{children}</AppearanceContext>;
}

export function useAppearance(): Appearance {
  const value = useContext(AppearanceContext);
  if (!value) throw new Error("useAppearance needs <AppearanceProvider>");
  return value;
}
