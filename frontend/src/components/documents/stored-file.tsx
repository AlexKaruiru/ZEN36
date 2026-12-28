"use client";

import { useQuery } from "@tanstack/react-query";
import { Download, Eye } from "lucide-react";
import { useEffect, useState } from "react";
import { type DocumentVersion, documentsApi } from "@/lib/api/edms/documents";
import { toProblem } from "@/lib/api/problem";
import { msg } from "@/lib/i18n/msg";
import { QueryState } from "../query-state";
import { Button, Dialog, toast } from "../ui";

/**
 * What the browser may show, by the end of the file's name. Nothing else, and never as the type the file itself claims: a
 * web page someone uploaded would otherwise run here, signed in as whoever opens it.
 */
const shownAs: Record<string, string> = {
  pdf: "application/pdf",
  png: "image/png",
  jpg: "image/jpeg",
  jpeg: "image/jpeg",
  gif: "image/gif",
  webp: "image/webp",
  txt: "text/plain",
  csv: "text/plain",
  md: "text/plain",
  log: "text/plain",
};
export const typeToShow = (fileName: string): string | undefined =>
  shownAs[fileName.split(".").pop()?.toLowerCase() ?? ""];

const textLimit = 200_000;

/** View (when the browser can) and download, for one version of a document. */
export function FileButtons({ id, version }: { id: string; version: DocumentVersion }) {
  const [shown, setShown] = useState(false);
  const [saving, setSaving] = useState(false);
  const save = async () => {
    setSaving(true);
    try {
      await documentsApi.download(id, version);
    } catch (error) {
      const { detail, title } = toProblem(error);
      toast.error(detail ?? title ?? "");
    } finally {
      setSaving(false);
    }
  };
  const type = typeToShow(version.fileName);
  return (
    <span className="flex justify-end gap-1">
      {type && (
        <Button
          variant="ghost"
          size="sm"
          aria-label={msg("edms.viewOne", { name: version.fileName })}
          onClick={() => setShown(true)}
        >
          <Eye aria-hidden />
          {msg("edms.view")}
        </Button>
      )}
      <Button
        variant="ghost"
        size="sm"
        loading={saving}
        aria-label={msg("edms.downloadOne", { name: version.fileName })}
        onClick={save}
      >
        <Download aria-hidden />
        {msg("edms.download")}
      </Button>
      {shown && type && (
        <Dialog
          open
          onOpenChange={(open) => !open && setShown(false)}
          title={version.fileName}
          className="sm:max-w-5xl"
          footer={
            <Button variant="secondary" loading={saving} onClick={save}>
              <Download aria-hidden />
              {msg("edms.download")}
            </Button>
          }
        >
          <FileContent id={id} version={version} type={type} />
        </Dialog>
      )}
    </span>
  );
}

function FileContent({ id, version, type }: { id: string; version: DocumentVersion; type: string }) {
  const file = useQuery({
    queryKey: ["edms-file", id, version.versionNo], // a version never changes
    queryFn: async () => {
      const blob = await documentsApi.file(id, version.versionNo);
      return type === "text/plain" ? await blob.text() : new Blob([blob], { type });
    },
    staleTime: Number.POSITIVE_INFINITY,
    gcTime: 0,
  });
  return (
    <QueryState query={file}>
      {(content) =>
        typeof content === "string" ? (
          <>
            <pre className="max-h-[56dvh] overflow-auto whitespace-pre-wrap break-words rounded border border-line p-3 text-sm">
              {content.slice(0, textLimit)}
            </pre>
            {content.length > textLimit && (
              <p className="mt-2 text-muted text-sm">{msg("edms.onlyBeginning")}</p>
            )}
          </>
        ) : (
          <BlobView blob={content} type={type} name={version.fileName} />
        )
      }
    </QueryState>
  );
}

/** A picture or a PDF that is in memory. */
export function BlobView({ blob, type, name }: { blob: Blob; type: string; name: string }) {
  const [url, setUrl] = useState("");
  useEffect(() => {
    const made = URL.createObjectURL(blob);
    setUrl(made);
    return () => URL.revokeObjectURL(made);
  }, [blob]);
  if (!url) return null;
  return type.startsWith("image/") ? (
    // biome-ignore lint/performance/noImgElement: a file in memory, nothing to fetch or optimise
    <img src={url} alt={name} className="mx-auto max-h-[56dvh] max-w-full rounded bg-white object-contain" />
  ) : (
    <>
      <iframe
        src={`${url}#navpanes=0`}
        title={name}
        className="h-[56dvh] w-full rounded border border-line bg-white"
      />
      <p className="mt-2 text-muted text-sm">{msg("edms.blank")}</p>
    </>
  );
}
