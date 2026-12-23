"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { useBankAccounts } from "@/components/ledger/bank";
import { useAccounts } from "@/components/ledger/pickers";
import { QueryState } from "@/components/query-state";
import {
  Badge,
  Button,
  Card,
  CardBody,
  DataTable,
  EmptyState,
  Facts,
  PageHeader,
  Section,
  toast,
} from "@/components/ui";
import { useCan, useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { type BankAccount, bankApi } from "@/lib/api/ledger/bank";
import { formatMoney, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { BankAccountDialog } from "./account-dialog";
import { entryColumns } from "./shared";

export default function BankAccountScreen() {
  const code = useScreenTab().params.code ?? "";
  const banks = useBankAccounts();
  return (
    <QueryState query={banks}>
      {(all) => {
        const account = all.find((b) => b.code === code);
        if (account) return <BankAccountPage account={account} />;
        return (
          <Card>
            <EmptyState title={msg("bank.unknown", { code })} />
          </Card>
        );
      }}
    </QueryState>
  );
}

function BankAccountPage({ account }: { account: BankAccount }) {
  const { code, name, isActive } = account;
  const { setTitle } = useScreenTab();
  const { open } = useWorkspace();
  useEffect(() => setTitle(name), [setTitle, name]);
  const canEdit = useCan("fin.bank.edit");
  const [dialog, setDialog] = useState<"edit" | "active" | null>(null);
  const close = () => setDialog(null);
  const { data: banks = [] } = useBankAccounts();
  const { data: accounts = [] } = useAccounts();
  const gl = accounts.find((a) => a.code === account.glAccountCode);
  const asOf = today();
  const { data: balances } = useQuery({
    queryKey: ["ledger", "bank", "reconciliation", code, asOf],
    queryFn: () => bankApi.reconciliation(code, asOf),
  });
  const entries = useQuery({
    queryKey: ["ledger", "bank", "entries", { account: code }],
    queryFn: () => bankApi.entries(code),
  });
  const money = (value?: number) => value !== undefined && `${formatMoney(value)} ${account.currencyCode}`;

  return (
    <>
      <PageHeader
        title={
          <span className="flex items-center gap-3">
            {name}
            {!isActive && <Badge>{msg("common.inactive")}</Badge>}
          </span>
        }
        description={code}
        actions={
          <>
            {canEdit && (
              <>
                <Button variant="secondary" onClick={() => setDialog("active")}>
                  {msg(isActive ? "common.deactivate" : "common.activate")}
                </Button>
                <Button variant="secondary" onClick={() => setDialog("edit")}>
                  {msg("common.edit")}
                </Button>
              </>
            )}
            <Button onClick={() => open(`/ledger/bank/reconciliation/${code}`)}>
              {msg("bank.reconcile")}
            </Button>
          </>
        }
      />
      <div className="space-y-8">
        <Card>
          <CardBody>
            <Facts
              items={[
                { label: msg("bank.bookBalance"), value: money(balances?.bookBalance) },
                { label: msg("bank.statementBalance"), value: money(balances?.statementBalance) },
                { label: msg("bank.bankName"), value: account.bankName },
                { label: msg("bank.last4"), value: account.accountNumberLast4 },
                { label: msg("bank.glAccount"), value: `${account.glAccountCode} ${gl?.name ?? ""}` },
              ]}
            />
          </CardBody>
        </Card>
        <Section title={msg("menu.fin.bank_entries")}>
          <QueryState query={entries}>
            {(rows) => (
              <DataTable
                label={msg("menu.fin.bank_entries")}
                columns={entryColumns(banks, accounts, code)}
                rows={rows}
                rowId={(e) => e.id}
                onRowClick={(e) => open(`/ledger/bank/entries/${e.id}`)}
                searchable={rows.length > 10}
                pageSize={10}
                empty={<EmptyState title={msg("bank.entries.empty")} />}
              />
            )}
          </QueryState>
        </Section>
      </div>
      {dialog === "edit" && <BankAccountDialog account={account} onClose={close} />}
      {dialog === "active" && (
        <ActionDialog
          open
          onClose={close}
          title={msg(isActive ? "party.deactivateTitle" : "party.activateTitle", { name })}
          description={msg(isActive ? "bank.deactivateBody" : "bank.activateBody")}
          submitLabel={msg(isActive ? "common.deactivate" : "common.activate")}
          action={() => bankApi.setAccountActive(code, !isActive)}
          refresh={[["ledger", "bank", "accounts"]]}
          onDone={() => toast.success(msg("party.saved", { name }))}
        />
      )}
    </>
  );
}
