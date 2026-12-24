"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect } from "react";
import { approvalFacts } from "@/components/approval-actions";
import { posting } from "@/components/journal-records";
import { JournalLink } from "@/components/ledger/links";
import { PostingAlert } from "@/components/posting";
import { QueryState } from "@/components/query-state";
import { Card, CardBody, Facts } from "@/components/ui";
import { useScreenTab } from "@/components/workspace/workspace";
import { assetsApi, type DepreciationRun } from "@/lib/api/fa/assets";
import { formatMoney, formatMonth } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { RunLines } from "./run-lines";
import { RecordHeader, useSeesLedger } from "./shared";

export default function DepreciationRunScreen() {
  const id = useScreenTab().params.id ?? "";
  const run = useQuery({ queryKey: ["fa", "run", id], queryFn: () => assetsApi.run(id) });
  return <QueryState query={run}>{(r) => <RunPage run={r} />}</QueryState>;
}

function RunPage({ run }: { run: DepreciationRun }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(run.number), [setTitle, run.number]);
  const seesLedger = useSeesLedger();
  return (
    <>
      <RecordHeader
        kind="depreciation-runs"
        record={run}
        description={msg("asset.run.of", { month: formatMonth(run.month) })}
      />
      <div className="space-y-6">
        <PostingAlert record={posting(run)} />
        <Card>
          <CardBody>
            <Facts
              items={[
                { label: msg("ledger.col.total"), value: formatMoney(run.total) },
                { label: msg("menu.fa.assets"), value: String(run.lines.length) },
                {
                  label: msg("ledger.journal.one"),
                  value: seesLedger && run.journalId && <JournalLink id={run.journalId} />,
                },
                ...approvalFacts({ ...run, createdBy: run.changedBy }),
              ]}
            />
          </CardBody>
        </Card>
        <RunLines lines={run.lines} />
      </div>
    </>
  );
}
