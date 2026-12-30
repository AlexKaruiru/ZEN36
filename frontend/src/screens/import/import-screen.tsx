"use client";

import { useQueryClient } from "@tanstack/react-query";
import { FileDown } from "lucide-react";
import { useMemo, useState } from "react";
import { ProblemMessage } from "@/components/problem-message";
import {
  Alert,
  Button,
  Card,
  CardBody,
  CardHeader,
  type Column,
  DataTable,
  Field,
  FileInput,
  Input,
  PageHeader,
  Section,
} from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import { saveBlob } from "@/lib/api/client";
import { importRows, maxImportRows } from "@/lib/api/imports";
import { toProblem } from "@/lib/api/problem";
import type { ProblemDetails } from "@/lib/api/types";
import { formatDate, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import type { ImportKind } from "./kinds";
import {
  type FoundColumns,
  findColumns,
  makeTemplate,
  type ReadRow,
  type RowProblem,
  readRows,
  readSheets,
  toShare,
} from "./read-rows";

const problemColumns: Column<RowProblem>[] = [
  { accessorKey: "row", header: msg("import.row") },
  { accessorKey: "record", header: msg("ledger.col.code"), meta: { primary: true } },
  { accessorKey: "message", header: msg("import.problem") },
];

/** The rows as they were understood. */
export const previewColumns = (kind: ImportKind): Column<ReadRow>[] => [
  { id: "row", accessorFn: (r) => r.number, header: msg("import.row") },
  ...kind.columns.map(
    (c): Column<ReadRow> => ({
      id: c.key,
      accessorFn: (r) => r.values[c.key] ?? "",
      header: msg(c.label),
      meta: { primary: c.key === kind.id, numeric: c.type === "number" },
      cell: ({ row }) => {
        const value = row.original.values[c.key];
        if (value === null || value === undefined) return "";
        if (c.type === "day") return formatDate(String(value));
        if (c.choices) return c.choices[String(value)]?.[0];
        if (c.type === "yesNo") return msg(value ? "common.yes" : "common.no");
        return c.type === "number" ? formatNumber(Number(value)) : value;
      },
    }),
  ),
];

/** Brings a list in from Excel or CSV: read here, checked by the backend, then all of it saved or nothing. */
export function ImportScreen({ kind }: { kind: ImportKind }) {
  const { open } = useWorkspace();
  const queries = useQueryClient();
  const [file, setFile] = useState<File | null>(null);
  const [found, setFound] = useState<FoundColumns | null>(null);
  const [fileProblem, setFileProblem] = useState<"import.unreadable" | "import.noHeadings" | null>(null);
  const [shared, setShared] = useState<Record<string, string>>({});
  /** null: not checked yet, or something changed since. */
  const [refused, setRefused] = useState<RowProblem[] | null>(null);
  const [busy, setBusy] = useState(false);
  const [problem, setProblem] = useState<ProblemDetails | null>(null);
  const [imported, setImported] = useState(0);

  const { rows, problems, untyped } = useMemo(
    () => (found ? readRows(kind, found, shared) : { rows: [], problems: [], untyped: new Set<string>() }),
    [kind, found, shared],
  );
  const columns = useMemo(() => previewColumns(kind), [kind]);
  const toType = useMemo(() => (found ? toShare(kind, found) : []), [kind, found]);
  const wrong = problems.length > 0 ? problems : (refused ?? []);
  const checked = refused?.length === 0;
  const tooMany = rows.length > maxImportRows;

  const changed = () => {
    setRefused(null);
    setProblem(null);
  };
  const choose = async (chosen: File) => {
    changed();
    setImported(0);
    setFile(chosen);
    setFound(null);
    setFileProblem(null);
    try {
      const columnsFound = findColumns(kind, await readSheets(chosen));
      setFound(columnsFound);
      if (!columnsFound) setFileProblem("import.noHeadings");
    } catch {
      setFileProblem("import.unreadable");
    }
  };
  const run = async () => {
    setBusy(true);
    setProblem(null);
    try {
      const result = await importRows(
        kind.route,
        rows.map((r) => r.values),
        !checked,
      );
      if (result.saved) {
        setImported(result.rows);
        setFile(null);
        setFound(null);
        setRefused(null);
        queries.invalidateQueries(); // pickers and reports of any module may show them
      } else {
        setRefused(
          result.problems.map((p) => {
            const row = rows[p.row - 1];
            return {
              row: row?.number ?? p.row,
              record: String(row?.values[kind.id] ?? ""),
              message: p.message,
            };
          }),
        );
      }
    } catch (error) {
      setProblem(toProblem(error));
    }
    setBusy(false);
  };

  return (
    <>
      <PageHeader
        title={msg(kind.title)}
        description={msg("import.intro")}
        actions={
          <Button
            variant="secondary"
            onClick={async () => saveBlob(await makeTemplate(kind), `${msg(kind.title)}.xlsx`)}
          >
            <FileDown aria-hidden />
            {msg("import.template")}
          </Button>
        }
      />
      <div className="space-y-6">
        {imported > 0 && (
          <Alert tone="success" title={msg("import.done", { count: formatNumber(imported) })}>
            <Button variant="secondary" size="sm" onClick={() => open(kind.list)}>
              {msg("import.openList", { list: msg(kind.listTitle) })}
            </Button>
          </Alert>
        )}
        <Card>
          <CardBody className="space-y-4">
            <Field label={msg("import.file")} hint={msg("import.fileHint")}>
              <FileInput value={file} onChange={choose} accept=".xlsx,.csv,.txt,.tsv" />
            </Field>
            {fileProblem && <Alert tone="danger">{msg(fileProblem)}</Alert>}
            {found && found.unused.length > 0 && (
              <Alert>{msg("import.unused", { columns: found.unused.join(", ") })}</Alert>
            )}
            {found && rows.length === 0 && <Alert tone="warning">{msg("import.noRows")}</Alert>}
            {tooMany && (
              <Alert tone="danger">
                {msg("import.tooMany", {
                  count: formatNumber(rows.length),
                  max: formatNumber(maxImportRows),
                })}
              </Alert>
            )}
          </CardBody>
        </Card>
        {toType.length > 0 && rows.length > 0 && (
          <Card>
            <CardHeader title={msg("import.shared")} description={msg("import.sharedHint")} />
            <CardBody className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
              {toType.map((c) => (
                <Field key={c.key} label={msg(c.label)} required={c.required}>
                  <Input
                    type={c.type === "day" ? "date" : "text"}
                    value={shared[c.key] ?? ""}
                    disabled={busy}
                    onChange={(e) => {
                      changed();
                      setShared({ ...shared, [c.key]: e.target.value });
                    }}
                  />
                </Field>
              ))}
            </CardBody>
          </Card>
        )}
        <ProblemMessage problem={problem} />
        {rows.length > 0 && !tooMany && (
          <>
            {wrong.length > 0 && (
              <Section
                title={msg("import.problems", { count: formatNumber(wrong.length) })}
                description={msg("import.problemsHint")}
              >
                <DataTable
                  label={msg("import.problem")}
                  columns={problemColumns}
                  rows={wrong}
                  rowId={(p) => `${p.row} ${p.message}`}
                />
              </Section>
            )}
            {checked && <Alert tone="success">{msg("import.good")}</Alert>}
            <div className="flex flex-col items-start gap-2">
              <Button onClick={run} loading={busy} disabled={problems.length > 0 || untyped.size > 0}>
                {msg(checked ? "import.run" : "import.check", { count: formatNumber(rows.length) })}
              </Button>
              {untyped.size > 0 && <p className="text-muted text-sm">{msg("import.typeFirst")}</p>}
              {busy && rows.length > 500 && <p className="text-muted text-sm">{msg("import.patience")}</p>}
            </div>
            <Section title={msg("import.preview")}>
              <DataTable
                label={msg("import.preview")}
                columns={columns}
                rows={rows}
                rowId={(r) => String(r.number)}
                preview={false}
              />
            </Section>
          </>
        )}
      </div>
    </>
  );
}
