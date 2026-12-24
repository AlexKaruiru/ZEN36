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
import { assetsApi, type Disposal } from "@/lib/api/fa/assets";
import { formatDate, formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { gainText } from "./change-dialogs";
import { AssetLink, RecordHeader, useAccountLabel, useSeesLedger } from "./shared";

export default function DisposalScreen() {
  const id = useScreenTab().params.id ?? "";
  const disposal = useQuery({ queryKey: ["fa", "disposal", id], queryFn: () => assetsApi.disposal(id) });
  return <QueryState query={disposal}>{(r) => <DisposalPage disposal={r} />}</QueryState>;
}

function DisposalPage({ disposal }: { disposal: Disposal }) {
  const { number, journalId } = disposal;
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(number), [setTitle, number]);
  const account = useAccountLabel();
  const seesLedger = useSeesLedger();
  return (
    <>
      <RecordHeader kind="disposals" record={disposal} description={msg("asset.disposal")} />
      <div className="space-y-6">
        <PostingAlert record={posting(disposal)} />
        <Card>
          <CardBody>
            <Facts
              items={[
                {
                  label: msg("asset.one"),
                  value: <AssetLink id={disposal.assetId} number={disposal.assetNumber} />,
                },
                { label: msg("ledger.journal.date"), value: formatDate(disposal.disposalDate) },
                { label: msg("asset.proceeds"), value: formatMoney(disposal.proceeds) },
                {
                  label: msg("asset.receivedInto"),
                  value: disposal.proceedsAccountCode && account(disposal.proceedsAccountCode),
                },
                {
                  label: msg("asset.gainOrLoss"),
                  value: disposal.gainOrLoss !== null && gainText(disposal.gainOrLoss),
                },
                { label: msg("approval.reason"), value: disposal.reason },
                {
                  label: msg("ledger.journal.one"),
                  value: seesLedger && journalId && <JournalLink id={journalId} />,
                },
                ...approvalFacts({ ...disposal, createdBy: disposal.changedBy }),
              ]}
            />
          </CardBody>
        </Card>
      </div>
    </>
  );
}
