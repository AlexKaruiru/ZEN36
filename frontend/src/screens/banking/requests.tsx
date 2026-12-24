"use client";

import { useState } from "react";
import { QueryState } from "@/components/query-state";
import { Alert, PageHeader } from "@/components/ui";
import { ViewSelect } from "@/components/view-select";
import type { AccessRequest } from "@/lib/api/banking/banking";
import { msg } from "@/lib/i18n/msg";
import { isOpen, RequestsTable, SendButton, useChoices, useRequests } from "./shared";

const views = {
  open: isOpen,
  waiting: (r: AccessRequest) => r.status === "PendingApproval",
  toSend: (r: AccessRequest) => r.status === "Approved" || r.status === "Failed",
  closed: (r: AccessRequest) => !isOpen(r),
  all: () => true,
};
type View = keyof typeof views;

export default function RequestsScreen() {
  const requests = useRequests();
  const { data: choices } = useChoices();
  const [view, setView] = useState<View>("open");
  const toSend = requests.data?.filter((r) => r.status === "Approved").length ?? 0;
  return (
    <>
      <PageHeader
        title={msg("menu.bnk.approvals")}
        description={msg("banking.requests.intro")}
        actions={toSend > 0 && <SendButton count={toSend} />}
      />
      <div className="space-y-4">
        {choices?.linkOn === false && (
          <Alert tone="warning">{msg("banking.linkOff", { system: choices.systemName })}</Alert>
        )}
        <QueryState query={requests}>
          {(all) => (
            <RequestsTable
              requests={all.filter(views[view])}
              empty={msg(all.length ? "records.noneInView" : "banking.requests.empty")}
              toolbar={
                <ViewSelect
                  views={Object.keys(views) as View[]}
                  text={(v) => msg(`banking.requests.view.${v}`)}
                  value={view}
                  onChange={setView}
                />
              }
            />
          )}
        </QueryState>
      </div>
    </>
  );
}
