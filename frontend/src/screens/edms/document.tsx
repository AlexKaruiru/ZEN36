"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { FileButtons } from "@/components/documents/stored-file";
import { EditDocumentDialog, useFolders } from "@/components/documents/upload-dialog";
import { QueryState } from "@/components/query-state";
import {
  Badge,
  Button,
  Card,
  CardBody,
  type Column,
  DataTable,
  EmptyState,
  Facts,
  Field,
  FileInput,
  Input,
  PageHeader,
  Section,
  Textarea,
  TextLink,
  toast,
} from "@/components/ui";
import { ScreenLink, useCan, useScreenTab } from "@/components/workspace/workspace";
import { type DocumentVersion, documentsApi, type StoredDocument } from "@/lib/api/edms/documents";
import { formatDate, formatDateTime, formatSize, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { orNull } from "@/lib/text";
import { DocumentBadges, isKept, recordPages } from "./shared";

const refresh = [["edms"]];
type Link = StoredDocument["links"][number];

export default function DocumentScreen() {
  const id = useScreenTab().params.id ?? "";
  const document = useQuery({
    queryKey: ["edms", "document", id],
    queryFn: () => documentsApi.document(id),
  });
  return <QueryState query={document}>{(d) => <DocumentPage document={d} />}</QueryState>;
}

function DocumentPage({ document: d }: { document: StoredDocument }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(d.title), [setTitle, d.title]);
  const { data: folders } = useFolders();
  const live = !d.archivedAt;
  const canUpload = useCan("edms.documents.upload") && live;
  const canManage = useCan("edms.documents.manage") && live;
  const canHold = useCan("edms.legal_hold") && live;
  const [doing, setDoing] = useState<"edit" | "version" | "keep" | "hold" | "archive" | null>(null);
  const [detaching, setDetaching] = useState<Link | null>(null);
  const close = () => setDoing(null);

  const versions: Column<DocumentVersion>[] = [
    { accessorKey: "fileName", header: msg("edms.file"), meta: { primary: true } },
    { accessorKey: "versionNo", header: msg("edms.version") },
    { id: "size", header: msg("edms.size"), cell: ({ row }) => formatSize(row.original.sizeBytes) },
    { accessorKey: "comment", header: msg("edms.comment") },
    { accessorKey: "createdBy", header: msg("edms.by") },
    {
      accessorKey: "createdAt",
      header: msg("edms.addedAt"),
      cell: ({ row }) => formatDateTime(row.original.createdAt),
    },
    {
      id: "actions",
      header: msg("common.action"),
      enableSorting: false,
      cell: ({ row }) => <FileButtons id={d.id} version={row.original} />,
    },
  ];
  const links: Column<Link>[] = [
    {
      id: "record",
      header: msg("edms.record"),
      meta: { primary: true },
      cell: ({ row: { original: l } }) => {
        const page = recordPages[l.recordType as keyof typeof recordPages];
        return page ? (
          <TextLink asChild>
            <ScreenLink href={`${page.path}/${l.recordId}`}>{msg(page.text)}</ScreenLink>
          </TextLink>
        ) : (
          `${l.recordType} ${l.recordId}`
        );
      },
    },
    {
      id: "actions",
      header: msg("common.action"),
      cell: ({ row }) =>
        canManage && (
          <Button variant="ghost" size="sm" onClick={() => setDetaching(row.original)}>
            {msg("edms.detach")}
          </Button>
        ),
    },
  ];
  return (
    <>
      <PageHeader
        title={
          <span className="flex flex-wrap items-center gap-3">
            {d.title}
            <DocumentBadges document={d} />
          </span>
        }
        description={d.number}
        actions={
          <>
            {canHold && (
              <Button variant="secondary" onClick={() => setDoing("hold")}>
                {msg(d.legalHold ? "edms.release" : "edms.hold")}
              </Button>
            )}
            {canManage && (
              <>
                <Button variant="secondary" onClick={() => setDoing("keep")}>
                  {msg("edms.keep")}
                </Button>
                {!d.legalHold && !isKept(d) && (
                  <Button variant="secondary" onClick={() => setDoing("archive")}>
                    {msg("edms.archive")}
                  </Button>
                )}
                <Button variant="secondary" onClick={() => setDoing("edit")}>
                  {msg("common.edit")}
                </Button>
              </>
            )}
            {canUpload && <Button onClick={() => setDoing("version")}>{msg("edms.newVersion")}</Button>}
          </>
        }
      />
      <div className="space-y-6">
        <Card>
          <CardBody>
            <Facts
              items={[
                {
                  label: msg("edms.folder"),
                  value: d.folderId && folders?.find((f) => f.id === d.folderId)?.path,
                },
                { label: msg("edms.category"), value: d.category },
                { label: msg("edms.keepUntil"), value: d.retainUntil && formatDate(d.retainUntil) },
                { label: msg("edms.by"), value: d.createdBy },
                { label: msg("edms.addedAt"), value: formatDateTime(d.createdAt) },
                { label: msg("edms.archivedAt"), value: d.archivedAt && formatDateTime(d.archivedAt) },
                {
                  label: msg("edms.tags"),
                  value: d.tags.length > 0 && (
                    <span className="flex flex-wrap gap-1">
                      {d.tags.map((t) => (
                        <Badge key={t}>{t}</Badge>
                      ))}
                    </span>
                  ),
                },
              ]}
            />
          </CardBody>
        </Card>
        <Section title={msg("edms.versions")}>
          <DataTable
            label={msg("edms.versions")}
            columns={versions}
            rows={d.versions}
            rowId={(v) => String(v.versionNo)}
            searchable={false}
          />
        </Section>
        <Section title={msg("edms.attachedTo")}>
          <DataTable
            label={msg("edms.attachedTo")}
            columns={links}
            rows={d.links}
            rowId={(l) => l.id}
            searchable={false}
            empty={<EmptyState title={msg("edms.attachedTo.empty")} />}
          />
        </Section>
      </div>
      {doing === "edit" && <EditDocumentDialog document={d} onClose={close} />}
      {doing === "version" && <VersionDialog document={d} onClose={close} />}
      {doing === "keep" && <KeepDialog document={d} onClose={close} />}
      {doing === "hold" && (
        <ActionDialog
          open
          onClose={close}
          title={msg(d.legalHold ? "edms.releaseOne" : "edms.holdOne", { name: d.title })}
          description={msg(d.legalHold ? "edms.releaseBody" : "edms.holdBody")}
          submitLabel={msg(d.legalHold ? "edms.release" : "edms.hold")}
          action={() => documentsApi.hold(d.id, !d.legalHold)}
          refresh={refresh}
        />
      )}
      {doing === "archive" && (
        <ActionDialog
          open
          onClose={close}
          title={msg("edms.archiveOne", { name: d.title })}
          description={msg("edms.archiveBody")}
          submitLabel={msg("edms.archive")}
          danger
          action={() => documentsApi.archive(d.id)}
          refresh={refresh}
        />
      )}
      {detaching && (
        <ActionDialog
          open
          onClose={() => setDetaching(null)}
          title={msg("edms.detachOne", { name: d.title })}
          description={msg("edms.detachBody")}
          submitLabel={msg("edms.detach")}
          action={() => documentsApi.unlink(d.id, detaching.id)}
          refresh={refresh}
        />
      )}
    </>
  );
}

function VersionDialog({ document: d, onClose }: { document: StoredDocument; onClose: () => void }) {
  const [file, setFile] = useState<File | null>(null);
  const [comment, setComment] = useState("");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={`${msg("edms.newVersion")}: ${d.number}`}
      description={msg("edms.versionBody")}
      submitLabel={msg("edms.upload")}
      disabled={!file}
      action={async () => {
        if (!file) throw new Error("no file");
        return documentsApi.addVersion(d.id, file, orNull(comment));
      }}
      refresh={refresh}
      onDone={(saved) => toast.success(msg("edms.versionSaved", { version: saved.currentVersion }))}
    >
      <Field label={msg("edms.file")} required>
        <FileInput value={file} onChange={setFile} />
      </Field>
      <Field label={msg("edms.comment")} hint={msg("edms.versionHint")}>
        <Textarea rows={2} maxLength={500} value={comment} onChange={(e) => setComment(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}

function KeepDialog({ document: d, onClose }: { document: StoredDocument; onClose: () => void }) {
  const [until, setUntil] = useState(d.retainUntil ?? "");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={`${msg("edms.keep")}: ${d.number}`}
      description={msg("edms.keepBody")}
      submitLabel={msg("edms.keepSave")}
      action={() => documentsApi.retain(d.id, until)}
      refresh={refresh}
    >
      <Field label={msg("edms.keepUntil")} required>
        <Input
          type="date"
          min={d.retainUntil ?? today()}
          value={until}
          onChange={(e) => setUntil(e.target.value)}
        />
      </Field>
    </ActionDialog>
  );
}
