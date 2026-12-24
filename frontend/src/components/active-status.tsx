"use client";

import type { QueryKey } from "@tanstack/react-query";
import type { ReactNode } from "react";
import { msg } from "@/lib/i18n/msg";
import { ActionDialog } from "./action-dialog";
import { Badge, toast } from "./ui";

/** For set-up records that are switched off instead of deleted: warehouses, tills, payment methods. */
export function ActiveBadge({ isActive }: { isActive: boolean }) {
  return (
    <Badge tone={isActive ? "success" : "neutral"}>
      {msg(isActive ? "common.active" : "common.inactive")}
    </Badge>
  );
}

/** Asks before switching `record` on or off. */
export function SetActiveDialog({
  record: { name, isActive },
  effect,
  action,
  refresh,
  onClose,
}: {
  record: { name: string; isActive: boolean };
  /** What it means for the user's work. */
  effect: ReactNode;
  action: (isActive: boolean) => Promise<unknown>;
  refresh: QueryKey[];
  onClose: () => void;
}) {
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg(isActive ? "party.deactivateTitle" : "party.activateTitle", { name })}
      description={effect}
      submitLabel={msg(isActive ? "common.deactivate" : "common.activate")}
      action={() => action(!isActive)}
      refresh={refresh}
      onDone={() => toast.success(msg("party.saved", { name }))}
    />
  );
}
