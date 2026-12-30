"use client";

import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { ProblemMessage } from "@/components/problem-message";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  Badge,
  Button,
  Card,
  CardBody,
  type Column,
  CopyButton,
  DataTable,
  Dialog,
  EmptyState,
  Facts,
  PageHeader,
  Section,
} from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useCan, useScreenTab } from "@/components/workspace/workspace";
import { toProblem } from "@/lib/api/problem";
import { appsApi, type ConnectedApp } from "@/lib/api/settings/apps";
import { type Delivery, type DeliveryStatus, hooksApi, type ImportHook } from "@/lib/api/settings/hooks";
import { formatDateTime } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { importKinds } from "@/screens/import/kinds";
import { HookForm, Problems } from "./hook-form";

const tones: Record<DeliveryStatus, "neutral" | "success" | "danger" | "warning"> = {
  Received: "warning",
  Saved: "success",
  Refused: "danger",
  Dismissed: "neutral",
};

export default function HookScreen() {
  const { id = "", hookId = "" } = useScreenTab().params;
  const page = useQuery({
    queryKey: ["iam", "apps", id, "hooks", hookId],
    queryFn: async () => {
      const [app, hooks] = await Promise.all([appsApi.one(id), hooksApi.list(id)]);
      return { app, hook: hooks.find((h) => h.id === hookId) };
    },
  });
  return (
    <QueryState query={page}>
      {({ app, hook }) =>
        hook ? <HookPage app={app} hook={hook} /> : <EmptyState title={msg("hook.gone")} />
      }
    </QueryState>
  );
}

function HookPage({ app, hook }: { app: ConnectedApp; hook: ImportHook }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(hook.name), [setTitle, hook.name]);
  const queries = useQueryClient();
  const canManage = useCan("core.apps.manage");
  const [editing, setEditing] = useState(false);
  const kind = importKinds.find((k) => k.target === hook.target);
  const list = kind ? msg(kind.listTitle) : hook.target;

  if (editing) {
    return (
      <>
        <PageHeader title={msg("party.edit", { name: hook.name })} />
        <HookForm
          app={app}
          hook={hook}
          onCancel={() => setEditing(false)}
          onSaved={() => {
            queries.invalidateQueries({ queryKey: ["iam", "apps", app.id, "hooks"] });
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
            {hook.name}
            {!hook.isActive && <Badge tone="danger">{msg("app.off")}</Badge>}
          </span>
        }
        description={msg("hook.about", { app: app.name, list })}
        actions={
          canManage && (
            <Button variant="secondary" onClick={() => setEditing(true)}>
              {msg("common.edit")}
            </Button>
          )
        }
      />
      <div className="space-y-8">
        <Card>
          <CardBody className="space-y-4">
            <p className="text-sm">{msg("hook.sendHint")}</p>
            <div className="flex flex-wrap items-center gap-3">
              <code className="select-all break-all rounded-md bg-subtle px-3 py-2 text-sm">
                {hook.address}
              </code>
              <CopyButton text={hook.address} />
            </div>
            <Facts
              items={[
                { label: msg("hook.rowsAt"), value: hook.rowsAt ?? msg("hook.whole") },
                ...hook.fields.map((f) => {
                  const column = kind?.columns.find((c) => c.key === f.field);
                  return {
                    label: column ? msg(column.label) : f.field,
                    value:
                      f.from && f.value
                        ? msg("hook.fromOr", { from: f.from, value: f.value })
                        : (f.from ?? f.value),
                  };
                }),
              ]}
            />
          </CardBody>
        </Card>
        <Deliveries app={app} hook={hook} canManage={canManage} />
      </div>
    </>
  );
}

function Deliveries({ app, hook, canManage }: { app: ConnectedApp; hook: ImportHook; canManage: boolean }) {
  const [opened, setOpened] = useState<string | null>(null);
  const deliveries = useQuery({
    queryKey: ["iam", "apps", app.id, "hooks", hook.id, "deliveries"],
    queryFn: () => hooksApi.deliveries(app.id, hook.id),
  });
  const columns: Column<Delivery>[] = [
    {
      accessorKey: "receivedAt",
      header: msg("hook.received"),
      meta: { primary: true },
      cell: ({ row }) => formatDateTime(row.original.receivedAt),
    },
    {
      accessorKey: "status",
      header: msg("ledger.col.status"),
      cell: ({ row: { original: d } }) => (
        <Badge tone={tones[d.status]}>{msg(`hook.status.${d.status}`)}</Badge>
      ),
    },
    { accessorKey: "rows", header: msg("hook.records"), meta: { numeric: true } },
    {
      id: "problem",
      header: msg("import.problem"),
      accessorFn: (d) => d.problems[0]?.message ?? "",
    },
    { accessorKey: "handledBy", header: msg("hook.handledBy") },
  ];
  return (
    <Section title={msg("hook.deliveries")} description={msg("hook.deliveriesHint")}>
      <QueryState query={deliveries}>
        {(rows) => (
          <DataTable
            label={msg("hook.deliveries")}
            columns={columns}
            rows={rows}
            rowId={(d) => d.id}
            onRowClick={(d) => setOpened(d.id)}
            searchable
            empty={<EmptyState title={msg("hook.noDeliveries")} />}
          />
        )}
      </QueryState>
      <DeliveryDialog
        app={app.id}
        hook={hook.id}
        delivery={deliveries.data?.find((d) => d.id === opened) ?? null}
        canManage={canManage}
        onClose={() => setOpened(null)}
      />
    </Section>
  );
}

interface DeliveryDialogProps {
  app: string;
  hook: string;
  delivery: Delivery | null;
  canManage: boolean;
  onClose: () => void;
}

/** What was sent and what is wrong with it. It stays open after another try, with the new answer. */
function DeliveryDialog({ app, hook, delivery, canManage, onClose }: DeliveryDialogProps) {
  const queries = useQueryClient();
  const waits = delivery?.status === "Refused" || delivery?.status === "Received";
  const detail = useQuery({
    queryKey: ["iam", "apps", app, "hooks", hook, "deliveries", delivery?.id],
    queryFn: () => hooksApi.delivery(app, hook, delivery?.id ?? ""),
    enabled: waits,
  });
  const { busy, problem, run } = useSubmit();
  const handle = (what: "retry" | "dismiss") =>
    run(async () => {
      if (!delivery) return;
      await hooksApi.handle(app, hook, delivery.id, what);
      // The records may show in any list or picker.
      await queries.invalidateQueries();
    });
  return (
    <Dialog
      open={delivery !== null}
      onOpenChange={(open) => !open && !busy && onClose()}
      title={delivery ? formatDateTime(delivery.receivedAt) : ""}
      description={delivery ? msg(`hook.explain.${delivery.status}`) : undefined}
    >
      {delivery && (
        <div className="space-y-4 pb-3">
          {delivery.problems.length > 0 && <Problems of={delivery.problems} />}
          {detail.isError && <Alert>{toProblem(detail.error).detail}</Alert>}
          {waits && detail.data?.body && (
            <pre className="max-h-64 overflow-auto whitespace-pre-wrap break-all rounded-md bg-subtle p-3 text-xs">
              {detail.data.body}
            </pre>
          )}
          <ProblemMessage problem={problem} />
          {canManage && waits && (
            <div className="flex flex-wrap justify-end gap-2">
              <Button variant="secondary" disabled={busy} onClick={handle("dismiss")}>
                {msg("hook.dismiss")}
              </Button>
              <Button loading={busy} disabled={!detail.data?.body} onClick={handle("retry")}>
                {msg("hook.retry")}
              </Button>
            </div>
          )}
        </div>
      )}
    </Dialog>
  );
}
