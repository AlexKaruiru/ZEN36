"use client";

import { Download, ExternalLink, FileText } from "lucide-react";
import { type ReactNode, useEffect, useMemo, useState } from "react";
import { saveBlob } from "@/lib/api/client";
import { toProblem } from "@/lib/api/problem";
import { cn } from "@/lib/cn";
import { type Doc, fileNameOf, isNumeric } from "@/lib/documents/document";
import { loadLetterhead } from "@/lib/documents/letterhead";
import { fitsPdf, pdfRowLimit, toPdf } from "@/lib/documents/pdf";
import { cellText, sheetRows, toCsv, toExcel } from "@/lib/documents/sheet";
import { formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { Alert } from "../ui/alert";
import { Button } from "../ui/button";
import { Dialog } from "../ui/overlay";
import { Skeleton } from "../ui/page";
import { Tabs } from "../ui/tabs";
import { toast } from "../ui/toaster";

/**
 * "Preview": any list or document as it will be on paper and in a spreadsheet, then PDF, Excel or CSV. `of` is asked when it
 * is pressed, so it may fetch.
 */
export function PreviewButton({
  of,
  label = msg("file.preview"),
  size,
  variant = "secondary",
  className,
}: {
  of: () => Doc | Promise<Doc>;
  label?: ReactNode;
  size?: "sm";
  variant?: "secondary" | "ghost";
  className?: string;
}) {
  const [doc, setDoc] = useState<Doc | null>(null);
  const [busy, setBusy] = useState(false);
  const make = async () => {
    setBusy(true);
    try {
      const [made] = await Promise.all([of(), loadLetterhead()]);
      setDoc(made);
    } catch (error) {
      sayError(error);
    } finally {
      setBusy(false);
    }
  };
  return (
    <>
      <Button
        variant={variant}
        size={size}
        className={cn("print:hidden", className)}
        loading={busy}
        onClick={make}
      >
        <FileText aria-hidden />
        {label}
      </Button>
      {doc && <DocumentPreview doc={doc} onClose={() => setDoc(null)} />}
    </>
  );
}

type Kind = "pdf" | "xlsx" | "csv";

const sayError = (error: unknown) => {
  const { detail, title } = toProblem(error);
  toast.error(detail ?? title ?? "");
};

export function DocumentPreview({ doc, onClose }: { doc: Doc; onClose: () => void }) {
  const [pdf, setPdf] = useState<{ blob: Blob; url: string } | null>(null);
  const [failed, setFailed] = useState(false);
  const fits = fitsPdf(doc);
  useEffect(() => {
    if (!fits) return;
    let url = "";
    let gone = false;
    toPdf(doc).then(
      (blob) => {
        if (gone) return;
        url = URL.createObjectURL(blob);
        setPdf({ blob, url });
      },
      () => !gone && setFailed(true),
    );
    return () => {
      gone = true;
      if (url) URL.revokeObjectURL(url);
    };
  }, [doc, fits]);

  const name = fileNameOf(doc);
  const [saving, setSaving] = useState<Kind | null>(null);
  const save = async (kind: Kind) => {
    setSaving(kind);
    try {
      const blob = kind === "pdf" ? pdf?.blob : kind === "xlsx" ? await toExcel(doc) : toCsv(doc);
      if (blob) saveBlob(blob, `${name}.${kind}`);
    } catch (error) {
      sayError(error);
    } finally {
      setSaving(null);
    }
  };
  const button = (kind: Kind, text: string, first = false) => (
    <Button
      variant={first ? "primary" : "secondary"}
      disabled={(kind === "pdf" && !pdf) || saving !== null}
      loading={saving === kind}
      onClick={() => save(kind)}
    >
      <Download aria-hidden />
      {text}
    </Button>
  );
  const title = [doc.title, doc.number].filter(Boolean).join(" ");
  return (
    <Dialog
      open
      onOpenChange={(open) => !open && onClose()}
      title={title}
      className="sm:max-w-5xl"
      footer={
        <>
          {button("csv", msg("file.csv"))}
          {button("xlsx", msg("file.excel"))}
          {button("pdf", msg("file.pdf"), true)}
        </>
      }
    >
      <Tabs
        defaultTab={fits ? "pdf" : "sheet"}
        tabs={[
          {
            id: "pdf",
            label: msg("file.asPdf"),
            content: !fits ? (
              <Alert>{msg("file.tooLong", { count: formatNumber(pdfRowLimit) })}</Alert>
            ) : failed ? (
              <Alert tone="danger">{msg("file.failed")}</Alert>
            ) : pdf ? (
              <>
                <iframe
                  src={`${pdf.url}#navpanes=0`}
                  title={title}
                  className="h-[58dvh] w-full rounded border border-line bg-white"
                />
                <p className="mt-2 text-muted text-sm">
                  {msg("file.blank")}{" "}
                  <a
                    href={pdf.url}
                    target="_blank"
                    rel="noreferrer"
                    className="inline-flex items-center gap-1 font-medium text-primary underline-offset-4 hover:underline"
                  >
                    {msg("file.newTab")}
                    <ExternalLink className="size-3.5" aria-hidden />
                  </a>
                </p>
              </>
            ) : (
              <Skeleton className="h-[58dvh] w-full" />
            ),
          },
          { id: "sheet", label: msg("file.asSheet"), content: <Sheet doc={doc} /> },
        ]}
      />
    </Dialog>
  );
}

const shownRows = 200;
const letter = (i: number): string =>
  (i < 26 ? "" : letter(Math.floor(i / 26) - 1)) + String.fromCharCode(65 + (i % 26));

/** The spreadsheet as it will open: letters above, numbers beside it. Paper colours in every theme, like the PDF. */
function Sheet({ doc }: { doc: Doc }) {
  const rows = useMemo(() => sheetRows(doc), [doc]);
  const width = Math.max(1, ...rows.map((r) => r.cells.length));
  const edge = "border border-gray-300 bg-gray-100 px-2 py-1 text-center font-normal text-gray-500";
  return (
    <>
      <div className="max-h-[58dvh] overflow-auto rounded border border-gray-300 bg-white text-gray-900">
        <table className="border-collapse text-xs" aria-label={msg("file.asSheet")}>
          <thead>
            <tr>
              <th className={cn(edge, "sticky top-0 left-0 z-20")} />
              {Array.from({ length: width }, (_, i) => (
                <th key={letter(i)} className={cn(edge, "sticky top-0 z-10")}>
                  {letter(i)}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {rows.slice(0, shownRows).map((row, n) => {
              const wide = !row.kinds;
              return (
                // biome-ignore lint/suspicious/noArrayIndexKey: rows of a finished file never move
                <tr key={n}>
                  <th className={cn(edge, "sticky left-0")}>{n + 1}</th>
                  {(wide ? [row.cells[0]] : Array.from({ length: width }, (_, i) => row.cells[i])).map(
                    (value, i) => (
                      <td
                        // biome-ignore lint/suspicious/noArrayIndexKey: same
                        key={i}
                        colSpan={wide ? width : undefined}
                        className={cn(
                          "h-6 max-w-80 truncate whitespace-nowrap border border-gray-200 px-2 py-1",
                          isNumeric(row.kinds?.[i]) && "text-right tabular-nums",
                          !["row", "fact", "note"].includes(row.kind) && "font-semibold",
                          row.kind === "head" && "bg-gray-200",
                          row.kind === "total" && "border-t-2 border-t-gray-500",
                          row.kind === "title" && "text-sm",
                        )}
                      >
                        {cellText(value, row.kind === "head" ? undefined : row.kinds?.[i])}
                      </td>
                    ),
                  )}
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>
      {rows.length > shownRows && (
        <p className="mt-2 text-muted text-sm">
          {msg("file.firstRows", { shown: formatNumber(shownRows), count: formatNumber(rows.length) })}
        </p>
      )}
    </>
  );
}
