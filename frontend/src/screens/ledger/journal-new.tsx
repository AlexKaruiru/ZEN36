"use client";

import { useQuery } from "@tanstack/react-query";
import { Plus, Trash2 } from "lucide-react";
import { useState } from "react";
import { ProblemMessage } from "@/components/problem-message";
import { QueryState } from "@/components/query-state";
import {
  AmountInput,
  Button,
  Card,
  CardBody,
  Field,
  Input,
  PageHeader,
  Select,
  toast,
} from "@/components/ui";
import { useScreenTab } from "@/components/workspace/workspace";
import { clientApi } from "@/lib/api/client";
import { ApiProblem } from "@/lib/api/problem";
import type { Account, ProblemDetails } from "@/lib/api/types";
import { formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

interface Line {
  key: number;
  accountId: string;
  debit: string;
  credit: string;
}

const emptyLine = (key: number): Line => ({ key, accountId: "", debit: "", credit: "" });

export default function NewJournalScreen() {
  const accounts = useQuery({ queryKey: ["ledger", "accounts"], queryFn: clientApi.accounts });
  return (
    <>
      <PageHeader title={msg("menu.fin.journals")} description={msg("ledger.journal.intro")} />
      <QueryState query={accounts}>
        {(rows) => <JournalForm accounts={rows.filter((a) => a.isActive)} />}
      </QueryState>
    </>
  );
}

/**
 * Totals shown here are a typing aid only. The backend decides whether the journal balances
 * (and the database checks it again).
 */
function JournalForm({ accounts }: { accounts: Account[] }) {
  const [entryDate, setEntryDate] = useState(() => new Date().toISOString().slice(0, 10));
  const [reference, setReference] = useState("");
  const [description, setDescription] = useState("");
  const [lines, setLines] = useState<Line[]>([emptyLine(1), emptyLine(2)]);
  const [problem, setProblem] = useState<ProblemDetails | null>(null);
  const [busy, setBusy] = useState(false);
  const { setUnsaved } = useScreenTab();

  const update = (key: number, patch: Partial<Line>) =>
    setLines((all) => all.map((l) => (l.key === key ? { ...l, ...patch } : l)));
  const total = (side: "debit" | "credit") => lines.reduce((sum, l) => sum + (Number(l[side]) || 0), 0);

  const remove = (key: number) => setLines((all) => all.filter((l) => l.key !== key));

  async function submit(event: React.FormEvent) {
    event.preventDefault();
    setBusy(true);
    setProblem(null);
    try {
      const posted = await clientApi.postJournal({
        entryDate,
        reference: reference || null,
        description,
        lines: lines.map((l) => ({
          accountId: l.accountId,
          debit: Number(l.debit) || 0,
          credit: Number(l.credit) || 0,
        })),
      });
      toast.success(msg("ledger.journal.posted", { number: posted.number }));
      setLines([emptyLine(1), emptyLine(2)]);
      setDescription("");
      setReference("");
      setUnsaved(false);
    } catch (error) {
      setProblem(error instanceof ApiProblem ? error.problem : { title: String(error) });
    } finally {
      setBusy(false);
    }
  }

  const addLine = () => setLines((all) => [...all, emptyLine(Math.max(...all.map((l) => l.key)) + 1)]);

  return (
    <Card>
      <form onSubmit={submit}>
        <CardBody className="space-y-6">
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-[12rem_12rem_1fr]">
            <Field label={msg("ledger.journal.date")} required>
              <Input type="date" value={entryDate} onChange={(e) => setEntryDate(e.target.value)} />
            </Field>
            <Field label={msg("ledger.journal.reference")}>
              <Input value={reference} maxLength={50} onChange={(e) => setReference(e.target.value)} />
            </Field>
            <Field label={msg("ledger.journal.description")} required className="sm:col-span-2 lg:col-span-1">
              <Input value={description} maxLength={500} onChange={(e) => setDescription(e.target.value)} />
            </Field>
          </div>

          <div>
            {/* One row per line on wide screens; on phones the account takes its own row above the two amounts. */}
            <div
              className="mb-1.5 hidden grid-cols-[1fr_10rem_10rem_2.25rem] gap-3 font-medium text-sm md:grid"
              aria-hidden
            >
              <span>{msg("ledger.col.account")}</span>
              <span className="text-right">{msg("ledger.col.debit")}</span>
              <span className="text-right">{msg("ledger.col.credit")}</span>
            </div>
            <ul className="space-y-4 md:space-y-2">
              {lines.map((line, i) => (
                <li
                  key={line.key}
                  className="grid grid-cols-2 gap-3 border-line border-b pb-4 md:grid-cols-[1fr_10rem_10rem_2.25rem] md:border-0 md:pb-0"
                >
                  <div className="col-span-2 flex items-end gap-2 md:col-span-1">
                    <Field
                      label={msg("ledger.journal.lineAccount", { line: i + 1 })}
                      hideLabel
                      required
                      className="flex-1"
                    >
                      <Select
                        value={line.accountId}
                        onChange={(e) => update(line.key, { accountId: e.target.value })}
                      >
                        <option value="">{msg("ledger.journal.pickAccount")}</option>
                        {accounts.map((a) => (
                          <option key={a.id} value={a.id}>
                            {a.code} {a.name}
                          </option>
                        ))}
                      </Select>
                    </Field>
                    <RemoveLine
                      line={i + 1}
                      disabled={lines.length <= 2}
                      onClick={() => remove(line.key)}
                      className="md:hidden"
                    />
                  </div>
                  <Field label={msg("ledger.col.debit")} className="md:[&>label]:sr-only">
                    <AmountInput
                      value={line.debit}
                      onChange={(e) => update(line.key, { debit: e.target.value, credit: "" })}
                    />
                  </Field>
                  <Field label={msg("ledger.col.credit")} className="md:[&>label]:sr-only">
                    <AmountInput
                      value={line.credit}
                      onChange={(e) => update(line.key, { credit: e.target.value, debit: "" })}
                    />
                  </Field>
                  <RemoveLine
                    line={i + 1}
                    disabled={lines.length <= 2}
                    onClick={() => remove(line.key)}
                    className="max-md:hidden"
                  />
                </li>
              ))}
            </ul>
            <div className="mt-3 grid grid-cols-2 gap-3 md:grid-cols-[1fr_10rem_10rem_2.25rem] md:items-center">
              <Button
                variant="soft"
                size="sm"
                onClick={addLine}
                className="col-span-2 md:col-span-1 md:justify-self-start"
              >
                <Plus aria-hidden />
                {msg("ledger.journal.addLine")}
              </Button>
              <Total label={msg("ledger.col.debit")} value={total("debit")} />
              <Total label={msg("ledger.col.credit")} value={total("credit")} />
            </div>
          </div>

          <ProblemMessage problem={problem} />
        </CardBody>
        <div className="flex justify-end border-line border-t px-4 py-3 sm:px-5">
          <Button type="submit" loading={busy} className="w-full sm:w-auto">
            {msg("ledger.journal.post")}
          </Button>
        </div>
      </form>
    </Card>
  );
}

function RemoveLine({
  line,
  ...props
}: {
  line: number;
  disabled: boolean;
  onClick: () => void;
  className?: string;
}) {
  return (
    <Button variant="ghost" size="icon" aria-label={msg("ledger.journal.removeLine", { line })} {...props}>
      <Trash2 />
    </Button>
  );
}

function Total({ label, value }: { label: string; value: number }) {
  return (
    <p className="pr-3 text-right font-semibold tabular-nums">
      <span className="block font-normal text-muted text-xs md:sr-only">
        {msg("ledger.journal.total", { side: label })}
      </span>
      {formatMoney(value)}
    </p>
  );
}
