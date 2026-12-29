"use client";

import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { PageHeader } from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import { msg } from "@/lib/i18n/msg";
import { AppForm } from "./form";

export default function NewConnectedAppScreen() {
  const { open } = useWorkspace();
  const queries = useQueryClient();
  const [form, setForm] = useState(0); // a new number is an empty form
  return (
    <>
      <PageHeader title={msg("app.new")} description={msg("app.newIntro")} />
      <AppForm
        key={form}
        onSaved={(saved) => {
          queries.setQueryData(["iam", "apps", saved.id], saved);
          queries.invalidateQueries({ queryKey: ["iam", "apps"] });
          setForm(form + 1);
          open(`/settings/apps/${saved.id}`);
        }}
      />
    </>
  );
}
