"use client";

import { useState } from "react";
import { ProblemMessage } from "@/components/problem-message";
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
const inputClass = "w-full rounded border border-slate-300 px-2 py-1";

/**
 * Totals shown here are a typing aid only. The backend decides whether the journal balances
 * (and the database checks it again).
 */
export function JournalForm({ accounts }: { accounts: Account[] }) {
  const [entryDate, setEntryDate] = useState(() => new Date().toISOString().slice(0, 10));
  const [reference, setReference] = useState("");
  const [description, setDescription] = useState("");
  const [lines, setLines] = useState<Line[]>([emptyLine(1), emptyLine(2)]);
  const [problem, setProblem] = useState<ProblemDetails | null>(null);
  const [done, setDone] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const update = (key: number, patch: Partial<Line>) =>
    setLines((all) => all.map((l) => (l.key === key ? { ...l, ...patch } : l)));
  const total = (side: "debit" | "credit") => lines.reduce((sum, l) => sum + (Number(l[side]) || 0), 0);

  async function submit(event: React.FormEvent) {
    event.preventDefault();
    setBusy(true);
    setProblem(null);
    setDone(null);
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
      setDone(msg("ledger.journal.posted", { number: posted.number }));
      setLines([emptyLine(1), emptyLine(2)]);
      setDescription("");
      setReference("");
    } catch (error) {
      setProblem(error instanceof ApiProblem ? error.problem : { title: String(error) });
    } finally {
      setBusy(false);
    }
  }

  return (
    <form onSubmit={submit} className="max-w-4xl space-y-4 rounded-lg bg-white p-6 shadow-sm">
      <div className="grid gap-4 sm:grid-cols-3">
        <label className="text-sm">
          {msg("ledger.journal.date")}
          <input type="date" required value={entryDate} onChange={(e) => setEntryDate(e.target.value)} className={inputClass} />
        </label>
        <label className="text-sm">
          {msg("ledger.journal.reference")}
          <input value={reference} maxLength={50} onChange={(e) => setReference(e.target.value)} className={inputClass} />
        </label>
        <label className="text-sm">
          {msg("ledger.journal.description")}
          <input required value={description} maxLength={500} onChange={(e) => setDescription(e.target.value)} className={inputClass} />
        </label>
      </div>

      <table className="w-full text-sm">
        <thead className="text-left text-slate-600">
          <tr>
            <th className="py-1">{msg("ledger.col.account")}</th>
            <th className="w-40 py-1">{msg("ledger.col.debit")}</th>
            <th className="w-40 py-1">{msg("ledger.col.credit")}</th>
          </tr>
        </thead>
        <tbody>
          {lines.map((line) => (
            <tr key={line.key}>
              <td className="py-1 pr-2">
                <select required value={line.accountId} onChange={(e) => update(line.key, { accountId: e.target.value })} className={inputClass}>
                  <option value="" />
                  {accounts.map((a) => (
                    <option key={a.id} value={a.id}>
                      {a.code} — {a.name}
                    </option>
                  ))}
                </select>
              </td>
              <td className="py-1 pr-2">
                <input inputMode="decimal" value={line.debit} onChange={(e) => update(line.key, { debit: e.target.value, credit: "" })} className={inputClass} />
              </td>
              <td className="py-1">
                <input inputMode="decimal" value={line.credit} onChange={(e) => update(line.key, { credit: e.target.value, debit: "" })} className={inputClass} />
              </td>
            </tr>
          ))}
        </tbody>
        <tfoot className="font-medium">
          <tr>
            <td className="py-2">{msg("ledger.journal.totals")}</td>
            <td className="py-2">{formatMoney(total("debit"))}</td>
            <td className="py-2">{formatMoney(total("credit"))}</td>
          </tr>
        </tfoot>
      </table>

      <ProblemMessage problem={problem} />
      {done && <p className="rounded-md bg-green-50 p-3 text-sm text-green-800">{done}</p>}

      <div className="flex gap-3">
        <button type="button" onClick={() => setLines((all) => [...all, emptyLine(Math.max(...all.map((l) => l.key)) + 1)])} className="rounded border border-slate-300 px-3 py-1.5 text-sm">
          {msg("ledger.journal.addLine")}
        </button>
        <button type="submit" disabled={busy} className="rounded bg-brand-600 px-4 py-1.5 text-sm text-white hover:bg-brand-700 disabled:opacity-50">
          {msg("ledger.journal.post")}
        </button>
      </div>
    </form>
  );
}
