"use client";

import { useQuery } from "@tanstack/react-query";
import { ChevronDown } from "lucide-react";
import { useEffect, useState } from "react";
import { approvalFacts } from "@/components/approval-actions";
import { posting } from "@/components/journal-records";
import { JournalLink } from "@/components/ledger/links";
import { PostingAlert } from "@/components/posting";
import { QueryState } from "@/components/query-state";
import { Button, Card, CardBody, Facts, Menu, MenuItem, MenuSeparator, Tabs } from "@/components/ui";
import { useCan, useScreenTab } from "@/components/workspace/workspace";
import { type AdjustmentKind, type Asset, assetsApi } from "@/lib/api/fa/assets";
import { formatDate, formatMoney, formatMonth } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { CorrectDialog, DetailsDialog, MoveDialog } from "./asset-dialogs";
import { Changes, Locations, Schedule } from "./asset-history";
import { AdjustDialog, allAdjustmentKinds, DisposeDialog } from "./change-dialogs";
import {
  AssetBadge,
  inUse,
  methodText,
  RecordHeader,
  useAccountLabel,
  useCategories,
  useSeesLedger,
} from "./shared";

export default function AssetScreen() {
  const id = useScreenTab().params.id ?? "";
  const asset = useQuery({ queryKey: ["fa", "asset", id], queryFn: () => assetsApi.asset(id) });
  return <QueryState query={asset}>{(a) => <AssetPage asset={a} />}</QueryState>;
}

type Doing = "details" | "terms" | "move" | "dispose" | AdjustmentKind;

function AssetPage({ asset }: { asset: Asset }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(asset.name), [setTitle, asset.name]);
  const [doing, setDoing] = useState<Doing | null>(null);
  const { data: categories = [] } = useCategories();
  const account = useAccountLabel();
  const seesLedger = useSeesLedger();
  const canEdit = useCan("fa.assets.edit");
  const canMove = useCan("fa.assets.transfer");
  const canAdjust = useCan("fa.adjustments.edit");
  const canDispose = useCan("fa.disposals.edit");
  const close = () => setDoing(null);
  const used = inUse(asset);
  const canChange = !asset.disposedOn && (canMove || (used && (canAdjust || canDispose)));

  return (
    <>
      <RecordHeader
        kind="assets"
        record={asset}
        title={asset.name}
        description={asset.number}
        badge={<AssetBadge asset={asset} />}
        actions={
          <>
            {canEdit && !asset.journalId && (
              <Button variant="secondary" onClick={() => setDoing("terms")}>
                {msg("asset.correct")}
              </Button>
            )}
            {canEdit && !asset.disposedOn && (
              <Button variant="secondary" onClick={() => setDoing("details")}>
                {msg("common.edit")}
              </Button>
            )}
            {canChange && (
              <Menu
                trigger={
                  <Button variant="secondary">
                    {msg("asset.more")}
                    <ChevronDown aria-hidden />
                  </Button>
                }
              >
                {canMove && <MenuItem onSelect={() => setDoing("move")}>{msg("asset.move")}</MenuItem>}
                {used &&
                  canAdjust &&
                  allAdjustmentKinds.map((k) => (
                    <MenuItem key={k} onSelect={() => setDoing(k)}>
                      {msg(`asset.kind.${k}`)}
                    </MenuItem>
                  ))}
                {used && canDispose && (
                  <>
                    <MenuSeparator />
                    <MenuItem danger onSelect={() => setDoing("dispose")}>
                      {msg("asset.dispose")}
                    </MenuItem>
                  </>
                )}
              </Menu>
            )}
          </>
        }
      />
      <div className="space-y-6">
        <PostingAlert record={posting(asset)} />
        <Card>
          <CardBody>
            <Facts
              items={[
                { label: msg("asset.cost"), value: formatMoney(asset.cost) },
                { label: msg("asset.accumulated"), value: formatMoney(asset.accumulatedDepreciation) },
                { label: msg("asset.bookValue"), value: formatMoney(asset.netBookValue) },
                {
                  label: msg("asset.residual"),
                  value: asset.residualValue > 0 && formatMoney(asset.residualValue),
                },
                {
                  label: msg("asset.category"),
                  value: categories.find((c) => c.code === asset.categoryCode)?.name ?? asset.categoryCode,
                },
                { label: msg("asset.method"), value: methodText(asset) },
                { label: msg("asset.start"), value: formatMonth(asset.depreciationStartMonth) },
                {
                  label: msg("asset.depreciatedTo"),
                  value: asset.depreciatedToMonth && formatMonth(asset.depreciatedToMonth),
                },
                { label: msg("asset.location"), value: asset.location },
                { label: msg("asset.serial"), value: asset.serialNumber },
                { label: msg("asset.acquired"), value: formatDate(asset.acquisitionDate) },
                { label: msg("asset.funding"), value: account(asset.fundingAccountCode) },
                { label: msg("asset.disposedOn"), value: asset.disposedOn && formatDate(asset.disposedOn) },
                {
                  label: msg("ledger.journal.one"),
                  value: seesLedger && asset.journalId && <JournalLink id={asset.journalId} />,
                },
                ...approvalFacts({ ...asset, createdBy: asset.changedBy }),
                { label: msg("asset.description"), value: asset.description, wide: true },
              ]}
            />
          </CardBody>
        </Card>
        <Tabs
          tabs={[
            ...(asset.disposedOn
              ? []
              : [{ id: "schedule", label: msg("asset.schedule"), content: <Schedule id={asset.id} /> }]),
            { id: "changes", label: msg("asset.changes"), content: <Changes id={asset.id} /> },
            { id: "locations", label: msg("asset.locations"), content: <Locations id={asset.id} /> },
          ]}
        />
      </div>
      {doing === "details" && <DetailsDialog asset={asset} onClose={close} />}
      {doing === "terms" && <CorrectDialog asset={asset} onClose={close} />}
      {doing === "move" && <MoveDialog asset={asset} onClose={close} />}
      {doing === "dispose" && <DisposeDialog asset={asset} onClose={close} />}
      {allAdjustmentKinds.map(
        (k) => doing === k && <AdjustDialog key={k} asset={asset} kind={k} onClose={close} />,
      )}
    </>
  );
}
