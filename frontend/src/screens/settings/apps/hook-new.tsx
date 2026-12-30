"use client";

import { useQuery, useQueryClient } from "@tanstack/react-query";
import { QueryState } from "@/components/query-state";
import { PageHeader } from "@/components/ui";
import { useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { appsApi } from "@/lib/api/settings/apps";
import { msg } from "@/lib/i18n/msg";
import { HookForm } from "./hook-form";

export default function NewHookScreen() {
  const id = useScreenTab().params.id ?? "";
  const { open } = useWorkspace();
  const queries = useQueryClient();
  const app = useQuery({ queryKey: ["iam", "apps", id], queryFn: () => appsApi.one(id) });
  return (
    <>
      <PageHeader title={msg("hook.new")} description={msg("hook.newIntro")} />
      <QueryState query={app}>
        {(a) => (
          <HookForm
            app={a}
            onSaved={(saved) => {
              queries.invalidateQueries({ queryKey: ["iam", "apps", id, "hooks"] });
              open(`/settings/apps/${id}/hooks/${saved.id}`);
            }}
          />
        )}
      </QueryState>
    </>
  );
}
