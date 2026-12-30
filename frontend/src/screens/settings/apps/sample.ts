import { plain } from "@/lib/delimited";
import { msg } from "@/lib/i18n/msg";
import type { ImportKind } from "@/screens/import/kinds";

export interface Place {
  /** customer.name, lines.0.sku */
  path: string;
  /** What stands there in the example. */
  example: string;
}

const isObject = (value: unknown): value is Record<string, unknown> =>
  typeof value === "object" && value !== null && !Array.isArray(value);

/** The JSON of an example, undefined when it is not JSON. */
export function readSample(text: string): unknown {
  try {
    return JSON.parse(text);
  } catch {
    return undefined;
  }
}

const join = (path: string, step: string | number) => (path ? `${path}.${step}` : String(step));

/** Every single value of a record; of a list inside it only the first line. */
export function placesIn(record: unknown, path = "", depth = 0): Place[] {
  if (depth > 6 || record === null || record === undefined) return [];
  if (Array.isArray(record)) return placesIn(record[0], join(path, 0), depth + 1);
  if (isObject(record))
    return Object.entries(record)
      .filter(([key]) => key !== "" && !key.includes(".")) // a dot separates steps
      .flatMap(([key, value]) => placesIn(value, join(path, key), depth + 1));
  return path ? [{ path, example: String(record) }] : [];
}

/** Where the records can be: the whole ("") and every object or list of objects inside it. */
export function recordPlaces(sample: unknown, path = "", depth = 0): { path: string; first: unknown }[] {
  if (depth > 4) return [];
  if (Array.isArray(sample)) return isObject(sample[0]) ? [{ path, first: sample[0] }] : [];
  if (!isObject(sample)) return [];
  return [
    { path, first: sample },
    ...Object.entries(sample)
      .filter(([key]) => key !== "" && !key.includes("."))
      .flatMap(([key, value]) => recordPlaces(value, join(path, key), depth + 1)),
  ];
}

/** customerName and customer_name are both "customer name". */
const words = (text: string) => plain(text.replace(/([a-z0-9])([A-Z])/g, "$1 $2").replace(/\d+/g, " "));

/** Which place goes with which field, by the names people give them; a place is used once. */
export function matchFields(kind: ImportKind, places: Place[]): Record<string, string> {
  const known = places.map(({ path }) => ({
    path,
    all: words(path.replace(/\./g, " ")),
    last: words(path.split(".").at(-1) ?? ""),
  }));
  const used = new Set<string>();
  const found: Record<string, string> = {};
  for (const by of ["all", "last"] as const)
    for (const column of kind.columns) {
      if (found[column.key]) continue;
      const names = [words(column.key), words(msg(column.label)), ...column.names];
      const place = names
        .map((name) => known.find((k) => !used.has(k.path) && k[by] === name))
        .find((k) => k !== undefined);
      if (place) {
        found[column.key] = place.path;
        used.add(place.path);
      }
    }
  return found;
}

/** The place whose records fit the list best; the outermost of equals. */
export function bestRecords(kind: ImportKind, sample: unknown) {
  let best: { path: string; fields: Record<string, string> } | null = null;
  let most = 0;
  for (const { path, first } of recordPlaces(sample)) {
    const fields = matchFields(kind, placesIn(first));
    // A value of the record itself says more than one deep inside something else.
    const fit = Object.values(fields).reduce((sum, p) => sum + 1 / p.split(".").length, 0);
    if (fit > most) {
      most = fit;
      best = { path, fields };
    }
  }
  return best;
}
