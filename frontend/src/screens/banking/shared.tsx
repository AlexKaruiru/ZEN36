"use client";

import { type QueryKey, useQuery } from "@tanstack/react-query";
import { type ReactNode, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { Badge, Button, type Column, DataTable, EmptyState, type Tone, toast } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { type AccessRequest, bankingApi, type CoreUser, type GlDay } from "@/lib/api/banking/banking";
import type { AccountType } from "@/lib/api/types";
import { formatDate, formatDateTime } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

export const paths = { access: "/banking/access", requests: "/banking/approvals", gl: "/banking/gl" };
/** What is out of date after any change here. */
export const refresh: QueryKey[] = [["banking"]];

/** A bank's totals can go to any kind of account. */
export const accountTypes: AccountType[] = ["Asset", "Liability", "Equity", "Income", "Expense"];

export const useChoices = () => useQuery({ queryKey: ["banking", "choices"], queryFn: bankingApi.choices });
export const useUsers = () => useQuery({ queryKey: ["banking", "users"], queryFn: bankingApi.users });
export const useRequests = () =>
  useQuery({ queryKey: ["banking", "requests"], queryFn: bankingApi.requests });
export const useRoleMaps = () => useQuery({ queryKey: ["banking", "roles"], queryFn: bankingApi.roleMaps });

/** "teller, enquiry" -> ["TELLER", "ENQUIRY"] */
export const toRoles = (text: string) =>
  text
    .split(/[,;\s]+/)
    .filter(Boolean)
    .map((r) => r.toUpperCase());

const requestTones: Record<AccessRequest["status"], Tone> = {
  PendingApproval: "warning",
  Approved: "primary",
  Done: "success",
  Failed: "danger",
  Rejected: "neutral",
};
export const RequestBadge = ({ status }: { status: AccessRequest["status"] }) => (
  <Badge tone={requestTones[status]}>{msg(`banking.request.${status}`)}</Badge>
);

export const UserBadge = ({ status }: { status: CoreUser["status"] }) => (
  <Badge tone={status === "Active" ? "success" : "neutral"}>{msg(`banking.user.${status}`)}</Badge>
);

export const DayBadge = ({ day }: { day: Pick<GlDay, "status"> & { unmapped: number } }) => (
  <Badge tone={day.status === "Posted" ? "success" : day.unmapped > 0 ? "warning" : "primary"}>
    {msg(
      day.status === "Posted"
        ? "banking.gl.Posted"
        : day.unmapped > 0
          ? "banking.gl.unmapped"
          : "banking.gl.Imported",
    )}
  </Badge>
);

export const isOpen = (r: AccessRequest) => ["PendingApproval", "Approved", "Failed"].includes(r.status);

const requestColumns: Column<AccessRequest>[] = [
  { accessorKey: "name", header: msg("banking.staff"), meta: { primary: true } },
  { accessorKey: "staffCode", header: msg("banking.staffCode") },
  { accessorKey: "number", header: msg("ledger.col.number") },
  { id: "kind", accessorFn: (r) => msg(`banking.kind.${r.kind}`), header: msg("banking.kind") },
  { id: "reason", accessorFn: (r) => msg(`banking.reason.${r.reason}`), header: msg("banking.why") },
  { id: "roles", accessorFn: (r) => r.roles.join(", "), header: msg("banking.roles") },
  {
    accessorKey: "createdAt",
    header: msg("banking.raisedAt"),
    enableGlobalFilter: false,
    cell: ({ row }) => formatDateTime(row.original.createdAt),
  },
  {
    id: "status",
    accessorFn: (r) => msg(`banking.request.${r.status}`),
    header: msg("ledger.col.status"),
    cell: ({ row }) => <RequestBadge status={row.original.status} />,
  },
];

export function RequestsTable({
  requests,
  history,
  toolbar,
  empty,
}: {
  requests: AccessRequest[];
  /** On the page of one member of staff: without their name, nothing to search. */
  history?: boolean;
  toolbar?: ReactNode;
  empty: string;
}) {
  const { open } = useWorkspace();
  return (
    <DataTable
      label={msg(history ? "banking.history" : "menu.bnk.approvals")}
      columns={
        history
          ? requestColumns.slice(2).map((c, i) => (i === 0 ? { ...c, meta: { primary: true } } : c))
          : requestColumns
      }
      rows={requests}
      rowId={(r) => r.number}
      onRowClick={(r) => open(`${paths.requests}/${encodeURIComponent(r.number)}`)}
      searchable={!history}
      toolbar={toolbar}
      empty={<EmptyState title={empty} />}
    />
  );
}

/**
 * Sends what is approved to core banking, the leavers first. With `retry`, that failed request too, also after its last
 * automatic attempt.
 */
export function SendButton({ count, retry }: { count?: number; retry?: string }) {
  const { data: choices } = useChoices();
  const allowed = useCan("bnk.access.approve");
  const [asking, setAsking] = useState(false);
  if (!allowed || !choices?.linkOn) return null;
  const label =
    count === undefined
      ? msg(retry ? "banking.sendAgain" : "banking.sendNow")
      : msg("banking.send", { count });
  return (
    <>
      <Button onClick={() => setAsking(true)}>{label}</Button>
      {asking && (
        <ActionDialog
          open
          onClose={() => setAsking(false)}
          title={msg("banking.send.title", { system: choices.systemName })}
          description={msg("banking.send.body")}
          submitLabel={label}
          action={async () => {
            if (retry) await bankingApi.retry(retry);
            return bankingApi.process();
          }}
          refresh={refresh}
          onDone={({ done, failed }) =>
            failed > 0
              ? toast.error(msg("banking.sent.failed", { done, failed }))
              : toast.success(msg("banking.sent", { done }))
          }
        />
      )}
    </>
  );
}

export const dayTitle = (date: string) => msg("banking.gl.day", { date: formatDate(date) });
