"use client";

import { AddLine, RemoveLine } from "@/components/line-buttons";
import { Alert, Checkbox, Input } from "@/components/ui";
import type { Away, Teacher } from "@/lib/api/school/school";
import { msg } from "@/lib/i18n/msg";
import { TeacherSelect } from "./shared";

/** Everyone who teaches is on the roster unless unticked. */
export function PoolFields({
  teachers,
  out,
  onChange,
}: {
  teachers: Teacher[] | undefined;
  /** Staff numbers left out. */
  out: string[];
  onChange: (out: string[]) => void;
}) {
  if (teachers?.length === 0) return <Alert tone="warning">{msg("school.teachers.first")}</Alert>;
  return (
    <fieldset>
      <legend className="mb-1 font-medium text-sm">{msg("school.teachers")}</legend>
      <div className="grid max-h-44 gap-1 overflow-y-auto rounded-md border border-line p-3 sm:grid-cols-2">
        {teachers?.map((t) => (
          <Checkbox
            key={t.staffNo}
            label={t.name}
            checked={!out.includes(t.staffNo)}
            onCheckedChange={(on) =>
              onChange(on ? out.filter((no) => no !== t.staffNo) : [...out, t.staffNo])
            }
          />
        ))}
      </div>
    </fieldset>
  );
}

/** The lines filled in; one without a teacher is not one yet. */
export const readyAway = (away: Away[]) => away.filter((a) => a.staffNo && a.from && a.to);

/** Who is not there for some days: they are left out of the plan on those. */
export function AwayFields({
  teachers,
  away,
  onChange,
}: {
  teachers: Teacher[] | undefined;
  away: Away[];
  onChange: (away: Away[]) => void;
}) {
  const change = (i: number, part: Partial<Away>) =>
    onChange(away.map((a, x) => (x === i ? { ...a, ...part } : a)));
  return (
    <fieldset className="space-y-2">
      <legend className="mb-1 font-medium text-sm">{msg("school.away")}</legend>
      {away.map((a, i) => (
        // biome-ignore lint/suspicious/noArrayIndexKey: lines have no name of their own and every field is controlled
        <div key={i} className="grid grid-cols-[1fr_1fr_auto] gap-2 sm:grid-cols-[2fr_1fr_1fr_auto]">
          <div className="col-span-3 sm:col-span-1">
            <TeacherSelect
              aria-label={`${msg("school.teacher")} ${i + 1}`}
              teachers={teachers}
              value={a.staffNo}
              onChange={(staffNo) => change(i, { staffNo })}
            />
          </div>
          <Input
            type="date"
            aria-label={`${msg("common.from")} ${i + 1}`}
            required
            value={a.from}
            onChange={(e) => change(i, { from: e.target.value })}
          />
          <Input
            type="date"
            aria-label={`${msg("common.to")} ${i + 1}`}
            required
            min={a.from}
            value={a.to}
            onChange={(e) => change(i, { to: e.target.value })}
          />
          <RemoveLine
            line={i + 1}
            disabled={false}
            onClick={() => onChange(away.filter((_, x) => x !== i))}
          />
        </div>
      ))}
      <AddLine onClick={() => onChange([...away, { staffNo: "", from: "", to: "" }])} />
    </fieldset>
  );
}
