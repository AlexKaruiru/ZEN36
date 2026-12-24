"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { Field, Input, Textarea, toast } from "@/components/ui";
import { type Asset, assetsApi } from "@/lib/api/fa/assets";
import { today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { refresh } from "./shared";
import { blankTerms, TermsFields, termsComplete, toTerms } from "./terms";

interface AssetDialogProps {
  asset: Asset;
  onClose: () => void;
}

/** What it is called. No approval: its value does not change. */
export function DetailsDialog({ asset, onClose }: AssetDialogProps) {
  const [name, setName] = useState(asset.name);
  const [serial, setSerial] = useState(asset.serialNumber ?? "");
  const [description, setDescription] = useState(asset.description ?? "");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("party.edit", { name: asset.name })}
      submitLabel={msg("asset.saveDetails")}
      action={() =>
        assetsApi.updateAsset(asset.id, {
          name: name.trim(),
          serialNumber: serial.trim() || null,
          description: description.trim() || null,
          location: asset.location, // moving it is its own action, with a date and a reason
        })
      }
      refresh={refresh}
      onDone={(saved) => toast.success(msg("party.saved", { name: saved.name }))}
    >
      <Field label={msg("ledger.col.name")} required>
        <Input value={name} maxLength={200} onChange={(e) => setName(e.target.value)} />
      </Field>
      <Field label={msg("asset.serial")}>
        <Input value={serial} maxLength={100} onChange={(e) => setSerial(e.target.value)} />
      </Field>
      <Field label={msg("asset.description")}>
        <Textarea value={description} maxLength={500} onChange={(e) => setDescription(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}

/** Cost and dates, until it is posted. */
export function CorrectDialog({ asset, onClose }: AssetDialogProps) {
  const [terms, setTerms] = useState(() => blankTerms(asset));
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("asset.correctOne", { name: asset.name })}
      description={msg("approval.changeHint")}
      submitLabel={msg("asset.saveCorrection")}
      disabled={!termsComplete(terms)}
      action={() => assetsApi.correctAsset(asset.id, toTerms(terms))}
      refresh={refresh}
      onDone={(saved) => toast.success(msg("party.saved", { name: saved.name }))}
    >
      <TermsFields value={terms} onChange={(patch) => setTerms((t) => ({ ...t, ...patch }))} />
    </ActionDialog>
  );
}

export function MoveDialog({ asset, onClose }: AssetDialogProps) {
  const [to, setTo] = useState("");
  const [date, setDate] = useState(() => today());
  const [reason, setReason] = useState("");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("asset.moveOne", { name: asset.name })}
      description={asset.location && msg("asset.isAt", { location: asset.location })}
      submitLabel={msg("asset.move")}
      action={() =>
        assetsApi.transfer(asset.id, { date, toLocation: to.trim(), reason: reason.trim() || null })
      }
      refresh={[["fa"]]}
      onDone={() => toast.success(msg("asset.moved", { name: asset.name, location: to.trim() }))}
    >
      <Field label={msg("asset.to")} required>
        <Input value={to} maxLength={100} onChange={(e) => setTo(e.target.value)} />
      </Field>
      <Field label={msg("ledger.journal.date")} required>
        <Input type="date" value={date} onChange={(e) => setDate(e.target.value)} />
      </Field>
      <Field label={msg("approval.reason")}>
        <Input value={reason} maxLength={200} onChange={(e) => setReason(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}
