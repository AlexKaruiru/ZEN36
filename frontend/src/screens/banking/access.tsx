"use client";

import { RefreshCw } from "lucide-react";
import { useState } from "react";
import { QueryState } from "@/components/query-state";
import { Button, type Column, DataTable, EmptyState, PageHeader } from "@/components/ui";
import { ViewSelect } from "@/components/view-select";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import type { CoreUser, SyncResult } from "@/lib/api/banking/banking";
import { msg } from "@/lib/i18n/msg";
import { AskDialog, ExistingUserDialog, SyncDialog, SyncResultDialog } from "./access-dialogs";
import { paths, UserBadge, useUsers } from "./shared";

const views = {
  active: (u: CoreUser) => u.status === "Active",
  disabled: (u: CoreUser) => u.status === "Disabled",
  all: () => true,
};
type View = keyof typeof views;

const columns: Column<CoreUser>[] = [
  { accessorKey: "name", header: msg("banking.staff"), meta: { primary: true } },
  { accessorKey: "staffCode", header: msg("banking.staffCode") },
  { accessorKey: "coreUserId", header: msg("banking.userId") },
  { accessorKey: "coreBranchCode", header: msg("banking.branch") },
  { id: "roles", accessorFn: (u) => u.roles.join(", "), header: msg("banking.roles") },
  {
    id: "status",
    accessorFn: (u) => msg(`banking.user.${u.status}`),
    header: msg("ledger.col.status"),
    cell: ({ row }) => <UserBadge status={row.original.status} />,
  },
];

export default function AccessScreen() {
  const { open } = useWorkspace();
  const canAsk = useCan("bnk.access.request");
  const canSetUp = useCan("bnk.setup.manage");
  const users = useUsers();
  const [view, setView] = useState<View>("active");
  const [doing, setDoing] = useState<"sync" | "ask" | "existing" | null>(null);
  const [synced, setSynced] = useState<SyncResult | null>(null);
  const close = () => setDoing(null);
  return (
    <>
      <PageHeader
        title={msg("menu.bnk.access")}
        description={msg("banking.access.intro")}
        actions={
          <>
            {canSetUp && (
              <Button variant="secondary" onClick={() => setDoing("existing")}>
                {msg("banking.existing")}
              </Button>
            )}
            {canAsk && (
              <>
                <Button variant="secondary" onClick={() => setDoing("ask")}>
                  {msg("banking.ask")}
                </Button>
                <Button onClick={() => setDoing("sync")}>
                  <RefreshCw aria-hidden />
                  {msg("banking.sync")}
                </Button>
              </>
            )}
          </>
        }
      />
      <QueryState query={users}>
        {(all) => (
          <DataTable
            label={msg("menu.bnk.access")}
            columns={columns}
            rows={all.filter(views[view])}
            rowId={(u) => u.staffCode}
            onRowClick={(u) => open(`${paths.access}/${encodeURIComponent(u.staffCode)}`)}
            toolbar={
              <ViewSelect
                views={Object.keys(views) as View[]}
                text={(v) => msg(`banking.access.view.${v}`)}
                value={view}
                onChange={setView}
              />
            }
            empty={<EmptyState title={msg(all.length ? "records.noneInView" : "banking.access.empty")} />}
          />
        )}
      </QueryState>
      {doing === "sync" && <SyncDialog onClose={close} onDone={setSynced} />}
      {synced && <SyncResultDialog result={synced} onClose={() => setSynced(null)} />}
      {doing === "ask" && (
        <AskDialog kind="Create" onClose={close} onSaved={(r) => open(`${paths.requests}/${r.number}`)} />
      )}
      {doing === "existing" && <ExistingUserDialog onClose={close} />}
    </>
  );
}
