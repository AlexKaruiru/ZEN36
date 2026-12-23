"use client";

import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { ChangeApproval, changeFacts } from "@/components/approval-actions";
import { useAccounts } from "@/components/ledger/pickers";
import { QueryState } from "@/components/query-state";
import {
  Button,
  Card,
  CardBody,
  type Column,
  DataTable,
  Facts,
  PageHeader,
  Section,
  StatusBadge,
} from "@/components/ui";
import { useCan, useScreenTab } from "@/components/workspace/workspace";
import { type PostingRule, setupApi } from "@/lib/api/ledger/finance";
import { msg } from "@/lib/i18n/msg";
import { PostingRuleForm } from "./posting-rule-form";

export default function PostingRuleScreen() {
  const code = useScreenTab().params.code ?? "";
  const rule = useQuery({ queryKey: ["ledger", "posting-rules", code], queryFn: () => setupApi.rule(code) });
  return <QueryState query={rule}>{(r) => <PostingRulePage rule={r} />}</QueryState>;
}

function PostingRulePage({ rule }: { rule: PostingRule }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(rule.code), [setTitle, rule.code]);
  const queries = useQueryClient();
  const canEdit = useCan("fin.setup.edit");
  const [editing, setEditing] = useState(false);
  const { data: accounts = [] } = useAccounts();
  if (editing) {
    return (
      <>
        <PageHeader title={msg("party.edit", { name: rule.code })} description={msg("approval.changeHint")} />
        <PostingRuleForm
          rule={rule}
          onCancel={() => setEditing(false)}
          onSaved={(saved) => {
            queries.setQueryData(["ledger", "posting-rules", saved.code], saved);
            queries.invalidateQueries({ queryKey: ["ledger", "posting-rules"] });
            setEditing(false);
          }}
        />
      </>
    );
  }
  const columns: Column<PostingRule["lines"][number]>[] = [
    {
      id: "account",
      accessorFn: (l) => `${l.accountCode} ${accounts.find((a) => a.code === l.accountCode)?.name ?? ""}`,
      header: msg("ledger.col.account"),
      meta: { primary: true },
    },
    { accessorKey: "side", header: msg("rule.side") },
    { accessorKey: "amountKey", header: msg("rule.amount") },
    { accessorKey: "memo", header: msg("ledger.col.memo") },
  ];
  return (
    <>
      <PageHeader
        title={
          <span className="flex flex-wrap items-center gap-3 break-all">
            {rule.code}
            <StatusBadge status={rule.status} />
          </span>
        }
        description={rule.description}
        actions={
          <>
            {canEdit && (
              <Button variant="secondary" onClick={() => setEditing(true)}>
                {msg("common.edit")}
              </Button>
            )}
            <ChangeApproval
              name={rule.code}
              record={rule}
              permission="fin.setup.approve"
              effect={msg("rule.approveEffect")}
              decide={(decision, remarks) => setupApi.decideRule(rule.code, decision, remarks)}
              refresh={[["ledger", "posting-rules"]]}
            />
          </>
        }
      />
      <div className="space-y-8">
        <Card>
          <CardBody>
            <Facts
              items={changeFacts({
                ...rule,
                verifiedBy: rule.verifiedBy ?? null,
                verifierRemarks: rule.verifierRemarks ?? null,
              })}
            />
          </CardBody>
        </Card>
        <Section title={msg("ledger.journal.lines")}>
          <DataTable
            label={msg("ledger.journal.lines")}
            columns={columns}
            rows={rule.lines}
            rowId={(l) => String(l.lineNo)}
            searchable={false}
          />
        </Section>
      </div>
    </>
  );
}
