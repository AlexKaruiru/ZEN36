"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { ExpiryBadge } from "@/components/inventory/expiry-badge";
import {
  useBalances,
  useBatches,
  useItemGroups,
  useItems,
  useStockAccounts,
  useWarehouseNames,
  useWarehouses,
} from "@/components/inventory/pickers";
import { QueryState } from "@/components/query-state";
import {
  Badge,
  Button,
  Card,
  CardBody,
  type Column,
  DataTable,
  DateRange,
  EmptyState,
  Facts,
  PageHeader,
  Section,
  Select,
  toast,
} from "@/components/ui";
import { useCan, useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import {
  type BatchOnHand,
  type Item,
  type StockBalance,
  type StockMove,
  stockApi,
} from "@/lib/api/inventory/stock";
import { addDays, formatDate, formatMoney, formatNumber, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { ItemDialog } from "./item-dialog";
import { SellingDialog } from "./selling-dialog";
import { batchPath, paths } from "./shared";

export default function ItemScreen() {
  const code = decodeURIComponent(useScreenTab().params.code ?? "");
  const items = useItems();
  return (
    <QueryState query={items}>
      {(all) => {
        const item = all.find((i) => i.code === code);
        if (item) return <ItemPage item={item} />;
        return (
          <Card>
            <EmptyState title={msg("item.unknown", { code })} />
          </Card>
        );
      }}
    </QueryState>
  );
}

function ItemPage({ item }: { item: Item }) {
  const { code, name, isActive } = item;
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(name), [setTitle, name]);
  const canEdit = useCan("inv.setup.edit");
  const [dialog, setDialog] = useState<"edit" | "active" | "selling" | null>(null);
  const { data: balances } = useBalances({ itemCode: code });
  const { data: accounts = [] } = useStockAccounts();
  const names = useWarehouseNames();
  const account = (wanted: string) => `${wanted} ${accounts.find((a) => a.code === wanted)?.name ?? ""}`;

  const quantity = balances?.reduce((sum, b) => sum + b.quantity, 0) ?? 0;
  const value = balances?.reduce((sum, b) => sum + b.value, 0) ?? 0;
  const close = () => setDialog(null);
  const columns: Column<StockBalance>[] = [
    {
      id: "warehouse",
      accessorFn: (b) => names.get(b.warehouseCode) ?? b.warehouseCode,
      header: msg("stock.warehouse"),
      meta: { primary: true },
    },
    {
      accessorKey: "quantity",
      header: msg("stock.onHand"),
      meta: { numeric: true },
      cell: ({ row }) => formatNumber(row.original.quantity),
    },
    {
      accessorKey: "reserved",
      header: msg("stock.reserved"),
      meta: { numeric: true },
      cell: ({ row }) => row.original.reserved > 0 && formatNumber(row.original.reserved),
    },
    {
      accessorKey: "averageCost",
      header: msg("stock.averageCost"),
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.averageCost),
    },
    {
      accessorKey: "value",
      header: msg("stock.value"),
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.value),
    },
  ];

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
          canEdit && (
            <>
              <Button variant="secondary" onClick={() => setDialog("active")}>
                {msg(isActive ? "common.deactivate" : "common.activate")}
              </Button>
              <Button variant="secondary" onClick={() => setDialog("edit")}>
                {msg("common.edit")}
              </Button>
            </>
          )
        }
      />
      <div className="space-y-8">
        <Card>
          <CardBody>
            <Facts
              items={[
                { label: msg("stock.onHand"), value: balances && `${formatNumber(quantity)} ${item.unit}` },
                { label: msg("stock.value"), value: balances && formatMoney(value) },
                {
                  label: msg("stock.reorderLevel"),
                  value: item.reorderLevel !== null && formatNumber(item.reorderLevel),
                },
                { label: msg("item.weight"), value: item.weight !== null && formatNumber(item.weight) },
                { label: msg("item.inventoryAccount"), value: account(item.inventoryAccountCode) },
                { label: msg("item.adjustmentAccount"), value: account(item.adjustmentAccountCode) },
              ]}
            />
          </CardBody>
        </Card>
        <Selling item={item} onEdit={canEdit ? () => setDialog("selling") : undefined} />
        {balances && balances.length > 1 && (
          <Section title={msg("menu.inv.warehouses")}>
            <DataTable
              label={msg("menu.inv.warehouses")}
              columns={columns}
              rows={balances}
              rowId={(b) => b.warehouseCode}
              searchable={false}
            />
          </Section>
        )}
        {item.tracksBatches && <Batches item={item} />}
        <StockCard item={item} />
      </div>
      {dialog === "edit" && <ItemDialog item={item} hasStock={quantity !== 0} onClose={close} />}
      {dialog === "selling" && <SellingDialog item={item} onClose={close} />}
      {dialog === "active" && (
        <ActionDialog
          open
          onClose={close}
          title={msg(isActive ? "party.deactivateTitle" : "party.activateTitle", { name })}
          description={msg(isActive ? "item.deactivateBody" : "item.activateBody")}
          submitLabel={msg(isActive ? "common.deactivate" : "common.activate")}
          action={() => stockApi.updateItem(code, { ...item, isActive: !isActive })}
          refresh={[["inv"]]}
          onDone={() => toast.success(msg("party.saved", { name }))}
        />
      )}
    </>
  );
}

function Selling({ item, onEdit }: { item: Item; onEdit?: () => void }) {
  const { data: groups = [] } = useItemGroups();
  return (
    <Section
      title={msg("selling.title")}
      actions={
        onEdit && (
          <Button variant="secondary" size="sm" onClick={onEdit}>
            {msg("selling.edit")}
          </Button>
        )
      }
    >
      <Card>
        <CardBody>
          <Facts
            items={[
              {
                label: msg("selling.price"),
                value: item.price === null ? msg("selling.none") : formatMoney(item.price),
              },
              { label: msg("selling.tax"), value: item.taxCode },
              {
                label: msg("selling.group"),
                value:
                  item.groupCode && (groups.find((g) => g.code === item.groupCode)?.name ?? item.groupCode),
              },
              { label: msg("selling.barcodes"), value: item.barcodes.join(", ") },
              ...item.packs.map((p) => ({
                label: msg("selling.packOf", { name: p.name, quantity: formatNumber(p.quantity) }),
                value: [
                  p.price != null
                    ? formatMoney(p.price)
                    : item.price !== null && formatMoney(item.price * p.quantity),
                  ...(p.barcodes ?? []),
                ]
                  .filter(Boolean)
                  .join(", "),
              })),
            ]}
          />
        </CardBody>
      </Card>
    </Section>
  );
}

/** What there is of each batch, and how long it can still be sold. */
function Batches({ item }: { item: Item }) {
  const { open } = useWorkspace();
  const batches = useBatches({ itemCode: item.code });
  const names = useWarehouseNames();
  const columns: Column<BatchOnHand>[] = [
    { accessorKey: "batch", header: msg("batch.number"), meta: { primary: true } },
    {
      accessorKey: "expiryDate",
      header: msg("batch.expires"),
      cell: ({ row: { original: b } }) => (b.expiryDate ? formatDate(b.expiryDate) : msg("batch.noExpiry")),
    },
    {
      accessorKey: "daysLeft",
      header: msg("batch.left"),
      cell: ({ row }) => <ExpiryBadge daysLeft={row.original.daysLeft} />,
    },
    {
      id: "warehouse",
      accessorFn: (b) => names.get(b.warehouseCode) ?? b.warehouseCode,
      header: msg("stock.warehouse"),
    },
    {
      accessorKey: "quantity",
      header: msg("stock.onHand"),
      meta: { numeric: true },
      cell: ({ row }) => formatNumber(row.original.quantity),
    },
  ];
  return (
    <Section title={msg("batch.many")}>
      <QueryState query={batches}>
        {(rows) => (
          <DataTable
            label={msg("batch.many")}
            columns={columns}
            rows={rows}
            rowId={(b) => `${b.batch} ${b.warehouseCode}`}
            onRowClick={(b) => open(batchPath(b))}
            searchable={false}
            empty={<EmptyState title={msg("stock.balances.empty")} />}
          />
        )}
      </QueryState>
    </Section>
  );
}

/** Every movement, newest first, with what was in that warehouse after it. */
function StockCard({ item }: { item: Item }) {
  const { open } = useWorkspace();
  const { data: warehouses = [] } = useWarehouses();
  const names = useWarehouseNames();
  const [warehouseCode, setWarehouseCode] = useState("");
  const [period, setPeriod] = useState(() => ({ from: addDays(today(), -90), to: "" }));
  const filter = { warehouseCode, start: period.from, end: period.to };
  const moves = useQuery({
    queryKey: ["inv", "moves", item.code, filter],
    queryFn: () => stockApi.moves(item.code, filter),
    placeholderData: (previous) => previous,
  });
  const columns: Column<StockMove>[] = [
    { accessorKey: "documentNumber", header: msg("ledger.col.number"), meta: { primary: true } },
    {
      accessorKey: "date",
      header: msg("ledger.journal.date"),
      cell: ({ row }) => formatDate(row.original.date),
    },
    { id: "kind", accessorFn: (m) => msg(`stock.kind.${m.kind}`), header: msg("stock.what") },
    {
      id: "warehouse",
      accessorFn: (m) => names.get(m.warehouseCode) ?? m.warehouseCode,
      header: msg("stock.warehouse"),
    },
    {
      accessorKey: "quantity",
      header: msg("doc.quantity"),
      meta: { numeric: true },
      cell: ({ row: { original: m } }) => `${m.quantity > 0 ? "+" : ""}${formatNumber(m.quantity)}`,
    },
    {
      accessorKey: "value",
      header: msg("stock.value"),
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.value),
    },
    {
      accessorKey: "quantityAfter",
      header: msg("stock.after"),
      meta: { numeric: true },
      cell: ({ row }) => formatNumber(row.original.quantityAfter),
    },
  ];
  return (
    <Section title={msg("stock.card")}>
      <QueryState query={moves}>
        {(rows) => (
          <DataTable
            label={msg("stock.card")}
            columns={columns}
            rows={[...rows].reverse()}
            rowId={(m) => `${m.documentId} ${m.warehouseCode}`}
            onRowClick={(m) => open(`${paths.documents}/${m.documentId}`)}
            searchable={false}
            toolbar={
              <>
                <DateRange value={period} onChange={setPeriod} />
                {warehouses.length > 1 && (
                  <Select
                    aria-label={msg("stock.warehouse")}
                    value={warehouseCode}
                    onChange={(e) => setWarehouseCode(e.target.value)}
                  >
                    <option value="">{msg("stock.allWarehouses")}</option>
                    {warehouses.map((w) => (
                      <option key={w.code} value={w.code}>
                        {w.name}
                      </option>
                    ))}
                  </Select>
                )}
              </>
            }
            empty={<EmptyState title={msg("stock.noMoves")} />}
          />
        )}
      </QueryState>
    </Section>
  );
}
