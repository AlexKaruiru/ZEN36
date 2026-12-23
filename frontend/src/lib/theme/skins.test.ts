import { readFileSync } from "node:fs";
import { describe, expect, it } from "vitest";
import en from "../i18n/en.json";
import { colourOf, isSkin, maxChroma, type SkinColour, skinIds, skins } from "./skins";

/** Reads the real tokens from globals.css, so a change there is checked too. */
const css = readFileSync("src/app/globals.css", "utf8")
  .replace(/\s+/g, " ")
  .replace(/\( /g, "(")
  .replace(/ \)/g, ")");

type Rgb = [number, number, number];

/** OKLCH to linear sRGB, clipped to what a screen can show. */
function linear(l: number, c: number, h: number): Rgb {
  const a = c * Math.cos((h * Math.PI) / 180);
  const b = c * Math.sin((h * Math.PI) / 180);
  const [L, M, S] = [
    (l + 0.3963377774 * a + 0.2158037573 * b) ** 3,
    (l - 0.1055613458 * a - 0.0638541728 * b) ** 3,
    (l - 0.0894841775 * a - 1.291485548 * b) ** 3,
  ];
  const clip = (v: number) => Math.min(1, Math.max(0, v));
  return [
    clip(4.0767416621 * L - 3.3077115913 * M + 0.2309699292 * S),
    clip(-1.2684380046 * L + 2.6097574011 * M - 0.3413193965 * S),
    clip(-0.0041960863 * L - 0.7034186147 * M + 1.707614701 * S),
  ];
}

const luminance = ([r, g, b]: Rgb) => 0.2126 * r + 0.7152 * g + 0.0722 * b;

function token(name: string, dark: boolean, skin: SkinColour): Rgb {
  const line = css.match(new RegExp(`--${name}: light-dark\\((.*?)\\);`))?.[1];
  const colour = line?.split(/, (?=oklch)/)[dark ? 1 : 0];
  const parts = colour
    ?.slice("oklch(".length, -1)
    .replace(/calc\(var\(--skin-c\) \* ([\d.]+)\)/, (_, f) => String(skin.chroma * Number(f)))
    .replace("var(--skin-c)", String(skin.chroma))
    .replace("var(--skin-h)", String(skin.hue))
    .split(" ")
    .map(Number);
  if (parts?.length !== 3 || parts.some(Number.isNaN)) throw new Error(`Cannot read --${name}: ${line}`);
  return linear(...(parts as Rgb));
}

/** Text needs 4.5:1 (WCAG AA); control borders need 3:1. */
const pairs: [text: string, background: string, least: number][] = [
  ["ink", "canvas", 7],
  ["ink", "surface", 7],
  ["muted", "canvas", 4.5],
  ["muted", "surface", 4.5],
  ["muted", "subtle", 4.5],
  ["on-primary", "primary", 4.5],
  ["on-primary", "primary-strong", 4.5],
  ["primary", "surface", 4.5],
  ["primary", "canvas", 4.5],
  ["on-primary-soft", "primary-soft", 4.5],
  ["success", "success-soft", 4.5],
  ["warning", "warning-soft", 4.5],
  ["danger", "danger-soft", 4.5],
  ["danger", "surface", 4.5],
  ["on-danger", "danger", 4.5],
  ["line-strong", "surface", 3],
];

/** The pairs that are too hard to read on this colour. */
function poorPairs(skin: SkinColour, dark: boolean) {
  return pairs
    .map(([text, background, least]) => {
      const [x, y] = [text, background].map((n) => luminance(token(n, dark, skin))) as [number, number];
      const ratio = (Math.max(x, y) + 0.05) / (Math.min(x, y) + 0.05);
      return { pair: `${text} on ${background}`, ratio: Number(ratio.toFixed(2)), least };
    })
    .filter((p) => p.ratio < p.least);
}

describe.each(skinIds)("skin %s", (id) => {
  it("has a name", () => expect(en).toHaveProperty([`skin.${id}`]));
  it.each(["light", "dark"])("is readable in %s mode", (mode) =>
    expect(poorPairs(skins[id], mode === "dark")).toEqual([]),
  );
});

describe("a colour of your own", () => {
  it.each(["light", "dark"])("is readable whatever is picked, in %s mode", (mode) => {
    const poor = [];
    for (let hue = 0; hue < 360; hue += 5) {
      for (const chroma of [0, maxChroma / 4, maxChroma / 2, (maxChroma * 3) / 4, maxChroma]) {
        poor.push(...poorPairs({ hue, chroma }, mode === "dark").map((p) => ({ hue, chroma, ...p })));
      }
    }
    expect(poor).toEqual([]);
  });

  it("keeps the hue and strength of the pick", () => {
    expect(colourOf("#ff0000")).toEqual({ hue: 29, chroma: maxChroma }); // OKLCH 0.628 0.258 29.2, capped
    expect(colourOf("#7b4b2a").hue).toBeGreaterThan(45); // a brown stays brown
    expect(colourOf("#7b4b2a").hue).toBeLessThan(65);
    for (const grey of ["#000000", "#808080", "#ffffff"] as const) expect(colourOf(grey).chroma).toBe(0);
  });

  it("takes only #rrggbb, so nothing else reaches the page's styles", () => {
    expect(["#7B4B2A", "brown"].every(isSkin)).toBe(true);
    expect(["#fff", "7b4b2a", "#7b4b2a;x", "red;}", "", undefined].some(isSkin)).toBe(false);
  });
});
