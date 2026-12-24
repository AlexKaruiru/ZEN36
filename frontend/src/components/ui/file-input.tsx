"use client";

import { FileUp } from "lucide-react";
import { useRef, useState } from "react";
import { cn } from "@/lib/cn";
import { formatSize } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { Button } from "./button";
import { useFieldControl } from "./field";

/** Chooses one file, or takes one dropped on it. Inside a <Field>. */
export function FileInput({
  value,
  onChange,
  accept,
}: {
  value: File | null;
  onChange: (file: File) => void;
  accept?: string;
}) {
  const { required, ...field } = useFieldControl();
  const input = useRef<HTMLInputElement>(null);
  const [over, setOver] = useState(false);
  const take = (file: File | undefined) => file && onChange(file);
  return (
    // biome-ignore lint/a11y/noStaticElementInteractions: dropping is only a shortcut for the button
    <div
      onDragOver={(e) => {
        e.preventDefault();
        setOver(true);
      }}
      onDragLeave={() => setOver(false)}
      onDrop={(e) => {
        e.preventDefault();
        setOver(false);
        take(e.dataTransfer.files[0]);
      }}
      className={cn(
        "relative flex flex-wrap items-center gap-3 rounded-md border border-line-strong border-dashed p-3",
        over && "border-primary bg-primary-soft",
      )}
    >
      <input
        {...field}
        ref={input}
        type="file"
        accept={accept}
        required={required && !value} // a dropped file is not in the input
        className="sr-only"
        tabIndex={-1}
        onChange={(e) => {
          take(e.target.files?.[0]);
          e.target.value = ""; // the same file again is a change too
        }}
      />
      <Button type="button" variant="secondary" size="sm" onClick={() => input.current?.click()}>
        <FileUp aria-hidden />
        {msg(value ? "fileInput.other" : "fileInput.choose")}
      </Button>
      <span className="min-w-0 flex-1 break-words text-sm">
        {value ? (
          <>
            {value.name} <span className="text-muted">{formatSize(value.size)}</span>
          </>
        ) : (
          <span className="text-muted">{msg("fileInput.drop")}</span>
        )}
      </span>
    </div>
  );
}
