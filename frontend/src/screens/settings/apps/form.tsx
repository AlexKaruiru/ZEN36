"use client";

import { useState } from "react";
import { ProblemMessage } from "@/components/problem-message";
import { useRoles } from "@/components/settings/iam";
import { Button, Card, CardBody, CardFooter, Field, Input, Select, Textarea, toast } from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useScreenTab } from "@/components/workspace/workspace";
import { appsApi, type ConnectedApp } from "@/lib/api/settings/apps";
import { msg } from "@/lib/i18n/msg";
import { everything } from "@/lib/permissions";

interface AppFormProps {
  /** Leave out for a new one. */
  app?: ConnectedApp;
  onSaved: (app: ConnectedApp) => void;
  onCancel?: () => void;
}

export function AppForm({ app, onSaved, onCancel }: AppFormProps) {
  const roles = useRoles(!app);
  const [code, setCode] = useState("");
  const [roleCode, setRoleCode] = useState("");
  const [name, setName] = useState(app?.name ?? "");
  const [contact, setContact] = useState(app?.contact ?? "");
  const [limit, setLimit] = useState(String(app?.requestsPerMinute ?? 60));
  const [addresses, setAddresses] = useState(app?.allowedAddresses.join("\n") ?? "");
  const { busy, problem, run } = useSubmit();
  const { setUnsaved } = useScreenTab();

  const save = run(async () => {
    const details = {
      name: name.trim(),
      contact: contact.trim() || null,
      requestsPerMinute: Number(limit),
      allowedAddresses: addresses.split(/[\s,]+/).filter(Boolean),
    };
    const saved = app
      ? await appsApi.change(app.id, details)
      : await appsApi.create({ ...details, code: code.trim(), roleCode });
    toast.success(
      !app && saved.status === "Pending"
        ? msg("doc.sentForApproval", { number: saved.name })
        : msg("party.saved", { name: saved.name }),
    );
    setUnsaved(false);
    onSaved(saved);
  });

  return (
    <form onSubmit={save}>
      <Card>
        <CardBody className="grid gap-4 sm:grid-cols-2">
          <Field label={msg("app.name")} required hint={msg("app.nameHint")}>
            <Input value={name} maxLength={100} onChange={(e) => setName(e.target.value)} />
          </Field>
          {!app && (
            <>
              <Field label={msg("ledger.col.code")} required hint={msg("app.codeHint")}>
                <Input
                  value={code}
                  minLength={2}
                  maxLength={30}
                  pattern="[A-Z0-9_\-]+"
                  title={msg("app.codeHint")}
                  onChange={(e) => setCode(e.target.value.toUpperCase())}
                />
              </Field>
              <Field label={msg("app.role")} required hint={msg("app.roleHint")}>
                <Select value={roleCode} onChange={(e) => setRoleCode(e.target.value)}>
                  <option value="" />
                  {roles.data
                    ?.filter((r) => r.activatedAt && !r.permissions.includes(everything))
                    .map((r) => (
                      <option key={r.code} value={r.code}>
                        {r.name}
                      </option>
                    ))}
                </Select>
              </Field>
            </>
          )}
          <Field label={msg("app.contact")} hint={msg("app.contactHint")}>
            <Input value={contact} maxLength={200} onChange={(e) => setContact(e.target.value)} />
          </Field>
          <Field label={msg("app.limit")} required>
            <Input
              type="number"
              min={1}
              max={6000}
              className="max-w-32"
              value={limit}
              onChange={(e) => setLimit(e.target.value)}
            />
          </Field>
          <Field label={msg("app.addresses")} hint={msg("app.addressesHint")}>
            <Textarea rows={3} value={addresses} onChange={(e) => setAddresses(e.target.value)} />
          </Field>
          <div className="empty:hidden sm:col-span-2">
            <ProblemMessage problem={problem} />
          </div>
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
          <Button type="submit" loading={busy}>
            {msg(app ? "common.save" : "app.send")}
          </Button>
        </CardFooter>
      </Card>
    </form>
  );
}
