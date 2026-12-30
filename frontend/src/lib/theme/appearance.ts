import "server-only";
import { cookies } from "next/headers";
import { type MenuPrefs, readMenuPrefs } from "../menu-prefs";
import { fallbackSkin, isMode, isSkin, type Mode, modeCookie, type Skin, skinCookie } from "./skins";

/** The menu as this user left it. */
export async function menuPrefs(userName: string): Promise<MenuPrefs> {
  const jar = await cookies();
  return readMenuPrefs(userName, (name) => jar.get(name)?.value);
}

/**
 * What this visitor sees: their own choice (cookies), else the company's colour from the organisation screen, else the
 * default of this server (ZEN36_DEFAULT_SKIN and ZEN36_DEFAULT_MODE). Read on the server, so the first paint already has the right colours.
 */
export async function appearance(companySkin: Skin | null): Promise<{ skin: Skin; mode: Mode }> {
  const jar = await cookies();
  const skin =
    [jar.get(skinCookie)?.value, companySkin, process.env.ZEN36_DEFAULT_SKIN].find(isSkin) ?? fallbackSkin;
  const mode = [jar.get(modeCookie)?.value, process.env.ZEN36_DEFAULT_MODE].find(isMode) ?? "system";
  return { skin, mode };
}
