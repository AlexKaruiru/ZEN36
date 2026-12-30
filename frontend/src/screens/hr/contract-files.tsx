"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { FileList } from "@/components/documents/file-list";
import { QueryState } from "@/components/query-state";
import { Button, Card, CardBody, EmptyState, Field, FileInput, Input, Select } from "@/components/ui";
import { useCan } from "@/components/workspace/workspace";
import { type ContractFile, contractsApi, type StaffContract } from "@/lib/api/hr/contracts";
import { msg } from "@/lib/i18n/msg";
import { refresh } from "./shared";

const accept = ".pdf,.png,.jpg,.jpeg,.doc,.docx,.odt";
const kept = {
  load: contractsApi.file,
  download: contractsApi.downloadFile,
  remove: contractsApi.removeFile,
  refresh,
};

export const templatesQuery = { queryKey: ["hr", "contract-templates"], queryFn: contractsApi.templates };

/** The company's contract forms: uploaded once, there for every new contract. */
export function ContractTemplates() {
  const canEdit = useCan("hr.employees.edit");
  const [adding, setAdding] = useState(false);
  const templates = useQuery(templatesQuery);
  return (
    <Card>
      <CardBody>
        <div className="mb-4 flex flex-wrap items-start justify-between gap-3">
          <p className="max-w-prose text-muted text-sm">{msg("hr.templates.intro")}</p>
          {canEdit && (
            <Button variant="secondary" onClick={() => setAdding(true)}>
              {msg("hr.template.add")}
            </Button>
          )}
        </div>
        <QueryState query={templates}>
          {(files) =>
            files.length === 0 ? (
              <EmptyState title={msg("hr.templates.none")} />
            ) : (
              <FileList<ContractFile>
                {...kept}
                files={files}
                title={(f) => f.name}
                canRemove={() => canEdit}
                removeBody={msg("hr.template.removeBody")}
              />
            )
          }
        </QueryState>
        {adding && <TemplateDialog onClose={() => setAdding(false)} />}
      </CardBody>
    </Card>
  );
}

function TemplateDialog({ onClose }: { onClose: () => void }) {
  const [name, setName] = useState("");
  const [file, setFile] = useState<File | null>(null);
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("hr.template.add")}
      submitLabel={msg("hr.template.add")}
      disabled={!name.trim() || !file}
      action={async () => file && contractsApi.addTemplate(name, file)}
      refresh={refresh}
    >
      <Field label={msg("hr.template.name")} hint={msg("hr.template.nameHint")} required>
        <Input value={name} maxLength={200} onChange={(e) => setName(e.target.value)} />
      </Field>
      <Field label={msg("hr.template.file")} hint={msg("hr.template.fileHint")} required>
        <FileInput value={file} onChange={setFile} accept={accept} />
      </Field>
    </ActionDialog>
  );
}

/** On the page of an employee: the signed papers of all their contracts. */
export function SignedCopies({ contracts }: { contracts: StaffContract[] }) {
  const canEdit = useCan("hr.employees.edit");
  const [adding, setAdding] = useState(false);
  const files = contracts.flatMap((c) => c.files.map((f) => ({ ...f, number: c.number })));
  return (
    <Card>
      <CardBody>
        <div className="mb-3 flex flex-wrap items-center justify-between gap-3">
          <h2 className="font-semibold">{msg("hr.signed")}</h2>
          {canEdit && (
            <Button variant="secondary" size="sm" onClick={() => setAdding(true)}>
              {msg("hr.signed.add")}
            </Button>
          )}
        </div>
        {files.length === 0 ? (
          <p className="text-muted text-sm">{msg("hr.signed.none")}</p>
        ) : (
          <FileList
            {...kept}
            files={files}
            title={(f) => `${f.number}: ${f.fileName}`}
            canRemove={() => canEdit}
            removeBody={msg("hr.signed.removeBody")}
          />
        )}
        {adding && <SignedDialog contracts={contracts} onClose={() => setAdding(false)} />}
      </CardBody>
    </Card>
  );
}

function SignedDialog({ contracts, onClose }: { contracts: StaffContract[]; onClose: () => void }) {
  const [id, setId] = useState((contracts.find((c) => c.isLatest) ?? contracts[0])?.id ?? "");
  const [file, setFile] = useState<File | null>(null);
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("hr.signed.add")}
      submitLabel={msg("hr.signed.add")}
      disabled={!file}
      action={async () => file && contractsApi.addSigned(id, file)}
      refresh={refresh}
    >
      <Field label={msg("hr.signed.contract")} required>
        <Select value={id} onChange={(e) => setId(e.target.value)}>
          {contracts.map((c) => (
            <option key={c.id} value={c.id}>
              {c.number}, {msg(`hr.contract.kind.${c.kind}`)}
            </option>
          ))}
        </Select>
      </Field>
      <Field label={msg("hr.template.file")} hint={msg("hr.template.fileHint")} required>
        <FileInput value={file} onChange={setFile} accept={accept} />
      </Field>
    </ActionDialog>
  );
}
