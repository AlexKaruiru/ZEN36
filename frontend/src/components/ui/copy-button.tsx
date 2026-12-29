"use client";

import { useState } from "react";
import { msg } from "@/lib/i18n/msg";
import { Button } from "./button";

/** Puts a text on the clipboard and says so. Where the browser does not allow it, the text on the page can be selected. */
export function CopyButton({ text }: { text: string }) {
  const [copied, setCopied] = useState<string | null>(null);
  const copy = () =>
    navigator.clipboard?.writeText(text).then(
      () => setCopied(text),
      () => setCopied(null),
    );
  return (
    <Button variant="secondary" onClick={copy}>
      {msg(copied === text ? "common.copied" : "common.copy")}
    </Button>
  );
}
