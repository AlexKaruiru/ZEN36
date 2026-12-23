"use client";

import { CalendarDays } from "lucide-react";
import { useState } from "react";
import { AccountSelect, useCurrencies } from "@/components/ledger/pickers";
import { AddLine, RemoveLine } from "@/components/line-buttons";
import { ProblemMessage } from "@/components/problem-message";
import { QueryState } from "@/components/query-state";
import {
  AmountInput,
  Button,
  Card,
  CardBody,
  CardFooter,
  Field,
  Input,
  Select,
  toast,
} from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useScreenTab } from "@/components/workspace/workspace";
import { type Budget, budgetApi } from "@/lib/api/ledger/finance";
import { formatMonth, parseAmount, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { addMonths, monthsFrom } from "@/lib/ranges";
import { blankLine, type DraftLine, draftOf, setMonth, spread, toRequest } from "./draft";

interface BudgetFormProps {
  /** Leave out for a new one. */
  budget?: Budget;
  onSaved: (budget: Budget) => void;
  onCancel?: () => void;
}

/** Waits for the currency: how a total spreads over the months depends on its decimals. */
export function BudgetForm(props: BudgetFormProps) {
  const currencies = useCurrencies();
  return (
    <QueryState query={currencies}>
      {(all) => <Form {...props} decimals={all.find((c) => c.isBase)?.decimalPlaces ?? 2} />}
    </QueryState>
  );
}

function Form({ budget, onSaved, onCancel, decimals }: BudgetFormProps & { decimals: number }) {
  const nextYear = `${Number(today().slice(0, 4)) + 1}-01-01`;
  const [head, setHead] = useState({
    code: "",
    name: budget?.name ?? "",
    startMonth: budget?.startMonth ?? nextYear,
    months: budget?.months ?? 12,
  });
  const [lines, setLines] = useState<DraftLine[]>(() =>
    budget ? draftOf(budget, decimals) : [blankLine(0), blankLine(1)],
  );
  const [opened, setOpened] = useState<ReadonlySet<number>>(new Set());
  const { busy, problem, run } = useSubmit();
  const { setUnsaved } = useScreenTab();
  const months = monthsFrom(head.startMonth, head.months);

  const change = (key: number, edit: (line: DraftLine) => DraftLine) => {
    setLines((all) => all.map((l) => (l.key === key ? edit(l) : l)));
    setUnsaved(true);
  };
  const byMonth = (line: DraftLine) => {
    setOpened((all) => {
      const next = new Set(all);
      if (!next.delete(line.key)) next.add(line.key);
      return next;
    });
    if (!line.months) {
      const amounts = spread(parseAmount(line.total) || 0, head.months, decimals).map(String);
      setLines((all) => all.map((l) => (l.key === line.key ? { ...l, months: amounts } : l)));
    }
  };
  const save = run(async () => {
    const content = { name: head.name.trim(), lines: toRequest(lines) };
    const saved = budget
      ? await budgetApi.update(budget.code, content)
      : await budgetApi.create({
          ...content,
          code: head.code.trim(),
          startMonth: head.startMonth,
          months: head.months,
        });
    toast.success(
      saved.status === "Pending"
        ? msg("doc.sentForApproval", { number: saved.code })
        : msg("party.saved", { name: saved.code }),
    );
    setUnsaved(false);
    onSaved(saved);
  });

  return (
    <Card>
      <form onSubmit={save}>
        <CardBody className="space-y-6">
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-[10rem_1fr_12rem_8rem]">
            {!budget && (
              <Field label={msg("ledger.col.code")} required>
                <Input
                  value={head.code}
                  maxLength={20}
                  placeholder={`FY${nextYear.slice(0, 4)}`}
                  onChange={(e) => setHead({ ...head, code: e.target.value.toUpperCase() })}
                />
              </Field>
            )}
            <Field label={msg("ledger.col.name")} required className={budget && "col-span-full"}>
              <Input
                value={head.name}
                maxLength={200}
                onChange={(e) => setHead({ ...head, name: e.target.value })}
              />
            </Field>
            {!budget && (
              <>
                <Field label={msg("budget.firstMonth")} required>
                  <Select
                    value={head.startMonth}
                    onChange={(e) => setHead({ ...head, startMonth: e.target.value })}
                  >
                    {monthsFrom(addMonths(nextYear, -24), 48).map((m) => (
                      <option key={m} value={m}>
                        {formatMonth(m)}
                      </option>
                    ))}
                  </Select>
                </Field>
                <Field label={msg("budget.months")} required>
                  <Select
                    value={head.months}
                    onChange={(e) => {
                      setHead({ ...head, months: Number(e.target.value) });
                      setLines((all) => all.map((l) => ({ ...l, months: null }))); // spread anew
                      setOpened(new Set());
                    }}
                  >
                    {Array.from({ length: 24 }, (_, i) => i + 1).map((n) => (
                      <option key={n}>{n}</option>
                    ))}
                  </Select>
                </Field>
              </>
            )}
          </div>

          <div>
            <h2 className="mb-1 font-semibold">{msg("budget.lines")}</h2>
            <p className="mb-3 text-muted text-sm">{msg("budget.linesHint")}</p>
            <ul className="space-y-4">
              {lines.map((line, i) => (
                <li key={line.key} className="border-line border-b pb-4 last:border-0">
                  <div className="grid grid-cols-[1fr_auto_auto] items-end gap-3 md:grid-cols-[1fr_12rem_auto_auto]">
                    <Field
                      label={msg("ledger.journal.lineAccount", { line: i + 1 })}
                      required
                      className="col-span-full md:col-span-1"
                    >
                      <AccountSelect
                        by="code"
                        includeInactive={Boolean(budget)}
                        value={line.accountCode}
                        onChange={(accountCode) => change(line.key, (l) => ({ ...l, accountCode }))}
                      />
                    </Field>
                    <Field label={msg("budget.total")} required>
                      <AmountInput
                        value={line.total}
                        onChange={(e) =>
                          change(line.key, (l) => ({
                            ...l,
                            total: e.target.value,
                            months:
                              l.months &&
                              spread(parseAmount(e.target.value) || 0, head.months, decimals).map(String),
                          }))
                        }
                      />
                    </Field>
                    <Button
                      variant="secondary"
                      aria-expanded={opened.has(line.key)}
                      onClick={() => byMonth(line)}
                    >
                      <CalendarDays aria-hidden />
                      {msg("budget.byMonth")}
                    </Button>
                    <RemoveLine
                      line={i + 1}
                      disabled={lines.length <= 1}
                      onClick={() => setLines((all) => all.filter((l) => l.key !== line.key))}
                    />
                  </div>
                  {opened.has(line.key) && (
                    <div className="mt-3 grid grid-cols-2 gap-3 rounded-md bg-subtle p-3 sm:grid-cols-4 lg:grid-cols-6">
                      {months.map((m, index) => (
                        <Field key={m} label={formatMonth(m)}>
                          <AmountInput
                            value={line.months?.[index] ?? ""}
                            onChange={(e) => change(line.key, (l) => setMonth(l, index, e.target.value))}
                          />
                        </Field>
                      ))}
                    </div>
                  )}
                </li>
              ))}
            </ul>
            <AddLine
              className="mt-3"
              onClick={() =>
                setLines((all) => [...all, blankLine(Math.max(-1, ...all.map((l) => l.key)) + 1)])
              }
            />
          </div>
          <ProblemMessage problem={problem} />
        </CardBody>
        <CardFooter>
          {onCancel && (
            <Button
              variant="secondary"
              onClick={() => {
                setUnsaved(false);
                onCancel();
              }}
            >
              {msg("common.cancel")}
            </Button>
          )}
          <Button type="submit" loading={busy}>
            {msg("budget.save")}
          </Button>
        </CardFooter>
      </form>
    </Card>
  );
}
