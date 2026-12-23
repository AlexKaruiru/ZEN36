"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { JournalLink } from "@/components/ledger/links";
import { useAccounts } from "@/components/ledger/pickers";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  Button,
  Card,
  CardBody,
  Facts,
  Field,
  Input,
  PageHeader,
  StatementTable,
} from "@/components/ui";
import { reportsApi, type YearEndClose } from "@/lib/api/ledger/finance";
import { formatDate, formatMoney, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { rangeOf } from "@/lib/ranges";

export default function YearEndScreen() {
  const [yearEnd, setYearEnd] = useState(() => rangeOf("lastYear").to);
  const [asking, setAsking] = useState(false);
  const [closed, setClosed] = useState<YearEndClose | null>(null);
  const { data: accounts = [] } = useAccounts();
  const preview = useQuery({
    queryKey: ["ledger", "year-end", yearEnd],
    queryFn: () => reportsApi.previewYearEnd(yearEnd),
    enabled: closed === null && !asking, // not while it closes: then there is nothing left to show
    staleTime: 0, // what it shows is what will post
  });
  const name = (code: string) => `${code} ${accounts.find((a) => a.code === code)?.name ?? ""}`;
  const day = formatDate(yearEnd);
  const sum = (c: YearEndClose, side: "debit" | "credit") =>
    Math.round(c.lines.reduce((total, l) => total + l[side], 0) * 10_000) / 10_000;

  return (
    <>
      <PageHeader
        title={msg("menu.fin.year_end")}
        description={msg("yearEnd.intro")}
        actions={
          <Field label={msg("yearEnd.lastDay")}>
            <Input
              type="date"
              value={yearEnd}
              max={today()}
              onChange={(e) => {
                setYearEnd(e.target.value || yearEnd);
                setClosed(null);
              }}
            />
          </Field>
        }
      />
      {closed?.journalId ? (
        <Alert tone="success">
          {msg("yearEnd.done", { day, number: closed.journalNumber ?? "" })}{" "}
          <JournalLink id={closed.journalId} />
        </Alert>
      ) : (
        <QueryState query={preview}>
          {(p) => (
            <div className="space-y-4">
              <Card>
                <CardBody className="flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
                  <Facts
                    items={[
                      {
                        label: msg(p.netProfit < 0 ? "report.netLoss" : "report.netProfit"),
                        value: formatMoney(p.netProfit),
                      },
                      { label: msg("yearEnd.movesTo"), value: name(p.retainedEarningsAccountCode) },
                    ]}
                  />
                  <Button onClick={() => setAsking(true)}>{msg("yearEnd.close")}</Button>
                </CardBody>
              </Card>
              <StatementTable
                label={msg("yearEnd.lines")}
                first={msg("yearEnd.lines")}
                columns={[msg("ledger.col.debit"), msg("ledger.col.credit")]}
                parts={[
                  {
                    rows: p.lines.map((l) => ({
                      id: l.accountCode,
                      name: name(l.accountCode),
                      amounts: [l.debit || null, l.credit || null],
                    })),
                    total: { label: msg("ledger.col.total"), amounts: [sum(p, "debit"), sum(p, "credit")] },
                  },
                ]}
              />
            </div>
          )}
        </QueryState>
      )}
      {asking && (
        <ActionDialog
          open
          onClose={() => setAsking(false)}
          title={msg("yearEnd.closeOne", { day })}
          description={msg("yearEnd.closeBody")}
          submitLabel={msg("yearEnd.close")}
          action={() => reportsApi.closeYear(yearEnd)}
          refresh={[["ledger"]]}
          onDone={setClosed}
        />
      )}
    </>
  );
}
