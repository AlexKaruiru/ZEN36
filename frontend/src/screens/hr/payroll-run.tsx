"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect } from "react";
import { ApprovalActions, changeFacts } from "@/components/approval-actions";
import { PreviewButton } from "@/components/documents/preview";
import { posting } from "@/components/journal-records";
import { JournalLink } from "@/components/ledger/links";
import { PostAgain, PostingAlert, PostingBadge } from "@/components/posting";
import { QueryState } from "@/components/query-state";
import { Card, CardBody, Facts, PageHeader } from "@/components/ui";
import { useCan, useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { type PayrollRun, payrollApi } from "@/lib/api/hr/payroll";
import { formatDate, formatMonth } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { Payslips, payrollPaper, totalFacts } from "./payslips";
import { paths } from "./shared";

export default function PayrollRunScreen() {
  const id = useScreenTab().params.id ?? "";
  const run = useQuery({ queryKey: ["hr", "run", id], queryFn: () => payrollApi.run(id) });
  return <QueryState query={run}>{(r) => <RunPage run={r} />}</QueryState>;
}

const refresh = [["hr"], ["ledger"]];

function RunPage({ run }: { run: PayrollRun }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(run.number), [setTitle, run.number]);
  const { open } = useWorkspace();
  const seesLedger = useCan("fin.accounts.view");
  return (
    <>
      <PageHeader
        title={
          <span className="flex items-center gap-3">
            {run.number}
            <PostingBadge record={posting(run)} />
          </span>
        }
        description={
          run.departureId
            ? msg("pay.run.finalOf", {
                name: run.payslips[0]?.employeeName ?? "",
                month: formatMonth(run.period),
              })
            : msg("pay.run.of", { month: formatMonth(run.period) })
        }
        actions={
          <>
            <PreviewButton of={() => payrollPaper(run)} />
            <ApprovalActions
              name={run.number}
              record={{ status: run.status, createdBy: run.changedBy }}
              permission="hr.payroll.approve"
              effect={msg("pay.run.approveBody")}
              approve={(remarks) => payrollApi.decide(run.id, "approve", remarks)}
              reject={(remarks) => payrollApi.decide(run.id, "reject", remarks)}
              rejectEffect={msg("pay.run.rejectBody")}
              refresh={refresh}
            />
            <PostAgain
              record={posting(run)}
              permission="hr.payroll.run"
              post={() => payrollApi.post(run.id)}
              refresh={refresh}
            />
          </>
        }
      />
      <div className="space-y-6">
        <PostingAlert record={posting(run)} />
        <Card>
          <CardBody>
            <Facts
              items={[
                ...totalFacts(run),
                { label: msg("pay.payDate"), value: formatDate(run.payDate) },
                {
                  label: msg("ledger.journal.one"),
                  value: seesLedger && run.journalId && <JournalLink id={run.journalId} />,
                },
                ...changeFacts(run),
              ]}
            />
          </CardBody>
        </Card>
        <Payslips
          payslips={run.payslips}
          onOpen={(p) => open(`${paths.runs}/${run.id}/payslips/${p.employeeCode}`)}
        />
      </div>
    </>
  );
}
