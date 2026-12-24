"use client";

import { type QueryKey, useQuery } from "@tanstack/react-query";
import type { ReactNode } from "react";
import { ApprovalActions } from "@/components/approval-actions";
import { AccountCodeSelect, accountLabel } from "@/components/ledger/account-select";
import { isRefused, PostAgain, PostingBadge } from "@/components/posting";
import { Badge, Combobox, PageHeader, Select, TextLink, toast } from "@/components/ui";
import { ScreenLink, useCan } from "@/components/workspace/workspace";
import { type Asset, type AssetCategory, type AssetRecordKind, assetsApi } from "@/lib/api/fa/assets";
import type { ApprovalStatus } from "@/lib/api/types";
import { formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

export const paths = {
  assets: "/fa/assets",
  "depreciation-runs": "/fa/depreciation-runs",
  adjustments: "/fa/adjustments",
  disposals: "/fa/disposals",
  categories: "/fa/categories",
};
/** What is out of date after any change here. */
export const refresh: QueryKey[] = [["fa"], ["ledger"]];

/** The whole register, once for all screens: also for the names of assets in other lists. */
export const useAssets = () => useQuery({ queryKey: ["fa", "assets"], queryFn: assetsApi.assets });
export const useCategories = () =>
  useQuery({ queryKey: ["fa", "categories"], queryFn: assetsApi.categories });
const useAccounts = () => useQuery({ queryKey: ["fa", "accounts"], queryFn: assetsApi.accounts });

export function useAssetNames(): ReadonlyMap<string, string> {
  const { data = [] } = useAssets();
  return new Map(data.map((a) => [a.id, a.name]));
}

/** code -> "1500 Equipment". */
export function useAccountLabel() {
  const { data } = useAccounts();
  return (code: string) => accountLabel(data, code);
}

export function AssetAccountSelect(props: Omit<Parameters<typeof AccountCodeSelect>[0], "accounts">) {
  return <AccountCodeSelect accounts={useAccounts().data} {...props} />;
}

export const inUse = (a: Asset) => a.journalId !== null && a.disposedOn === null;

/** Only what is in use can change or be disposed of. `value` is the asset's id. */
export function AssetSelect({ value, onChange }: { value: string; onChange: (id: string) => void }) {
  const { data = [], isLoading } = useAssets();
  return (
    <Combobox
      options={data.filter(inUse).map((a) => ({ value: a.id, label: a.name, hint: a.number }))}
      placeholder={msg(isLoading ? "common.loading" : "asset.pick")}
      value={value}
      onChange={onChange}
    />
  );
}

export const methodText = (
  c: Pick<AssetCategory, "method" | "usefulLifeMonths" | "annualRatePercent">,
): string =>
  c.method === "StraightLine"
    ? msg("asset.method.straight", { months: formatNumber(c.usefulLifeMonths ?? 0) })
    : msg("asset.method.reducing", { rate: formatNumber(c.annualRatePercent ?? 0) });

interface AssetRecord {
  id: string;
  number: string;
  status: ApprovalStatus;
  journalId: string | null;
  postingError: string | null;
  changedBy: string | null;
}

/** For the shared posting pieces: here a record is posted once it has its journal. */
export const posting = <T extends Pick<AssetRecord, "journalId">>(record: T) => ({
  ...record,
  postedAt: record.journalId,
});

export function AssetBadge({ asset }: { asset: Asset }) {
  if (asset.disposedOn) return <Badge>{msg("asset.disposed")}</Badge>;
  return <PostingBadge record={posting(asset)} done={msg("asset.inUse")} />;
}

const permissions = {
  assets: "fa.assets.approve",
  "depreciation-runs": "fa.depreciation.approve",
  adjustments: "fa.adjustments.approve",
  disposals: "fa.disposals.approve",
} satisfies Record<AssetRecordKind, string>;

/** Number, status, and approve, reject or post again: the same for an asset, a run, an adjustment and a disposal. */
export function RecordHeader({
  kind,
  record,
  title = record.number,
  description,
  badge = <PostingBadge record={posting(record)} />,
  actions,
}: {
  kind: AssetRecordKind;
  record: AssetRecord;
  title?: string;
  description: ReactNode;
  badge?: ReactNode;
  /** What else can be done with it. */
  actions?: ReactNode;
}) {
  const permission = permissions[kind];
  return (
    <PageHeader
      title={
        <span className="flex items-center gap-3">
          {title}
          {badge}
        </span>
      }
      description={description}
      actions={
        <>
          {actions}
          <ApprovalActions
            name={record.number}
            record={{ status: record.status, createdBy: record.changedBy }}
            permission={permission}
            effect={msg(`asset.approve.${kind}`)}
            approve={(remarks) => assetsApi.decide(kind, record.id, "approve", remarks)}
            reject={(remarks) => assetsApi.decide(kind, record.id, "reject", remarks)}
            rejectEffect={kind === "assets" ? msg("asset.rejectBody") : undefined}
            refresh={refresh}
          />
          <PostAgain
            record={posting(record)}
            permission={permission}
            post={() => assetsApi.post(kind, record.id)}
            refresh={refresh}
          />
        </>
      }
    />
  );
}

export function AssetLink({ id, number }: { id: string; number: string }) {
  const name = useAssetNames().get(id);
  return (
    <TextLink asChild>
      <ScreenLink href={`${paths.assets}/${id}`}>{name ? `${name} (${number})` : number}</ScreenLink>
    </TextLink>
  );
}

export const useSeesLedger = () => useCan("fin.accounts.view");

/** After saving something new: waiting for approval, posted, or (said on its page) refused. */
export function toastSaved(record: { number: string; status: ApprovalStatus; journalId: string | null }) {
  if (record.status === "Pending") toast.success(msg("doc.sentForApproval", { number: record.number }));
  else if (record.journalId) toast.success(msg("doc.saved", { number: record.number }));
}

/** The filter above each list. */
export const views = {
  all: () => true,
  pending: (r: AssetRecord) => r.status === "Pending",
  refused: (r: AssetRecord) => isRefused(posting(r)),
};
export type View = keyof typeof views;

export function ViewSelect({ value, onChange }: { value: View; onChange: (view: View) => void }) {
  return (
    <Select aria-label={msg("common.show")} value={value} onChange={(e) => onChange(e.target.value as View)}>
      {(Object.keys(views) as View[]).map((v) => (
        <option key={v} value={v}>
          {msg(`asset.view.${v}`)}
        </option>
      ))}
    </Select>
  );
}
