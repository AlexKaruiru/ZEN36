"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { QueryState } from "@/components/query-state";
import { TemporaryPassword, useRoles } from "@/components/settings/iam";
import { Alert, Checkbox, Field, Input, toast } from "@/components/ui";
import { type User, usersApi } from "@/lib/api/settings/users";
import { msg } from "@/lib/i18n/msg";

/** Adds a user, or changes the roles of one. Either waits for a second person. */
export function UserDialog({
  user,
  onClose,
  onSaved,
}: {
  user?: User;
  onClose: () => void;
  onSaved?: (user: User) => void;
}) {
  const roles = useRoles();
  const [form, setForm] = useState({ displayName: "", userName: "", email: "", password: "" });
  const [codes, setCodes] = useState<string[]>(
    () => (user?.status === "Pending" ? user.proposedRoles : user?.roles) ?? [],
  );
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={user ? msg("user.rolesOf", { name: user.displayName }) : msg("user.new")}
      description={msg(user ? "user.rolesHint" : "user.newHint")}
      submitLabel={msg(user ? "user.saveRoles" : "user.save")}
      disabled={codes.length === 0}
      action={() =>
        user
          ? usersApi.setRoles(user.id, codes)
          : usersApi.create({
              displayName: form.displayName.trim(),
              userName: form.userName.trim(),
              email: form.email.trim(),
              roleCodes: codes,
              initialPassword: form.password,
            })
      }
      refresh={[["iam"]]}
      onDone={(saved) => {
        toast.success(
          saved.status === "Pending"
            ? msg("doc.sentForApproval", { number: saved.displayName })
            : msg("party.saved", { name: saved.displayName }),
        );
        onSaved?.(saved);
      }}
    >
      {!user && (
        <>
          <Field label={msg("user.fullName")} required>
            <Input
              value={form.displayName}
              maxLength={100}
              autoComplete="off"
              onChange={(e) => set({ displayName: e.target.value })}
            />
          </Field>
          <div className="grid gap-4 sm:grid-cols-2">
            <Field label={msg("user.userName")} required hint={msg("user.userNameHint")}>
              <Input
                value={form.userName}
                minLength={3}
                maxLength={50}
                pattern="[A-Za-z0-9._\-]+"
                title={msg("user.userNameHint")}
                autoCapitalize="none"
                autoComplete="off"
                onChange={(e) => set({ userName: e.target.value.toLowerCase() })}
              />
            </Field>
            <Field label={msg("user.email")} required>
              <Input
                type="email"
                value={form.email}
                maxLength={254}
                autoComplete="off"
                onChange={(e) => set({ email: e.target.value })}
              />
            </Field>
          </div>
        </>
      )}
      <fieldset>
        <legend className="mb-2 font-medium text-sm">{msg("menu.core.roles")}</legend>
        <QueryState query={roles}>
          {(all) => {
            const usable = all.filter((r) => r.activatedAt); // others are not approved yet
            if (usable.length === 0) return <Alert>{msg("user.noRoles")}</Alert>;
            return (
              <div className="grid max-h-60 gap-2 overflow-y-auto rounded-md border border-line p-3 sm:grid-cols-2">
                {usable.map((r) => (
                  <Checkbox
                    key={r.id}
                    label={r.name}
                    checked={codes.includes(r.code)}
                    onCheckedChange={(on) =>
                      setCodes((c) => (on === true ? [...c, r.code] : c.filter((x) => x !== r.code)))
                    }
                  />
                ))}
              </div>
            );
          }}
        </QueryState>
      </fieldset>
      {!user && <TemporaryPassword value={form.password} onChange={(password) => set({ password })} />}
    </ActionDialog>
  );
}
