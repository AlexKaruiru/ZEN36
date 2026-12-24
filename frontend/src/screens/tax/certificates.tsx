"use client";

import { useQuery } from "@tanstack/react-query";
import { Plus } from "lucide-react";
import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { QueryState } from "@/components/query-state";
import {
  AmountInput,
  Badge,
  Button,
  type Column,
  DataTable,
  EmptyState,
  Field,
  Input,
  PageHeader,
  Select,
  Textarea,
  toast,
  YearSelect,
} from "@/components/ui";
import { useCan } from "@/components/workspace/workspace";
import { type Certificate, taxApi } from "@/lib/api/tax/tax";
import { formatDate, formatMoney, parseAmount, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { refresh } from "./shared";

type Direction = Certificate["direction"];
type Kind = Certificate["kind"];

const amount = (key: "grossAmount" | "taxWithheld", header: string): Column<Certificate> => ({
  accessorKey: key,
  header,
  enableGlobalFilter: false,
  meta: { numeric: true },
  cell: ({ row }) => formatMoney(row.original[key]),
});

const columns: Column<Certificate>[] = [
  { accessorKey: "certificateNo", header: msg("ledger.col.number"), meta: { primary: true } },
  {
    accessorKey: "date",
    header: msg("ledger.journal.date"),
    cell: ({ row }) => <span className="whitespace-nowrap">{formatDate(row.original.date)}</span>,
  },
  {
    accessorKey: "partyName",
    header: msg("filing.party"),
    cell: ({ row: { original: c } }) => (
      <>
        {c.partyName}
        <span className="block text-muted text-xs">{c.partyPin}</span>
      </>
    ),
  },
  { id: "kind", accessorFn: (c) => msg(`filing.withheld.${c.kind}`), header: msg("filing.tax") },
  { accessorKey: "invoiceNumber", header: msg("filing.invoice") },
  amount("grossAmount", msg("filing.gross")),
  amount("taxWithheld", msg("filing.taxWithheld")),
];

export default function CertificatesScreen() {
  const canManage = useCan("tax.manage");
  const [year, setYear] = useState(Number(today().slice(0, 4)));
  const [direction, setDirection] = useState<Direction>("Received");
  const [adding, setAdding] = useState(false);
  const [voiding, setVoiding] = useState<Certificate | null>(null);
  const certificates = useQuery({
    queryKey: ["tax", "certificates", year],
    queryFn: () => taxApi.certificates(year),
  });
  const status: Column<Certificate> = {
    id: "status",
    header: msg("common.action"),
    enableSorting: false,
    cell: ({ row: { original: c } }) =>
      c.voidedAt ? (
        <span title={c.voidReason ?? undefined}>
          <Badge>{msg("filing.voided")}</Badge>
          <span className="block text-muted text-xs">{c.voidReason}</span>
        </span>
      ) : (
        canManage && (
          <Button size="sm" variant="ghost" onClick={() => setVoiding(c)}>
            {msg("filing.void")}
          </Button>
        )
      ),
  };
  return (
    <>
      <PageHeader
        title={msg("menu.tax.certificates")}
        description={msg("filing.certificates.intro")}
        actions={
          canManage && (
            <Button onClick={() => setAdding(true)}>
              <Plus aria-hidden />
              {msg("filing.certificate.new")}
            </Button>
          )
        }
      />
      <QueryState query={certificates}>
        {(all) => (
          <DataTable
            label={msg("menu.tax.certificates")}
            columns={[...columns, status]}
            rows={all.filter((c) => c.direction === direction)}
            rowId={(c) => c.id}
            toolbar={
              <>
                <Select
                  aria-label={msg("common.show")}
                  value={direction}
                  onChange={(e) => setDirection(e.target.value as Direction)}
                >
                  <option value="Received">{msg("filing.direction.Received")}</option>
                  <option value="Issued">{msg("filing.direction.Issued")}</option>
                </Select>
                <YearSelect value={year} onChange={setYear} />
              </>
            }
            empty={<EmptyState title={msg("filing.certificates.empty")} />}
          />
        )}
      </QueryState>
      {adding && (
        <CertificateDialog
          direction={direction}
          onClose={() => setAdding(false)}
          onSaved={(c) => setDirection(c.direction)}
        />
      )}
      {voiding && <VoidDialog certificate={voiding} onClose={() => setVoiding(null)} />}
    </>
  );
}

function CertificateDialog({
  direction: shown,
  onClose,
  onSaved,
}: {
  direction: Direction;
  onClose: () => void /** The list then shows its kind. */;
  onSaved: (saved: Certificate) => void;
}) {
  const [direction, setDirection] = useState(shown);
  const [kind, setKind] = useState<Kind>("Vat");
  const [form, setForm] = useState({
    certificateNo: "",
    date: today(),
    partyName: "",
    partyPin: "",
    invoiceNumber: "",
    gross: "",
    withheld: "",
  });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("filing.certificate.new")}
      submitLabel={msg("filing.certificate.save")}
      action={() =>
        taxApi.addCertificate({
          direction,
          kind,
          certificateNo: form.certificateNo.trim(),
          date: form.date,
          partyName: form.partyName.trim(),
          partyPin: form.partyPin.trim(),
          invoiceNumber: form.invoiceNumber.trim() || null,
          grossAmount: parseAmount(form.gross),
          taxWithheld: parseAmount(form.withheld),
        })
      }
      refresh={refresh}
      onDone={(c) => {
        toast.success(msg("party.saved", { name: c.certificateNo }));
        onSaved(c);
      }}
    >
      <Field
        label={msg("filing.whoWithheld")}
        required
        hint={msg(`filing.directionHint.${direction}.${kind}`)}
      >
        <Select value={direction} onChange={(e) => setDirection(e.target.value as Direction)}>
          <option value="Received">{msg("filing.withheldBy.Received")}</option>
          <option value="Issued">{msg("filing.withheldBy.Issued")}</option>
        </Select>
      </Field>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={msg("filing.tax")} required>
          <Select value={kind} onChange={(e) => setKind(e.target.value as Kind)}>
            <option value="Vat">{msg("filing.withheld.Vat")}</option>
            <option value="IncomeTax">{msg("filing.withheld.IncomeTax")}</option>
          </Select>
        </Field>
        <Field label={msg("ledger.journal.date")} required>
          <Input
            type="date"
            max={today()}
            value={form.date}
            onChange={(e) => set({ date: e.target.value })}
          />
        </Field>
        <Field label={msg("filing.certificateNo")} required>
          <Input
            value={form.certificateNo}
            maxLength={50}
            onChange={(e) => set({ certificateNo: e.target.value.toUpperCase() })}
          />
        </Field>
        <Field label={msg("filing.invoice")}>
          <Input
            value={form.invoiceNumber}
            maxLength={50}
            onChange={(e) => set({ invoiceNumber: e.target.value })}
          />
        </Field>
        <Field label={msg(`filing.partyName.${direction}`)} required>
          <Input
            value={form.partyName}
            maxLength={200}
            onChange={(e) => set({ partyName: e.target.value })}
          />
        </Field>
        <Field label={msg("filing.pin")} required>
          <Input
            value={form.partyPin}
            maxLength={20}
            onChange={(e) => set({ partyPin: e.target.value.toUpperCase() })}
          />
        </Field>
        <Field label={msg("filing.gross")} required>
          <AmountInput value={form.gross} onChange={(e) => set({ gross: e.target.value })} />
        </Field>
        <Field label={msg("filing.taxWithheld")} required>
          <AmountInput value={form.withheld} onChange={(e) => set({ withheld: e.target.value })} />
        </Field>
      </div>
    </ActionDialog>
  );
}

function VoidDialog({ certificate, onClose }: { certificate: Certificate; onClose: () => void }) {
  const [reason, setReason] = useState("");
  return (
    <ActionDialog
      open
      danger
      onClose={onClose}
      title={msg("filing.void.title", { name: certificate.certificateNo })}
      description={msg("filing.void.body")}
      submitLabel={msg("filing.void")}
      action={() => taxApi.voidCertificate(certificate.id, reason.trim())}
      refresh={refresh}
      onDone={(c) => toast.success(msg("filing.void.done", { name: c.certificateNo }))}
    >
      <Field label={msg("approval.reason")} required>
        <Textarea value={reason} maxLength={200} onChange={(e) => setReason(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}
