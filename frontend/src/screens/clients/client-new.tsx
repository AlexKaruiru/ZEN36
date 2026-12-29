"use client";

import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { PageHeader } from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import { msg } from "@/lib/i18n/msg";
import { ClientForm } from "./form";

export default function NewClientScreen() {
  const { open } = useWorkspace();
  const queries = useQueryClient();
  const [form, setForm] = useState(0); // a new number is an empty form
  return (
    <>
      <PageHeader title={msg("client.new")} description={msg("client.newIntro")} />
      <ClientForm
        key={form}
        onSaved={(saved) => {
          queries.setQueryData(["clients", saved.id], saved);
          queries.invalidateQueries({ queryKey: ["clients"], exact: true });
          setForm(form + 1);
          open(`/clients/${saved.id}`);
        }}
      />
    </>
  );
}
