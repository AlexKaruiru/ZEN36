"use client";

import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { ProblemMessage } from "@/components/problem-message";
import {
  AmountInput,
  Button,
  Card,
  CardBody,
  CardFooter,
  CardHeader,
  EmptyState,
  Field,
  Select,
} from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { posApi, type Till } from "@/lib/api/pos/pos";
import { parseAmount } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

/** Before the first sale: which till, and how much money is in its drawer. */
export function OpenShift({ tills }: { tills: Till[] }) {
  const { userName } = useWorkspace();
  const allowed = useCan("pos.shifts.open");
  const queries = useQueryClient();
  const { busy, problem, run } = useSubmit();
  const free = tills.filter((t) => t.isActive && !t.openShiftId);
  const [chosen, setChosen] = useState("");
  const [float, setFloat] = useState("");
  const tillCode = chosen || (free[0]?.code ?? "");
  if (!allowed) return <EmptyState title={msg("shift.none")} description={msg("shift.askOther")} />;
  if (free.length === 0)
    return <EmptyState title={msg("shift.noTill")} description={msg("shift.noTillBody")} />;
  return (
    <Card className="mx-auto max-w-lg">
      <form
        data-unsaved-ignore
        onSubmit={run(async () => {
          await posApi.openShift({ tillCode, cashier: userName, openingFloat: parseAmount(float) });
          await queries.invalidateQueries({ queryKey: ["pos"] });
        })}
      >
        <CardHeader title={msg("shift.start")} description={msg("shift.startBody")} />
        <CardBody className="space-y-4">
          <Field label={msg("till.one")} required>
            <Select value={tillCode} onChange={(e) => setChosen(e.target.value)}>
              {free.map((t) => (
                <option key={t.id} value={t.code}>
                  {t.name}
                </option>
              ))}
            </Select>
          </Field>
          <Field label={msg("shift.float")} required hint={msg("shift.floatHint")}>
            <AmountInput value={float} onChange={(e) => setFloat(e.target.value)} />
          </Field>
          <ProblemMessage problem={problem} />
        </CardBody>
        <CardFooter>
          <Button type="submit" loading={busy} disabled={Number.isNaN(parseAmount(float))}>
            {msg("shift.start")}
          </Button>
        </CardFooter>
      </form>
    </Card>
  );
}
