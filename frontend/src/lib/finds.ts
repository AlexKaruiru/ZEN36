/** For search boxes over a list. Every word typed must be somewhere in the text; 0 = no match, higher = better. */
export function finds(haystack: string, typed: string): number {
  const text = haystack.toLowerCase();
  const words = typed.toLowerCase().split(/\s+/).filter(Boolean);
  if (!words.every((w) => text.includes(w))) return 0;
  const first = words[0] ?? "";
  return text.startsWith(first) ? 1 : text.includes(` ${first}`) ? 0.7 : 0.4; // the start of a word first
}
