"use client";

import { FileUp } from "lucide-react";
import { msg } from "@/lib/i18n/msg";
import { Button } from "./ui";
import { useWorkspace } from "./workspace/workspace";

/** On a list whose records can come from Excel; `list` is its own address. Only for those who may add records. */
export function ImportButton({ list }: { list: string }) {
  const { open } = useWorkspace();
  return (
    <Button variant="secondary" onClick={() => open(`${list}/import`)}>
      <FileUp aria-hidden />
      {msg("import.button")}
    </Button>
  );
}
