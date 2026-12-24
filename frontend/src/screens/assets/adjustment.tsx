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
import { type Adjustment, assetsApi } from "@/lib/api/fa/assets";
import { formatDate, formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { AssetLink, RecordHeader, useAccountLabel, useSeesLedger } from "./shared";

export default function AdjustmentScreen() {
  const id = useScreenTab().params.id ?? "";
  const adjustment = useQuery({
    queryKey: ["fa", "adjustment", id],
    queryFn: () => assetsApi.adjustment(id),
  });
  return <QueryState query={adjustment}>{(r) => <AdjustmentPage adjustment={r} />}</QueryState>;
}

function AdjustmentPage({ adjustment }: { adjustment: Adjustment }) {
  const { number, journalId } = adjustment;
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(number), [setTitle, number]);
  const account = useAccountLabel();
  const seesLedger = useSeesLedger();
  return (
    <>
      <RecordHeader
        kind="adjustments"
        record={adjustment}
        description={msg(`asset.kind.${adjustment.kind}`)}
      />
      <div className="space-y-6">
        <PostingAlert record={posting(adjustment)} />
        <Card>
          <CardBody>
            <Facts
              items={[
                {
                  label: msg("asset.one"),
                  value: <AssetLink id={adjustment.assetId} number={adjustment.assetNumber} />,
                },
                { label: msg("ledger.journal.date"), value: formatDate(adjustment.date) },
                { label: msg("doc.amount"), value: formatMoney(adjustment.amount) },
                {
                  label: msg(`asset.contra.${adjustment.kind}`),
                  value: account(adjustment.contraAccountCode),
                },
                { label: msg("approval.reason"), value: adjustment.reason },
                {
                  label: msg("ledger.journal.one"),
                  value: seesLedger && journalId && <JournalLink id={journalId} />,
                },
                ...approvalFacts({ ...adjustment, createdBy: adjustment.changedBy }),
              ]}
            />
          </CardBody>
        </Card>
      </div>
    </>
  );
}
