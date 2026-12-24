"use client";

import { useQuery } from "@tanstack/react-query";
import { Paperclip } from "lucide-react";
import { useState } from "react";
import { documentsApi, type RecordRef, type StoredDocument } from "@/lib/api/edms/documents";
import { formatDateTime, formatSize } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { ActionDialog } from "../action-dialog";
import { QueryState } from "../query-state";
import { Button, type Column, DataTable, EmptyState, Section, TextLink } from "../ui";
import { ScreenLink, useCan } from "../workspace/workspace";
import { FileButtons } from "./stored-file";
import { UploadDialog } from "./upload-dialog";

/**
 * The files of one record of any module, kept in Documents. Nothing at all for who may not see documents, or when the client
 * does not have that module.
 */
export function Attachments({ record }: { record: RecordRef }) {
  const canView = useCan("edms.documents.view");
  return canView ? <Files record={record} /> : null;
}

function Files({ record }: { record: RecordRef }) {
  const canUpload = useCan("edms.documents.upload");
  const canManage = useCan("edms.documents.manage");
  const [adding, setAdding] = useState(false);
  const [removing, setRemoving] = useState<StoredDocument | null>(null);
  const documents = useQuery({
    queryKey: ["edms", "record", record.recordType, record.recordId],
    queryFn: () => documentsApi.ofRecord(record),
  });
  const columns: Column<StoredDocument>[] = [
    {
      accessorKey: "title",
      header: msg("edms.title"),
      meta: { primary: true },
      cell: ({ row }) => (
        <TextLink asChild>
          <ScreenLink href={`/edms/documents/${row.original.id}`}>{row.original.title}</ScreenLink>
        </TextLink>
      ),
    },
    { accessorKey: "category", header: msg("edms.category") },
    {
      id: "size",
      header: msg("edms.size"),
      cell: ({ row }) => formatSize(row.original.versions[0]?.sizeBytes ?? 0),
    },
    {
      id: "changed",
      header: msg("edms.changed"),
      cell: ({ row }) => formatDateTime(row.original.versions[0]?.createdAt ?? row.original.createdAt),
    },
    {
      id: "actions",
      header: msg("common.action"),
      enableSorting: false,
      cell: ({ row }) => {
        const [latest] = row.original.versions;
        return (
          <span className="flex flex-wrap justify-end gap-1">
            {latest && <FileButtons id={row.original.id} version={latest} />}
            {canManage && (
              <Button variant="ghost" size="sm" onClick={() => setRemoving(row.original)}>
                {msg("edms.detach")}
              </Button>
            )}
          </span>
        );
      },
    },
  ];
  const link = removing?.links.find(
    (l) => l.recordType === record.recordType && l.recordId === record.recordId,
  );
  return (
    <Section
      title={msg("edms.files")}
      actions={
        canUpload && (
          <Button variant="secondary" size="sm" onClick={() => setAdding(true)}>
            <Paperclip aria-hidden />
            {msg("edms.attach")}
          </Button>
        )
      }
    >
      <QueryState query={documents}>
        {(all) => (
          <DataTable
            label={msg("edms.files")}
            columns={columns}
            rows={all}
            rowId={(d) => d.id}
            searchable={false}
            empty={<EmptyState title={msg("edms.files.empty")} />}
          />
        )}
      </QueryState>
      {adding && <UploadDialog record={record} onClose={() => setAdding(false)} />}
      {removing && link && (
        <ActionDialog
          open
          onClose={() => setRemoving(null)}
          title={msg("edms.detachOne", { name: removing.title })}
          description={msg("edms.detachBody")}
          submitLabel={msg("edms.detach")}
          action={() => documentsApi.unlink(removing.id, link.id)}
          refresh={[["edms"]]}
        />
      )}
    </Section>
  );
}
