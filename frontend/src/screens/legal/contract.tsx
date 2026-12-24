"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { ApprovalActions, approvalFacts } from "@/components/approval-actions";
import { Attachments } from "@/components/documents/attachments";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  Button,
  Card,
  CardBody,
  type Column,
  DataTable,
  Facts,
  PageHeader,
  Section,
} from "@/components/ui";
import { useCan, useScreenTab } from "@/components/workspace/workspace";
import { type Contract, legalApi } from "@/lib/api/legal/legal";
import { formatDate, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { ContractDialog, RenewDialog, TerminateDialog } from "./contract-dialogs";
import { Fees } from "./fees";
import { ContractBadge, DueDate, refresh, worth } from "./shared";

type Renewal = Contract["renewals"][number];

const renewals: Column<Renewal>[] = [
  {
    accessorKey: "newEndDate",
    header: msg("legal.newEnd"),
    meta: { primary: true },
    cell: ({ row }) => formatDate(row.original.newEndDate),
  },
  {
    accessorKey: "previousEndDate",
    header: msg("legal.oldEnd"),
    cell: ({ row }) => formatDate(row.original.previousEndDate),
  },
  { accessorKey: "note", header: msg("ledger.col.memo") },
  { accessorKey: "createdBy", header: msg("legal.by") },
];

export default function ContractScreen() {
  const id = useScreenTab().params.id ?? "";
  const contract = useQuery({ queryKey: ["legal", "contract", id], queryFn: () => legalApi.contract(id) });
  return <QueryState query={contract}>{(c) => <ContractPage contract={c} />}</QueryState>;
}

function ContractPage({ contract: c }: { contract: Contract }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(c.title), [setTitle, c.title]);
  const canManage = useCan("legal.contracts.manage");
  const [doing, setDoing] = useState<"edit" | "renew" | "terminate" | null>(null);
  const close = () => setDoing(null);
  const active = c.state === "Active";
  return (
    <>
      <PageHeader
        title={
          <span className="flex flex-wrap items-center gap-3">
            {c.title}
            <ContractBadge state={c.state} />
          </span>
        }
        description={c.number}
        actions={
          <>
            {canManage && c.status === "Pending" && (
              <Button variant="secondary" onClick={() => setDoing("edit")}>
                {msg("common.edit")}
              </Button>
            )}
            {canManage && active && (
              <Button variant="secondary" onClick={() => setDoing("terminate")}>
                {msg("legal.terminate")}
              </Button>
            )}
            {canManage && c.endDate && (active || c.state === "Expired") && (
              <Button onClick={() => setDoing("renew")}>{msg("legal.renew")}</Button>
            )}
            <ApprovalActions
              name={c.number}
              record={c}
              permission="legal.contracts.approve"
              effect={msg("legal.contract.approveEffect")}
              rejectEffect={msg("legal.contract.rejectEffect")}
              approve={(remarks) => legalApi.decide(c.id, "approve", remarks)}
              reject={(remarks) => legalApi.decide(c.id, "reject", remarks)}
              refresh={refresh}
            />
          </>
        }
      />
      <div className="space-y-6">
        {c.state === "Expired" && (
          <Alert tone="warning">{msg(c.autoRenew ? "legal.expiredRenews" : "legal.expired")}</Alert>
        )}
        <Card>
          <CardBody>
            <Facts
              items={[
                { label: msg("legal.counterparty"), value: c.counterparty },
                { label: msg("legal.type"), value: c.contractType },
                { label: msg("legal.value"), value: worth(c.value, c.currencyCode) },
                { label: msg("legal.owner"), value: c.owner },
                { label: msg("legal.starts"), value: formatDate(c.startDate) },
                {
                  label: msg("legal.ends"),
                  value: c.endDate ? formatDate(c.endDate) : msg("legal.openEnded"),
                },
                {
                  label: msg("legal.noticeBy"),
                  value: c.noticeDate && (
                    <DueDate date={c.noticeDate} late={active && c.noticeDate < today()} />
                  ),
                },
                {
                  label: msg("legal.renewal"),
                  value:
                    c.autoRenew && c.renewalTermMonths
                      ? msg("legal.renewsItself", { count: c.renewalTermMonths })
                      : c.endDate && msg("legal.renewsNot"),
                },
                {
                  label: msg("legal.terminatedOn"),
                  value: c.terminatedOn && formatDate(c.terminatedOn),
                },
                { label: msg("approval.reason"), value: c.terminationReason, wide: true },
                ...approvalFacts({
                  ...c,
                  verifiedBy: c.verifiedBy ?? null,
                  verifierRemarks: c.verifierRemarks ?? null,
                }),
              ]}
            />
          </CardBody>
        </Card>
        <Attachments record={{ module: "legal", recordType: "legal.contract", recordId: c.id }} />
        <Fees target={{ contractId: c.id }} />
        {c.renewals.length > 0 && (
          <Section title={msg("legal.renewals")}>
            <DataTable
              label={msg("legal.renewals")}
              columns={renewals}
              rows={c.renewals}
              rowId={(r) => r.newEndDate}
              searchable={false}
            />
          </Section>
        )}
      </div>
      {doing === "edit" && <ContractDialog contract={c} onClose={close} />}
      {doing === "renew" && <RenewDialog contract={c} onClose={close} />}
      {doing === "terminate" && <TerminateDialog contract={c} onClose={close} />}
    </>
  );
}
