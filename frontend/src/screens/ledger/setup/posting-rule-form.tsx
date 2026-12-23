"use client";

import { useId, useState } from "react";
import { AccountSelect } from "@/components/ledger/pickers";
import { AddLine, RemoveLine } from "@/components/line-buttons";
import { ProblemMessage } from "@/components/problem-message";
import { Button, Card, CardBody, CardFooter, Field, Input, Select, toast } from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useScreenTab } from "@/components/workspace/workspace";
import { type PostingRule, type PostingRuleLine, setupApi } from "@/lib/api/ledger/finance";
import { msg } from "@/lib/i18n/msg";

type DraftLine = PostingRuleLine & { key: number };

const blank = (key: number, side: DraftLine["side"]): DraftLine => ({
  key,
  side,
  accountCode: "",
  amountKey: "",
  memo: "",
});

export function PostingRuleForm({
  rule,
  onSaved,
  onCancel,
}: {
  /** Leave out for a new one. */
  rule?: PostingRule;
  onSaved: (rule: PostingRule) => void;
  onCancel?: () => void;
}) {
  const [code, setCode] = useState("");
  const [description, setDescription] = useState(rule?.description ?? "");
  const [lines, setLines] = useState<DraftLine[]>(
    () => rule?.lines.map((l) => ({ ...l, key: l.lineNo })) ?? [blank(1, "Debit"), blank(2, "Credit")],
  );
  const { busy, problem, run } = useSubmit();
  const { setUnsaved } = useScreenTab();
  const names = useId();
  const change = (key: number, patch: Partial<DraftLine>) => {
    setLines((all) => all.map((l) => (l.key === key ? { ...l, ...patch } : l)));
    setUnsaved(true);
  };
  const save = run(async () => {
    const content = {
      description: description.trim(),
      lines: lines.map(({ side, accountCode, amountKey, memo }) => ({
        side,
        accountCode,
        amountKey,
        memo: memo?.trim() || null,
      })),
    };
    const saved = rule
      ? await setupApi.updateRule(rule.code, content)
      : await setupApi.createRule({ ...content, code: code.trim() });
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
          <div className="grid gap-4 sm:grid-cols-[16rem_1fr]">
            {!rule && (
              <Field label={msg("ledger.col.code")} required hint={msg("rule.codeHint")}>
                <Input
                  value={code}
                  maxLength={50}
                  autoCapitalize="none"
                  onChange={(e) => setCode(e.target.value.toLowerCase())}
                />
              </Field>
            )}
            <Field label={msg("ledger.journal.description")} required className={rule && "col-span-full"}>
              <Input value={description} maxLength={200} onChange={(e) => setDescription(e.target.value)} />
            </Field>
          </div>
          <div>
            <h2 className="mb-1 font-semibold">{msg("ledger.journal.lines")}</h2>
            <p className="mb-3 text-muted text-sm">{msg("rule.linesHint")}</p>
            <datalist id={names}>
              {[...new Set(lines.map((l) => l.amountKey))].filter(Boolean).map((k) => (
                <option key={k} value={k} />
              ))}
            </datalist>
            <ul className="space-y-4">
              {lines.map((line, i) => (
                <li
                  key={line.key}
                  className="grid grid-cols-2 items-end gap-3 border-line border-b pb-4 last:border-0 lg:grid-cols-[8rem_1fr_10rem_1fr_2.25rem]"
                >
                  <Field label={msg("rule.side")} required>
                    <Select
                      value={line.side}
                      onChange={(e) => change(line.key, { side: e.target.value as DraftLine["side"] })}
                    >
                      <option value="Debit">{msg("ledger.col.debit")}</option>
                      <option value="Credit">{msg("ledger.col.credit")}</option>
                    </Select>
                  </Field>
                  <Field
                    label={msg("ledger.journal.lineAccount", { line: i + 1 })}
                    required
                    className="max-lg:order-first max-lg:col-span-full"
                  >
                    <AccountSelect
                      by="code"
                      includeInactive={Boolean(rule)}
                      value={line.accountCode}
                      onChange={(accountCode) => change(line.key, { accountCode })}
                    />
                  </Field>
                  <Field label={msg("rule.amount")} required>
                    <Input
                      value={line.amountKey}
                      list={names}
                      pattern="[a-z][a-z0-9_]*"
                      maxLength={30}
                      title={msg("rule.amountHint")}
                      autoCapitalize="none"
                      onChange={(e) => change(line.key, { amountKey: e.target.value.toLowerCase() })}
                    />
                  </Field>
                  <Field label={msg("ledger.col.memo")}>
                    <Input
                      value={line.memo ?? ""}
                      maxLength={200}
                      onChange={(e) => change(line.key, { memo: e.target.value })}
                    />
                  </Field>
                  <RemoveLine
                    line={i + 1}
                    disabled={lines.length <= 2}
                    onClick={() => setLines((all) => all.filter((l) => l.key !== line.key))}
                    className="max-lg:justify-self-end"
                  />
                </li>
              ))}
            </ul>
            <AddLine
              className="mt-3"
              onClick={() =>
                setLines((all) => [...all, blank(Math.max(...all.map((l) => l.key)) + 1, "Credit")])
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
            {msg("rule.save")}
          </Button>
        </CardFooter>
      </form>
    </Card>
  );
}
