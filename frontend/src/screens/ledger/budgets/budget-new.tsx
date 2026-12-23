"use client";

import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { PageHeader } from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import { msg } from "@/lib/i18n/msg";
import { BudgetForm } from "./form";

export default function NewBudgetScreen() {
  const { open } = useWorkspace();
  const queries = useQueryClient();
  const [form, setForm] = useState(0); // a new number is an empty form
  return (
    <>
      <PageHeader title={msg("budget.new")} description={msg("budget.new.intro")} />
      <BudgetForm
        key={form}
        onSaved={(saved) => {
          queries.invalidateQueries({ queryKey: ["ledger", "budgets"] });
          queries.setQueryData(["ledger", "budgets", saved.code], saved);
          setForm(form + 1);
          open(`/ledger/budgets/${saved.code}`);
        }}
      />
    </>
  );
}
