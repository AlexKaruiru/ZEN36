import { Minus, Plus } from "lucide-react";
import { msg } from "@/lib/i18n/msg";
import { Button } from "./button";
import { AmountInput } from "./field";

/** A quantity with buttons for one less and one more; it can be typed too, "0.75" included. */
export function QuantityInput({
  label,
  value,
  onChange,
}: {
  /** What is counted, for screen readers. */
  label: string;
  /** As typed. */
  value: string;
  onChange: (value: string) => void;
}) {
  const count = Number(value) || 0;
  return (
    <div className="flex items-center gap-1">
      <Button
        variant="secondary"
        size="icon"
        aria-label={msg("quantity.less", { name: label })}
        disabled={count <= 1}
        onClick={() => onChange(String(count - 1))}
      >
        <Minus />
      </Button>
      <AmountInput
        aria-label={msg("quantity.of", { name: label })}
        className="w-14 text-center"
        value={value}
        onChange={(e) => onChange(e.target.value)}
      />
      <Button
        variant="secondary"
        size="icon"
        aria-label={msg("quantity.more", { name: label })}
        onClick={() => onChange(String(count + 1))}
      >
        <Plus />
      </Button>
    </div>
  );
}
