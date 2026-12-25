"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  Badge,
  Button,
  type Column,
  DataTable,
  EmptyState,
  Facts,
  PageHeader,
  toast,
} from "@/components/ui";
import { useCan } from "@/components/workspace/workspace";
import { hospitalApi, type Work } from "@/lib/api/hospital/hospital";
import { formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { quantityColumn, useWorklist, workColumns } from "./lab";
import { refresh, useHospitalChoices, useServices } from "./shared";

/** Dispensing also takes the medicine out of the store and books its cost. */
const afterDispensing = [...refresh, ["inv"], ["ledger"]];

export default function PharmacyScreen() {
  const canDispense = useCan("hms.pharmacy");
  const work = useWorklist("Pharmacy");
  const { data: services } = useServices();
  const { data: choices } = useHospitalChoices();
  const [giving, setGiving] = useState<Work | null>(null);
  const inStore = (w: Work) => {
    const item = services?.find((s) => s.code === w.serviceCode)?.itemCode;
    return choices?.items.find((i) => i.code === item);
  };
  const columns: Column<Work>[] = [
    ...workColumns,
    quantityColumn,
    {
      id: "inStore",
      accessorFn: (w) => inStore(w)?.quantity,
      header: msg("hospital.inStore"),
      meta: { numeric: true },
      cell: ({ row: { original: w } }) => {
        const stock = inStore(w);
        if (!stock) return null;
        const enough = stock.quantity >= w.quantity;
        return enough ? (
          formatNumber(stock.quantity)
        ) : (
          <Badge tone="danger">{msg("hospital.tooFew", { count: formatNumber(stock.quantity) })}</Badge>
        );
      },
    },
    {
      id: "actions",
      header: msg("common.action"),
      enableSorting: false,
      cell: ({ row: { original: w } }) => (
        <Button
          variant="ghost"
          size="sm"
          disabled={!choices?.pharmacyReady || (inStore(w)?.quantity ?? w.quantity) < w.quantity}
          aria-label={msg("hospital.dispense.title", { service: w.serviceName, name: w.patientName })}
          onClick={() => setGiving(w)}
        >
          {msg("hospital.dispense")}
        </Button>
      ),
    },
  ];
  return (
    <>
      <PageHeader title={msg("menu.hms.pharmacy")} description={msg("hospital.pharmacy.intro")} />
      {choices && !choices.pharmacyReady && (
        <Alert tone="warning" className="mb-4">
          {msg("hospital.pharmacy.notReady")}
        </Alert>
      )}
      <QueryState query={work}>
        {(all) => (
          <DataTable
            label={msg("menu.hms.pharmacy")}
            columns={canDispense ? columns : columns.slice(0, -1)}
            rows={all}
            rowId={(w) => w.orderId}
            empty={<EmptyState title={msg("hospital.pharmacy.empty")} />}
          />
        )}
      </QueryState>
      {giving && (
        <ActionDialog
          open
          onClose={() => setGiving(null)}
          title={msg("hospital.dispense.title", { service: giving.serviceName, name: giving.patientName })}
          description={msg("hospital.dispense.body")}
          submitLabel={msg("hospital.dispense")}
          action={() => hospitalApi.dispense(giving.orderId)}
          refresh={afterDispensing}
          onDone={() => toast.success(msg("hospital.dispensed", { service: giving.serviceName }))}
        >
          <Facts
            items={[
              {
                label: msg("doc.quantity"),
                value: `${formatNumber(giving.quantity)} ${inStore(giving)?.unit ?? ""}`,
              },
              { label: msg("hospital.dose"), value: giving.instructions, wide: true },
            ]}
          />
        </ActionDialog>
      )}
    </>
  );
}
