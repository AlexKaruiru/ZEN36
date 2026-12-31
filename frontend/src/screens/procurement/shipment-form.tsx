"use client";

import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { AddLine, RemoveLine } from "@/components/line-buttons";
import { ProblemMessage } from "@/components/problem-message";
import { QueryState } from "@/components/query-state";
import {
  Button,
  Card,
  CardBody,
  CardFooter,
  Combobox,
  Field,
  Input,
  PageHeader,
  Section,
  Select,
  SuggestInput,
  toast,
} from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { purchasingApi, type Shipment, type ShipmentRequest } from "@/lib/api/procurement/purchasing";
import { msg } from "@/lib/i18n/msg";
import { CostLines, costLines, costsComplete, toCosts } from "./cost-lines";
import { isOpen, paths, useOrders } from "./shared";

interface PaperLine {
  key: number;
  kind: string;
  number: string;
  receivedOn: string;
}
const usualPapers = [
  msg("ship.paper.invoice"),
  msg("ship.paper.packingList"),
  msg("ship.paper.billOfLading"),
  msg("ship.paper.origin"),
];
const otherPapers = [
  msg("ship.paper.conformity"),
  msg("ship.paper.declaration"),
  msg("ship.paper.insurance"),
  msg("ship.paper.release"),
];

const texts = [
  "carrier",
  "transportNumber",
  "containers",
  "port",
  "agent",
  "declarationNumber",
  "entryNumber",
  "notes",
] as const;
const lengths: Partial<Record<(typeof texts)[number], number>> = {
  transportNumber: 50,
  containers: 200,
  declarationNumber: 50,
  entryNumber: 50,
  notes: 500,
};
const dates = ["departedOn", "expectedOn", "arrivedOn", "freeUntil", "clearedOn"] as const;
type Details = Record<(typeof texts)[number] | (typeof dates)[number], string> & Pick<Shipment, "mode">;

const detailsOf = (s?: Shipment): Details => ({
  ...(Object.fromEntries([...texts, ...dates].map((k) => [k, s?.[k] ?? ""])) as Omit<Details, "mode">),
  mode: s?.mode ?? "Sea",
});

export default function NewShipmentScreen() {
  return <ShipmentForm />;
}

export function ChangeShipmentScreen() {
  const id = useScreenTab().params.id ?? "";
  const found = useQuery({ queryKey: ["proc", "shipment", id], queryFn: () => purchasingApi.shipment(id) });
  return <QueryState query={found}>{(s) => <ShipmentForm changing={s} />}</QueryState>;
}

function ShipmentForm({ changing }: { changing?: Shipment }) {
  const { params, setUnsaved, close } = useScreenTab();
  const { open } = useWorkspace();
  const queries = useQueryClient();
  const { busy, problem, run } = useSubmit();
  const { data: orders = [] } = useOrders(true);
  const [details, setDetails] = useState(() => detailsOf(changing));
  // An order's page starts a file for that order.
  const [orderIds, setOrderIds] = useState<string[]>(
    () => changing?.orders.map((o) => o.orderId) ?? (params.order ? [params.order] : []),
  );
  const [papers, setPapers] = useState<PaperLine[]>(() =>
    (changing?.papers ?? usualPapers.map((kind) => ({ kind, number: null, receivedOn: null }))).map(
      (p, i) => ({ key: i + 1, kind: p.kind, number: p.number ?? "", receivedOn: p.receivedOn ?? "" }),
    ),
  );
  const [costs, setCosts] = useState(() => costLines(changing?.costs ?? []));

  const set = (patch: Partial<Details>) => {
    setDetails((d) => ({ ...d, ...patch }));
    setUnsaved(true);
  };
  const setPaper = (key: number, patch: Partial<PaperLine>) => {
    setPapers(papers.map((p) => (p.key === key ? { ...p, ...patch } : p)));
    setUnsaved(true);
  };
  const nameOf = (id: string) => {
    const on = changing?.orders.find((o) => o.orderId === id);
    const order = orders.find((o) => o.id === id);
    return on ? `${on.orderNumber}, ${on.supplierName}` : order && `${order.number}, ${order.supplierName}`;
  };
  const received = new Set(changing?.receipts.map((r) => r.orderNumber));
  const complete = orderIds.length > 0 && papers.every((p) => p.kind.trim()) && costsComplete(costs);

  const save = run(async () => {
    const filled = Object.fromEntries(
      [...texts, ...dates].map((k) => [k, details[k].trim() || null]),
    ) as Partial<ShipmentRequest>;
    const request: ShipmentRequest = {
      ...filled,
      mode: details.mode,
      orderIds,
      papers: papers.map((p) => ({
        kind: p.kind.trim(),
        number: p.number.trim() || null,
        receivedOn: p.receivedOn || null,
      })),
      costs: toCosts(costs),
      revision: changing?.revision ?? null,
    };
    const saved = changing
      ? await purchasingApi.changeShipment(changing.id, request)
      : await purchasingApi.createShipment(request);
    queries.invalidateQueries({ queryKey: ["proc"] });
    toast.success(msg("ship.saved", { number: saved.number }));
    setUnsaved(false);
    close();
    open(`${paths.shipments}/${saved.id}`);
  });

  const text = (key: (typeof texts)[number], hint?: string) => (
    <Field label={msg(`ship.${key}`)} hint={hint}>
      <Input
        value={details[key]}
        maxLength={lengths[key] ?? 100}
        onChange={(e) => set({ [key]: e.target.value })}
      />
    </Field>
  );
  const date = (key: (typeof dates)[number], hint?: string) => (
    <Field label={msg(`ship.${key}`)} hint={hint}>
      <Input type="date" value={details[key]} onChange={(e) => set({ [key]: e.target.value })} />
    </Field>
  );

  return (
    <>
      <PageHeader
        title={changing ? msg("ship.changeOf", { number: changing.number }) : msg("ship.new")}
        description={msg("ship.new.intro")}
      />
      <Card>
        <form onSubmit={save}>
          <CardBody className="space-y-8">
            <Section title={msg("menu.proc.purchase_orders")}>
              <div className="space-y-3">
                {orderIds.length > 0 && (
                  <ul className="divide-y divide-line rounded-lg border border-line">
                    {orderIds.map((id) => {
                      const number = nameOf(id)?.split(",")[0] ?? "";
                      return (
                        <li key={id} className="flex items-center gap-3 px-3 py-2 text-sm">
                          <span className="min-w-0 flex-1 truncate">{nameOf(id)}</span>
                          <Button
                            variant="ghost"
                            size="sm"
                            disabled={received.has(number)}
                            aria-label={msg("landed.removeReceipt", { number })}
                            onClick={() => {
                              setOrderIds(orderIds.filter((o) => o !== id));
                              setUnsaved(true);
                            }}
                          >
                            {msg("common.remove")}
                          </Button>
                        </li>
                      );
                    })}
                  </ul>
                )}
                {orderIds.length < 20 && (
                  <Combobox
                    aria-label={msg("ship.addOrder")}
                    className="sm:max-w-md"
                    placeholder={msg("ship.addOrder")}
                    value=""
                    onChange={(id) => {
                      setOrderIds([...orderIds, id]);
                      setUnsaved(true);
                    }}
                    options={orders
                      .filter((o) => isOpen(o) && !orderIds.includes(o.id))
                      .map((o) => ({ value: o.id, label: `${o.number}, ${o.supplierName}` }))}
                  />
                )}
              </div>
            </Section>

            <Section title={msg("ship.transport")}>
              <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
                <Field label={msg("ship.mode")}>
                  <Select
                    value={details.mode}
                    onChange={(e) => set({ mode: e.target.value as Shipment["mode"] })}
                  >
                    {(["Sea", "Air", "Road"] as const).map((m) => (
                      <option key={m} value={m}>
                        {msg(`ship.mode.${m}`)}
                      </option>
                    ))}
                  </Select>
                </Field>
                {text("carrier", msg("ship.carrierHint"))}
                {text("transportNumber")}
                {text("containers")}
                {text("port")}
                {text("agent")}
                {text("declarationNumber")}
                {text("entryNumber")}
              </div>
            </Section>

            <Section title={msg("ship.dates")}>
              <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3 2xl:grid-cols-5">
                {date("departedOn")}
                {date("expectedOn")}
                {date("arrivedOn")}
                {date("freeUntil", msg("ship.freeUntilHint"))}
                {date("clearedOn")}
              </div>
            </Section>

            <Section title={msg("ship.papers")}>
              <ul className="space-y-4">
                {papers.map((p, i) => (
                  <li
                    key={p.key}
                    className="grid grid-cols-2 items-end gap-3 border-line border-b pb-4 lg:grid-cols-[2fr_1fr_11rem_2.25rem]"
                  >
                    <Field label={msg("ship.paper")} required className="col-span-2 lg:col-span-1">
                      <SuggestInput
                        value={p.kind}
                        maxLength={100}
                        suggestions={[...usualPapers, ...otherPapers]}
                        onChange={(e) => setPaper(p.key, { kind: e.target.value })}
                      />
                    </Field>
                    <Field label={msg("ledger.col.number")}>
                      <Input
                        value={p.number}
                        maxLength={50}
                        onChange={(e) => setPaper(p.key, { number: e.target.value })}
                      />
                    </Field>
                    <Field label={msg("ship.receivedOn")}>
                      <Input
                        type="date"
                        value={p.receivedOn}
                        onChange={(e) => setPaper(p.key, { receivedOn: e.target.value })}
                      />
                    </Field>
                    <RemoveLine
                      line={i + 1}
                      disabled={false}
                      onClick={() => {
                        setPapers(papers.filter((x) => x !== p));
                        setUnsaved(true);
                      }}
                      className="col-start-2 justify-self-end lg:col-start-auto"
                    />
                  </li>
                ))}
              </ul>
              {papers.length < 50 && (
                <AddLine
                  className="mt-4"
                  onClick={() =>
                    setPapers([
                      ...papers,
                      { key: (papers.at(-1)?.key ?? 0) + 1, kind: "", number: "", receivedOn: "" },
                    ])
                  }
                />
              )}
            </Section>

            <Section title={msg("ship.expectedCosts")}>
              <CostLines
                optional
                value={costs}
                onChange={(next) => {
                  setCosts(next);
                  setUnsaved(true);
                }}
              />
            </Section>
            {text("notes")}
            <ProblemMessage problem={problem} />
          </CardBody>
          <CardFooter>
            <Button type="submit" loading={busy} disabled={!complete}>
              {msg("ship.save")}
            </Button>
          </CardFooter>
        </form>
      </Card>
    </>
  );
}
