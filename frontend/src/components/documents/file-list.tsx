"use client";

import type { QueryKey } from "@tanstack/react-query";
import { type ReactNode, useState } from "react";
import { formatSize } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { ActionDialog } from "../action-dialog";
import { Button } from "../ui";
import { FileActions } from "./stored-file";

export interface KeptFile {
  id: string;
  fileName: string;
  sizeBytes: number;
  addedBy: string;
}

/** Files a module keeps itself: each to view, download and remove. */
export function FileList<T extends KeptFile>({
  files,
  title = (f) => f.fileName,
  load,
  download,
  canRemove,
  remove,
  removeBody,
  refresh,
}: {
  files: T[];
  /** The bold words; the name of the file unless given. */
  title?: (file: T) => ReactNode;
  load: (file: T) => Promise<Blob>;
  download: (file: T) => Promise<void>;
  canRemove: (file: T) => boolean;
  remove: (file: T) => Promise<void>;
  /** What happens then. */
  removeBody: string;
  refresh: QueryKey[];
}) {
  const [removing, setRemoving] = useState<T | null>(null);
  return (
    <>
      <ul className="space-y-1">
        {files.map((f) => (
          <li key={f.id} className="flex flex-wrap items-center gap-x-3 gap-y-1 text-sm">
            <span className="min-w-0 break-words font-medium">{title(f)}</span>
            <span className="text-muted">
              {formatSize(f.sizeBytes)}, {f.addedBy}
            </span>
            <span className="ml-auto flex flex-wrap">
              <FileActions
                name={f.fileName}
                fileKey={[f.id]}
                load={() => load(f)}
                download={() => download(f)}
              />
              {canRemove(f) && (
                <Button
                  variant="ghost"
                  size="sm"
                  aria-label={msg("fileList.removeOne", { name: f.fileName })}
                  onClick={() => setRemoving(f)}
                >
                  {msg("fileList.remove")}
                </Button>
              )}
            </span>
          </li>
        ))}
      </ul>
      {removing && (
        <ActionDialog
          open
          onClose={() => setRemoving(null)}
          title={msg("fileList.removeOne", { name: removing.fileName })}
          description={removeBody}
          submitLabel={msg("fileList.remove")}
          danger
          action={() => remove(removing)}
          refresh={refresh}
        />
      )}
    </>
  );
}
