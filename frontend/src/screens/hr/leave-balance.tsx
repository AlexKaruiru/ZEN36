"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { QueryState } from "@/components/query-state";
import { Button, Field, Input, PageHeader, Select, Textarea, toast, YearSelect } from "@/components/ui";
import { useCan, useScreenTab } from "@/components/workspace/workspace";
import { type LeaveYear, leaveApi } from "@/lib/api/hr/leave";
import { today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { LeaveYearView } from "./leave-parts";
import { refresh } from "./shared";

export default function LeaveBalanceScreen() {
  const { params, setTitle } = useScreenTab();
  const code = params.code ?? "";
  const canManage = useCan("hr.leave.manage");
  const [year, setYear] = useState(Number(today().slice(0, 4)));
  const [adjusting, setAdjusting] = useState(false);
  const leave = useQuery({
    queryKey: ["hr", "leave-of", code, year],
    queryFn: () => leaveApi.of(code, year),
  });
  const name = leave.data?.employeeName;
  useEffect(() => {
    if (name) setTitle(msg("hr.leave.titleOf", { name }));
  }, [setTitle, name]);
  return (
    <>
      <PageHeader
        title={name ?? code}
        description={msg("hr.leave.balance")}
        actions={
          <>
            <YearSelect value={year} onChange={setYear} ahead />
            {canManage && leave.data && (
              <Button variant="secondary" onClick={() => setAdjusting(true)}>
                {msg("hr.leave.adjust")}
              </Button>
            )}
          </>
        }
      />
      <QueryState query={leave}>{(y) => <LeaveYearView year={y} />}</QueryState>
      {adjusting && leave.data && <AdjustDialog leave={leave.data} onClose={() => setAdjusting(false)} />}
    </>
  );
}

function AdjustDialog({ leave, onClose }: { leave: LeaveYear; onClose: () => void }) {
  const types = leave.balances.filter((b) => b.entitled !== null);
  const [typeCode, setType] = useState(types[0]?.typeCode ?? "");
  const [days, setDays] = useState("");
  const [reason, setReason] = useState("");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("hr.leave.adjustOf", { name: leave.employeeName, year: leave.year })}
      submitLabel={msg("common.save")}
      disabled={!typeCode}
      action={() =>
        leaveApi.adjust({
          employeeCode: leave.employeeCode,
          typeCode,
          year: leave.year,
          days: Number(days),
          reason: reason.trim(),
        })
      }
      refresh={refresh}
      onDone={() => toast.success(msg("party.saved", { name: leave.employeeName }))}
    >
      <Field label={msg("hr.leave.type")} required>
        <Select value={typeCode} onChange={(e) => setType(e.target.value)}>
          {types.map((t) => (
            <option key={t.typeCode} value={t.typeCode}>
              {t.typeName}
            </option>
          ))}
        </Select>
      </Field>
      <Field label={msg("hr.leave.adjustDays")} required hint={msg("hr.leave.adjustHint")}>
        <Input type="number" step={0.25} value={days} onChange={(e) => setDays(e.target.value)} />
      </Field>
      <Field label={msg("approval.reason")} required>
        <Textarea rows={2} maxLength={500} value={reason} onChange={(e) => setReason(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}
