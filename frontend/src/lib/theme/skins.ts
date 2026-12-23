/**
 * The ready-made colour skins. THIS IS THE ONLY PLACE TO ADD OR CHANGE ONE: every button, link and tint in the app is
 * worked out from these two numbers, in light and in dark mode.
 *
 * hue:    the colour's angle, 0-360 (25 red, 60 orange, 150 green, 195 teal, 255 blue, 295 purple, 350 pink)
 * chroma: how strong it is, 0 (grey) to 0.2 (vivid); brown is a weak orange
 *
 * A skin needs a name in lib/i18n/en.json ("skin.<id>"). skins.test.ts checks that text stays readable on every skin.
 * Besides these, a skin can be any colour written as #rrggbb: a user's own pick, or a customer's brand colour.
 */
export const skins = {
  blue: { hue: 257, chroma: 0.18 },
  navy: { hue: 262, chroma: 0.09 },
  sky: { hue: 232, chroma: 0.13 },
  teal: { hue: 195, chroma: 0.1 },
  green: { hue: 152, chroma: 0.13 },
  olive: { hue: 118, chroma: 0.09 },
  gold: { hue: 85, chroma: 0.11 },
  orange: { hue: 48, chroma: 0.15 },
  brown: { hue: 55, chroma: 0.065 },
  maroon: { hue: 18, chroma: 0.12 },
  rose: { hue: 12, chroma: 0.18 },
  pink: { hue: 350, chroma: 0.19 },
  purple: { hue: 295, chroma: 0.19 },
  indigo: { hue: 277, chroma: 0.19 },
  graphite: { hue: 260, chroma: 0.015 },
} as const satisfies Record<string, SkinColour>;

export interface SkinColour {
  hue: number;
  chroma: number;
}

export type SkinId = keyof typeof skins;
export type CustomSkin = `#${string}`;
export type Skin = SkinId | CustomSkin;
export const skinIds = Object.keys(skins) as SkinId[];

export const modes = ["light", "dark", "system"] as const;
export type Mode = (typeof modes)[number];

export const fallbackSkin: Skin = "blue";
export const skinCookie = "zen36-skin";
export const modeCookie = "zen36-mode";
/** Stronger colours than this no longer fit a screen at the lightness we use. */
export const maxChroma = 0.2;

export const isSkinId = (value: unknown): value is SkinId =>
  typeof value === "string" && Object.hasOwn(skins, value);
export const isCustomSkin = (value: unknown): value is CustomSkin =>
  typeof value === "string" && /^#[0-9a-f]{6}$/i.test(value);
export const isSkin = (value: unknown): value is Skin => isSkinId(value) || isCustomSkin(value);
export const isMode = (value: unknown): value is Mode => modes.includes(value as Mode);

/**
 * Hue and strength of a picked colour (sRGB to OKLCH). Its lightness is left out on purpose: globals.css sets that, so a
 * very pale or very dark pick still gives readable buttons in light and dark mode.
 */
export function colourOf(hex: CustomSkin): SkinColour {
  const [r, g, b] = [1, 3, 5].map((i) => {
    const v = Number.parseInt(hex.slice(i, i + 2), 16) / 255;
    return v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4;
  }) as [number, number, number];
  const l = Math.cbrt(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b);
  const m = Math.cbrt(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b);
  const s = Math.cbrt(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b);
  const x = 1.9779984951 * l - 2.428592205 * m + 0.4505937099 * s;
  const y = 0.0259040371 * l + 0.7827717662 * m - 0.808675766 * s;
  const chroma = Math.min(maxChroma, Math.hypot(x, y));
  const hue = (Math.atan2(y, x) * 180) / Math.PI;
  return { hue: Math.round((hue + 360) % 360), chroma: chroma < 0.002 ? 0 : Number(chroma.toFixed(3)) };
}

/** What an element needs to show a skin: <html {...skinProps(skin)}>, or a preview tile. */
export function skinProps(skin: Skin): { "data-skin": string; style?: Record<`--${string}`, number> } {
  if (isSkinId(skin)) return { "data-skin": skin };
  const { hue, chroma } = colourOf(skin);
  return { "data-skin": "custom", style: { "--skin-h": hue, "--skin-c": chroma } };
}

/** One small rule per ready-made skin; globals.css turns the two numbers into the full palette. */
export const skinCss = skinIds
  .map((id) => `[data-skin="${id}"]{--skin-h:${skins[id].hue};--skin-c:${skins[id].chroma}}`)
  .join("");
