"use client";

import { useEffect, useState } from "react";
import { Attachments } from "@/components/documents/attachments";
import { QueryState } from "@/components/query-state";
import {
  Badge,
  Button,
  Card,
  CardBody,
  type Column,
  DataTable,
  EmptyState,
  Facts,
  PageHeader,
  Section,
} from "@/components/ui";
import { useCan, useScreenTab } from "@/components/workspace/workspace";
import type { Obligation } from "@/lib/api/legal/legal";
import { formatDate } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { CompleteDialog, ObligationDialog } from "./obligation-dialogs";
import { DueDate, ObligationBadge, useObligations } from "./shared";

type Completion = Obligation["completions"][number];

const completions: Column<Completion>[] = [
  {
    accessorKey: "dueDate",
    header: msg("legal.obligation.dueOn"),
    meta: { primary: true },
    cell: ({ row }) => formatDate(row.original.dueDate),
  },
  {
    accessorKey: "completedOn",
    header: msg("legal.obligation.completedOn"),
    cell: ({ row: { original: c } }) => (
      <span className="inline-flex items-center gap-2">
        {formatDate(c.completedOn)}
        {c.late && <Badge tone="danger">{msg("legal.late")}</Badge>}
      </span>
    ),
  },
  { accessorKey: "evidenceReference", header: msg("legal.obligation.evidence") },
  { accessorKey: "note", header: msg("ledger.col.memo") },
  { accessorKey: "createdBy", header: msg("legal.by") },
];

export default function ObligationScreen() {
  const id = useScreenTab().params.id ?? "";
  const obligations = useObligations(); // the list has everything there is to know
  return (
    <QueryState query={obligations}>
      {(all) => {
        const obligation = all.find((o) => o.id === id);
        return obligation ? (
          <ObligationPage obligation={obligation} />
        ) : (
          <EmptyState title={msg("legal.obligation.missing")} />
        );
      }}
    </QueryState>
  );
}

function ObligationPage({ obligation: o }: { obligation: Obligation }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(o.title), [setTitle, o.title]);
  const canChange = useCan("legal.obligations.manage") && Boolean(o.nextDueDate);
  const [doing, setDoing] = useState<"edit" | "complete" | null>(null);
  const close = () => setDoing(null);
  return (
    <>
      <PageHeader
        title={
          <span className="flex flex-wrap items-center gap-3">
            {o.title}
            <ObligationBadge obligation={o} />
          </span>
        }
        description={o.number}
        actions={
          canChange && (
            <>
              <Button variant="secondary" onClick={() => setDoing("edit")}>
                {msg("common.edit")}
              </Button>
              <Button onClick={() => setDoing("complete")}>{msg("legal.obligation.complete")}</Button>
            </>
          )
        }
      />
      <div className="space-y-6">
        <Card>
          <CardBody>
            <Facts
              items={[
                { label: msg("legal.obligation.authority"), value: o.authority },
                { label: msg("legal.owner"), value: o.owner },
                { label: msg("legal.obligation.frequency"), value: msg(`legal.every.${o.frequency}`) },
                {
                  label: msg("legal.obligation.due"),
                  value: o.nextDueDate && <DueDate date={o.nextDueDate} />,
                },
              ]}
            />
          </CardBody>
        </Card>
        <Section title={msg("legal.completions")}>
          <DataTable
            label={msg("legal.completions")}
            columns={completions}
            rows={[...o.completions].reverse()}
            rowId={(c) => `${c.dueDate} ${o.completions.indexOf(c)}`}
            searchable={false}
            empty={<EmptyState title={msg("legal.completions.empty")} />}
          />
        </Section>
        <Attachments record={{ module: "legal", recordType: "legal.obligation", recordId: o.id }} />
      </div>
      {doing === "edit" && <ObligationDialog obligation={o} onClose={close} />}
      {doing === "complete" && <CompleteDialog obligation={o} onClose={close} />}
    </>
  );
}
