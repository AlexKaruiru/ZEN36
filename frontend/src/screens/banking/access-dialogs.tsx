"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { ChoiceSelect } from "@/components/choice-select";
import { Alert, Dialog, Field, Input, OverlayClose, Textarea, toast } from "@/components/ui";
import {
  type AccessKind,
  type AccessRequest,
  bankingApi,
  type CoreUser,
  type SyncResult,
} from "@/lib/api/banking/banking";
import { msg } from "@/lib/i18n/msg";
import { orNull } from "@/lib/text";
import { refresh, toRoles, useChoices, useUsers } from "./shared";

/** Compares HR with core banking; what came of it shows in <SyncResultDialog>. */
export const SyncDialog = (props: { onClose: () => void; onDone: (result: SyncResult) => void }) => (
  <ActionDialog
    open
    title={msg("banking.sync")}
    description={msg("banking.sync.body")}
    submitLabel={msg("banking.sync.submit")}
    action={bankingApi.sync}
    refresh={refresh}
    {...props}
  />
);

/** What the comparison raised, and who could not be handled. */
export function SyncResultDialog({ result, onClose }: { result: SyncResult; onClose: () => void }) {
  const { raised, skipped, unknownStaff } = result;
  return (
    <Dialog
      open
      onOpenChange={onClose}
      title={msg(raised.length ? "banking.sync.raised" : "banking.sync.none", { count: raised.length })}
      footer={<OverlayClose>{msg("common.close")}</OverlayClose>}
    >
      <div className="space-y-4 pb-3 text-sm">
        {raised.length > 0 && (
          <ul className="space-y-1">
            {raised.map((r) => (
              <li key={r.number}>
                <span className="font-medium">{r.name}</span>: {msg(`banking.kind.${r.kind}`)} (
                {r.roles.join(", ")})
              </li>
            ))}
          </ul>
        )}
        {skipped.length > 0 && (
          <Alert tone="warning" title={msg("banking.sync.skipped")}>
            <ul className="space-y-1">
              {skipped.map((s) => (
                <li key={s.staffCode}>
                  {s.name}: {s.reason}
                </li>
              ))}
            </ul>
          </Alert>
        )}
        {unknownStaff.length > 0 && (
          <Alert tone="warning" title={msg("banking.sync.unknown")}>
            {unknownStaff.join(", ")}
          </Alert>
        )}
      </div>
    </Dialog>
  );
}

/** Asks for a new user, other roles, or switching a user off or on. Needs a second person, except switching off. */
export function AskDialog({
  kind,
  user,
  onClose,
  onSaved,
}: {
  kind: AccessKind;
  /** Whose access changes; left out for a new user. */
  user?: CoreUser;
  onClose: () => void;
  onSaved: (request: AccessRequest) => void;
}) {
  const { data: choices } = useChoices();
  const { data: users = [] } = useUsers();
  const [staff, setStaff] = useState(user?.staffCode ?? "");
  const [branch, setBranch] = useState(user?.coreBranchCode ?? "");
  const [roles, setRoles] = useState(user?.roles.join(", ") ?? "");
  const [note, setNote] = useState("");
  const without = choices?.staff.filter(
    (s) => s.isActive && !users.some((u) => u.staffCode === s.code.toUpperCase()),
  );
  const off = kind === "Disable";
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={user ? `${msg(`banking.kind.${kind}`)}: ${user.name}` : msg("banking.ask")}
      description={msg(off ? "banking.ask.offBody" : "banking.ask.body")}
      submitLabel={msg(off ? "banking.kind.Disable" : "banking.ask.submit")}
      danger={off}
      action={() =>
        bankingApi.raise({
          staffCode: staff,
          kind,
          coreBranchCode: off ? null : orNull(branch),
          roles: off || !roles.trim() ? null : toRoles(roles),
          note: orNull(note),
        })
      }
      refresh={refresh}
      onDone={(r) => {
        toast.success(msg("banking.asked", { number: r.number }));
        onSaved(r);
      }}
    >
      {!user && (
        <Field label={msg("banking.staff")} required hint={msg("banking.ask.staffHint")}>
          <ChoiceSelect
            options={without}
            placeholder={msg("person.pick")}
            value={staff}
            onChange={setStaff}
          />
        </Field>
      )}
      {!off && (
        <div className="grid gap-4 sm:grid-cols-2">
          <Field label={msg("banking.branch")} hint={msg("banking.ask.fromMaps")}>
            <Input value={branch} maxLength={20} onChange={(e) => setBranch(e.target.value)} />
          </Field>
          <RolesField value={roles} onChange={setRoles} hint={msg("banking.ask.rolesHint")} />
        </div>
      )}
      <Field label={msg("ledger.col.memo")}>
        <Textarea rows={2} maxLength={300} value={note} onChange={(e) => setNote(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}

export const RolesField = ({
  value,
  onChange,
  required,
  hint = msg("banking.rolesHint"),
}: {
  value: string;
  onChange: (text: string) => void;
  required?: boolean;
  hint?: string;
}) => (
  <Field label={msg("banking.roles")} required={required} hint={hint}>
    <Input value={value} maxLength={700} onChange={(e) => onChange(e.target.value)} />
  </Field>
);

/** Someone who has a user in core banking from before the link: recorded here only, nothing is sent. */
export function ExistingUserDialog({ onClose }: { onClose: () => void }) {
  const { data: choices } = useChoices();
  const { data: users = [] } = useUsers();
  const [form, setForm] = useState({ staff: "", userId: "", branch: "", roles: "" });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  const people = choices?.staff.filter((s) => !users.some((u) => u.staffCode === s.code.toUpperCase()));
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("banking.existing")}
      description={msg("banking.existing.body")}
      submitLabel={msg("banking.existing.submit")}
      action={() =>
        bankingApi.addUser({
          staffCode: form.staff,
          name: people?.find((p) => p.code === form.staff)?.name ?? form.staff,
          coreUserId: form.userId.trim(),
          coreBranchCode: form.branch.trim(),
          roles: toRoles(form.roles),
        })
      }
      refresh={refresh}
      onDone={(u) => toast.success(msg("party.saved", { name: u.name }))}
    >
      <Field label={msg("banking.staff")} required>
        <ChoiceSelect
          options={people}
          placeholder={msg("person.pick")}
          value={form.staff}
          onChange={(staff) => set({ staff })}
        />
      </Field>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={msg("banking.userId")} required>
          <Input value={form.userId} maxLength={50} onChange={(e) => set({ userId: e.target.value })} />
        </Field>
        <Field label={msg("banking.branch")} required>
          <Input value={form.branch} maxLength={20} onChange={(e) => set({ branch: e.target.value })} />
        </Field>
      </div>
      <RolesField required value={form.roles} onChange={(roles) => set({ roles })} />
    </ActionDialog>
  );
}
