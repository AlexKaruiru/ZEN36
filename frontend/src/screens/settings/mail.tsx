"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { BlobView } from "@/components/documents/stored-file";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  Badge,
  Button,
  type Column,
  DataTable,
  Dialog,
  EmptyState,
  Facts,
  PageHeader,
  Tabs,
  toast,
} from "@/components/ui";
import { useCan } from "@/components/workspace/workspace";
import { type Mail, mailApi } from "@/lib/api/settings/mail";
import { formatDateTime } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

const tones = { Queued: "warning", Sent: "success", Failed: "danger" } as const;
/** The most the backend sends at once. */
const most = 500;

const columns: Column<Mail>[] = [
  {
    accessorKey: "createdAt",
    header: msg("event.when"),
    enableGlobalFilter: false,
    cell: ({ row }) => formatDateTime(row.original.createdAt),
  },
  { accessorKey: "subject", header: msg("mail.subject"), meta: { primary: true } },
  { accessorKey: "to", header: msg("mail.to") },
  { accessorKey: "createdBy", header: msg("mail.by") },
  {
    id: "status",
    accessorFn: (m) => msg(`mail.${m.status}`),
    header: msg("mail.status"),
    cell: ({ row: { original: m } }) => <Badge tone={tones[m.status]}>{msg(`mail.${m.status}`)}</Badge>,
  },
];

/** Every message that was sent, so that a failed one is seen and can go out again. */
export default function MailScreen() {
  const [shown, setShown] = useState<Mail | null>(null);
  const list = useQuery({
    queryKey: ["iam", "mail", {}],
    queryFn: () => mailApi.list({ take: most }),
    // Until they are out.
    refetchInterval: (q) => (q.state.data?.some((m) => m.status === "Queued") ? 5000 : false),
  });
  const seesAll = useCan("core.mail.view");
  return (
    <>
      <PageHeader
        title={msg("menu.core.mail")}
        description={msg(seesAll ? "mail.introAll" : "mail.introOwn")}
      />
      <QueryState query={list}>
        {(rows) => (
          <DataTable
            label={msg("menu.core.mail")}
            columns={columns}
            rows={rows}
            rowId={(m) => m.id}
            onRowClick={setShown}
            empty={<EmptyState title={msg("mail.none")} />}
          />
        )}
      </QueryState>
      {shown && <MailDialog mail={shown} onClose={() => setShown(null)} />}
    </>
  );
}

function MailDialog({ mail, onClose }: { mail: Mail; onClose: () => void }) {
  const [again, setAgain] = useState(false);
  const maySend = useCan("core.mail.send");
  if (again) {
    return (
      <ActionDialog
        open
        onClose={() => setAgain(false)}
        title={msg("mail.againTitle", { subject: mail.subject })}
        description={msg("mail.againBody", { to: mail.to })}
        submitLabel={msg("mail.again")}
        action={() => mailApi.retry(mail.id)}
        refresh={[["iam", "mail"]]}
        onDone={() => {
          toast.success(msg("mail.queued", { to: mail.to }));
          onClose();
        }}
      />
    );
  }
  return (
    <Dialog
      open
      onOpenChange={(open) => !open && onClose()}
      title={mail.subject}
      className="sm:max-w-5xl"
      footer={
        maySend &&
        mail.status === "Failed" && <Button onClick={() => setAgain(true)}>{msg("mail.again")}</Button>
      }
    >
      <div className="space-y-4">
        {mail.lastError && (
          <Alert tone="danger">
            {msg(mail.status === "Failed" ? "mail.failedWhy" : "mail.waitingWhy", { why: mail.lastError })}
          </Alert>
        )}
        <Facts
          items={[
            { label: msg("mail.to"), value: mail.to },
            { label: msg("mail.by"), value: mail.createdBy },
            { label: msg("mail.status"), value: msg(`mail.${mail.status}`) },
            { label: msg("mail.sentAt"), value: mail.sentAt && formatDateTime(mail.sentAt) },
          ]}
        />
        <Tabs
          defaultTab="body"
          tabs={[
            {
              id: "body",
              label: msg("mail.body"),
              content: <p className="whitespace-pre-wrap break-words">{mail.body}</p>,
            },
            ...(mail.fileName
              ? [
                  {
                    id: "file",
                    label: mail.fileName,
                    content: <SentFile id={mail.id} name={mail.fileName} />,
                  },
                ]
              : []),
          ]}
        />
      </div>
    </Dialog>
  );
}

function SentFile({ id, name }: { id: string; name: string }) {
  const type = "application/pdf";
  const file = useQuery({
    queryKey: ["mail-file", id], // never changes
    queryFn: async () => new Blob([await mailApi.file(id)], { type }),
    staleTime: Number.POSITIVE_INFINITY,
    gcTime: 0,
  });
  return <QueryState query={file}>{(blob) => <BlobView blob={blob} type={type} name={name} />}</QueryState>;
}
