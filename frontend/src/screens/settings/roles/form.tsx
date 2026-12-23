"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { ProblemMessage } from "@/components/problem-message";
import { QueryState } from "@/components/query-state";
import { PermissionPicker } from "@/components/settings/permission-picker";
import { Alert, Button, Card, CardBody, CardFooter, Field, Input, Switch, toast } from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useScreenTab } from "@/components/workspace/workspace";
import { type Role, rolesApi } from "@/lib/api/settings/users";
import { msg } from "@/lib/i18n/msg";
import { everything } from "@/lib/permissions";

interface RoleFormProps {
  /** Leave out for a new one. */
  role?: Role;
  onSaved: (role: Role) => void;
  onCancel?: () => void;
}

export function RoleForm(props: RoleFormProps) {
  const permissions = useQuery({ queryKey: ["iam", "permissions"], queryFn: rolesApi.permissions });
  return (
    <QueryState query={permissions}>
      {(all) => <Form {...props} available={all.map((p) => p.permission)} />}
    </QueryState>
  );
}

function Form({ role, onSaved, onCancel, available }: RoleFormProps & { available: string[] }) {
  const had = (role?.status === "Pending" ? role.proposedPermissions : role?.permissions) ?? [];
  // Of a module the client no longer has: the backend refuses them, so they go.
  const gone = had.filter((p) => p !== everything && !available.includes(p));
  const [code, setCode] = useState("");
  const [name, setName] = useState("");
  const [all, setAll] = useState(had.includes(everything));
  const [chosen, setChosen] = useState<Set<string>>(() => new Set(had.filter((p) => available.includes(p))));
  const { busy, problem, run } = useSubmit();
  const { setUnsaved } = useScreenTab();
  const save = run(async () => {
    const permissions = all ? [everything] : [...chosen];
    const saved = role
      ? await rolesApi.setPermissions(role.id, permissions)
      : await rolesApi.create({ code: code.trim(), name: name.trim(), permissions });
    toast.success(
      saved.status === "Pending"
        ? msg("doc.sentForApproval", { number: saved.name })
        : msg("party.saved", { name: saved.name }),
    );
    setUnsaved(false);
    onSaved(saved);
  });
  return (
    <form onSubmit={save}>
      <Card>
        <CardBody className="space-y-6">
          {!role && (
            <div className="grid gap-4 sm:grid-cols-[1fr_16rem]">
              <Field label={msg("ledger.col.name")} required>
                <Input value={name} maxLength={100} onChange={(e) => setName(e.target.value)} />
              </Field>
              <Field label={msg("ledger.col.code")} required hint={msg("role.codeHint")}>
                <Input
                  value={code}
                  minLength={2}
                  maxLength={30}
                  pattern="[A-Z0-9_\-]+"
                  title={msg("role.codeHint")}
                  onChange={(e) => setCode(e.target.value.toUpperCase())}
                />
              </Field>
            </div>
          )}
          {gone.length > 0 && <Alert>{msg("role.gone", { count: gone.length })}</Alert>}
          <div className="space-y-4">
            <div>
              <h2 className="mb-1 font-semibold">{msg("role.may")}</h2>
              <p className="text-muted text-sm">{msg("role.mayHint")}</p>
            </div>
            <Switch
              label={msg("role.everythingHint")}
              checked={all}
              onCheckedChange={(on) => {
                setAll(on);
                setUnsaved(true);
              }}
            />
            {!all && (
              <PermissionPicker
                available={available}
                chosen={chosen}
                onChange={(next) => {
                  setChosen(next);
                  setUnsaved(true);
                }}
              />
            )}
          </div>
          <ProblemMessage problem={problem} />
        </CardBody>
        <CardFooter>
          {onCancel && (
            <Button
              variant="secondary"
              onClick={() => {
                setUnsaved(false);
                onCancel();
              }}
            >
              {msg("common.cancel")}
            </Button>
          )}
          <Button type="submit" loading={busy} disabled={!all && chosen.size === 0}>
            {msg("role.save")}
          </Button>
        </CardFooter>
      </Card>
    </form>
  );
}
