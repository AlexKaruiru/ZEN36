"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { AccountCodeSelect, accountLabel } from "@/components/ledger/account-select";
import { JournalLink } from "@/components/ledger/links";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  Badge,
  Button,
  Card,
  CardBody,
  type Column,
  DataTable,
  Facts,
  Field,
  PageHeader,
  Section,
  toast,
} from "@/components/ui";
import { useCan, useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { bankingApi, type GlBatch } from "@/lib/api/banking/banking";
import { formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { accountTypes, DayBadge, dayTitle, paths, refresh, useChoices } from "./shared";

type Line = GlBatch["lines"][number];

export default function GlDayScreen() {
  const date = useScreenTab().params.id ?? "";
  const day = useQuery({ queryKey: ["banking", "day", date], queryFn: () => bankingApi.day(date) });
  return <QueryState query={day}>{(d) => <DayPage day={d} />}</QueryState>;
}

function DayPage({ day: d }: { day: GlBatch }) {
  const title = dayTitle(d.businessDate);
  const { setTitle, close: closeTab } = useScreenTab();
  useEffect(() => setTitle(title), [setTitle, title]);
  const { open } = useWorkspace();
  const canImport = useCan("bnk.gl.import");
  const canPost = useCan("bnk.gl.post");
  const canSetUp = useCan("bnk.setup.manage");
  const seesLedger = useCan("fin.accounts.view");
  const { data: choices } = useChoices();
  const [doing, setDoing] = useState<"post" | "remove" | "map" | null>(null);
  const close = () => setDoing(null);
  const waiting = d.status === "Imported";
  const unmapped = waiting
    ? [...new Map(d.lines.filter((l) => !l.accountCode).map((l) => [l.coreAccount, l])).values()]
    : [];
  const columns: Column<Line>[] = [
    { accessorKey: "coreAccount", header: msg("banking.coreAccount"), meta: { primary: true } },
    { accessorKey: "name", header: msg("ledger.col.name") },
    {
      id: "debit",
      accessorFn: (l) => l.debit || null,
      header: msg("ledger.col.debit"),
      meta: { numeric: true },
      cell: ({ row }) => row.original.debit > 0 && formatMoney(row.original.debit),
    },
    {
      id: "credit",
      accessorFn: (l) => l.credit || null,
      header: msg("ledger.col.credit"),
      meta: { numeric: true },
      cell: ({ row }) => row.original.credit > 0 && formatMoney(row.original.credit),
    },
    {
      id: "account",
      accessorFn: (l) => l.accountCode && accountLabel(choices?.accounts, l.accountCode),
      header: msg("banking.ledgerAccount"),
      cell: ({ getValue }) =>
        (getValue() as string | null) ?? <Badge tone="warning">{msg("banking.gl.noAccount")}</Badge>,
    },
  ];
  return (
    <>
      <PageHeader
        title={
          <span className="flex flex-wrap items-center gap-3">
            {title}
            <DayBadge day={{ status: d.status, unmapped: unmapped.length }} />
          </span>
        }
        actions={
          waiting && (
            <>
              {canImport && (
                <Button variant="secondary" onClick={() => setDoing("remove")}>
                  {msg("banking.gl.remove")}
                </Button>
              )}
              {canPost && unmapped.length === 0 && (
                <Button onClick={() => setDoing("post")}>{msg("banking.gl.post")}</Button>
              )}
            </>
          )
        }
      />
      <div className="space-y-6">
        {unmapped.length > 0 && (
          <Alert tone="warning" title={msg("banking.gl.unmappedTitle", { count: unmapped.length })}>
            {canSetUp ? (
              <Button size="sm" variant="secondary" onClick={() => setDoing("map")}>
                {msg("banking.gl.choose")}
              </Button>
            ) : (
              msg("banking.gl.askSetUp")
            )}
          </Alert>
        )}
        <Card>
          <CardBody>
            <Facts
              items={[
                { label: msg("ledger.col.debit"), value: formatMoney(d.debit) },
                { label: msg("ledger.col.credit"), value: formatMoney(d.credit) },
                {
                  label: msg("banking.gl.journal"),
                  value: d.journalId && seesLedger ? <JournalLink id={d.journalId} /> : d.journalNumber,
                },
                { label: msg("banking.gl.postedBy"), value: d.postedBy },
              ]}
            />
          </CardBody>
        </Card>
        <Section title={msg("banking.gl.totals")}>
          <DataTable
            label={msg("banking.gl.totals")}
            columns={columns}
            rows={d.lines}
            // An account may be there twice.
            rowId={(l) => String(d.lines.indexOf(l))}
          />
        </Section>
      </div>
      {doing === "post" && (
        <ActionDialog
          open
          onClose={close}
          title={msg("banking.gl.postTitle", { day: title })}
          description={msg("banking.gl.postBody")}
          submitLabel={msg("banking.gl.post")}
          action={() => bankingApi.postDay(d.businessDate)}
          refresh={[...refresh, ["ledger"]]}
          onDone={(posted) =>
            toast.success(msg("banking.gl.postedAs", { number: String(posted.journalNumber) }))
          }
        />
      )}
      {doing === "remove" && (
        <ActionDialog
          open
          onClose={close}
          title={msg("banking.gl.removeTitle", { day: title })}
          description={msg("banking.gl.removeBody")}
          submitLabel={msg("banking.gl.remove")}
          danger
          action={() => bankingApi.removeDay(d.businessDate)}
          refresh={[["banking", "days"]]} // not this day: it is gone
          onDone={() => {
            closeTab();
            open(paths.gl);
          }}
        />
      )}
      {doing === "map" && <MapDialog lines={unmapped} onClose={close} />}
    </>
  );
}

/** A ledger account for each core account that has none; those left open stay as they are. */
function MapDialog({ lines, onClose }: { lines: Line[]; onClose: () => void }) {
  const { data: choices } = useChoices();
  const [codes, setCodes] = useState<Record<string, string>>({});
  const chosen = Object.entries(codes).filter(([, code]) => code);
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("banking.gl.choose")}
      description={msg("banking.gl.chooseBody")}
      submitLabel={msg("banking.maps.save")}
      disabled={chosen.length === 0}
      action={async () => {
        for (const [coreAccount, accountCode] of chosen) {
          await bankingApi.setGlMap({ coreAccount, accountCode });
        }
      }}
      refresh={refresh}
    >
      {lines.slice(0, 50).map((l) => (
        <Field key={l.coreAccount} label={`${l.coreAccount} ${l.name ?? ""}`.trim()}>
          <AccountCodeSelect
            accounts={choices?.accounts}
            type={accountTypes}
            value={codes[l.coreAccount] ?? ""}
            onChange={(code) => setCodes((c) => ({ ...c, [l.coreAccount]: code }))}
          />
        </Field>
      ))}
    </ActionDialog>
  );
}
