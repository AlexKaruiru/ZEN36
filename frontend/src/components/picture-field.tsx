"use client";

import { Trash2, Upload } from "lucide-react";
import { useRef, useState } from "react";
import { msg } from "@/lib/i18n/msg";
import { shrinkPicture } from "@/lib/picture";
import { Button } from "./ui/button";

interface PictureFieldProps {
  label: string;
  hint?: string;
  /** A data URL. */
  value: string | null;
  onChange: (value: string | null) => void;
  /** The most characters the backend takes. */
  limit: number;
}

/** Chooses a picture, makes it small enough and shows it, on white as on paper. */
export function PictureField({ label, hint, value, onChange, limit }: PictureFieldProps) {
  const input = useRef<HTMLInputElement>(null);
  const [busy, setBusy] = useState(false);
  const [bad, setBad] = useState(false);
  const choose = async (file: File | undefined) => {
    if (!file) return;
    setBusy(true);
    setBad(false);
    try {
      onChange(await shrinkPicture(file, limit));
    } catch {
      setBad(true);
    } finally {
      setBusy(false);
    }
  };
  return (
    <fieldset className="space-y-2">
      <legend className="font-medium text-sm">{label}</legend>
      {value && (
        // biome-ignore lint/performance/noImgElement: a data URL, nothing to fetch or optimise
        <img
          src={value}
          alt={label}
          className="max-h-20 max-w-60 rounded border border-line bg-white object-contain p-2"
        />
      )}
      <div className="flex flex-wrap gap-2">
        <input
          ref={input}
          type="file"
          accept="image/png,image/jpeg,image/webp"
          className="sr-only"
          tabIndex={-1}
          aria-label={label}
          onChange={(e) => {
            choose(e.target.files?.[0]);
            e.target.value = ""; // the same file again is a change too
          }}
        />
        <Button type="button" variant="secondary" loading={busy} onClick={() => input.current?.click()}>
          <Upload aria-hidden />
          {msg(value ? "picture.replace" : "picture.choose")}
        </Button>
        {value && (
          <Button type="button" variant="ghost" onClick={() => onChange(null)}>
            <Trash2 aria-hidden />
            {msg("picture.remove")}
          </Button>
        )}
      </div>
      {bad ? (
        <p role="alert" className="text-danger text-sm">
          {msg("picture.bad")}
        </p>
      ) : (
        hint && <p className="text-muted text-sm">{hint}</p>
      )}
    </fieldset>
  );
}
