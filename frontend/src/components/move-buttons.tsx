import { ArrowDown, ArrowUp } from "lucide-react";
import { msg } from "@/lib/i18n/msg";
import { Button } from "./ui";

/** The list with the item at `from` moved one place up (-1) or down (1). */
export function moved<T>(list: readonly T[], from: number, by: -1 | 1): T[] {
  const next = [...list];
  const [item] = next.splice(from, 1);
  if (item !== undefined) next.splice(from + by, 0, item);
  return next;
}

/** Up and down for one row of a list the user puts in order. Works with the keyboard and on a phone. */
export function MoveButtons<T>({
  name,
  list,
  index,
  onChange,
}: {
  /** Of the row, for screen readers. */
  name: string;
  list: readonly T[];
  index: number;
  onChange: (list: T[]) => void;
}) {
  return (
    <span className="flex shrink-0">
      <Button
        type="button"
        variant="ghost"
        size="sm"
        disabled={index === 0}
        aria-label={msg("common.moveUp", { name })}
        onClick={() => onChange(moved(list, index, -1))}
      >
        <ArrowUp aria-hidden />
      </Button>
      <Button
        type="button"
        variant="ghost"
        size="sm"
        disabled={index === list.length - 1}
        aria-label={msg("common.moveDown", { name })}
        onClick={() => onChange(moved(list, index, 1))}
      >
        <ArrowDown aria-hidden />
      </Button>
    </span>
  );
}
