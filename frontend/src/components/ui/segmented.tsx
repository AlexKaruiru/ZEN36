import { useId } from "react";
import { cn } from "@/lib/cn";

const on = {
  success: "has-checked:border-success has-checked:bg-success-soft has-checked:text-success",
  warning: "has-checked:border-warning has-checked:bg-warning-soft has-checked:text-warning",
  danger: "has-checked:border-danger has-checked:bg-danger-soft has-checked:text-danger",
  primary: "has-checked:border-primary has-checked:bg-primary-soft has-checked:text-on-primary-soft",
};

export interface Segment<V extends string> {
  value: V;
  label: string;
  tone?: keyof typeof on;
}

/** One of a few choices, all in view: quicker than a list when it is asked on every line (a class register). */
export function Segmented<V extends string>({
  label,
  options,
  value,
  onChange,
  disabled,
}: {
  /** What is being chosen, for screen readers. */
  label: string;
  options: Segment<V>[];
  value: V | null;
  onChange: (value: V) => void;
  disabled?: boolean;
}) {
  const name = useId();
  return (
    <fieldset disabled={disabled} className="flex flex-wrap gap-1 disabled:opacity-60">
      <legend className="sr-only">{label}</legend>
      {options.map((o) => (
        <label
          key={o.value}
          className={cn(
            "inline-flex cursor-pointer items-center rounded-md border border-line-strong px-2.5 py-1 text-muted text-sm has-focus-visible:outline-2 has-focus-visible:outline-primary has-focus-visible:outline-offset-1 has-checked:font-medium pointer-coarse:py-2.5",
            on[o.tone ?? "primary"],
          )}
        >
          <input
            type="radio"
            name={name}
            className="sr-only"
            checked={value === o.value}
            onChange={() => onChange(o.value)}
          />
          {o.label}
        </label>
      ))}
    </fieldset>
  );
}
