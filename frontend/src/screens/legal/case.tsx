"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { Attachments } from "@/components/documents/attachments";
import { QueryState } from "@/components/query-state";
import {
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
import { type LegalCase, legalApi } from "@/lib/api/legal/legal";
import { formatDate, formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { CaseDialog, CloseCaseDialog, EventDialog } from "./case-dialogs";
import { Fees } from "./fees";
import { CaseBadge, DueDate, nextStep } from "./shared";

type CaseEvent = LegalCase["events"][number];

const events: Column<CaseEvent>[] = [
  {
    accessorKey: "eventDate",
    header: msg("ledger.journal.date"),
    meta: { primary: true },
    cell: ({ row }) => formatDate(row.original.eventDate),
  },
  {
    accessorKey: "description",
    header: msg("legal.event.what"),
    cell: ({ row }) => <span className="whitespace-pre-wrap break-words">{row.original.description}</span>,
  },
  {
    accessorKey: "nextActionOn",
    header: msg("legal.event.nextOn"),
    cell: ({ row }) => row.original.nextActionOn && formatDate(row.original.nextActionOn),
  },
  { accessorKey: "nextAction", header: msg("legal.event.next") },
  { accessorKey: "createdBy", header: msg("legal.by") },
];

export default function CaseScreen() {
  const id = useScreenTab().params.id ?? "";
  const legalCase = useQuery({ queryKey: ["legal", "case", id], queryFn: () => legalApi.case(id) });
  return <QueryState query={legalCase}>{(c) => <CasePage legalCase={c} />}</QueryState>;
}

function CasePage({ legalCase: c }: { legalCase: LegalCase }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(c.title), [setTitle, c.title]);
  const canChange = useCan("legal.cases.manage") && !c.closedOn;
  const [doing, setDoing] = useState<"edit" | "event" | "close" | null>(null);
  const close = () => setDoing(null);
  const next = nextStep(c);
  return (
    <>
      <PageHeader
        title={
          <span className="flex flex-wrap items-center gap-3">
            {c.title}
            <CaseBadge legalCase={c} />
          </span>
        }
        description={c.number}
        actions={
          canChange && (
            <>
              <Button variant="secondary" onClick={() => setDoing("edit")}>
                {msg("common.edit")}
              </Button>
              <Button variant="secondary" onClick={() => setDoing("close")}>
                {msg("legal.case.close")}
              </Button>
              <Button onClick={() => setDoing("event")}>{msg("legal.event.new")}</Button>
            </>
          )
        }
      />
      <div className="space-y-6">
        <Card>
          <CardBody>
            <Facts
              items={[
                { label: msg("legal.case.opposing"), value: c.opposingParty },
                { label: msg("legal.case.role"), value: msg(`legal.role.${c.ourRole}`) },
                { label: msg("legal.case.forum"), value: c.forum },
                { label: msg("legal.case.reference"), value: c.courtReference },
                { label: msg("legal.type"), value: c.caseType },
                { label: msg("legal.case.counsel"), value: c.counsel },
                {
                  label: msg("legal.case.exposure"),
                  value: typeof c.exposure === "number" && formatMoney(c.exposure),
                },
                { label: msg("legal.case.fees"), value: formatMoney(c.feesTotal) },
                { label: msg("legal.case.opened"), value: formatDate(c.openedOn) },
                { label: msg("legal.case.closedOn"), value: c.closedOn && formatDate(c.closedOn) },
                {
                  label: msg("legal.case.next"),
                  value: next?.nextActionOn && (
                    <>
                      <DueDate date={next.nextActionOn} /> {next.nextAction}
                    </>
                  ),
                  wide: true,
                },
                { label: msg("legal.case.outcome"), value: c.outcome, wide: true },
              ]}
            />
          </CardBody>
        </Card>
        <Section title={msg("legal.events")}>
          <DataTable
            label={msg("legal.events")}
            columns={events}
            rows={[...c.events].reverse()}
            rowId={(e) => `${e.eventDate} ${c.events.indexOf(e)}`}
            searchable={false}
            empty={<EmptyState title={msg("legal.events.empty")} />}
          />
        </Section>
        <Attachments record={{ module: "legal", recordType: "legal.case", recordId: c.id }} />
        <Fees target={{ caseId: c.id }} />
      </div>
      {doing === "edit" && <CaseDialog legalCase={c} onClose={close} />}
      {doing === "event" && <EventDialog legalCase={c} onClose={close} />}
      {doing === "close" && <CloseCaseDialog legalCase={c} onClose={close} />}
    </>
  );
}
