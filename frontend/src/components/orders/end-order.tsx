"use client";

import type { QueryKey } from "@tanstack/react-query";
import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { Button, toast } from "@/components/ui";
import { msg } from "@/lib/i18n/msg";

interface EndOrderProps {
  number: string;
  /** Part of it was received or delivered: it can only be closed, not cancelled. */
  started: boolean;
  /** What closing and cancelling mean here. */
  body: Record<"close" | "cancel", string>;
  end: (how: "close" | "cancel") => Promise<unknown>;
  refresh: QueryKey[];
}

/** Nothing has moved: cancel the order. Part of it has: close it, no more is expected. */
export function EndOrder({ number, started, body, end, refresh }: EndOrderProps) {
  const [asking, setAsking] = useState(false);
  const how = started ? "close" : "cancel";
  return (
    <>
      <Button variant="secondary" onClick={() => setAsking(true)}>
        {msg(`order.${how}`)}
      </Button>
      <ActionDialog
        open={asking}
        onClose={() => setAsking(false)}
        title={`${msg(`order.${how}`)}: ${number}`}
        description={body[how]}
        submitLabel={msg(`order.${how}`)}
        danger
        action={() => end(how)}
        refresh={refresh}
        onDone={() => toast.success(msg(`order.${how}Done`, { name: number }))}
      />
    </>
  );
}
