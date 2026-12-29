"use client";

import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { toastSaved } from "@/components/journal-records";
import { ProblemMessage } from "@/components/problem-message";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  Button,
  Card,
  CardBody,
  CardFooter,
  Dialog,
  Facts,
  Field,
  Input,
  MonthInput,
  PageHeader,
  TextLink,
} from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { ScreenLink, useWorkspace } from "@/components/workspace/workspace";
import { type PayrollRun, type Payslip, payrollApi } from "@/lib/api/hr/payroll";
import { addDays, endOfMonth, formatMonth, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { PayslipStatement, Payslips, totalFacts } from "./payslips";
import { paths, refresh, useRuns } from "./shared";

/** The month after the last one paid; this month when there is none. */
export function nextMonth(runs: Pick<PayrollRun, "period" | "status" | "departureId">[]): string {
  const last = runs
    .filter((r) => r.status !== "Rejected" && !r.departureId)
    .map((r) => r.period)
    .sort()
    .at(-1);
  return last ? addDays(endOfMonth(last), 1) : `${today().slice(0, 7)}-01`;
}

export default function NewPayrollRunScreen() {
  const runs = useRuns();
  return (
    <>
      <PageHeader title={msg("pay.run.new")} description={msg("pay.run.intro")} />
      <QueryState query={runs}>{(all) => <Choose runs={all} />}</QueryState>
    </>
  );
}

function Choose({ runs }: { runs: PayrollRun[] }) {
  const [typedMonth, setMonth] = useState<string | null>(null);
  const [typedDate, setPayDate] = useState("");
  const month = typedMonth ?? nextMonth(runs);
  const payDate = typedDate || (month && endOfMonth(month));
  const existing = runs.find((r) => r.period === month && r.status !== "Rejected" && !r.departureId);
  const preview = useQuery({
    queryKey: ["hr", "preview", month],
    queryFn: () => payrollApi.preview(month, month), // the pay date changes nothing in the amounts
    enabled: month !== "" && !existing,
  });
  return (
    <div className="space-y-6">
      <Card>
        <CardBody className="grid gap-4 sm:grid-cols-2">
          <Field label={msg("asset.month")} required>
            <MonthInput
              value={month}
              onChange={(m) => {
                setMonth(m);
                setPayDate("");
              }}
            />
          </Field>
          <Field label={msg("pay.payDate")} required>
            <Input
              type="date"
              min={month || undefined}
              value={payDate}
              onChange={(e) => setPayDate(e.target.value)}
            />
          </Field>
        </CardBody>
      </Card>
      {existing ? (
        <Alert title={msg("pay.run.exists", { month: formatMonth(month) })}>
          <TextLink asChild>
            <ScreenLink href={`${paths.runs}/${existing.id}`}>{existing.number}</ScreenLink>
          </TextLink>
        </Alert>
      ) : (
        month && <QueryState query={preview}>{(p) => <Preview preview={p} payDate={payDate} />}</QueryState>
      )}
    </div>
  );
}

function Preview({ preview, payDate }: { preview: PayrollRun; payDate: string }) {
  const { busy, problem, run } = useSubmit();
  const { open } = useWorkspace();
  const queries = useQueryClient();
  const [slip, setSlip] = useState<Payslip | null>(null);
  const month = formatMonth(preview.period);
  const save = run(async () => {
    const saved = await payrollApi.createRun(preview.period, payDate);
    toastSaved(saved);
    for (const queryKey of [...refresh, ["ledger"]]) queries.invalidateQueries({ queryKey });
    queries.setQueryData(["hr", "run", saved.id], saved); // its tab shows it at once
    open(`${paths.runs}/${saved.id}`);
  });
  return (
    <>
      <Card>
        <form onSubmit={save}>
          <CardBody className="space-y-4">
            <Facts items={totalFacts(preview)} />
            {preview.held.length > 0 && <Alert>{msg("pay.held", { names: preview.held.join(", ") })}</Alert>}
            <ProblemMessage problem={problem} />
          </CardBody>
          <CardFooter>
            <Button type="submit" loading={busy}>
              {msg("pay.run.save", { month })}
            </Button>
          </CardFooter>
        </form>
      </Card>
      <Payslips payslips={preview.payslips} onOpen={setSlip} />
      {slip && (
        <Dialog
          open
          onOpenChange={() => setSlip(null)}
          title={slip.employeeName}
          description={msg("pay.payslipFor", { month })}
        >
          <div className="pb-3">
            <PayslipStatement payslip={slip} />
          </div>
        </Dialog>
      )}
    </>
  );
}
