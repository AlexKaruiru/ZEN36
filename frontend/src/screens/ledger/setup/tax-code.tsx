"use client";

import { useEffect, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { ChangeApproval, changeFacts } from "@/components/approval-actions";
import { useAccounts, useTaxCodes } from "@/components/ledger/pickers";
import { QueryState } from "@/components/query-state";
import {
  Badge,
  Button,
  Card,
  CardBody,
  EmptyState,
  Facts,
  PageHeader,
  StatusBadge,
  toast,
} from "@/components/ui";
import { useCan, useScreenTab } from "@/components/workspace/workspace";
import { setupApi } from "@/lib/api/ledger/finance";
import type { TaxCode } from "@/lib/api/types";
import { formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { TaxCodeDialog } from "./tax-codes";

export default function TaxCodeScreen() {
  const code = decodeURIComponent(useScreenTab().params.code ?? "");
  const codes = useTaxCodes();
  return (
    <QueryState query={codes}>
      {(all) => {
        const found = all.find((t) => t.code === code);
        if (found) return <TaxCodePage taxCode={found} />;
        return (
          <Card>
            <EmptyState title={msg("tax.unknown", { code })} />
          </Card>
        );
      }}
    </QueryState>
  );
}

function TaxCodePage({ taxCode }: { taxCode: TaxCode }) {
  const { code, name, isActive } = taxCode;
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(code), [setTitle, code]);
  const canEdit = useCan("fin.setup.edit");
  const [dialog, setDialog] = useState<"edit" | "active" | null>(null);
  const close = () => setDialog(null);
  const { data: accounts = [] } = useAccounts();
  const account = (of: string | null) => of && `${of} ${accounts.find((a) => a.code === of)?.name ?? ""}`;
  return (
    <>
      <PageHeader
        title={
          <span className="flex items-center gap-3">
            {code}
            <StatusBadge status={taxCode.status} />
            {!isActive && <Badge>{msg("common.inactive")}</Badge>}
          </span>
        }
        description={name}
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
            <ChangeApproval
              name={code}
              record={taxCode}
              permission="fin.setup.approve"
              effect={msg("tax.approveEffect")}
              decide={(decision, remarks) => setupApi.decideTaxCode(code, decision, remarks)}
              refresh={[["ledger", "tax-codes"]]}
            />
          </>
        }
      />
      <Card>
        <CardBody>
          <Facts
            items={[
              { label: msg("tax.rate"), value: `${formatNumber(taxCode.rate)}%` },
              { label: msg("tax.output"), value: account(taxCode.outputAccountCode) },
              { label: msg("tax.input"), value: account(taxCode.inputAccountCode) },
              ...changeFacts(taxCode),
            ]}
          />
        </CardBody>
      </Card>
      {dialog === "edit" && <TaxCodeDialog taxCode={taxCode} onClose={close} />}
      {dialog === "active" && (
        <ActionDialog
          open
          onClose={close}
          title={msg(isActive ? "party.deactivateTitle" : "party.activateTitle", { name: code })}
          description={msg(isActive ? "tax.deactivateBody" : "tax.activateBody")}
          submitLabel={msg(isActive ? "common.deactivate" : "common.activate")}
          action={() => setupApi.setTaxCodeActive(code, !isActive)}
          refresh={[["ledger", "tax-codes"]]}
          onDone={() => toast.success(msg("party.saved", { name: code }))}
        />
      )}
    </>
  );
}
