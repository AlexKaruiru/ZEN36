"use client";

import { useQuery } from "@tanstack/react-query";
import { Printer } from "lucide-react";
import { useEffect } from "react";
import { posting } from "@/components/journal-records";
import { PostingBadge } from "@/components/posting";
import { QueryState } from "@/components/query-state";
import { Button, Card, CardBody, EmptyState, Facts, PageHeader, TextLink } from "@/components/ui";
import { ScreenLink, useScreenTab } from "@/components/workspace/workspace";
import { type PayrollRun, type Payslip, payrollApi } from "@/lib/api/hr/payroll";
import { formatDate, formatMoney, formatMonth } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { PayslipStatement } from "./payslips";
import { paths } from "./shared";

/** One employee's month, to look at or print (the menu and the tabs are not printed). */
export default function PayslipScreen() {
  const { id = "", code = "" } = useScreenTab().params;
  const run = useQuery({ queryKey: ["hr", "run", id], queryFn: () => payrollApi.run(id) });
  return (
    <QueryState query={run}>
      {(r) => {
        const slip = r.payslips.find((p) => p.employeeCode === code);
        return slip ? <PayslipPage run={r} slip={slip} /> : <EmptyState title={msg("pay.payslips.empty")} />;
      }}
    </QueryState>
  );
}

function PayslipPage({ run, slip }: { run: PayrollRun; slip: Payslip }) {
  const { setTitle } = useScreenTab();
  const month = formatMonth(run.period);
  useEffect(() => setTitle(`${slip.employeeName}, ${month}`), [setTitle, slip.employeeName, month]);
  return (
    <>
      <PageHeader
        title={slip.employeeName}
        description={msg("pay.payslipFor", { month })}
        actions={
          <Button variant="secondary" className="print:hidden" onClick={() => window.print()}>
            <Printer aria-hidden />
            {msg("pay.print")}
          </Button>
        }
      />
      <div className="max-w-2xl space-y-6">
        <Card>
          <CardBody>
            <Facts
              items={[
                { label: msg("hr.staffNo"), value: slip.employeeCode },
                { label: msg("pay.payDate"), value: formatDate(run.payDate) },
                { label: msg("pay.taxablePay"), value: formatMoney(slip.taxable) },
                {
                  label: msg("pay.run.one"),
                  value: (
                    <span className="flex flex-wrap items-center gap-2">
                      <TextLink asChild>
                        <ScreenLink href={`${paths.runs}/${run.id}`}>{run.number}</ScreenLink>
                      </TextLink>
                      <PostingBadge record={posting(run)} />
                    </span>
                  ),
                },
              ]}
            />
          </CardBody>
        </Card>
        <PayslipStatement payslip={slip} />
      </div>
    </>
  );
}
