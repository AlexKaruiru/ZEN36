"use client";

import { Monitor, Moon, Palette, Sun } from "lucide-react";
import type { ReactNode } from "react";
import { useAppearance } from "@/components/appearance-provider";
import { Button } from "@/components/ui/button";
import {
  Menu,
  MenuLabel,
  MenuRadioGroup,
  MenuRadioItem,
  MenuSeparator,
  MenuSwatch,
} from "@/components/ui/menu";
import { msg } from "@/lib/i18n/msg";
import { isMode, isSkin, isSkinId, type Mode, modes, skinIds, skinProps } from "@/lib/theme/skins";

const modeIcons: Record<Mode, typeof Sun> = { light: Sun, dark: Moon, system: Monitor };

/** The quick colour and light/dark switch, on the sign-in page too (there without the link to the settings). */
export function AppearanceMenu({ children }: { children?: ReactNode }) {
  const { skin, mode, setSkin, setMode } = useAppearance();
  return (
    <Menu
      trigger={
        <Button variant="ghost" size="icon" aria-label={msg("appearance.title")}>
          <Palette />
        </Button>
      }
    >
      <MenuLabel>{msg("appearance.skin")}</MenuLabel>
      <MenuRadioGroup
        value={skin}
        onValueChange={(v) => isSkin(v) && setSkin(v)}
        className="grid grid-cols-5 gap-0.5 px-1"
      >
        {[...skinIds, ...(isSkinId(skin) ? [] : [skin])].map((id) => {
          const name = isSkinId(id) ? msg(`skin.${id}`) : msg("skin.custom");
          return (
            <MenuSwatch
              key={id}
              value={id}
              aria-label={name}
              title={name}
              onSelect={(e) => e.preventDefault()}
            >
              <span {...skinProps(id)} className="size-6 rounded-full bg-primary" aria-hidden />
            </MenuSwatch>
          );
        })}
      </MenuRadioGroup>
      {children}
      <MenuSeparator />
      <MenuLabel>{msg("appearance.mode")}</MenuLabel>
      <MenuRadioGroup value={mode} onValueChange={(v) => isMode(v) && setMode(v)}>
        {modes.map((id) => {
          const Icon = modeIcons[id];
          return (
            <MenuRadioItem key={id} value={id} onSelect={(e) => e.preventDefault()}>
              <Icon className="text-muted" aria-hidden />
              {msg(`mode.${id}`)}
            </MenuRadioItem>
          );
        })}
      </MenuRadioGroup>
    </Menu>
  );
}
