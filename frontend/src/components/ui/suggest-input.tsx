import { type ComponentProps, useId } from "react";
import { Input } from "./field";

/** Free text that offers what was typed before (a lead's source, a ticket's category), so the same thing gets one name. */
export function SuggestInput({
  suggestions,
  ...props
}: ComponentProps<"input"> & { suggestions: (string | null | undefined)[] }) {
  const id = useId();
  const distinct = [...new Set(suggestions.filter((s): s is string => Boolean(s)))].sort((a, b) =>
    a.localeCompare(b),
  );
  return (
    <>
      <datalist id={id}>
        {distinct.map((s) => (
          <option key={s} value={s} />
        ))}
      </datalist>
      {/* Last: Field leaves room below everything but its last child. */}
      <Input list={id} autoComplete="off" {...props} />
    </>
  );
}
