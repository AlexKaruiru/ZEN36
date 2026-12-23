import { msg } from "@/lib/i18n/msg";
import { Badge } from "./ui";

/** What something has now and what it would have: added ones green with a plus, removed ones red and crossed out. */
export function ChangeBadges({
  now,
  next,
  name = (id) => id,
}: {
  now: string[];
  /** null when nothing is waiting. */
  next: string[] | null;
  name?: (id: string) => string;
}) {
  const all = [...new Set([...now, ...(next ?? [])])];
  if (all.length === 0) return <p className="text-muted text-sm">{msg("common.none")}</p>;
  return (
    <ul className="flex flex-wrap gap-2">
      {all.map((id) => {
        const added = !now.includes(id);
        const removed = next !== null && !next.includes(id);
        return (
          <li key={id}>
            {added ? (
              <Badge tone="success">
                <span aria-hidden>+ </span>
                <span className="sr-only">{msg("change.added")} </span>
                {name(id)}
              </Badge>
            ) : removed ? (
              <Badge tone="danger">
                <span className="sr-only">{msg("change.removed")} </span>
                <s>{name(id)}</s>
              </Badge>
            ) : (
              <Badge>{name(id)}</Badge>
            )}
          </li>
        );
      })}
    </ul>
  );
}
