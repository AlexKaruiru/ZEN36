"use client";

import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  Button,
  Card,
  CardBody,
  CopyButton,
  type Fact,
  Facts,
  PageHeader,
  Section,
  Tabs,
} from "@/components/ui";
import { useCan, useScreenTab } from "@/components/workspace/workspace";
import { saveBlob } from "@/lib/api/client";
import { type Client, clientsApi } from "@/lib/api/clients/clients";
import { formatDate, formatDateTime } from "@/lib/format";
import { type MessageId, msg } from "@/lib/i18n/msg";
import { ClientForm } from "./form";
import { missingText, StageBadge, type StepId, steps, valueText } from "./shared";

export default function ClientScreen() {
  const id = useScreenTab().params.id ?? "";
  const client = useQuery({ queryKey: ["clients", id], queryFn: () => clientsApi.one(id) });
  return <QueryState query={client}>{(c) => <ClientPage client={c} />}</QueryState>;
}

function ClientPage({ client }: { client: Client }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(client.name), [setTitle, client.name]);
  const queries = useQueryClient();
  const canManage = useCan("clients.setups.manage");
  const [editing, setEditing] = useState(false);

  if (editing) {
    return (
      <>
        <PageHeader title={msg("party.edit", { name: client.name })} />
        <ClientForm
          client={client}
          onCancel={() => setEditing(false)}
          onSaved={(saved) => {
            queries.setQueryData(["clients", saved.id], saved);
            queries.invalidateQueries({ queryKey: ["clients"] });
            setEditing(false);
          }}
        />
      </>
    );
  }
  return (
    <>
      <PageHeader
        title={
          <span className="flex flex-wrap items-center gap-3">
            {client.name}
            <StageBadge stage={client.stage} />
          </span>
        }
        description={client.code}
        actions={canManage && <Button onClick={() => setEditing(true)}>{msg("common.edit")}</Button>}
      />
      {client.missing.length > 0 && (
        <Alert tone="warning" title={msg("client.missing")} className="mb-5">
          {client.missing.map(missingText).join(", ")}
        </Alert>
      )}
      <Tabs
        tabs={[
          { id: "setup", label: msg("client.one"), content: <Setup client={client} /> },
          { id: "settings", label: msg("client.settings"), content: <SettingsFile client={client} /> },
          { id: "history", label: msg("client.history"), content: <History client={client} /> },
        ]}
      />
    </>
  );
}

function Setup({ client: { setup } }: { client: Client }) {
  const facts = (step: StepId): Fact[] =>
    steps[step].map((field) => {
      const value = setup[field];
      const text = Array.isArray(value) ? value.join(", ") : value == null ? null : String(value);
      return {
        label: msg(`client.f.${field}`),
        value: field === "goLive" && text ? formatDate(text) : valueText(field, text),
      };
    });
  return (
    <div className="space-y-6">
      {(Object.keys(steps) as StepId[]).map((step) => (
        <Section key={step} title={msg(`client.step.${step}`)}>
          <Card>
            <CardBody>
              <Facts items={facts(step)} />
            </CardBody>
          </Card>
        </Section>
      ))}
    </div>
  );
}

function SettingsFile({ client }: { client: Client }) {
  const complete = client.missing.length === 0;
  const file = useQuery({
    queryKey: ["clients", client.id, "settings", client.version],
    queryFn: () => clientsApi.settings(client.id),
    enabled: complete,
  });
  if (!complete) return <Alert>{msg("client.settingsLater")}</Alert>;
  return (
    <QueryState query={file}>
      {(f) => (
        <div className="space-y-6">
          <Section
            title={f.fileName}
            description={msg("client.settingsHint", { file: f.fileName })}
            actions={
              <>
                <CopyButton text={f.content} />
                <Button variant="secondary" onClick={() => saveBlob(new Blob([f.content]), f.fileName)}>
                  {msg("common.download")}
                </Button>
              </>
            }
          >
            <pre className="max-h-96 overflow-auto rounded-md bg-subtle p-4 text-xs">{f.content}</pre>
          </Section>
          <Section title={msg("client.todo")}>
            <ol className="list-decimal space-y-1.5 pl-6 text-sm">
              {f.toDo.map((t) => (
                <li key={t}>{msg(`client.todo.${t}` as MessageId)}</li>
              ))}
            </ol>
          </Section>
        </div>
      )}
    </QueryState>
  );
}

const fieldName = (field: string) =>
  field === "name" || field === "stage" ? msg(`client.${field}`) : msg(`client.f.${field}` as MessageId);

function History({ client }: { client: Client }) {
  return (
    <ol className="space-y-3">
      {client.versions.map((v) => (
        <li key={v.number}>
          <Card>
            <CardBody className="space-y-2 text-sm">
              <p className="flex flex-wrap justify-between gap-2">
                <strong className="font-medium">{msg("client.version", { number: v.number })}</strong>
                <span className="text-muted">
                  {formatDateTime(v.savedAt)}, {v.savedBy}
                </span>
              </p>
              {v.note && <p>{v.note}</p>}
              <ul className="space-y-1 text-muted">
                {v.changes.map((c) => (
                  <li key={c.field}>
                    {msg("client.change", {
                      field: fieldName(c.field),
                      from: valueText(c.field, c.from),
                      to: valueText(c.field, c.to),
                    })}
                  </li>
                ))}
                {v.changes.length === 0 && (
                  <li>{msg(v.number === 1 ? "client.first" : "client.sameAsBefore")}</li>
                )}
              </ul>
            </CardBody>
          </Card>
        </li>
      ))}
    </ol>
  );
}
