"use client";

import { useQuery } from "@tanstack/react-query";
import { Plus } from "lucide-react";
import { type ReactNode, useEffect, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { PreviewButton } from "@/components/documents/preview";
import { QueryState } from "@/components/query-state";
import {
  Badge,
  Button,
  Card,
  CardBody,
  type Column,
  DataTable,
  EmptyState,
  Facts,
  PageHeader,
  Section,
  type Tab,
  Tabs,
} from "@/components/ui";
import { useCan, useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { hospitalApi, type Order, type Payer, type Visit, type Vitals } from "@/lib/api/hospital/hospital";
import type { Doc } from "@/lib/documents/document";
import { tableOf } from "@/lib/documents/from-columns";
import { formatDateTime, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { Charges } from "./charges";
import { billPath, PatientLink, payerName, refresh, StageBadge, usePayers, useWards } from "./shared";
import {
  BedDialog,
  DiagnosisDialog,
  DischargeDialog,
  MoveDialog,
  NoteDialog,
  OrderDialog,
  VitalsDialog,
} from "./visit-dialogs";

export const useVisit = (no: string) =>
  useQuery({ queryKey: ["hospital", "visit", no], queryFn: () => hospitalApi.visit(no) });

export default function VisitScreen() {
  const visit = useVisit(useScreenTab().params.no ?? "");
  return <QueryState query={visit}>{(v) => <VisitPage visit={v} />}</QueryState>;
}

/** The same rule as the backend's: whoever does something for the visit may send it on. */
function useCanMove() {
  const any = [
    useCan("hms.patients.manage"),
    useCan("hms.triage"),
    useCan("hms.clinical"),
    useCan("hms.lab"),
    useCan("hms.pharmacy"),
    useCan("hms.wards"),
    useCan("hms.billing"),
  ];
  return any.some(Boolean);
}

type Dialog = "move" | "vitals" | "bed" | "discharge" | "note" | "diagnosis" | "order";

function VisitPage({ visit }: { visit: Visit }) {
  const { setTitle } = useScreenTab();
  const { open } = useWorkspace();
  useEffect(() => setTitle(visit.patientName), [setTitle, visit.patientName]);
  const { data: payers } = usePayers();
  const { data: wards } = useWards();
  const clinical = useCan("hms.clinical");
  const triage = useCan("hms.triage");
  const canMove = useCanMove();
  const canAdmit = useCan("hms.wards");
  const canBill = useCan("hms.billing");
  const [dialog, setDialog] = useState<Dialog | null>(null);
  const close = () => setDialog(null);
  const isOpen = !visit.closedAt;
  const inBed = Boolean(visit.admittedAt && !visit.dischargedAt);
  const ward = wards?.find((w) => w.code === visit.wardCode)?.name ?? visit.wardCode;
  const add = (what: Dialog, label: string) =>
    isOpen && (
      <Button size="sm" onClick={() => setDialog(what)}>
        <Plus aria-hidden />
        {label}
      </Button>
    );
  const tabs: Tab[] = [
    ...(clinical
      ? [
          {
            id: "record",
            label: msg("hospital.record"),
            content: (
              <Record
                visit={visit}
                addNote={add("note", msg("hospital.note.add"))}
                addDiagnosis={add("diagnosis", msg("hospital.diagnosis.add"))}
              />
            ),
          },
          {
            id: "orders",
            label: msg("hospital.orders"),
            content: <Orders visit={visit} add={add("order", msg("hospital.order"))} />,
          },
        ]
      : []),
    ...(clinical || triage
      ? [
          {
            id: "vitals",
            label: msg("hospital.vitals"),
            content: <VitalsList visit={visit} add={triage && add("vitals", msg("hospital.vitals.take"))} />,
          },
        ]
      : []),
    ...(clinical || canBill
      ? [{ id: "charges", label: msg("hospital.charges"), content: <Charges visit={visit} /> }]
      : []),
  ];
  return (
    <>
      <PageHeader
        title={
          <span className="flex flex-wrap items-center gap-3">
            {visit.patientName}
            <StageBadge stage={visit.stage} closed={!isOpen} />
          </span>
        }
        description={visit.visitNo}
        actions={
          <>
            {clinical && <PreviewButton of={() => visitPaper(visit, payers, ward)} />}
            {canBill && (
              <Button variant="secondary" onClick={() => open(billPath(visit.visitNo))}>
                {msg("hospital.bill")}
              </Button>
            )}
            {isOpen && canAdmit && !visit.dischargedAt && (
              <Button variant="secondary" onClick={() => setDialog("bed")}>
                {msg(inBed ? "hospital.bed.change" : "hospital.admit")}
              </Button>
            )}
            {isOpen && canAdmit && inBed && (
              <Button onClick={() => setDialog("discharge")}>{msg("hospital.discharge")}</Button>
            )}
            {isOpen && canMove && !inBed && (
              <Button onClick={() => setDialog("move")}>{msg("hospital.move")}</Button>
            )}
          </>
        }
      />
      <div className="space-y-6">
        <Card>
          <CardBody>
            <Facts items={factsOf(visit, payers, ward, true)} />
          </CardBody>
        </Card>
        {tabs.length > 0 && <Tabs tabs={tabs} />}
      </div>
      {dialog === "move" && <MoveDialog visit={visit} onClose={close} />}
      {dialog === "vitals" && <VitalsDialog visit={visit} onClose={close} />}
      {dialog === "note" && <NoteDialog visit={visit} onClose={close} />}
      {dialog === "diagnosis" && <DiagnosisDialog visit={visit} onClose={close} />}
      {dialog === "order" && <OrderDialog visit={visit} onClose={close} />}
      {dialog === "bed" && <BedDialog visit={visit} inBed={inBed} onClose={close} />}
      {dialog === "discharge" && (
        <DischargeDialog visit={visit} pendingOrders={visit.pendingOrders} onClose={close} />
      )}
    </>
  );
}

const at = (moment: string | null | undefined) => moment && formatDateTime(moment);

function factsOf<Linked extends boolean>(
  v: Visit,
  payers: Payer[] | undefined,
  ward: string | null | undefined,
  linked: Linked,
): { label: string; value: Linked extends true ? ReactNode : string | null | undefined }[];
function factsOf(v: Visit, payers: Payer[] | undefined, ward: string | null | undefined, linked: boolean) {
  return [
    {
      label: msg("hospital.patient"),
      value: linked ? (
        <PatientLink no={v.patientNo} name={v.patientNo} />
      ) : (
        `${v.patientName}, ${v.patientNo}`
      ),
    },
    { label: msg("hospital.paidBy"), value: payerName(payers, v.payerCode) },
    { label: msg("hospital.memberNo"), value: v.memberNo },
    { label: msg("hospital.preAuth"), value: v.preAuthNo },
    { label: msg("hospital.arrived"), value: at(v.startedAt) },
    {
      label: msg("hospital.ward"),
      value: ward && `${ward}, ${msg("hospital.bedNo", { bed: v.bedNo ?? "" })}`,
    },
    { label: msg("hospital.admitted"), value: at(v.admittedAt) },
    { label: msg("hospital.discharged"), value: at(v.dischargedAt) },
    { label: msg("hospital.closedAt"), value: at(v.closedAt) },
  ];
}

function Record({
  visit,
  addNote,
  addDiagnosis,
}: {
  visit: Visit;
  addNote: ReactNode;
  addDiagnosis: ReactNode;
}) {
  return (
    <div className="space-y-6">
      <Section title={msg("hospital.diagnoses")} actions={addDiagnosis}>
        <Card>
          {visit.diagnoses.length === 0 ? (
            <CardBody className="text-muted">{msg("hospital.diagnoses.empty")}</CardBody>
          ) : (
            <ul className="divide-y divide-line">
              {visit.diagnoses.map((d) => (
                <li
                  key={d.icd10Code}
                  className="flex flex-wrap items-center gap-x-3 gap-y-1 px-4 py-3 sm:px-5"
                >
                  <span className="font-medium">{`${d.icd10Code} ${d.description}`}</span>
                  {d.primary && <Badge tone="primary">{msg("hospital.diagnosis.main")}</Badge>}
                  <span className="text-muted text-sm sm:ml-auto">{d.diagnosedBy}</span>
                </li>
              ))}
            </ul>
          )}
        </Card>
      </Section>
      <Section title={msg("hospital.notes")} actions={addNote}>
        {visit.notes.length === 0 ? (
          <Card>
            <CardBody className="text-muted">{msg("hospital.notes.empty")}</CardBody>
          </Card>
        ) : (
          <ol className="space-y-3">
            {visit.notes.map((n) => (
              <li key={n.writtenAt}>
                <Card>
                  <CardBody>
                    <p className="flex flex-wrap items-center justify-between gap-2 text-sm">
                      <span className="font-medium">{msg(`hospital.note.${n.kind}`)}</span>
                      <span className="text-muted">{`${n.writtenBy}, ${formatDateTime(n.writtenAt)}`}</span>
                    </p>
                    <p className="mt-2 max-w-prose whitespace-pre-wrap break-words">{n.text}</p>
                  </CardBody>
                </Card>
              </li>
            ))}
          </ol>
        )}
      </Section>
    </div>
  );
}

export function OrderBadge({ status }: Pick<Order, "status">) {
  const tone =
    status === "Ordered"
      ? "warning"
      : status === "Resulted"
        ? "primary"
        : status === "Cancelled"
          ? "neutral"
          : "success";
  return <Badge tone={tone}>{msg(`hospital.order.${status}`)}</Badge>;
}

/** The laboratory's answer. Until somebody else has confirmed it, that is said. */
export function ResultText({ result, abnormal, status }: Pick<Order, "result" | "abnormal" | "status">) {
  if (!result) return null;
  return (
    <span className="block min-w-52 max-w-prose space-y-1">
      {abnormal && <Badge tone="danger">{msg("hospital.abnormal")}</Badge>}
      <span className="block whitespace-pre-wrap break-words">{result}</span>
      {status === "Resulted" && (
        <span className="block text-muted text-xs">{msg("hospital.result.unconfirmed")}</span>
      )}
    </span>
  );
}

const orderColumns: Column<Order>[] = [
  { accessorKey: "serviceName", header: msg("hospital.service"), meta: { primary: true } },
  {
    id: "department",
    accessorFn: (o) => msg(`hospital.department.${o.department}`),
    header: msg("hospital.department"),
  },
  {
    accessorKey: "quantity",
    header: msg("doc.quantity"),
    meta: { numeric: true },
    cell: ({ row }) => formatNumber(row.original.quantity),
  },
  { accessorKey: "instructions", header: msg("hospital.instructions") },
  {
    id: "status",
    accessorFn: (o) => msg(`hospital.order.${o.status}`),
    header: msg("ledger.col.status"),
    cell: ({ row }) => <OrderBadge status={row.original.status} />,
  },
  {
    accessorKey: "result",
    header: msg("hospital.result"),
    cell: ({ row }) => <ResultText {...row.original} />,
  },
];

function Orders({ visit, add }: { visit: Visit; add: ReactNode }) {
  const [asking, setAsking] = useState<{ order: Order; what: "done" | "cancel" } | null>(null);
  const button = (order: Order, what: "done" | "cancel") => (
    <Button
      variant="ghost"
      size="sm"
      aria-label={msg(`hospital.order.${what}Title`, { name: order.serviceName })}
      onClick={() => setAsking({ order, what })}
    >
      {msg(what === "done" ? "hospital.order.done" : "common.cancel")}
    </Button>
  );
  const actions: Column<Order> = {
    id: "actions",
    header: msg("common.action"),
    enableSorting: false,
    cell: ({ row: { original: o } }) =>
      o.status === "Ordered" && (
        <span className="flex gap-1">
          {!["Laboratory", "Imaging", "Pharmacy"].includes(o.department) && button(o, "done")}
          {button(o, "cancel")}
        </span>
      ),
  };
  return (
    <>
      <DataTable
        label={msg("hospital.orders")}
        columns={visit.closedAt ? orderColumns : [...orderColumns, actions]}
        rows={visit.orders}
        rowId={(o) => o.id}
        searchable={false}
        preview={false}
        toolbar={add}
        empty={<EmptyState title={msg("hospital.orders.empty")} />}
      />
      {asking && (
        <ActionDialog
          open
          onClose={() => setAsking(null)}
          title={msg(`hospital.order.${asking.what}Title`, { name: asking.order.serviceName })}
          description={msg(`hospital.order.${asking.what}Body`)}
          submitLabel={msg(asking.what === "done" ? "hospital.order.done" : "hospital.order.cancel")}
          danger={asking.what === "cancel"}
          action={() => hospitalApi[asking.what === "done" ? "done" : "cancelOrder"](asking.order.id)}
          refresh={refresh}
        />
      )}
    </>
  );
}

const pressure = (v: Vitals) => (v.systolic ? `${v.systolic}/${v.diastolic}` : "");
const reading = (key: keyof Vitals, label: string): Column<Vitals> => ({
  accessorKey: key,
  header: label,
  meta: { numeric: true },
});
const vitalsColumns: Column<Vitals>[] = [
  {
    accessorKey: "takenAt",
    header: msg("hospital.vitals.when"),
    meta: { primary: true },
    cell: ({ row }) => formatDateTime(row.original.takenAt),
  },
  reading("temperatureC", msg("hospital.vitals.temperatureC")),
  reading("pulse", msg("hospital.vitals.pulse")),
  { id: "pressure", accessorFn: pressure, header: msg("hospital.vitals.pressure"), meta: { numeric: true } },
  reading("respiratoryRate", msg("hospital.vitals.respiratoryRate")),
  reading("spO2", msg("hospital.vitals.spO2")),
  reading("weightKg", msg("hospital.vitals.weightKg")),
  reading("heightCm", msg("hospital.vitals.heightCm")),
  reading("bmi", msg("hospital.vitals.bmi")),
  { accessorKey: "takenBy", header: msg("hospital.by") },
];

function VitalsList({ visit, add }: { visit: Visit; add: ReactNode }) {
  return (
    <DataTable
      label={msg("hospital.vitals")}
      columns={vitalsColumns}
      rows={[...visit.vitals].reverse()}
      rowId={(v) => v.takenAt}
      searchable={false}
      preview={false}
      toolbar={add}
      empty={<EmptyState title={msg("hospital.vitals.empty")} />}
    />
  );
}

/** The visit on paper: for the patient, or for the next hospital. */
export const visitPaper = (v: Visit, payers: Payer[] | undefined, ward: string | null | undefined): Doc => ({
  title: msg("hospital.summary"),
  number: v.visitNo,
  facts: factsOf(v, payers, ward, false),
  tables: [
    {
      title: msg("hospital.diagnoses"),
      columns: [{ label: msg("hospital.icd") }, { label: msg("hospital.diagnosis") }, { label: "" }],
      rows: v.diagnoses.map((d) => ({
        cells: [d.icd10Code, d.description, d.primary ? msg("hospital.diagnosis.main") : null],
      })),
    },
    { ...tableOf(vitalsColumns, v.vitals), title: msg("hospital.vitals") },
    {
      ...tableOf(
        orderColumns.filter((c) => c.header !== msg("ledger.col.status")),
        v.orders.filter((o) => o.status !== "Cancelled"),
      ),
      title: msg("hospital.orders"),
    },
    {
      title: msg("hospital.notes"),
      columns: [
        { label: msg("hospital.note.kind") },
        { label: msg("hospital.note") },
        { label: msg("hospital.by") },
      ],
      rows: v.notes.map((n) => ({ cells: [msg(`hospital.note.${n.kind}`), n.text, n.writtenBy] })),
    },
  ].filter((t) => t.rows.length > 0),
  mark: v.closedAt || v.dischargedAt ? null : msg("hospital.summary.open"),
  sign: [msg("hospital.clinician")],
});
