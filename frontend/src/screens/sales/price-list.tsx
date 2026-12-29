"use client";

import { useQuery } from "@tanstack/react-query";
import { FileUp } from "lucide-react";
import { useEffect, useMemo, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  AmountInput,
  Badge,
  Button,
  Checkbox,
  type Column,
  DataTable,
  EmptyState,
  Field,
  FileInput,
  Input,
  PageHeader,
  Select,
  Switch,
  Textarea,
  toast,
} from "@/components/ui";
import { useCan, useScreenTab } from "@/components/workspace/workspace";
import { type ListPrice, type PriceListPrices, pricesApi } from "@/lib/api/sales/quotes";
import { formatDate, formatMoney, formatNumber, parseAmount, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { ChoiceSelect, useChoices } from "./pickers";
import { PriceListBadge } from "./price-lists";
import { readPrices } from "./prices-file";

const states = { now: "success", coming: "primary", past: "neutral" } as const;
type When = keyof typeof states;

/** Of each item and quantity the price that started last is in force; those before it are history. */
export function whenOf(price: ListPrice, all: ListPrice[], now = today()): When {
  if (price.effectiveFrom > now) return "coming";
  const newer = all.some(
    (p) =>
      p.itemCode === price.itemCode &&
      p.minQuantity === price.minQuantity &&
      p.effectiveFrom > price.effectiveFrom &&
      p.effectiveFrom <= now,
  );
  return newer ? "past" : "now";
}

export default function PriceListScreen() {
  const code = decodeURIComponent(useScreenTab().params.code ?? "");
  const list = useQuery({ queryKey: ["sales", "price-list", code], queryFn: () => pricesApi.list(code) });
  return <QueryState query={list}>{(l) => <PriceListPage of={l} />}</QueryState>;
}

function PriceListPage({ of: { list, prices } }: { of: PriceListPrices }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(list.name), [setTitle, list.name]);
  const mayEdit = useCan("sales.prices.edit");
  const items = useChoices().data?.items ?? [];
  const [doing, setDoing] = useState<"list" | "price" | "import" | ListPrice | null>(null);
  const [history, setHistory] = useState(false);
  const nameOf = (code: string) => items.find((i) => i.code === code)?.name ?? code;
  const close = () => setDoing(null);

  const columns: Column<ListPrice>[] = [
    {
      id: "item",
      accessorFn: (p) => nameOf(p.itemCode),
      header: msg("doc.line"),
      meta: { primary: true },
    },
    { accessorKey: "itemCode", header: msg("ledger.col.code") },
    {
      accessorKey: "minQuantity",
      header: msg("price.fromQuantity"),
      meta: { numeric: true },
      cell: ({ row }) => (row.original.minQuantity > 0 ? formatNumber(row.original.minQuantity) : ""),
    },
    {
      accessorKey: "unitPrice",
      header: msg("doc.unitPrice"),
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.unitPrice),
    },
    {
      accessorKey: "effectiveFrom",
      header: msg("price.fromDay"),
      cell: ({ row }) => formatDate(row.original.effectiveFrom),
    },
    { accessorKey: "lastChangedBy", header: msg("approval.enteredBy") },
    {
      id: "when",
      accessorFn: (p) => msg(`price.when.${whenOf(p, prices)}`),
      header: msg("ledger.col.status"),
      cell: ({ row }) => {
        const when = whenOf(row.original, prices);
        return <Badge tone={states[when]}>{msg(`price.when.${when}`)}</Badge>;
      },
    },
  ];
  if (mayEdit) {
    columns.push({
      id: "action",
      header: msg("common.action"),
      enableSorting: false,
      cell: ({ row: { original: p } }) => (
        <Button
          variant="secondary"
          size="sm"
          aria-label={msg("price.removeOne", { item: nameOf(p.itemCode) })}
          onClick={() => setDoing(p)}
        >
          {msg("common.remove")}
        </Button>
      ),
    });
  }

  return (
    <>
      <PageHeader
        title={
          <span className="flex items-center gap-3">
            {list.name}
            <PriceListBadge list={list} />
          </span>
        }
        description={msg("price.listIntro", { currency: list.currencyCode })}
        actions={
          mayEdit && (
            <>
              <Button variant="secondary" onClick={() => setDoing("list")}>
                {msg("price.editList")}
              </Button>
              <Button variant="secondary" onClick={() => setDoing("import")}>
                <FileUp aria-hidden />
                {msg("price.import")}
              </Button>
              <Button onClick={() => setDoing("price")}>{msg("price.add")}</Button>
            </>
          )
        }
      />
      <DataTable
        label={msg("price.prices")}
        columns={columns}
        rows={history ? prices : prices.filter((p) => whenOf(p, prices) !== "past")}
        rowId={(p) => p.id}
        toolbar={
          <Select
            aria-label={msg("common.show")}
            value={history ? "all" : "now"}
            onChange={(e) => setHistory(e.target.value === "all")}
          >
            <option value="now">{msg("price.showNow")}</option>
            <option value="all">{msg("price.showAll")}</option>
          </Select>
        }
        empty={<EmptyState title={msg("price.noPrices")} />}
      />
      {doing === "list" && <EditDialog of={{ list, prices }} onClose={close} />}
      {doing === "price" && <PriceDialog code={list.code} onClose={close} />}
      {doing === "import" && <ImportDialog code={list.code} onClose={close} />}
      {doing && typeof doing === "object" && (
        <ActionDialog
          open
          onClose={close}
          title={msg("price.removeOne", { item: nameOf(doing.itemCode) })}
          description={msg("price.removeBody")}
          submitLabel={msg("common.remove")}
          danger
          action={() => pricesApi.removePrice(list.code, doing.id)}
          refresh={[["sales"]]}
          onDone={() => toast.success(msg("price.removed"))}
        />
      )}
    </>
  );
}

function EditDialog({ of: { list }, onClose }: { of: PriceListPrices; onClose: () => void }) {
  const [form, setForm] = useState({
    name: list.name,
    isDefault: list.isDefault,
    isActive: list.isActive,
  });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("price.editList")}
      description={!form.isActive && msg("price.inactiveBody")}
      submitLabel={msg("price.saveList")}
      action={() => pricesApi.update(list.code, { ...form, name: form.name.trim() })}
      refresh={[["sales"]]}
      onDone={(l) => toast.success(msg("party.saved", { name: l.list.name }))}
    >
      <Field label={msg("ledger.col.name")} required>
        <Input value={form.name} maxLength={100} onChange={(e) => set({ name: e.target.value })} />
      </Field>
      <Switch
        label={msg("common.active")}
        checked={form.isActive}
        onCheckedChange={(isActive) => set({ isActive, isDefault: isActive && form.isDefault })}
      />
      <Checkbox
        label={msg("price.makeDefault")}
        checked={form.isDefault}
        disabled={!form.isActive}
        onCheckedChange={(on) => set({ isDefault: on === true })}
      />
    </ActionDialog>
  );
}

function PriceDialog({ code, onClose }: { code: string; onClose: () => void }) {
  const [form, setForm] = useState({ itemCode: "", unitPrice: "", minQuantity: "", from: today() });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("price.add")}
      description={msg("price.addBody")}
      submitLabel={msg("price.save")}
      action={() =>
        pricesApi.setPrices(code, [
          {
            itemCode: form.itemCode,
            unitPrice: parseAmount(form.unitPrice),
            minQuantity: form.minQuantity ? parseAmount(form.minQuantity) : 0,
            effectiveFrom: form.from,
          },
        ])
      }
      refresh={[["sales"]]}
      onDone={() => toast.success(msg("price.saved", { count: 1 }))}
    >
      <Field label={msg("doc.line")} required>
        <ChoiceSelect of="items" value={form.itemCode} onChange={(itemCode) => set({ itemCode })} />
      </Field>
      <div className="grid grid-cols-2 gap-4">
        <Field label={msg("doc.unitPrice")} required hint={msg("price.beforeTax")}>
          <AmountInput value={form.unitPrice} onChange={(e) => set({ unitPrice: e.target.value })} />
        </Field>
        <Field label={msg("price.fromQuantity")} hint={msg("price.fromQuantityHint")}>
          <AmountInput value={form.minQuantity} onChange={(e) => set({ minQuantity: e.target.value })} />
        </Field>
      </div>
      <Field label={msg("price.fromDay")} required className="max-w-48">
        <Input type="date" value={form.from} onChange={(e) => set({ from: e.target.value })} />
      </Field>
    </ActionDialog>
  );
}

/** Reads the prices in the browser and sends them only when every row can be read. */
function ImportDialog({ code, onClose }: { code: string; onClose: () => void }) {
  const { data: choices } = useChoices();
  const known = useMemo(() => new Set(choices?.items.map((i) => i.code)), [choices]);
  const [from, setFrom] = useState(today);
  const [chosen, setChosen] = useState<File | null>(null);
  const [text, setText] = useState("");
  const file = readPrices(text, from, known);
  const shown = file.problems.slice(0, 5);
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("price.import")}
      description={msg("price.importBody")}
      submitLabel={msg("price.importSubmit", { count: file.prices.length })}
      disabled={file.prices.length === 0 || file.problems.length > 0}
      action={() => pricesApi.setPrices(code, file.prices)}
      refresh={[["sales"]]}
      onDone={() => toast.success(msg("price.saved", { count: file.prices.length }))}
    >
      <Field label={msg("price.fromDay")} required className="max-w-48">
        <Input type="date" value={from} onChange={(e) => setFrom(e.target.value)} />
      </Field>
      <Field label={msg("price.file")}>
        <FileInput
          value={chosen}
          accept=".csv,.txt,.tsv,text/csv,text/plain"
          onChange={async (f) => {
            setChosen(f);
            setText(await f.text());
          }}
        />
      </Field>
      <Field label={msg("bank.import.paste")} hint={msg("price.importHint")}>
        <Textarea
          rows={5}
          value={text}
          spellCheck={false}
          className="whitespace-pre font-mono text-xs"
          onChange={(e) => {
            setChosen(null);
            setText(e.target.value);
          }}
        />
      </Field>
      {file.noHeader && <Alert tone="warning">{msg("price.noHeader")}</Alert>}
      {file.problems.length > 0 && (
        <Alert tone="danger" title={msg("bank.import.problems", { count: file.problems.length })}>
          <ul>
            {shown.map((p) => (
              <li key={p.row}>{msg(`price.bad.${p.reason}`, { row: p.row })}</li>
            ))}
            {file.problems.length > shown.length && <li>…</li>}
          </ul>
        </Alert>
      )}
    </ActionDialog>
  );
}
