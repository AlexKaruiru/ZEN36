"use client";

import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { PageHeader } from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import { msg } from "@/lib/i18n/msg";
import { PostingRuleForm } from "./posting-rule-form";

export default function NewPostingRuleScreen() {
  const { open } = useWorkspace();
  const queries = useQueryClient();
  const [form, setForm] = useState(0); // a new number is an empty form
  return (
    <>
      <PageHeader title={msg("rule.new")} description={msg("rule.new.intro")} />
      <PostingRuleForm
        key={form}
        onSaved={(saved) => {
          queries.invalidateQueries({ queryKey: ["ledger", "posting-rules"] });
          queries.setQueryData(["ledger", "posting-rules", saved.code], saved);
          setForm(form + 1);
          open(`/ledger/setup/posting-rules/${saved.code}`);
        }}
      />
    </>
  );
}
