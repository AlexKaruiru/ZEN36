"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect } from "react";
import { ApprovalActions, approvalFacts } from "@/components/approval-actions";
import { PostAgain, PostingAlert, PostingBadge } from "@/components/posting";
import { QueryState } from "@/components/query-state";
import {
  Card,
  CardBody,
  type Column,
  DataTable,
  Facts,
  PageHeader,
  Section,
  TextLink,
} from "@/components/ui";
import { ScreenLink, useScreenTab } from "@/components/workspace/workspace";
import { type LandedCost, purchasingApi } from "@/lib/api/procurement/purchasing";
import { formatDate, formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { LandedItems } from "./landed-items";
import { paths } from "./shared";

const refresh = [["proc"], ["inv"], ["ledger"]];

const costColumns: Column<LandedCost["costs"][number]>[] = [
  { accessorKey: "description", header: msg("landed.cost"), meta: { primary: true } },
  { id: "basis", accessorFn: (c) => msg(`landed.basis.${c.basis}`), header: msg("landed.sharedBy") },
  { id: "item", accessorFn: (c) => c.itemCode ?? msg("landed.allItems"), header: msg("landed.onlyFor") },
  {
    accessorKey: "amount",
    header: msg("doc.amount"),
    meta: { numeric: true },
    cell: ({ row }) => formatMoney(row.original.amount),
  },
];

export default function LandedCostScreen() {
  const id = useScreenTab().params.id ?? "";
  const found = useQuery({
    queryKey: ["proc", "landed-cost", id],
    queryFn: () => purchasingApi.landedCost(id),
  });
  return <QueryState query={found}>{(c) => <LandedCostPage landed={c} />}</QueryState>;
}

function LandedCostPage({ landed }: { landed: LandedCost }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(landed.number), [setTitle, landed.number]);
  return (
    <>
      <PageHeader
        title={
          <span className="flex items-center gap-3">
            {landed.number}
            <PostingBadge record={landed} done={msg("landed.done")} />
          </span>
        }
        description={landed.notes}
        actions={
          <>
            <ApprovalActions
              name={landed.number}
              record={landed}
              permission="proc.receipts.approve"
              effect={msg("landed.approveEffect")}
              approve={(remarks) => purchasingApi.decideLandedCost(landed.id, "approve", remarks)}
              reject={(remarks) => purchasingApi.decideLandedCost(landed.id, "reject", remarks)}
              refresh={refresh}
            />
            <PostAgain
              record={landed}
              permission="proc.receipts.approve"
              post={() => purchasingApi.postLandedCost(landed.id)}
              refresh={refresh}
            />
          </>
        }
      />
      <div className="space-y-6">
        <PostingAlert record={landed} />
        <Card>
          <CardBody>
            <Facts
              items={[
                { label: msg("ledger.journal.date"), value: formatDate(landed.date) },
                { label: msg("ledger.journal.reference"), value: landed.reference },
                { label: msg("stock.warehouse"), value: landed.warehouseCode },
                {
                  label: msg("menu.proc.goods_receipts"),
                  value: (
                    <span className="flex flex-wrap gap-x-3">
                      {landed.receipts.map((r) => (
                        <TextLink key={r.receiptId} asChild>
                          <ScreenLink href={`${paths.receipts}/${r.receiptId}`}>{r.receiptNumber}</ScreenLink>
                        </TextLink>
                      ))}
                    </span>
                  ),
                },
                { label: msg("ledger.col.total"), value: formatMoney(landed.total) },
                {
                  label: msg("landed.inStock"),
                  value: landed.inStock !== null && formatMoney(landed.inStock),
                },
                {
                  label: msg("landed.gone"),
                  value: landed.inStock !== null && formatMoney(landed.total - landed.inStock),
                },
                { label: msg("grn.stockDocument"), value: landed.stockDocumentNumber },
                ...approvalFacts(landed),
              ]}
            />
          </CardBody>
        </Card>
        <Section title={msg("landed.costs")}>
          <DataTable
            label={msg("landed.costs")}
            columns={costColumns}
            rows={landed.costs}
            rowId={(c) => String(landed.costs.indexOf(c))}
            searchable={false}
            pageSize={100}
          />
        </Section>
        <Section title={msg("landed.items")}>
          <LandedItems items={landed.items} />
        </Section>
      </div>
    </>
  );
}
