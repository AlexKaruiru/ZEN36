import { Badge } from "@/components/ui";
import { formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

/** How long a batch can still be sold; nothing for what does not expire. */
export function ExpiryBadge({ daysLeft }: { daysLeft: number | null }) {
  if (daysLeft === null) return null;
  if (daysLeft < 0) return <Badge tone="danger">{msg("batch.expired")}</Badge>;
  if (daysLeft === 0) return <Badge tone="danger">{msg("batch.lastDay")}</Badge>;
  return (
    <Badge tone={daysLeft <= 30 ? "warning" : "neutral"}>
      {daysLeft === 1 ? msg("batch.oneDay") : msg("batch.daysLeft", { days: formatNumber(daysLeft) })}
    </Badge>
  );
}
