"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import {
  documentsApi,
  type Folder,
  type RecordRef,
  type StoredDocument,
  toTags,
} from "@/lib/api/edms/documents";
import { today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { orNull } from "@/lib/text";
import { ActionDialog } from "../action-dialog";
import { Combobox, Field, FileInput, Input, SuggestInput, Textarea, toast } from "../ui";

export const useFolders = () => useQuery({ queryKey: ["edms", "folders"], queryFn: documentsApi.folders });

export function FolderSelect({
  folders,
  value,
  onChange,
}: {
  folders: Folder[] | undefined;
  value: string;
  onChange: (id: string) => void;
}) {
  return (
    <Combobox
      options={(folders ?? []).map((f) => ({ value: f.id, label: f.path }))}
      placeholder={msg(folders ? "edms.noFolder" : "common.loading")}
      value={value}
      onChange={onChange}
    />
  );
}

interface Details {
  title: string;
  folder: string;
  category: string;
  tags: string;
}

/** What a document is called and where it lies. */
export function DetailFields({
  value,
  onChange,
}: {
  value: Details;
  onChange: (patch: Partial<Details>) => void;
}) {
  const { data: folders } = useFolders();
  const { data: others = [] } = useQuery({
    queryKey: ["edms", "documents", {}],
    queryFn: () => documentsApi.search({}),
  });
  return (
    <>
      <Field label={msg("edms.title")} required>
        <Input value={value.title} maxLength={200} onChange={(e) => onChange({ title: e.target.value })} />
      </Field>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={msg("edms.folder")}>
          <FolderSelect folders={folders} value={value.folder} onChange={(folder) => onChange({ folder })} />
        </Field>
        <Field label={msg("edms.category")} hint={msg("edms.categoryHint")}>
          <SuggestInput
            suggestions={others.map((d) => d.category)}
            value={value.category}
            maxLength={50}
            onChange={(e) => onChange({ category: e.target.value })}
          />
        </Field>
      </div>
      <Field label={msg("edms.tags")} hint={msg("edms.tagsHint")}>
        <Input value={value.tags} onChange={(e) => onChange({ tags: e.target.value })} />
      </Field>
    </>
  );
}

/** Adds a document; with `record` it is attached to that record at once. */
export function UploadDialog({
  record,
  folderId = "",
  onClose,
  onSaved,
}: {
  record?: RecordRef;
  folderId?: string;
  onClose: () => void;
  onSaved?: (saved: StoredDocument) => void;
}) {
  const [file, setFile] = useState<File | null>(null);
  const [form, setForm] = useState({
    title: "",
    folder: folderId,
    category: "",
    tags: "",
    retainUntil: "",
    comment: "",
  });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  const choose = (chosen: File) => {
    // The file's name is a fair title until someone types a better one.
    const nameOf = (f: File | null) => f?.name.replace(/\.[^.]+$/, "").slice(0, 200) ?? "";
    if (form.title === nameOf(file)) set({ title: nameOf(chosen) });
    setFile(chosen);
  };
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg(record ? "edms.attach" : "edms.upload")}
      submitLabel={msg(record ? "edms.attach" : "edms.upload")}
      disabled={!file}
      action={async () => {
        if (!file) throw new Error("no file");
        return documentsApi.add({
          file,
          title: form.title.trim(),
          folderId: form.folder || null,
          category: orNull(form.category),
          tags: form.tags,
          retainUntil: form.retainUntil || null,
          comment: orNull(form.comment),
          record,
        });
      }}
      refresh={[["edms"]]}
      onDone={(saved) => {
        toast.success(msg("party.saved", { name: saved.number }));
        onSaved?.(saved);
      }}
    >
      <Field label={msg("edms.file")} required>
        <FileInput value={file} onChange={choose} />
      </Field>
      <DetailFields value={form} onChange={set} />
      <Field label={msg("edms.keepUntil")} hint={msg("edms.keepUntilHint")}>
        <Input
          type="date"
          min={today()}
          value={form.retainUntil}
          onChange={(e) => set({ retainUntil: e.target.value })}
        />
      </Field>
      <Field label={msg("edms.comment")}>
        <Textarea
          rows={2}
          maxLength={500}
          value={form.comment}
          onChange={(e) => set({ comment: e.target.value })}
        />
      </Field>
    </ActionDialog>
  );
}

/** Title, folder, category and tags. */
export function EditDocumentDialog({ document, onClose }: { document: StoredDocument; onClose: () => void }) {
  const [form, setForm] = useState({
    title: document.title,
    folder: document.folderId ?? "",
    category: document.category ?? "",
    tags: document.tags.join(", "),
  });
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("party.edit", { name: document.number })}
      submitLabel={msg("edms.save")}
      action={() =>
        documentsApi.update(document.id, {
          title: form.title.trim(),
          folderId: form.folder || null,
          category: orNull(form.category),
          tags: toTags(form.tags),
        })
      }
      refresh={[["edms"]]}
      onDone={(saved) => toast.success(msg("party.saved", { name: saved.number }))}
    >
      <DetailFields value={form} onChange={(patch) => setForm((f) => ({ ...f, ...patch }))} />
    </ActionDialog>
  );
}
