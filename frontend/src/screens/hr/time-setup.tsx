"use client";

import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { ActiveBadge } from "@/components/active-status";
import { ChoiceSelect, PersonSelect } from "@/components/choice-select";
import { QueryState } from "@/components/query-state";
import { SetupList } from "@/components/setup-list";
import {
  Alert,
  Badge,
  Button,
  Checkbox,
  type Column,
  Dialog,
  Field,
  Input,
  PageHeader,
  Select,
  Switch,
  Tabs,
  toast,
} from "@/components/ui";
import { WorkingWeekForm } from "@/components/working-week";
import { useCan } from "@/components/workspace/workspace";
import {
  attendanceApi,
  type ClockDevice,
  type ClockDeviceKind,
  type ClockMethod,
  type StaffSignIn,
  type WorkPlace,
} from "@/lib/api/hr/attendance";
import { type LeaveType, leaveApi, type WorkWeek } from "@/lib/api/hr/leave";
import { formatDateTime, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { whereAmI } from "@/lib/location";
import { orNull } from "@/lib/text";
import { usePlaces } from "./clock-screens";
import { useLeaveTypes } from "./leave-parts";
import { refresh } from "./shared";
import { missingKinds, UsualLeaveDialog } from "./usual-leave";

export default function TimeSetupScreen() {
  const leave = useCan("hr.leave.manage");
  const attendance = useCan("hr.attendance.manage");
  return (
    <>
      <PageHeader title={msg("menu.hr.time_setup")} description={msg("hr.timeSetup.intro")} />
      <Tabs
        tabs={[
          { id: "week", label: msg("hr.week"), content: <Week /> },
          ...(leave ? [{ id: "types", label: msg("hr.leave.types"), content: <Types /> }] : []),
          ...(attendance
            ? [
                { id: "ways", label: msg("hr.ways"), content: <Ways /> },
                { id: "places", label: msg("hr.places"), content: <Places /> },
                { id: "devices", label: msg("hr.devices"), content: <Devices /> },
                { id: "staff", label: msg("hr.staffSignIn"), content: <Staff /> },
              ]
            : []),
        ]}
      />
    </>
  );
}

type Holiday = WorkWeek["holidays"][number];

function Week() {
  const queries = useQueryClient();
  const week = useQuery({ queryKey: ["hr", "work-week"], queryFn: leaveApi.workWeek });
  return (
    <QueryState query={week}>
      {(w) => (
        <WorkingWeekForm<Holiday>
          intro={msg("hr.week.intro")}
          days={w.days}
          offDays={w.holidays}
          texts={{ title: msg("hr.holidays"), empty: msg("hr.holidays.empty"), add: msg("hr.holiday.add") }}
          make={(day, everyYear) => ({ ...day, everyYear })}
          tick={{
            label: msg("hr.holiday.everyYear"),
            note: (h) => h.everyYear && msg("hr.holiday.everyYear").toLowerCase(),
          }}
          save={async (days, holidays) => {
            queries.setQueryData(["hr", "work-week"], await leaveApi.setWorkWeek({ days, holidays }));
            await queries.invalidateQueries({ queryKey: ["hr"] });
          }}
        />
      )}
    </QueryState>
  );
}

const activeColumn = <T extends { isActive: boolean }>(): Column<T> => ({
  id: "active",
  accessorFn: (x) => msg(x.isActive ? "common.active" : "common.inactive"),
  header: msg("ledger.col.status"),
  cell: ({ row }) => <ActiveBadge isActive={row.original.isActive} />,
});

const typeColumns: Column<LeaveType>[] = [
  { accessorKey: "name", header: msg("ledger.col.name"), meta: { primary: true } },
  { accessorKey: "code", header: msg("ledger.col.code") },
  {
    id: "days",
    accessorFn: (t) => t.daysPerYear,
    header: msg("hr.leave.perYear"),
    meta: { numeric: true },
    cell: ({ row: { original: t } }) =>
      t.daysPerYear === null ? msg("hr.leave.noLimit") : formatNumber(t.daysPerYear),
  },
  {
    accessorKey: "carryOverDays",
    header: msg("hr.leave.carryUpTo"),
    meta: { numeric: true },
    cell: ({ row }) => formatNumber(row.original.carryOverDays),
  },
  {
    id: "counts",
    accessorFn: (t) => msg(t.countsAllDays ? "hr.leave.allDays" : "hr.leave.workingDays"),
    header: msg("hr.leave.counts"),
  },
  {
    id: "paid",
    accessorFn: (t) => msg(t.isPaid ? "hr.leave.paid" : "hr.leave.unpaid"),
    header: msg("hr.leave.pay"),
  },
  activeColumn(),
];

function Types() {
  const types = useLeaveTypes();
  const [adding, setAdding] = useState(false);
  return (
    <QueryState query={types}>
      {(rows) => (
        <>
          {adding && <UsualLeaveDialog types={rows} onClose={() => setAdding(false)} />}
          <SetupList
            toolbar={
              missingKinds(rows).length > 0 && (
                <Button variant="secondary" onClick={() => setAdding(true)}>
                  {msg("hr.leave.usual")}
                </Button>
              )
            }
            label={msg("hr.leave.types")}
            columns={typeColumns}
            rows={rows}
            rowId={(t) => t.code}
            name={(t) => t.name}
            addLabel={msg("hr.leave.newType")}
            empty={msg("hr.leave.noTypes")}
            form={(t, onClose) => <TypeDialog type={t} onClose={onClose} />}
          />
        </>
      )}
    </QueryState>
  );
}

function TypeDialog({ type, onClose }: { type?: LeaveType; onClose: () => void }) {
  const [form, setForm] = useState({
    code: type?.code ?? "",
    name: type?.name ?? "",
    days: type?.daysPerYear?.toString() ?? "",
    carry: String(type?.carryOverDays ?? 0),
    isPaid: type?.isPaid ?? true,
    countsAllDays: type?.countsAllDays ?? false,
    isActive: type?.isActive ?? true,
  });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  const same = {
    name: form.name.trim(),
    daysPerYear: form.days === "" ? null : Number(form.days),
    isPaid: form.isPaid,
    carryOverDays: Number(form.carry || 0),
  };
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={type ? msg("party.edit", { name: type.name }) : msg("hr.leave.newType")}
      submitLabel={msg("common.save")}
      action={() =>
        type
          ? leaveApi.updateType(type.code, { ...same, isActive: form.isActive })
          : leaveApi.createType({ ...same, code: form.code.trim(), countsAllDays: form.countsAllDays })
      }
      refresh={refresh}
      onDone={(t) => toast.success(msg("party.saved", { name: t.name }))}
    >
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={msg("ledger.col.code")} required>
          <Input
            value={form.code}
            maxLength={20}
            disabled={Boolean(type)}
            onChange={(e) => set({ code: e.target.value })}
          />
        </Field>
        <Field label={msg("ledger.col.name")} required>
          <Input value={form.name} maxLength={100} onChange={(e) => set({ name: e.target.value })} />
        </Field>
        <Field label={msg("hr.leave.perYear")} hint={msg("hr.leave.perYearHint")}>
          <Input
            type="number"
            min={0.25}
            max={366}
            step={0.25}
            value={form.days}
            onChange={(e) => set({ days: e.target.value })}
          />
        </Field>
        <Field label={msg("hr.leave.carryUpTo")} hint={msg("hr.leave.carryHint")}>
          <Input
            type="number"
            min={0}
            max={366}
            step={0.25}
            disabled={form.days === ""}
            value={form.days === "" ? "0" : form.carry}
            onChange={(e) => set({ carry: e.target.value })}
          />
        </Field>
      </div>
      <Checkbox
        label={msg("hr.leave.paidLong")}
        checked={form.isPaid}
        onCheckedChange={(on) => set({ isPaid: on === true })}
      />
      <Checkbox
        label={msg("hr.leave.allDaysLong")}
        checked={form.countsAllDays}
        disabled={Boolean(type)}
        onCheckedChange={(on) => set({ countsAllDays: on === true })}
      />
      {type && (
        <Switch
          label={msg("common.active")}
          checked={form.isActive}
          onCheckedChange={(isActive) => set({ isActive })}
        />
      )}
    </ActionDialog>
  );
}

const useClockChoices = () => useQuery({ queryKey: ["hr", "clock-choices"], queryFn: attendanceApi.choices });

const allWays: ClockMethod[] = ["Scan", "AtPlace", "Remote", "App", "Pin", "Biometric", "Card", "Ussd"];

/** What this client uses, and what each way needs. Switched on and off in the settings, like every other choice. */
function Ways() {
  const choices = useClockChoices();
  return (
    <QueryState query={choices}>
      {({ methods }) => (
        <div className="max-w-3xl space-y-4">
          <Alert>{msg("hr.ways.where")}</Alert>
          <ul className="space-y-4" aria-label={msg("hr.ways")}>
            {allWays.map((w) => (
              <li key={w} className="flex gap-3">
                <span className="w-12 shrink-0">
                  <Badge tone={methods.includes(w) ? "success" : "neutral"}>
                    {msg(methods.includes(w) ? "hr.ways.on" : "hr.ways.off")}
                  </Badge>
                </span>
                <span className="min-w-0 text-sm">
                  <span className="font-medium">{msg(`hr.method.${w}`)}</span>
                  <span className="block text-muted">
                    {msg(`settings.help.Hr:ClockWith:${w}` as "hr.ways")}
                  </span>
                </span>
              </li>
            ))}
          </ul>
        </div>
      )}
    </QueryState>
  );
}

const placeColumns: Column<WorkPlace>[] = [
  { accessorKey: "name", header: msg("hr.place.name"), meta: { primary: true } },
  { accessorKey: "code", header: msg("hr.place.code") },
  {
    id: "where",
    accessorFn: (p) =>
      p.latitude === null
        ? msg("hr.place.noLocation")
        : msg("hr.place.within", {
            where: `${p.latitude}, ${p.longitude}`,
            meters: formatNumber(p.radiusMeters),
          }),
    header: msg("hr.place.location"),
  },
  activeColumn(),
];

function Places() {
  const places = usePlaces();
  return (
    <QueryState query={places}>
      {(rows) => (
        <SetupList
          label={msg("hr.places")}
          columns={placeColumns}
          rows={rows}
          rowId={(p) => p.code}
          name={(p) => p.name}
          addLabel={msg("hr.place.new")}
          empty={msg("hr.places.empty")}
          form={(p, onClose) => <PlaceDialog place={p} onClose={onClose} />}
        />
      )}
    </QueryState>
  );
}

function PlaceDialog({ place, onClose }: { place?: WorkPlace; onClose: () => void }) {
  const [form, setForm] = useState({
    code: place?.code ?? "",
    name: place?.name ?? "",
    latitude: place?.latitude?.toString() ?? "",
    longitude: place?.longitude?.toString() ?? "",
    radius: String(place?.radiusMeters ?? 100),
    scanNeedsLocation: place?.scanNeedsLocation ?? false,
    isActive: place?.isActive ?? true,
  });
  const [finding, setFinding] = useState(false);
  const [notFound, setNotFound] = useState("");
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  const hasLocation = form.latitude !== "" && form.longitude !== "";
  const here = async () => {
    setFinding(true);
    setNotFound("");
    try {
      const at = await whereAmI();
      set({ latitude: at.latitude.toFixed(6), longitude: at.longitude.toFixed(6) });
    } catch (error) {
      setNotFound((error as Error).message);
    }
    setFinding(false);
  };
  const number = (text: string) => (text === "" ? null : Number(text));
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={place ? msg("party.edit", { name: place.name }) : msg("hr.place.new")}
      submitLabel={msg("common.save")}
      action={() =>
        attendanceApi.savePlace(!place, {
          code: form.code.trim(),
          name: form.name.trim(),
          latitude: number(form.latitude),
          longitude: number(form.longitude),
          radiusMeters: Number(form.radius),
          scanNeedsLocation: hasLocation && form.scanNeedsLocation,
          isActive: form.isActive,
        })
      }
      refresh={refresh}
      onDone={(p) => toast.success(msg("party.saved", { name: p.name }))}
    >
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={msg("hr.place.code")} required>
          <Input
            value={form.code}
            maxLength={20}
            disabled={Boolean(place)}
            onChange={(e) => set({ code: e.target.value })}
          />
        </Field>
        <Field label={msg("hr.place.name")} required>
          <Input value={form.name} maxLength={100} onChange={(e) => set({ name: e.target.value })} />
        </Field>
        <Field label={msg("hr.place.latitude")} required={form.longitude !== ""}>
          <Input
            type="number"
            step="any"
            min={-90}
            max={90}
            value={form.latitude}
            onChange={(e) => set({ latitude: e.target.value })}
          />
        </Field>
        <Field label={msg("hr.place.longitude")} required={form.latitude !== ""}>
          <Input
            type="number"
            step="any"
            min={-180}
            max={180}
            value={form.longitude}
            onChange={(e) => set({ longitude: e.target.value })}
          />
        </Field>
      </div>
      <Button type="button" variant="secondary" size="sm" loading={finding} onClick={here}>
        {msg("hr.place.here")}
      </Button>
      {notFound && <Alert tone="warning">{notFound}</Alert>}
      <Field label={msg("hr.place.radius")} required hint={msg("hr.place.radiusHint")}>
        <Input
          type="number"
          min={10}
          max={5000}
          value={form.radius}
          onChange={(e) => set({ radius: e.target.value })}
        />
      </Field>
      <Checkbox
        label={msg("hr.place.scanNeedsLocation")}
        disabled={!hasLocation}
        checked={hasLocation && form.scanNeedsLocation}
        onCheckedChange={(on) => set({ scanNeedsLocation: on === true })}
      />
      {place && (
        <Switch
          label={msg("common.active")}
          checked={form.isActive}
          onCheckedChange={(isActive) => set({ isActive })}
        />
      )}
    </ActionDialog>
  );
}

const deviceColumns: Column<ClockDevice>[] = [
  { accessorKey: "name", header: msg("hr.device.name"), meta: { primary: true } },
  { accessorKey: "code", header: msg("ledger.col.code") },
  { id: "kind", accessorFn: (d) => msg(`hr.method.${d.kind}`), header: msg("hr.device.kind") },
  { accessorKey: "placeName", header: msg("hr.place.name") },
  {
    id: "last",
    accessorFn: (d) => (d.lastEventAt ? formatDateTime(d.lastEventAt) : msg("hr.device.never")),
    header: msg("hr.device.last"),
  },
  activeColumn(),
];

const clockUrl = (d: Pick<ClockDevice, "code" | "kind">, key: string) =>
  d.kind === "Ussd"
    ? `…/api/v1/hr/clock/ussd/${encodeURIComponent(d.code)}?key=${key}`
    : `…/api/v1/hr/clock/devices/${encodeURIComponent(d.code)}/events`;

function Devices() {
  const devices = useQuery({ queryKey: ["hr", "devices"], queryFn: attendanceApi.devices });
  const [shown, setShown] = useState<{ device: ClockDevice; key: string } | null>(null);
  return (
    <>
      <QueryState query={devices}>
        {(rows) => (
          <SetupList
            label={msg("hr.devices")}
            columns={deviceColumns}
            rows={rows}
            rowId={(d) => d.code}
            name={(d) => d.name}
            addLabel={msg("hr.device.new")}
            empty={msg("hr.devices.empty")}
            form={(d, onClose) => <DeviceDialog device={d} onClose={onClose} onKey={setShown} />}
          />
        )}
      </QueryState>
      {shown && (
        <Dialog
          open
          onOpenChange={() => setShown(null)}
          title={msg("hr.device.keyOf", { name: shown.device.name })}
        >
          <div className="space-y-4 pb-3 text-sm">
            <Alert tone="warning">{msg("hr.device.keyOnce")}</Alert>
            <p className="select-all break-all rounded bg-subtle p-3 font-mono">{shown.key}</p>
            <p>{msg(shown.device.kind === "Ussd" ? "hr.device.useUssd" : "hr.device.useReader")}</p>
            <p className="select-all break-all rounded bg-subtle p-3 font-mono">
              {clockUrl(shown.device, shown.key)}
            </p>
          </div>
        </Dialog>
      )}
    </>
  );
}

const kinds: ClockDeviceKind[] = ["Biometric", "Card", "Ussd"];

function DeviceDialog({
  device,
  onClose,
  onKey,
}: {
  device?: ClockDevice;
  onClose: () => void;
  onKey: (made: { device: ClockDevice; key: string }) => void;
}) {
  const { data: places } = usePlaces();
  const [form, setForm] = useState({
    code: device?.code ?? "",
    name: device?.name ?? "",
    kind: device?.kind ?? ("Biometric" as ClockDeviceKind),
    placeCode: device?.placeCode ?? "",
    isActive: device?.isActive ?? true,
  });
  const [renew, setRenew] = useState(false);
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  const save = async () => {
    const request = {
      ...form,
      code: form.code.trim(),
      name: form.name.trim(),
      placeCode: orNull(form.placeCode),
    };
    if (!device) return attendanceApi.addDevice(request);
    const saved = await attendanceApi.updateDevice(request);
    return renew ? attendanceApi.newKey(device.code) : { device: saved, key: "" };
  };
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={device ? msg("party.edit", { name: device.name }) : msg("hr.device.new")}
      submitLabel={msg("common.save")}
      action={save}
      refresh={refresh}
      onDone={(made) => {
        toast.success(msg("party.saved", { name: made.device.name }));
        if (made.key) onKey(made);
      }}
    >
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={msg("ledger.col.code")} required>
          <Input
            value={form.code}
            maxLength={20}
            disabled={Boolean(device)}
            onChange={(e) => set({ code: e.target.value })}
          />
        </Field>
        <Field label={msg("hr.device.name")} required>
          <Input value={form.name} maxLength={100} onChange={(e) => set({ name: e.target.value })} />
        </Field>
        <Field label={msg("hr.device.kind")}>
          <Select
            value={form.kind}
            disabled={Boolean(device)}
            onChange={(e) => set({ kind: e.target.value as ClockDeviceKind })}
          >
            {kinds.map((k) => (
              <option key={k} value={k}>
                {msg(`hr.method.${k}`)}
              </option>
            ))}
          </Select>
        </Field>
        <Field label={msg("hr.place.name")}>
          <ChoiceSelect
            options={[{ code: "", name: msg("common.none") }, ...(places?.filter((p) => p.isActive) ?? [])]}
            placeholder={msg("common.none")}
            value={form.placeCode}
            onChange={(placeCode) => set({ placeCode })}
          />
        </Field>
      </div>
      {device && (
        <>
          <Switch
            label={msg("common.active")}
            checked={form.isActive}
            onCheckedChange={(isActive) => set({ isActive })}
          />
          <Checkbox
            label={msg("hr.device.renew")}
            checked={renew}
            onCheckedChange={(on) => setRenew(on === true)}
          />
        </>
      )}
    </ActionDialog>
  );
}

const staffColumns: Column<StaffSignIn>[] = [
  { accessorKey: "employeeName", header: msg("ledger.col.name"), meta: { primary: true } },
  { accessorKey: "employeeCode", header: msg("hr.staffNo") },
  { accessorKey: "userName", header: msg("hr.staff.user") },
  { accessorKey: "phone", header: msg("hr.staff.phone") },
  { accessorKey: "deviceNumber", header: msg("hr.staff.number") },
  {
    id: "remote",
    accessorFn: (s) => (s.mayWorkRemotely ? msg("common.yes") : ""),
    header: msg("hr.staff.remote"),
  },
  { id: "pin", accessorFn: (s) => (s.hasPin ? msg("common.yes") : ""), header: msg("hr.pin") },
];

function Staff() {
  const staff = useQuery({ queryKey: ["hr", "staff"], queryFn: attendanceApi.staff });
  return (
    <QueryState query={staff}>
      {(rows) => (
        <SetupList
          label={msg("hr.staffSignIn")}
          columns={staffColumns}
          rows={rows}
          rowId={(s) => s.employeeCode}
          name={(s) => s.employeeName}
          empty={msg("hr.employees.empty")}
          canAdd={false}
          form={(s, onClose) => s && <StaffDialog staff={s} onClose={onClose} />}
        />
      )}
    </QueryState>
  );
}

function StaffDialog({ staff, onClose }: { staff: StaffSignIn; onClose: () => void }) {
  const { data: choices } = useClockChoices();
  const [form, setForm] = useState({
    userName: staff.userName ?? "",
    phone: staff.phone ?? "",
    deviceNumber: staff.deviceNumber ?? "",
    mayWorkRemotely: staff.mayWorkRemotely,
    pin: "",
  });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("hr.staff.of", { name: staff.employeeName })}
      description={msg("hr.staff.body")}
      submitLabel={msg("common.save")}
      action={() =>
        attendanceApi.setStaff(staff.employeeCode, {
          userName: orNull(form.userName),
          phone: orNull(form.phone),
          deviceNumber: orNull(form.deviceNumber),
          mayWorkRemotely: form.mayWorkRemotely,
          pin: orNull(form.pin),
        })
      }
      refresh={refresh}
      onDone={(s) => toast.success(msg("party.saved", { name: s.employeeName }))}
    >
      <Field label={msg("hr.staff.user")} hint={msg("hr.staff.userHint")}>
        <PersonSelect
          people={
            choices && [
              ...(choices.users.length ? [{ code: "", name: msg("common.none") }] : []),
              ...choices.users,
            ]
          }
          value={form.userName}
          onChange={(userName) => set({ userName })}
        />
      </Field>
      <Checkbox
        label={msg("hr.staff.remoteLong")}
        checked={form.mayWorkRemotely}
        onCheckedChange={(on) => set({ mayWorkRemotely: on === true })}
      />
      <Field label={msg("hr.staff.phone")} hint={msg("hr.staff.phoneHint")}>
        <Input
          type="tel"
          maxLength={20}
          placeholder="+254712345678"
          value={form.phone}
          onChange={(e) => set({ phone: e.target.value })}
        />
      </Field>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={msg("hr.staff.number")} hint={msg("hr.staff.numberHint")}>
          <Input
            maxLength={20}
            value={form.deviceNumber}
            onChange={(e) => set({ deviceNumber: e.target.value })}
          />
        </Field>
        <Field label={msg("hr.pin")} hint={msg(staff.hasPin ? "hr.staff.pinKept" : "hr.staff.pinHint")}>
          <Input
            type="password"
            inputMode="numeric"
            autoComplete="new-password"
            maxLength={8}
            value={form.pin}
            onChange={(e) => set({ pin: e.target.value })}
          />
        </Field>
      </div>
    </ActionDialog>
  );
}
