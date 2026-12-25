"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { AccountCodeSelect } from "@/components/ledger/account-select";
import { AddLine, RemoveLine } from "@/components/line-buttons";
import { Alert, AmountInput, Checkbox, Field, Input } from "@/components/ui";
import { type FeeStructure, type Grade, schoolApi, type Term } from "@/lib/api/school/school";
import { formatMoney, parseAmount } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { GradeSelect, refresh, useSchoolChoices } from "./shared";

/** What a term costs in a grade, or in several at once. Billed ones are only shown: their invoices are out. */
export function FeeDialog({
  term,
  grades,
  fees,
  readOnly,
  onClose,
}: {
  term: Term;
  grades: Grade[];
  /** Leave out for new ones. */
  fees?: FeeStructure;
  readOnly: boolean;
  onClose: () => void;
}) {
  const { data: choices } = useSchoolChoices();
  const [from, setFrom] = useState(fees?.gradeCode ?? "");
  const [to, setTo] = useState("");
  const [lines, setLines] = useState(() =>
    (
      fees?.lines ?? [
        { description: "", incomeAccountCode: "", amount: 0, boardersOnly: false, optional: false },
      ]
    ).map((l, id) => ({ ...l, id, amount: l.amount ? formatMoney(l.amount) : "" })),
  );
  const locked = readOnly || fees?.billed;
  const change = (id: number, part: Partial<(typeof lines)[number]>) =>
    setLines((all) => all.map((l) => (l.id === id ? { ...l, ...part } : l)));
  const add = () =>
    setLines((all) => {
      const last = all.at(-1);
      return [
        ...all,
        {
          id: (last?.id ?? 0) + 1,
          description: "",
          incomeAccountCode: last?.incomeAccountCode ?? "",
          amount: "",
          boardersOnly: false,
          optional: false,
        },
      ];
    });
  const gradeName = grades.find((g) => g.code === fees?.gradeCode)?.name ?? "";
  if (locked && fees) return <FeesShown fees={fees} title={`${gradeName}, ${term.name}`} onClose={onClose} />;
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={fees ? `${gradeName}, ${term.name}` : msg("school.fees.setTitle", { term: term.name })}
      submitLabel={msg("common.save")}
      action={() =>
        schoolApi.setFees({
          termCode: term.code,
          fromGradeCode: from,
          toGradeCode: to || from,
          lines: lines.map(({ id: _, amount, ...l }) => ({ ...l, amount: parseAmount(amount) })),
        })
      }
      refresh={refresh}
    >
      {!fees && (
        <div className="grid grid-cols-2 gap-4">
          <Field label={msg("school.fees.fromGrade")} required>
            <GradeSelect grades={grades} value={from} onChange={setFrom} none={msg("school.pickGrade")} />
          </Field>
          <Field label={msg("school.fees.toGrade")} hint={msg("school.fees.toGradeHint")}>
            <GradeSelect grades={grades} value={to} onChange={setTo} none={msg("school.fees.onlyThat")} />
          </Field>
        </div>
      )}
      {lines.map((l, i) => (
        <fieldset key={l.id} className="space-y-3 rounded-md border border-line p-3">
          <legend className="sr-only">{`${msg("doc.line")} ${i + 1}`}</legend>
          <div className="grid grid-cols-[2fr_1fr_auto] items-end gap-3">
            <Field label={msg("doc.line")} required>
              <Input
                value={l.description}
                maxLength={100}
                onChange={(e) => change(l.id, { description: e.target.value })}
              />
            </Field>
            <Field label={msg("doc.amount")} required>
              <AmountInput value={l.amount} onChange={(e) => change(l.id, { amount: e.target.value })} />
            </Field>
            <RemoveLine
              line={i + 1}
              disabled={lines.length === 1}
              onClick={() => setLines((all) => all.filter((x) => x.id !== l.id))}
            />
          </div>
          <Field label={msg("school.fees.account")} required>
            <AccountCodeSelect
              accounts={choices?.incomeAccounts}
              type={["Income"]}
              value={l.incomeAccountCode}
              onChange={(incomeAccountCode) => change(l.id, { incomeAccountCode })}
            />
          </Field>
          <div className="flex flex-wrap gap-x-6 gap-y-1">
            <Checkbox
              label={msg("school.fees.boardersOnly")}
              checked={l.boardersOnly}
              onCheckedChange={(on) => change(l.id, { boardersOnly: on === true })}
            />
            <Checkbox
              label={msg("school.fees.optional")}
              checked={l.optional}
              onCheckedChange={(on) => change(l.id, { optional: on === true })}
            />
          </div>
        </fieldset>
      ))}
      <AddLine onClick={add} />
    </ActionDialog>
  );
}

function FeesShown({ fees, title, onClose }: { fees: FeeStructure; title: string; onClose: () => void }) {
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={title}
      submitLabel={msg("common.close")}
      action={async () => {}}
    >
      {fees.billed && <Alert>{msg("school.fees.locked")}</Alert>}
      <ul className="divide-y divide-line">
        {fees.lines.map((l) => (
          <li key={l.description} className="flex justify-between gap-4 py-2">
            <span>
              {l.description}
              {(l.boardersOnly || l.optional) && (
                <span className="block text-muted text-sm">
                  {msg(l.optional ? "school.fees.optional" : "school.fees.boardersOnly")}
                </span>
              )}
            </span>
            <span className="tabular-nums">{formatMoney(l.amount)}</span>
          </li>
        ))}
      </ul>
    </ActionDialog>
  );
}
