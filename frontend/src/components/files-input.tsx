"use client";

import { Paperclip, X } from "lucide-react";
import { useRef } from "react";
import { formatSize } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { Button } from "./ui";

/** Several files to send along with something: added one after the other, or together. For exactly one: FileInput. */
export function FilesInput({ value, onChange }: { value: File[]; onChange: (files: File[]) => void }) {
  const input = useRef<HTMLInputElement>(null);
  return (
    <div className="space-y-2">
      <input
        ref={input}
        type="file"
        multiple
        aria-label={msg("fileInput.several")}
        className="sr-only"
        tabIndex={-1}
        onChange={(e) => {
          onChange([...value, ...(e.target.files ?? [])]);
          e.target.value = ""; // the same file again is a change too
        }}
      />
      {value.length > 0 && (
        <ul className="space-y-1">
          {value.map((file, i) => (
            // biome-ignore lint/suspicious/noArrayIndexKey: the same file may be there twice
            <li key={i} className="flex items-center gap-2 text-sm">
              <span className="min-w-0 break-words">{file.name}</span>
              <span className="shrink-0 text-muted">{formatSize(file.size)}</span>
              <Button
                type="button"
                variant="ghost"
                size="sm"
                aria-label={msg("fileInput.leaveOut", { name: file.name })}
                onClick={() => onChange(value.filter((_, at) => at !== i))}
              >
                <X aria-hidden />
              </Button>
            </li>
          ))}
        </ul>
      )}
      <Button type="button" variant="secondary" size="sm" onClick={() => input.current?.click()}>
        <Paperclip aria-hidden />
        {msg("fileInput.several")}
      </Button>
    </div>
  );
}
