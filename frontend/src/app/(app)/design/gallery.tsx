"use client";

// Developer page with sample data: its texts are not translated.
import { Download, EllipsisVertical, Pencil, Plus, Trash2 } from "lucide-react";
import { type ReactNode, useState } from "react";
import {
  Alert,
  AmountInput,
  Badge,
  Button,
  Card,
  CardBody,
  CardHeader,
  Checkbox,
  type Column,
  Combobox,
  ConfirmDialog,
  DataTable,
  DateRange,
  Dialog,
  Drawer,
  EmptyState,
  Facts,
  Field,
  Input,
  Menu,
  MenuItem,
  MenuSeparator,
  OverlayClose,
  PageHeader,
  SearchInput,
  Select,
  Skeleton,
  StatusBadge,
  Switch,
  Tabs,
  Textarea,
  toast,
} from "@/components/ui";
import { formatMoney } from "@/lib/format";

interface Invoice {
  id: string;
  number: string;
  customer: string;
  due: string;
  status: string;
  total: number;
}

const customers = ["Acme Ltd", "Mwangaza School", "Baraka Hospital", "Safari Traders", "Umoja Sacco"];
const statuses = ["Pending", "Approved", "Rejected", "Returned", "Draft"];
const invoices: Invoice[] = Array.from({ length: 23 }, (_, i) => ({
  id: String(i),
  number: `INV-${String(i + 1).padStart(6, "0")}`,
  customer: customers[i % 5] ?? "",
  due: `2027-01-${String((i % 28) + 1).padStart(2, "0")}`,
  status: statuses[i % 5] ?? "",
  total: 1250.5 * (i + 1),
}));

const columns: Column<Invoice>[] = [
  { accessorKey: "number", header: "Number", meta: { primary: true } },
  { accessorKey: "customer", header: "Customer" },
  { accessorKey: "due", header: "Due" },
  {
    accessorKey: "status",
    header: "Status",
    cell: ({ row }) => <StatusBadge status={row.original.status} />,
  },
  {
    accessorKey: "total",
    header: "Total",
    meta: { numeric: true },
    cell: ({ row }) => formatMoney(row.original.total),
  },
];

function Section({ title, children }: { title: string; children: ReactNode }) {
  return (
    <Card>
      <CardHeader title={title} />
      <CardBody className="flex flex-wrap items-center gap-3">{children}</CardBody>
    </Card>
  );
}

export function Gallery() {
  const [search, setSearch] = useState("");
  const [bank, setBank] = useState("");
  const [dates, setDates] = useState({ from: "2026-12-01", to: "" });
  const [selected, setSelected] = useState<Invoice | null>(null);
  const [confirming, setConfirming] = useState(false);
  return (
    <div className="space-y-6">
      <PageHeader
        title="Components"
        description="Everything in components/ui. Switch colour and light or dark in the header to check them all."
        actions={
          <>
            <Button variant="secondary">
              <Download /> Export
            </Button>
            <Button>
              <Plus /> New invoice
            </Button>
          </>
        }
      />
      <Section title="Buttons">
        <Button>Primary</Button>
        <Button variant="secondary">Secondary</Button>
        <Button variant="soft">Soft</Button>
        <Button variant="ghost">Ghost</Button>
        <Button variant="danger">Delete</Button>
        <Button variant="link">Link</Button>
        <Button loading>Saving</Button>
        <Button disabled>Disabled</Button>
        <Button size="sm">Small</Button>
        <Button size="lg">Large</Button>
      </Section>
      <Section title="Badges">
        <Badge>Neutral</Badge>
        <Badge tone="primary">Primary</Badge>
        {statuses.map((s) => (
          <StatusBadge key={s} status={s} />
        ))}
      </Section>
      <Card>
        <CardHeader title="Form controls" />
        <CardBody className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          <Field label="Customer" required>
            <Input placeholder="Acme Ltd" />
          </Field>
          <Field label="Email" error="Enter a full address, like name@company.com">
            <Input defaultValue="alex@" />
          </Field>
          <Field label="Amount" hint="In Kenya shillings">
            <AmountInput defaultValue="12500.00" />
          </Field>
          <Field label="Terms">
            <Select defaultValue="30">
              <option value="0">Pay now</option>
              <option value="30">30 days</option>
            </Select>
          </Field>
          <Field label="Bank" hint="Type part of the name or code">
            <Combobox
              placeholder="Choose a bank"
              value={bank}
              onChange={setBank}
              options={[
                { value: "KCB", label: "KCB Bank", hint: "01" },
                { value: "EQU", label: "Equity Bank", hint: "68" },
                { value: "COO", label: "Co-operative Bank", hint: "11" },
              ]}
            />
          </Field>
          <Field label="Date">
            <Input type="date" defaultValue="2026-12-23" />
          </Field>
          <Field label="Locked">
            <Input disabled value="INV-000001" />
          </Field>
          <Field label="Notes" className="sm:col-span-2">
            <Textarea />
          </Field>
          <div className="space-y-2">
            <Checkbox label="Email the customer" defaultChecked />
            <Switch label="Active" defaultChecked />
          </div>
        </CardBody>
      </Card>
      <div className="grid gap-3 sm:grid-cols-2">
        <Alert title="Period 2026-12 closes on Friday">Post any late invoices before then.</Alert>
        <Alert tone="success" title="Journal 42 posted" />
        <Alert tone="warning" title="This customer is near its credit limit" />
        <Alert tone="danger" title="Debits (100) must equal credits (90)" />
      </div>
      <Section title="Overlays">
        <Dialog
          trigger={<Button variant="secondary">Dialog</Button>}
          title="Approve invoice"
          description="It posts to the ledger as soon as you approve it."
          footer={
            <>
              <OverlayClose>Cancel</OverlayClose>
              <Button>Approve</Button>
            </>
          }
        >
          <Field label="Remarks">
            <Textarea />
          </Field>
        </Dialog>
        <Button variant="secondary" onClick={() => setConfirming(true)}>
          Confirm
        </Button>
        <ConfirmDialog
          open={confirming}
          onOpenChange={setConfirming}
          title="Delete this statement line?"
          description="It cannot be brought back."
          confirmLabel="Delete line"
          danger
          onConfirm={() => {
            setConfirming(false);
            toast.success("Statement line deleted");
          }}
        />
        <Menu
          trigger={
            <Button variant="secondary" size="icon" aria-label="Actions">
              <EllipsisVertical />
            </Button>
          }
        >
          <MenuItem>
            <Pencil /> Edit
          </MenuItem>
          <MenuSeparator />
          <MenuItem danger>
            <Trash2 /> Delete
          </MenuItem>
        </Menu>
        <Button variant="secondary" onClick={() => toast.success("Journal 42 posted")}>
          Toast
        </Button>
      </Section>
      <Section title="Filters">
        <SearchInput label="Invoices" value={search} onChange={setSearch} />
        <DateRange value={dates} onChange={setDates} />
      </Section>
      <Card>
        <CardHeader title="Facts" description="The details at the top of a record's page" />
        <CardBody>
          <Facts
            items={[
              { label: "Date", value: "23 Dec 2026" },
              { label: "Posted by", value: "accountant" },
              { label: "Total", value: "12,500.00" },
              { label: "Status", value: <StatusBadge status="Posted" /> },
            ]}
          />
        </CardBody>
      </Card>
      <DataTable
        label="Invoices"
        columns={columns}
        rows={invoices}
        rowId={(i) => i.id}
        pageSize={10}
        onRowClick={setSelected}
      />
      <Drawer
        open={selected !== null}
        onOpenChange={() => setSelected(null)}
        title={selected?.number}
        description={selected?.customer}
      >
        <p className="font-semibold text-2xl tabular-nums">{formatMoney(selected?.total ?? 0)}</p>
      </Drawer>
      <Card>
        <CardBody>
          <Tabs
            tabs={[
              {
                id: "lines",
                label: "Lines",
                content: (
                  <EmptyState
                    title="No lines yet"
                    description="Add what you are billing for."
                    action={<Button size="sm">Add line</Button>}
                  />
                ),
              },
              { id: "loading", label: "Loading", content: <Skeleton className="h-24 w-full" /> },
            ]}
          />
        </CardBody>
      </Card>
    </div>
  );
}
