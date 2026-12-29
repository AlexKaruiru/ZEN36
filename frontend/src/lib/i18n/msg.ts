import en from "./en.json";

export type MessageId = keyof typeof en;

/** All user-facing text comes from the message files. More languages: add fr.json etc. and pick by locale. */
export function msg(id: MessageId, values?: Record<string, string | number>): string {
  let text: string = en[id] ?? id;
  for (const [key, value] of Object.entries(values ?? {})) {
    text = text.replaceAll(`{${key}}`, String(value));
  }
  return text;
}
