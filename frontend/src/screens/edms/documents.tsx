"use client";

import { useQuery } from "@tanstack/react-query";
import { FolderClosed, FolderPlus, Upload } from "lucide-react";
import { useMemo, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { FolderSelect, UploadDialog, useFolders } from "@/components/documents/upload-dialog";
import { QueryState } from "@/components/query-state";
import {
  Badge,
  Button,
  Card,
  CardBody,
  Checkbox,
  type Column,
  DataTable,
  EmptyState,
  Field,
  Input,
  PageHeader,
  SearchInput,
  Select,
  TreeList,
  toast,
} from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { documentsApi, type Folder, type StoredDocument } from "@/lib/api/edms/documents";
import { cn } from "@/lib/cn";
import { formatDateTime, formatSize } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { toTree } from "@/lib/tree";
import { DocumentBadges } from "./shared";

const columnsWith = (folders: Folder[]): Column<StoredDocument>[] => [
  { accessorKey: "title", header: msg("edms.title"), meta: { primary: true } },
  { accessorKey: "number", header: msg("ledger.col.number") },
  {
    id: "folder",
    accessorFn: (d) => folders.find((f) => f.id === d.folderId)?.path,
    header: msg("edms.folder"),
  },
  { accessorKey: "category", header: msg("edms.category") },
  {
    id: "tags",
    accessorFn: (d) => d.tags.join(", "),
    header: msg("edms.tags"),
    cell: ({ row }) => (
      <span className="flex flex-wrap gap-1">
        {row.original.tags.map((t) => (
          <Badge key={t}>{t}</Badge>
        ))}
      </span>
    ),
  },
  {
    id: "size",
    accessorFn: (d) => d.versions[0]?.sizeBytes,
    header: msg("edms.size"),
    cell: ({ row }) => formatSize(row.original.versions[0]?.sizeBytes ?? 0),
  },
  {
    id: "changed",
    accessorFn: (d) => d.versions[0]?.createdAt,
    header: msg("edms.changed"),
    cell: ({ row }) => formatDateTime(row.original.versions[0]?.createdAt ?? row.original.createdAt),
  },
  {
    id: "state",
    header: msg("ledger.col.status"),
    enableSorting: false,
    cell: ({ row }) => <DocumentBadges document={row.original} />,
  },
];

export default function DocumentsScreen() {
  const { open } = useWorkspace();
  const canUpload = useCan("edms.documents.upload");
  const canManage = useCan("edms.documents.manage");
  const [folder, setFolder] = useState("");
  const [text, setText] = useState("");
  const [archived, setArchived] = useState(false);
  const [adding, setAdding] = useState<"file" | "folder" | null>(null);
  const { data: folders = [] } = useFolders();
  const filter = {
    ...(folder && { folderId: folder }),
    ...(text.trim() && { text: text.trim() }),
    ...(archived && { includeArchived: true }),
  };
  const documents = useQuery({
    queryKey: ["edms", "documents", filter],
    queryFn: () => documentsApi.search(filter),
    placeholderData: (before) => before, // no flicker while typing
  });
  const columns = useMemo(() => columnsWith(folders), [folders]);
  return (
    <>
      <PageHeader
        title={msg("menu.edms.documents")}
        description={msg("edms.intro")}
        actions={
          <>
            {canManage && (
              <Button variant="secondary" onClick={() => setAdding("folder")}>
                <FolderPlus aria-hidden />
                {msg("edms.newFolder")}
              </Button>
            )}
            {canUpload && (
              <Button onClick={() => setAdding("file")}>
                <Upload aria-hidden />
                {msg("edms.upload")}
              </Button>
            )}
          </>
        }
      />
      <div className="grid items-start gap-6 lg:grid-cols-[15rem_minmax(0,1fr)]">
        <Card className="hidden lg:block">
          <CardBody className="p-2">
            <FolderRow name={msg("edms.allFolders")} chosen={!folder} onClick={() => setFolder("")} />
            <TreeList
              label={msg("edms.folders")}
              nodes={toTree(
                folders,
                (f) => f.id,
                (f) => f.parentId,
              )}
              rowId={(f) => f.id}
            >
              {(f) => <FolderRow name={f.name} chosen={f.id === folder} onClick={() => setFolder(f.id)} />}
            </TreeList>
          </CardBody>
        </Card>
        <QueryState query={documents}>
          {(all) => (
            <div className="min-w-0 space-y-2">
              <DataTable
                label={msg("menu.edms.documents")}
                columns={columns}
                rows={all}
                rowId={(d) => d.id}
                onRowClick={(d) => open(`/edms/documents/${d.id}`)}
                searchable={false}
                preview
                toolbar={
                  <>
                    <SearchInput
                      label={msg("menu.edms.documents")}
                      placeholder={msg("edms.search")}
                      value={text}
                      onChange={setText}
                      delay={300}
                    />
                    <div className="lg:hidden">
                      <Select
                        aria-label={msg("edms.folder")}
                        value={folder}
                        onChange={(e) => setFolder(e.target.value)}
                      >
                        <option value="">{msg("edms.allFolders")}</option>
                        {folders.map((f) => (
                          <option key={f.id} value={f.id}>
                            {f.path}
                          </option>
                        ))}
                      </Select>
                    </div>
                    <Checkbox
                      checked={archived}
                      onCheckedChange={(on) => setArchived(on === true)}
                      label={msg("edms.withArchived")}
                    />
                  </>
                }
                empty={
                  <EmptyState title={msg(folder || filter.text ? "records.noneInView" : "edms.empty")} />
                }
              />
              {all.length >= documentsApi.limit && (
                <p className="text-muted text-sm">{msg("edms.onlyFirst", { count: all.length })}</p>
              )}
            </div>
          )}
        </QueryState>
      </div>
      {adding === "file" && (
        <UploadDialog
          folderId={folder}
          onClose={() => setAdding(null)}
          onSaved={(d) => open(`/edms/documents/${d.id}`)}
        />
      )}
      {adding === "folder" && (
        <FolderDialog folders={folders} parent={folder} onClose={() => setAdding(null)} />
      )}
    </>
  );
}

function FolderRow({ name, chosen, onClick }: { name: string; chosen: boolean; onClick: () => void }) {
  return (
    <button
      type="button"
      aria-current={chosen || undefined}
      onClick={onClick}
      className={cn(
        "flex w-full min-w-0 items-center gap-2 rounded-md px-2 py-1.5 text-left text-sm hover:bg-subtle",
        chosen && "bg-primary-soft font-medium text-on-primary-soft",
      )}
    >
      <FolderClosed className="size-4 shrink-0" aria-hidden />
      <span className="truncate">{name}</span>
    </button>
  );
}

function FolderDialog({
  folders,
  parent,
  onClose,
}: {
  folders: Folder[];
  parent: string;
  onClose: () => void;
}) {
  const [name, setName] = useState("");
  const [inside, setInside] = useState(parent);
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("edms.newFolder")}
      submitLabel={msg("edms.addFolder")}
      action={() => documentsApi.addFolder({ name: name.trim(), parentId: inside || null })}
      refresh={[["edms", "folders"]]}
      onDone={(f) => toast.success(msg("party.saved", { name: f.path }))}
    >
      <Field label={msg("ledger.col.name")} required>
        <Input value={name} maxLength={200} onChange={(e) => setName(e.target.value)} />
      </Field>
      <Field label={msg("edms.inside")}>
        <FolderSelect folders={folders} value={inside} onChange={setInside} />
      </Field>
    </ActionDialog>
  );
}
