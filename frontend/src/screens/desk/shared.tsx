"use client";

import { type QueryKey, useQuery } from "@tanstack/react-query";
import { Badge, type Tone, toast } from "@/components/ui";
import { deskApi, type Severity, type StaffTicketRow } from "@/lib/api/desk/desk";
import { toProblem } from "@/lib/api/problem";
import { msg } from "@/lib/i18n/msg";

export const ticketsPath = "/desk/tickets";
/** What is out of date after any change here. */
export const refresh: QueryKey[] = [["desk"]];

export const useChoices = () => useQuery({ queryKey: ["desk", "choices"], queryFn: deskApi.choices });

type State = Pick<StaffTicketRow, "status" | "stage" | "late">;
export const isOpen = ({ status }: Pick<State, "status">) => status === "Open" || status === "InProgress";

const tones: Record<State["status"], Tone> = {
  Open: "primary",
  InProgress: "warning",
  Resolved: "success",
  Testing: "primary",
  Closed: "neutral",
};
/** Where it stands, and whether it is or was late. */
export const TicketState = ({ status, stage, late }: State) => (
  <span className="inline-flex flex-wrap gap-1">
    <Badge tone={tones[status]}>{stage}</Badge>
    {late && <Badge tone="danger">{msg("desk.late")}</Badge>}
  </span>
);

const severityTones: Record<Severity, Tone> = {
  Low: "neutral",
  Normal: "neutral",
  High: "warning",
  Critical: "danger",
};
export const SeverityBadge = ({ severity }: { severity: Severity }) => (
  <Badge tone={severityTones[severity]}>{msg(`desk.severity.${severity}`)}</Badge>
);

/** One after the other. What was written is saved already, so a refused file is only said. */
export async function addFiles(ticketId: string, files: File[], commentId?: string) {
  for (const file of files) {
    try {
      await deskApi.addFile(ticketId, file, commentId);
    } catch (error) {
      const { detail, title } = toProblem(error);
      toast.error(msg("desk.files.failed", { name: file.name, reason: detail ?? title ?? "" }));
    }
  }
}
