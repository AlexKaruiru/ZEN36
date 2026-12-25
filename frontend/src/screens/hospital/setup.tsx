"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { ActiveBadge } from "@/components/active-status";
import { ChoiceSelect } from "@/components/choice-select";
import { AccountCodeSelect } from "@/components/ledger/account-select";
import { QueryState } from "@/components/query-state";
import { SetupList } from "@/components/setup-list";
import {
  AmountInput,
  Button,
  Checkbox,
  type Column,
  Field,
  Input,
  PageHeader,
  Select,
  Switch,
  Tabs,
} from "@/components/ui";
import {
  type Department,
  hospitalApi,
  type Payer,
  type Service,
  type Ward,
} from "@/lib/api/hospital/hospital";
import { formatMoney, formatNumber, parseAmount } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { orNull } from "@/lib/text";
import {
  BranchField,
  payerName,
  refresh,
  useHospitalChoices,
  usePayers,
  useServices,
  useWards,
} from "./shared";
import { wardColumns } from "./wards";

export default function HospitalSetupScreen() {
  return (
    <>
      <PageHeader title={msg("menu.hms.setup")} description={msg("hospital.setup.intro")} />
      <Tabs
        tabs={[
          { id: "payers", label: msg("hospital.payers"), content: <Payers /> },
          { id: "services", label: msg("hospital.services"), content: <Services /> },
          { id: "wards", label: msg("menu.hms.wards"), content: <Wards /> },
        ]}
      />
    </>
  );
}

const statusColumn = <T extends { isActive: boolean }>(): Column<T> => ({
  id: "active",
  accessorFn: (x) => msg(x.isActive ? "common.active" : "common.inactive"),
  header: msg("ledger.col.status"),
  cell: ({ row }) => <ActiveBadge isActive={row.original.isActive} />,
});

const payerColumns: Column<Payer>[] = [
  { accessorKey: "name", header: msg("ledger.col.name"), meta: { primary: true } },
  { accessorKey: "code", header: msg("ledger.col.code") },
  { id: "kind", accessorFn: (p) => msg(`hospital.payer.${p.kind}`), header: msg("ledger.col.type") },
  {
    id: "coPay",
    accessorFn: (p) => (p.kind === "Cash" ? "" : `${formatNumber(p.coPayPercent)} %`),
    header: msg("hospital.coPay"),
  },
  {
    id: "preAuth",
    accessorFn: (p) => (p.requiresPreAuth ? msg("hospital.preAuth.needed") : ""),
    header: msg("hospital.preAuth"),
  },
  statusColumn<Payer>(),
];

function Payers() {
  const payers = usePayers();
  return (
    <QueryState query={payers}>
      {(all) => (
        <SetupList
          label={msg("hospital.payers")}
          columns={payerColumns}
          rows={all}
          rowId={(p) => p.code}
          name={(p) => p.name}
          empty={msg("hospital.payers.empty")}
          form={(p, onClose) => <PayerDialog payer={p} onClose={onClose} />}
        />
      )}
    </QueryState>
  );
}

const payerKinds: Payer["kind"][] = ["Insurer", "Scheme", "Corporate"];

function PayerDialog({ payer, onClose }: { payer?: Payer; onClose: () => void }) {
  const [form, setForm] = useState({
    code: "",
    name: payer?.name ?? "",
    kind: payer?.kind ?? ("Insurer" as Payer["kind"]),
    coPay: String(payer?.coPayPercent ?? 0),
    requiresPreAuth: payer?.requiresPreAuth ?? false,
    isActive: payer?.isActive ?? true,
  });
  const set = (part: Partial<typeof form>) => setForm({ ...form, ...part });
  const cash = form.kind === "Cash";
  const save = () => {
    const terms = {
      name: form.name,
      coPayPercent: Number(form.coPay),
      requiresPreAuth: form.requiresPreAuth,
    };
    return payer
      ? hospitalApi.changePayer(payer.code, { ...terms, isActive: form.isActive })
      : hospitalApi.addPayer({ ...terms, code: form.code, kind: form.kind });
  };
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={payer ? msg("party.edit", { name: payer.name }) : msg("hospital.payer.new")}
      submitLabel={msg("common.save")}
      action={save}
      refresh={refresh}
    >
      <Field label={msg("ledger.col.name")} required>
        <Input value={form.name} maxLength={200} onChange={(e) => set({ name: e.target.value })} />
      </Field>
      {!payer && (
        <div className="grid grid-cols-2 gap-4">
          <Field label={msg("ledger.col.code")} required>
            <Input value={form.code} maxLength={16} onChange={(e) => set({ code: e.target.value })} />
          </Field>
          <Field label={msg("ledger.col.type")}>
            <Select value={form.kind} onChange={(e) => set({ kind: e.target.value as Payer["kind"] })}>
              {payerKinds.map((k) => (
                <option key={k} value={k}>
                  {msg(`hospital.payer.${k}`)}
                </option>
              ))}
            </Select>
          </Field>
        </div>
      )}
      {!cash && (
        <>
          <Field label={msg("hospital.coPayPercent")} required hint={msg("hospital.coPay.hint")}>
            <Input
              type="number"
              min={0}
              max={100}
              step={0.01}
              value={form.coPay}
              onChange={(e) => set({ coPay: e.target.value })}
            />
          </Field>
          <Checkbox
            label={msg("hospital.payer.preAuth")}
            checked={form.requiresPreAuth}
            onCheckedChange={(on) => set({ requiresPreAuth: on === true })}
          />
          {payer && (
            <Switch
              label={msg("common.active")}
              checked={form.isActive}
              onCheckedChange={(isActive) => set({ isActive })}
            />
          )}
        </>
      )}
    </ActionDialog>
  );
}

const departments: Department[] = [
  "Consultation",
  "Laboratory",
  "Imaging",
  "Pharmacy",
  "Procedure",
  "Ward",
  "Other",
];

function Services() {
  const services = useServices();
  const { data: payers } = usePayers();
  const [department, setDepartment] = useState<Department | "">("");
  const [rating, setRating] = useState<Service | null>(null);
  const others = payers?.filter((p) => p.kind !== "Cash") ?? [];
  const rates = (s: Service) =>
    s.payerPrices
      .map((r) => {
        const name = payerName(payers, r.payerCode);
        return r.excluded || typeof r.price !== "number"
          ? msg("hospital.rate.notCovered", { payer: name })
          : `${name} ${formatMoney(r.price)}`;
      })
      .join("; ");
  const columns: Column<Service>[] = [
    { accessorKey: "name", header: msg("ledger.col.name"), meta: { primary: true } },
    { accessorKey: "code", header: msg("ledger.col.code") },
    {
      id: "department",
      accessorFn: (s) => msg(`hospital.department.${s.department}`),
      header: msg("hospital.department"),
    },
    {
      accessorKey: "price",
      header: msg("hospital.price"),
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.price),
    },
    {
      id: "rates",
      accessorFn: rates,
      header: msg("hospital.rates"),
      cell: ({ row: { original: s } }) => (
        <span className="flex flex-wrap items-center gap-2">
          {rates(s)}
          {others.length > 0 && (
            <Button
              variant="ghost"
              size="sm"
              aria-label={msg("hospital.rate.title", { service: s.name })}
              onClick={() => setRating(s)}
            >
              {msg("hospital.rate.set")}
            </Button>
          )}
        </span>
      ),
    },
    statusColumn<Service>(),
  ];
  return (
    <QueryState query={services}>
      {(all) => (
        <>
          <SetupList
            label={msg("hospital.services")}
            columns={columns}
            rows={department ? all.filter((s) => s.department === department) : all}
            rowId={(s) => s.code}
            name={(s) => s.name}
            empty={msg("hospital.services.empty")}
            toolbar={
              <Select
                aria-label={msg("hospital.department")}
                value={department}
                onChange={(e) => setDepartment(e.target.value as Department)}
              >
                <option value="">{msg("hospital.allDepartments")}</option>
                {departments.map((d) => (
                  <option key={d} value={d}>
                    {msg(`hospital.department.${d}`)}
                  </option>
                ))}
              </Select>
            }
            form={(s, onClose) => <ServiceDialog service={s} onClose={onClose} />}
          />
          {rating && <RateDialog service={rating} payers={others} onClose={() => setRating(null)} />}
        </>
      )}
    </QueryState>
  );
}

function ServiceDialog({ service, onClose }: { service?: Service; onClose: () => void }) {
  const { data: choices } = useHospitalChoices();
  const [form, setForm] = useState({
    code: "",
    name: service?.name ?? "",
    department: "" as Department | "",
    price: service ? formatMoney(service.price) : "",
    account: service?.incomeAccountCode ?? "",
    item: "",
    isActive: service?.isActive ?? true,
  });
  const set = (part: Partial<typeof form>) => setForm({ ...form, ...part });
  const save = () => {
    const price = parseAmount(form.price);
    return service
      ? hospitalApi.changeService(service.code, {
          name: form.name,
          price,
          isActive: form.isActive,
          incomeAccountCode: form.account,
        })
      : hospitalApi.addService({
          code: form.code,
          name: form.name,
          department: form.department as Department,
          incomeAccountCode: form.account,
          price,
          itemCode: form.department === "Pharmacy" ? orNull(form.item) : null,
        });
  };
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={service ? msg("party.edit", { name: service.name }) : msg("hospital.service.new")}
      submitLabel={msg("common.save")}
      action={save}
      refresh={refresh}
    >
      <Field label={msg("ledger.col.name")} required>
        <Input value={form.name} maxLength={200} onChange={(e) => set({ name: e.target.value })} />
      </Field>
      {!service && (
        <>
          <div className="grid grid-cols-2 gap-4">
            <Field label={msg("ledger.col.code")} required>
              <Input value={form.code} maxLength={30} onChange={(e) => set({ code: e.target.value })} />
            </Field>
            <Field label={msg("hospital.department")} required>
              <Select
                value={form.department}
                onChange={(e) => set({ department: e.target.value as Department })}
              >
                <option value="">{msg("hospital.pickDepartment")}</option>
                {departments.map((d) => (
                  <option key={d} value={d}>
                    {msg(`hospital.department.${d}`)}
                  </option>
                ))}
              </Select>
            </Field>
          </div>
          {form.department === "Pharmacy" && (
            <Field label={msg("hospital.service.item")} required hint={msg("hospital.service.itemHint")}>
              <ChoiceSelect
                options={choices?.items}
                placeholder={msg("hospital.pickItem")}
                value={form.item}
                onChange={(item) => set({ item })}
              />
            </Field>
          )}
        </>
      )}
      <Field label={msg("hospital.service.account")} required>
        <AccountCodeSelect
          accounts={choices?.incomeAccounts}
          type={["Income"]}
          value={form.account}
          onChange={(account) => set({ account })}
        />
      </Field>
      <Field
        label={msg(
          (service?.department ?? form.department) === "Ward" ? "hospital.price.night" : "hospital.price",
        )}
        required
      >
        <AmountInput value={form.price} onChange={(e) => set({ price: e.target.value })} />
      </Field>
      {service && (
        <Switch
          label={msg("common.active")}
          checked={form.isActive}
          onCheckedChange={(isActive) => set({ isActive })}
        />
      )}
    </ActionDialog>
  );
}

/** What one payer agreed to pay for a service, or that it does not pay for it at all. */
function RateDialog({
  service,
  payers,
  onClose,
}: {
  service: Service;
  payers: Payer[];
  onClose: () => void;
}) {
  const [payerCode, setPayerCode] = useState("");
  const [kind, setKind] = useState<"normal" | "own" | "excluded">("normal");
  const [price, setPrice] = useState("");
  const choose = (code: string) => {
    const now = service.payerPrices.find((r) => r.payerCode === code);
    setPayerCode(code);
    setKind(now ? (now.excluded ? "excluded" : "own") : "normal");
    setPrice(typeof now?.price === "number" ? formatMoney(now.price) : "");
  };
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("hospital.rate.title", { service: service.name })}
      description={msg("hospital.rate.body", { price: formatMoney(service.price) })}
      submitLabel={msg("common.save")}
      action={() =>
        hospitalApi.setRate(service.code, {
          payerCode,
          price: kind === "own" ? parseAmount(price) : null,
          excluded: kind === "excluded",
        })
      }
      refresh={refresh}
    >
      <Field label={msg("hospital.payer")} required>
        <Select value={payerCode} onChange={(e) => choose(e.target.value)}>
          <option value="">{msg("hospital.pickPayer")}</option>
          {payers.map((p) => (
            <option key={p.code} value={p.code}>
              {p.name}
            </option>
          ))}
        </Select>
      </Field>
      <Field label={msg("hospital.rate")}>
        <Select value={kind} onChange={(e) => setKind(e.target.value as typeof kind)}>
          <option value="normal">{msg("hospital.rate.normal")}</option>
          <option value="own">{msg("hospital.rate.own")}</option>
          <option value="excluded">{msg("hospital.rate.excluded")}</option>
        </Select>
      </Field>
      {kind === "own" && (
        <Field label={msg("hospital.price")} required>
          <AmountInput value={price} onChange={(e) => setPrice(e.target.value)} />
        </Field>
      )}
    </ActionDialog>
  );
}

function Wards() {
  const wards = useWards();
  return (
    <QueryState query={wards}>
      {(all) => (
        <SetupList
          label={msg("menu.hms.wards")}
          columns={wardColumns}
          rows={all}
          rowId={(w) => w.code}
          name={(w) => w.name}
          empty={msg("hospital.wards.empty")}
          form={(w, onClose) => <WardDialog ward={w} onClose={onClose} />}
        />
      )}
    </QueryState>
  );
}

function WardDialog({ ward, onClose }: { ward?: Ward; onClose: () => void }) {
  const { data: services } = useServices();
  const [form, setForm] = useState({
    code: "",
    name: ward?.name ?? "",
    gender: "",
    beds: String(ward?.bedCount ?? ""),
    service: ward?.bedServiceCode ?? "",
    branch: "",
  });
  const set = (part: Partial<typeof form>) => setForm({ ...form, ...part });
  const save = () => {
    const details = { name: form.name, bedCount: Number(form.beds), bedServiceCode: form.service };
    return ward
      ? hospitalApi.changeWard(ward.code, details)
      : hospitalApi.addWard({
          ...details,
          code: form.code,
          gender: orNull(form.gender),
          branch: orNull(form.branch),
        });
  };
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={ward ? msg("party.edit", { name: ward.name }) : msg("hospital.ward.new")}
      submitLabel={msg("common.save")}
      action={save}
      refresh={refresh}
    >
      <Field label={msg("ledger.col.name")} required>
        <Input value={form.name} maxLength={100} onChange={(e) => set({ name: e.target.value })} />
      </Field>
      {!ward && (
        <div className="grid grid-cols-2 gap-4">
          <Field label={msg("ledger.col.code")} required>
            <Input value={form.code} maxLength={20} onChange={(e) => set({ code: e.target.value })} />
          </Field>
          <Field label={msg("hospital.for")}>
            <Select value={form.gender} onChange={(e) => set({ gender: e.target.value })}>
              <option value="">{msg("hospital.for.all")}</option>
              <option value="F">{msg("hospital.for.F")}</option>
              <option value="M">{msg("hospital.for.M")}</option>
            </Select>
          </Field>
        </div>
      )}
      <Field label={msg("hospital.beds")} required>
        <Input
          type="number"
          min={1}
          max={500}
          value={form.beds}
          onChange={(e) => set({ beds: e.target.value })}
        />
      </Field>
      <Field label={msg("hospital.ward.price")} required hint={msg("hospital.ward.priceHint")}>
        <Select value={form.service} onChange={(e) => set({ service: e.target.value })}>
          <option value="">{msg("hospital.pickService")}</option>
          {services
            ?.filter((s) => s.department === "Ward" && (s.isActive || s.code === form.service))
            .map((s) => (
              <option key={s.code} value={s.code}>
                {`${s.name}, ${formatMoney(s.price)}`}
              </option>
            ))}
        </Select>
      </Field>
      {!ward && <BranchField value={form.branch} onChange={(branch) => set({ branch })} />}
    </ActionDialog>
  );
}
