"use client";

import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { PageHeader } from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import { msg } from "@/lib/i18n/msg";
import { RoleForm } from "./form";

export default function NewRoleScreen() {
  const { open } = useWorkspace();
  const queries = useQueryClient();
  const [form, setForm] = useState(0); // a new number is an empty form
  return (
    <>
      <PageHeader title={msg("role.new")} description={msg("role.newIntro")} />
      <RoleForm
        key={form}
        onSaved={(saved) => {
          queries.invalidateQueries({ queryKey: ["iam", "roles"] });
          queries.setQueryData(["iam", "roles", saved.id], saved);
          setForm(form + 1);
          open(`/settings/roles/${saved.id}`);
        }}
      />
    </>
  );
}
