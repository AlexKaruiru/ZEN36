"use client";

import { useQuery, useQueryClient } from "@tanstack/react-query";
import { PauseCircle, ShoppingBasket } from "lucide-react";
import { useCallback, useEffect, useRef, useState } from "react";
import { RemoveLine } from "@/components/line-buttons";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  AmountInput,
  Badge,
  Button,
  Card,
  Dialog,
  EmptyState,
  OverlayClose,
  PageHeader,
  QuantityInput,
  SearchInput,
  Select,
  toast,
} from "@/components/ui";
import { useCan, useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { posApi, type Sale, type Shift, type TillCatalog } from "@/lib/api/pos/pos";
import { formatMoney, formatNumber, parseAmount } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import type { LineOffer } from "@/lib/offers/engine";
import { soundRefused } from "@/lib/sound";
import {
  addItem,
  type BasketLine,
  basketTotal,
  findItems,
  fixedPrice,
  isScan,
  lineKey,
  lineName,
  lineTotal,
  newReference,
  offersFor,
  recall,
  repack,
  savedBy,
  type TillItem,
  toHeld,
  unitsInBasket,
} from "./basket";
import { MoveCashDialog } from "./cash-movements";
import { HeldSalesDialog, HoldDialog, useHeldSales } from "./held-sales";
import { OpenShift } from "./open-shift";
import { type Paid, PayDialog } from "./pay-dialog";
import {
  beforeOffers,
  CloseShiftDialog,
  CountLaterDialog,
  paths,
  Receipt,
  useMethods,
  useTills,
} from "./shared";

/** More would only slow a phone down; searching finds the rest. */
const shown = 60;

export default function TillScreen() {
  const { userName } = useWorkspace();
  const shifts = useQuery({ queryKey: ["pos", "shifts", "open"], queryFn: () => posApi.shifts(true) });
  const tills = useTills();
  const [chosen, setChosen] = useState("");
  return (
    <QueryState query={shifts}>
      {(open) => {
        const mine = open.filter((s) => s.cashier.toLowerCase() === userName.toLowerCase());
        const shift = mine.find((s) => s.id === chosen) ?? mine[0];
        if (shift) return <Sell key={shift.id} shift={shift} mine={mine} onShift={setChosen} />;
        return (
          <>
            <PageHeader title={msg("menu.pos.till")} description={msg("shift.noneOpen")} />
            <QueryState query={tills}>{(rows) => <OpenShift tills={rows} />}</QueryState>
          </>
        );
      }}
    </QueryState>
  );
}

function Sell({
  shift,
  mine,
  onShift,
}: {
  shift: Shift;
  /** The cashier's open shifts; nearly always this one only. */
  mine: Shift[];
  onShift: (id: string) => void;
}) {
  const { open } = useWorkspace();
  const canClose = useCan("pos.shifts.close");
  const [closing, setClosing] = useState<"now" | "later" | null>(null);
  const [movingCash, setMovingCash] = useState(false);
  const [basketOpen, setBasketOpen] = useState(false);
  /** What is in the basket would be lost with the shift. */
  const end = (when: "now" | "later") =>
    basketOpen ? toast.error(msg("till.basketFirst")) : setClosing(when);
  const catalog = useQuery({
    queryKey: ["pos", "catalog", shift.tillCode],
    queryFn: () => posApi.catalog(shift.tillCode),
    refetchInterval: 5 * 60_000, // offers begin and end while the till is open
  });
  return (
    <>
      <PageHeader
        title={msg("menu.pos.till")}
        description={msg("till.at", { till: shift.tillCode, number: shift.number })}
        actions={
          <div className="flex flex-wrap gap-2 [&>button]:max-sm:flex-1">
            {mine.length > 1 && (
              <Select
                aria-label={msg("shift.one")}
                value={shift.id}
                onChange={(e) => onShift(e.target.value)}
              >
                {mine.map((s) => (
                  <option key={s.id} value={s.id}>
                    {s.tillCode} {s.number}
                  </option>
                ))}
              </Select>
            )}
            <Button variant="secondary" onClick={() => open(`${paths.shifts}/${shift.id}`)}>
              {msg("shift.sales")}
            </Button>
            {canClose && (
              <>
                <Button variant="secondary" onClick={() => setMovingCash(true)}>
                  {msg("cash.move")}
                </Button>
                <Button variant="secondary" onClick={() => end("later")}>
                  {msg("shift.end")}
                </Button>
                <Button variant="secondary" onClick={() => end("now")}>
                  {msg("shift.close")}
                </Button>
              </>
            )}
          </div>
        }
      />
      <QueryState query={catalog}>
        {(c) => <Counter shift={shift} catalog={c} away={movingCash} onBasket={setBasketOpen} />}
      </QueryState>
      {movingCash && <MoveCashDialog shift={shift} onClose={() => setMovingCash(false)} />}
      {closing === "later" && (
        <CountLaterDialog
          shift={shift}
          onClose={() => setClosing(null)}
          onDone={() => open(`${paths.shifts}/${shift.id}`)}
        />
      )}
      {closing === "now" && (
        <CloseShiftDialog
          shift={shift}
          onClose={() => setClosing(null)}
          onDone={(closed) => open(`${paths.shifts}/${closed.id}`)}
        />
      )}
    </>
  );
}

/** Items to tap on one side, what the customer takes on the other. */
function Counter({
  shift,
  catalog,
  away,
  onBasket,
}: {
  shift: Shift;
  catalog: TillCatalog;
  /** A dialog outside the counter is open. */
  away: boolean;
  onBasket: (hasLines: boolean) => void;
}) {
  const { setUnsaved } = useScreenTab();
  const queries = useQueryClient();
  const methods = useMethods();
  const [search, setSearch] = useState("");
  const typingSince = useRef(0);
  /** What was scanned or typed last, when no item has it. */
  const [unknown, setUnknown] = useState("");
  const [lines, setLines] = useState<BasketLine[]>([]);
  const [paying, setPaying] = useState(false);
  const held = useHeldSales(shift.id).data ?? [];
  const mayChangePrices = useCan("pos.prices.change");
  const [holding, setHolding] = useState(false);
  const [choosing, setChoosing] = useState(false);
  /** Items of a recalled basket that are not sold any more. */
  const [missing, setMissing] = useState<string[]>([]);
  const [sold, setSold] = useState<{ sale: Sale; expected: number; before: number } | null>(null);
  // One per basket, kept when a payment fails: sending it again never sells twice.
  const reference = useRef(newReference());
  const searchForm = useRef<HTMLFormElement>(null);
  const offers = offersFor(lines, catalog);
  const saved = savedBy(offers);
  const total = basketTotal(lines, offers);
  const [group, setGroup] = useState("");
  const groups = [...new Set(catalog.items.flatMap((i) => i.group ?? []))].sort();
  const found = findItems(catalog.items, search);
  const { exact } = found;
  // A search looks everywhere: what was typed or scanned may be in another group.
  const matches = group && !search.trim() ? found.matches.filter((i) => i.group === group) : found.matches;

  useEffect(() => {
    setUnsaved(lines.length > 0);
    onBasket(lines.length > 0);
  }, [setUnsaved, onBasket, lines.length]);
  const type = (text: string) => {
    if (!search) typingSince.current = performance.now();
    if (text) setUnknown("");
    setSearch(text);
  };
  const enter = () => {
    const text = search.trim();
    if (!text) return;
    const scanned = isScan(text, performance.now() - typingSince.current);
    const item = exact?.item ?? (!scanned && matches.length === 1 ? matches[0] : undefined);
    if (!item && !scanned && matches.length > 0) return; // still choosing
    if (item) {
      setLines(addItem(lines, item, exact?.pack));
      setUnknown("");
    } else {
      setUnknown(text);
      soundRefused();
    }
    setSearch(""); // the next scan starts from nothing, whatever this one was
  };
  /** Ready for the next scan; not on touch screens, where the keyboard would cover the items. */
  const focusSearch = useCallback(() => {
    if (!window.matchMedia?.("(pointer: coarse)").matches)
      searchForm.current?.querySelector("input")?.focus();
  }, []);
  const aside = holding || choosing || away;
  useEffect(() => {
    if (aside) return;
    const later = setTimeout(focusSearch); // after a dialog that closed gave the focus back
    return () => clearTimeout(later);
  }, [aside, focusSearch]);

  const change = (line: BasketLine, part: Partial<BasketLine>) =>
    setLines(lines.map((l) => (l === line ? { ...l, ...part } : l)));
  const sell = (paid: Paid) =>
    posApi
      .sell({
        shiftId: shift.id,
        clientReference: reference.current,
        soldAt: null,
        ...paid,
        lines: lines.map((l) => ({
          itemCode: l.item.code,
          pack: l.pack,
          description: lineName(l).slice(0, 200),
          quantity: parseAmount(l.quantity),
          unitPrice: parseAmount(l.price),
          taxCode: l.taxCode || null,
        })),
      })
      .catch((error) => {
        // Perhaps an offer ended just now: with today's prices and offers the cashier sees the right total.
        queries.invalidateQueries({ queryKey: ["pos", "catalog"] });
        throw error;
      });
  const startAnew = (next: BasketLine[] = [], gone: string[] = []) => {
    setLines(next);
    setMissing(gone);
    reference.current = newReference();
  };
  const done = (sale: Sale) => {
    setSold({ sale, expected: total, before: basketTotal(lines) });
    startAnew();
    queries.invalidateQueries({ queryKey: ["pos"] });
  };
  return (
    <div className="grid items-start gap-6 lg:grid-cols-[minmax(0,1fr)_minmax(22rem,26rem)]">
      <div className="min-w-0 space-y-4">
        <form
          ref={searchForm}
          data-unsaved-ignore
          onSubmit={(e) => {
            e.preventDefault();
            enter();
          }}
        >
          <SearchInput
            label={msg("till.items")}
            placeholder={msg("till.search")}
            value={search}
            onChange={type}
            className="sm:w-full"
          />
        </form>
        {unknown && (
          <Alert tone="danger" title={msg("till.unknown", { code: unknown })}>
            {msg("till.unknownHint")}
          </Alert>
        )}
        {groups.length > 0 && (
          // biome-ignore lint/a11y/useSemanticElements: a fieldset cannot scroll sideways in every browser
          <div role="group" aria-label={msg("till.groups")} className="flex gap-2 overflow-x-auto p-0.5">
            {["", ...groups].map((g) => (
              <Button
                key={g}
                size="sm"
                variant={g === group ? "primary" : "secondary"}
                aria-pressed={g === group}
                className="shrink-0"
                onClick={() => setGroup(g)}
              >
                {g || msg("till.everything")}
              </Button>
            ))}
          </div>
        )}
        {matches.length === 0 && <EmptyState title={msg("till.noItems")} />}
        <ul className="grid max-h-[45dvh] grid-cols-[repeat(auto-fill,minmax(8.5rem,1fr))] gap-2 overflow-y-auto p-0.5 lg:max-h-none">
          {matches.slice(0, shown).map((item) => (
            <li key={item.code}>
              <ItemTile item={item} onClick={() => setLines(addItem(lines, item))} />
            </li>
          ))}
        </ul>
        {matches.length > shown && <p className="text-muted text-sm">{msg("till.more")}</p>}
      </div>

      <Card aria-label={msg("till.basket")} className="lg:sticky lg:top-4">
        {held.length > 0 && (
          <div className="border-line border-b p-3">
            <Button variant="secondary" size="sm" className="w-full" onClick={() => setChoosing(true)}>
              <PauseCircle aria-hidden />
              {msg("held.button", { count: held.length })}
            </Button>
          </div>
        )}
        {missing.length > 0 && (
          <div className="p-3">
            <Alert tone="warning" title={msg("held.missing", { items: missing.join(", ") })} />
          </div>
        )}
        {lines.length === 0 ? (
          <EmptyState
            icon={<ShoppingBasket aria-hidden />}
            title={msg("till.empty")}
            description={msg("till.emptyBody")}
          />
        ) : (
          <>
            <ul className="divide-y divide-line lg:max-h-[55dvh] lg:overflow-y-auto">
              {lines.map((line, i) => (
                <BasketRow
                  key={lineKey(line)}
                  line={line}
                  offer={offers[i] ?? null}
                  position={i + 1}
                  units={unitsInBasket(lines, line.item)}
                  taxCodes={catalog.taxCodes}
                  onChange={(part) => change(line, part)}
                  onPack={(pack) => setLines(repack(lines, line, pack))}
                  onRemove={() => setLines(lines.filter((l) => l !== line))}
                />
              ))}
            </ul>
            <div className="sticky bottom-0 space-y-3 rounded-b-lg border-line border-t bg-surface p-4">
              {saved > 0 && (
                <p className="flex justify-between text-sm text-success tabular-nums">
                  <span>{msg("till.saves")}</span>
                  <span>{formatMoney(saved)}</span>
                </p>
              )}
              <p className="flex justify-between font-semibold text-xl tabular-nums" aria-live="polite">
                <span>{msg("ledger.col.total")}</span>
                <span>{Number.isNaN(total) ? "–" : formatMoney(total)}</span>
              </p>
              {Number.isNaN(total) && <p className="text-muted text-sm">{msg("till.incomplete")}</p>}
              {methods.data?.every((m) => !m.isActive) && (
                <Alert tone="warning" title={msg("till.noMethods")} />
              )}
              <div className="flex gap-2">
                <Button
                  size="lg"
                  variant="secondary"
                  disabled={Number.isNaN(total)}
                  onClick={() => setHolding(true)}
                >
                  {msg("held.hold")}
                </Button>
                <Button
                  size="lg"
                  className="flex-1"
                  disabled={!(total > 0) || !methods.data?.some((m) => m.isActive)}
                  onClick={() => setPaying(true)}
                >
                  {msg("pay.start")}
                </Button>
              </div>
            </div>
          </>
        )}
      </Card>

      {holding && (
        <HoldDialog
          shiftId={shift.id}
          reference={reference.current}
          lines={toHeld(lines)}
          onClose={() => setHolding(false)}
          onDone={() => startAnew()}
        />
      )}
      {choosing && (
        <HeldSalesDialog
          shiftId={shift.id}
          held={held}
          catalog={catalog}
          mayChangePrices={mayChangePrices}
          basketIsEmpty={lines.length === 0}
          onClose={() => setChoosing(false)}
          onRecalled={(sale) => {
            const basket = recall(sale.lines, catalog.items, mayChangePrices);
            startAnew(basket.lines, basket.missing);
            setChoosing(false);
          }}
        />
      )}
      {paying && (
        <PayDialog
          total={total}
          methods={methods.data?.filter((m) => m.isActive) ?? []}
          sell={sell}
          onClose={() => setPaying(false)}
          onDone={done}
        />
      )}
      <Dialog
        open={sold !== null}
        onOpenChange={(isOpen) => {
          if (isOpen) return;
          setSold(null);
          setTimeout(focusSearch); // after the dialog gave the focus back
        }}
        title={sold ? msg("sale.change.big", { amount: formatMoney(sold.sale.change) }) : ""}
        description={sold && msg("sale.done", { number: sold.sale.number })}
        footer={<OverlayClose variant="primary">{msg("sale.next")}</OverlayClose>}
      >
        {sold && (
          <div className="space-y-4">
            {sold.sale.total !== sold.expected && (
              <Alert
                tone="warning"
                title={msg(beforeOffers(sold.sale) === sold.before ? "sale.otherTotal" : "sale.earlier")}
              />
            )}
            <Receipt sale={sold.sale} />
          </div>
        )}
      </Dialog>
    </div>
  );
}

function ItemTile({ item, onClick }: { item: TillItem; onClick: () => void }) {
  return (
    <button
      type="button"
      onClick={onClick}
      className="flex h-full min-h-24 w-full flex-col justify-between gap-2 rounded-lg border border-line bg-surface p-3 text-left transition-colors hover:border-primary hover:bg-primary-soft"
    >
      <span className="min-w-0">
        <span className="line-clamp-2 break-words font-medium text-sm">{item.name}</span>
        <span className="text-muted text-xs">{item.code}</span>
      </span>
      <span className="flex flex-wrap items-center justify-between gap-1">
        <span className="font-semibold text-sm tabular-nums">
          {(item.price ?? item.lastPrice) === null ? "" : formatMoney(item.price ?? item.lastPrice ?? 0)}
        </span>
        <Badge tone={item.quantity > 0 ? "neutral" : "warning"}>
          {item.quantity > 0
            ? msg("till.left", { quantity: formatNumber(item.quantity), unit: item.unit })
            : msg("till.outOfStock")}
        </Badge>
      </span>
    </button>
  );
}

function BasketRow({
  line,
  offer,
  position,
  units,
  taxCodes,
  onChange,
  onPack,
  onRemove,
}: {
  line: BasketLine;
  offer: LineOffer | null;
  position: number;
  /** Of its item in the whole basket, in packs or not. */
  units: number;
  taxCodes: TillCatalog["taxCodes"];
  onChange: (part: Partial<BasketLine>) => void;
  onPack: (pack: string | null) => void;
  onRemove: () => void;
}) {
  const { item } = line;
  const total = lineTotal(line) - (offer?.discount ?? 0);
  const name = lineName(line);
  const mayChange = useCan("pos.prices.change");
  const locked = fixedPrice(line) !== null && !mayChange;
  return (
    <li className="space-y-2 p-4">
      <div className="flex items-start justify-between gap-2">
        <span className="min-w-0 pt-1">
          <span className="block font-medium text-sm">{name}</span>
          {offer && (
            <span className="block text-success text-xs tabular-nums">
              {offer.offer.name} −{formatMoney(offer.discount)}
            </span>
          )}
          {units > item.quantity && (
            <span className="text-warning text-xs">
              {item.quantity > 0
                ? msg("till.onlyLeft", { quantity: formatNumber(item.quantity) })
                : msg("till.outOfStock")}
            </span>
          )}
        </span>
        <span className="flex items-center gap-1 font-medium text-sm tabular-nums">
          {Number.isNaN(total) ? "–" : formatMoney(total)}
          <RemoveLine line={position} disabled={false} onClick={onRemove} />
        </span>
      </div>
      <div className="flex flex-wrap items-center gap-2">
        <QuantityInput label={name} value={line.quantity} onChange={(quantity) => onChange({ quantity })} />
        {item.packs.length > 0 && (
          <div className="min-w-0 grow basis-28">
            <Select
              aria-label={msg("till.packOf", { name: item.name })}
              value={line.pack ?? ""}
              onChange={(e) => onPack(e.target.value || null)}
            >
              <option value="">{item.unit}</option>
              {item.packs.map((p) => (
                <option key={p.name} value={p.name}>
                  {msg("selling.packOf", { name: p.name, quantity: formatNumber(p.quantity) })}
                </option>
              ))}
            </Select>
          </div>
        )}
        {locked ? (
          <span className="grow text-right text-muted text-sm tabular-nums">
            × {formatMoney(parseAmount(line.price))}
          </span>
        ) : (
          <AmountInput
            aria-label={msg("till.priceOf", { name })}
            placeholder={msg("till.price")}
            className="w-auto grow basis-24"
            value={line.price}
            onChange={(e) => onChange({ price: e.target.value })}
          />
        )}
        {!locked && taxCodes.length > 0 && (
          <div className="min-w-0 grow basis-28">
            <Select
              aria-label={msg("till.taxOf", { name })}
              value={line.taxCode}
              onChange={(e) => onChange({ taxCode: e.target.value })}
            >
              <option value="">{msg("till.noTax")}</option>
              {taxCodes.map((t) => (
                <option key={t.code} value={t.code}>
                  {t.name}
                </option>
              ))}
            </Select>
          </div>
        )}
      </div>
    </li>
  );
}
