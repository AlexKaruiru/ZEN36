"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  Badge,
  Button,
  type Column,
  DataTable,
  Field,
  Input,
  PageHeader,
  Select,
} from "@/components/ui";
import { useCan, useScreenTab } from "@/components/workspace/workspace";
import { type Away, type Roster, schoolApi } from "@/lib/api/school/school";
import { formatDate, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { AwayFields, readyAway } from "./duty-people";
import { refresh, TeacherSelect, useTeachers } from "./shared";

export default function RosterScreen() {
  const code = useScreenTab().params.code ?? "";
  const roster = useQuery({ queryKey: ["school", "roster", code], queryFn: () => schoolApi.roster(code) });
  return <QueryState query={roster}>{(r) => <RosterPage roster={r} />}</QueryState>;
}

type Slot = Roster["slots"][number];
const slotDays = (s: Slot) =>
  s.from === s.to ? formatDate(s.from) : `${formatDate(s.from)} – ${formatDate(s.to)}`;

function RosterPage({ roster }: { roster: Roster }) {
  const { setTitle, close } = useScreenTab();
  useEffect(() => setTitle(roster.name), [setTitle, roster.name]);
  const canManage = useCan("edu.duty.manage");
  const [dialog, setDialog] = useState<"plan" | "remove" | Slot | null>(null);
  const now = today();
  const columns: Column<Slot>[] = [
    {
      accessorKey: "from",
      header: msg("school.duty.when"),
      meta: { primary: true },
      cell: ({ row: { original: s } }) => (
        <span className="flex flex-wrap items-center gap-2">
          {slotDays(s)}
          {s.from <= now && now <= s.to && <Badge tone="success">{msg("school.duty.now")}</Badge>}
        </span>
      ),
    },
    {
      id: "teachers",
      accessorFn: (s) => s.teachers.map((t) => t.name).join(", "),
      header: msg("school.teachers"),
    },
    ...(canManage
      ? [
          {
            id: "swap",
            header: msg("common.action"),
            enableSorting: false,
            cell: ({ row: { original: s } }) =>
              s.to >= now &&
              s.teachers.length > 0 && (
                <Button variant="ghost" size="sm" onClick={() => setDialog(s)}>
                  {msg("school.duty.swap")}
                </Button>
              ),
          } satisfies Column<Slot>,
        ]
      : []),
  ];
  return (
    <>
      <PageHeader
        title={roster.name}
        description={`${formatDate(roster.startDate)} – ${formatDate(roster.endDate)}`}
        actions={
          canManage && (
            <>
              {roster.startDate > now && (
                <Button variant="secondary" onClick={() => setDialog("remove")}>
                  {msg("common.remove")}
                </Button>
              )}
              {roster.endDate >= now && (
                <Button variant="secondary" onClick={() => setDialog("plan")}>
                  {msg("school.duty.replan")}
                </Button>
              )}
            </>
          )
        }
      />
      {roster.shortSlots.length > 0 && (
        <Alert tone="warning" title={msg("school.duty.short")} className="mb-6">
          {roster.shortSlots.map(formatDate).join(", ")}
        </Alert>
      )}
      <DataTable
        label={roster.name}
        columns={columns}
        rows={roster.slots}
        rowId={(s) => s.from}
        pageSize={50}
      />
      {dialog === "plan" && <ReplanDialog roster={roster} onClose={() => setDialog(null)} />}
      {dialog === "remove" && (
        <ActionDialog
          open
          onClose={() => setDialog(null)}
          title={msg("common.removeOne", { name: roster.name })}
          description={msg("school.duty.removeBody")}
          submitLabel={msg("common.remove")}
          danger
          action={() => schoolApi.removeRoster(roster.code)}
          refresh={[
            ["school", "rosters"],
            ["school", "on-duty"],
          ]}
          onDone={close}
        />
      )}
      {dialog && typeof dialog === "object" && (
        <SwapDialog roster={roster} slot={dialog} onClose={() => setDialog(null)} />
      )}
    </>
  );
}

const yearOf = (roster: Roster) => Number(roster.startDate.slice(0, 4));

/** Plans the rest again, for a teacher who fell ill or one who joined. */
function ReplanDialog({ roster, onClose }: { roster: Roster; onClose: () => void }) {
  const teachers = useTeachers(yearOf(roster));
  // biome-ignore lint/complexity/useMathMinMax: days are text
  const [from, setFrom] = useState(roster.startDate > today() ? roster.startDate : today());
  const [everyone, setEveryone] = useState("same");
  const [away, setAway] = useState<Away[]>([]);
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("school.duty.replanTitle", { name: roster.name })}
      description={msg("school.duty.replanBody")}
      submitLabel={msg("school.duty.replan")}
      action={() =>
        schoolApi.replanRoster(roster.code, {
          fromDate: from,
          teachers: everyone === "all" ? teachers : null,
          away: readyAway(away),
        })
      }
      refresh={refresh}
    >
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={msg("common.from")} required>
          <Input
            type="date"
            min={roster.startDate}
            max={roster.endDate}
            value={from}
            onChange={(e) => setFrom(e.target.value)}
          />
        </Field>
        <Field label={msg("school.duty.with")}>
          <Select value={everyone} onChange={(e) => setEveryone(e.target.value)}>
            <option value="same">{msg("school.duty.same")}</option>
            <option value="all">{msg("school.duty.all")}</option>
          </Select>
        </Field>
      </div>
      <AwayFields teachers={teachers} away={away} onChange={setAway} />
    </ActionDialog>
  );
}

function SwapDialog({ roster, slot, onClose }: { roster: Roster; slot: Slot; onClose: () => void }) {
  const teachers = useTeachers(yearOf(roster))?.filter(
    (t) => !slot.teachers.some((s) => s.staffNo === t.staffNo),
  );
  const [from, setFrom] = useState(slot.teachers[0]?.staffNo ?? "");
  const [to, setTo] = useState("");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("school.duty.swapTitle")}
      description={slotDays(slot)}
      submitLabel={msg("school.duty.swap")}
      disabled={!to}
      action={() =>
        schoolApi.swapDuty(roster.code, {
          date: slot.from,
          fromStaffNo: from,
          toStaffNo: to,
          toName: teachers?.find((t) => t.staffNo === to)?.name ?? "",
        })
      }
      refresh={refresh}
    >
      <Field label={msg("school.duty.instead")}>
        <Select value={from} onChange={(e) => setFrom(e.target.value)}>
          {slot.teachers.map((t) => (
            <option key={t.staffNo} value={t.staffNo}>
              {t.name}
            </option>
          ))}
        </Select>
      </Field>
      <Field label={msg("school.duty.comes")} required>
        <TeacherSelect teachers={teachers} value={to} onChange={setTo} />
      </Field>
    </ActionDialog>
  );
}
