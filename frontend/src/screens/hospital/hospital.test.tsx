// @vitest-environment jsdom
import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { Patient, QueueEntry, Visit, Work } from "@/lib/api/hospital/hospital";
import { today } from "@/lib/format";
import { fakeBackend, pick, show } from "@/test/harness";
import AppointmentsScreen from "./appointments";
import BillScreen, { billPaper } from "./bill";
import BillingScreen from "./billing";
import LabScreen from "./lab";
import PatientScreen from "./patient";
import PatientsScreen from "./patients";
import PharmacyScreen from "./pharmacy";
import QueueScreen from "./queue";
import HospitalSetupScreen from "./setup";
import { ageText } from "./shared";
import VisitScreen, { visitPaper } from "./visit";
import WardsScreen from "./wards";

const tab = vi.hoisted(() => ({
  params: {} as Record<string, string>,
  open: vi.fn(),
  setTitle: vi.fn(),
  permissions: new Set<string>(),
}));
vi.mock("@/components/workspace/workspace", () => ({
  useWorkspace: () => ({ open: tab.open, userName: "amina" }),
  useScreenTab: () => ({ params: tab.params, setTitle: tab.setTitle, setUnsaved: vi.fn(), close: vi.fn() }),
  useCan: (permission: string) => tab.permissions.has(permission),
  ScreenLink: ({ href, children }: { href: string; children: ReactNode }) => <a href={href}>{children}</a>,
}));

const { answers, calls, sent } = fakeBackend();
beforeEach(() => {
  tab.params = {};
  tab.open.mockReset();
  tab.permissions = new Set([
    "hms.patients.view",
    "hms.patients.manage",
    "hms.appointments",
    "hms.triage",
    "hms.clinical",
    "hms.lab",
    "hms.lab.verify",
    "hms.pharmacy",
    "hms.wards",
    "hms.billing",
    "hms.claims",
    "hms.setup.manage",
    "fin.ar.view",
  ]);
});

const payer = (code: string, name: string, kind: string, requiresPreAuth = false) => ({
  code,
  name,
  kind,
  coPayPercent: kind === "Cash" ? 0 : 10,
  requiresPreAuth,
  isActive: true,
  customerCode: `PAY-${code}`,
});
const payers = [
  payer("CASH", "Cash", "Cash"),
  payer("INS1", "Afya Insurance", "Insurer"),
  payer("SHA", "Social Health Authority", "Scheme", true),
];
const service = (code: string, name: string, department: string, price: number, itemCode?: string) => ({
  code,
  name,
  department,
  price,
  itemCode: itemCode ?? null,
  incomeAccountCode: "4000",
  isActive: true,
  payerPrices: [] as { payerCode: string; price: number | null; excluded: boolean }[],
});
const services = [
  { ...service("CONS", "Consultation", "Consultation", 1000) },
  {
    ...service("FBC", "Full blood count", "Laboratory", 800),
    payerPrices: [{ payerCode: "INS1", price: 700, excluded: false }],
  },
  service("AMOX", "Amoxicillin 500mg", "Pharmacy", 50, "AMOX500"),
  service("BED", "General ward bed", "Ward", 3000),
];
const wards = [
  {
    code: "GEN",
    name: "General ward",
    gender: null,
    bedCount: 3,
    occupied: 1,
    free: 2,
    bedServiceCode: "BED",
    branch: null,
  },
  {
    code: "MAT",
    name: "Maternity",
    gender: "F",
    bedCount: 2,
    occupied: 0,
    free: 2,
    bedServiceCode: "BED",
    branch: null,
  },
];
const choices = {
  billingReady: true,
  pharmacyReady: true,
  currencyCode: "KES",
  users: [
    { code: "amina", name: "Amina Yusuf" },
    { code: "doctor", name: "Dr. Achieng" },
  ],
  branches: [],
  incomeAccounts: [{ code: "4000", name: "Medical income", type: "Income" }],
  items: [{ code: "AMOX500", name: "Amoxicillin 500mg", unit: "capsules", quantity: 20 }],
};
const grace: Patient = {
  patientNo: "P001",
  firstName: "Grace",
  lastName: "Atieno",
  name: "Grace Atieno",
  gender: "F",
  dateOfBirth: "1990-05-01",
  nationalId: "27001122",
  phone: "0722000111",
  nextOfKinName: null,
  nextOfKinPhone: null,
  customerCode: "PT-P001",
  status: "Active",
  diedOn: null,
  covers: [
    { payerCode: "SHA", memberNo: "SHA-9", validTo: "2020-01-01" },
    { payerCode: "INS1", memberNo: "M-77", validTo: null },
  ],
  openVisitNo: null,
};
const visit: Visit = {
  visitNo: "V-000001",
  patientNo: "P001",
  patientName: "Grace Atieno",
  type: "Outpatient",
  stage: "Consultation",
  payerCode: "INS1",
  memberNo: "M-77",
  preAuthNo: null,
  branch: null,
  startedAt: "2026-12-24T06:00:00Z",
  wardCode: null,
  bedNo: null,
  admittedAt: null,
  dischargedAt: null,
  closedAt: null,
  vitals: [],
  notes: [],
  diagnoses: [],
  orders: [],
  charges: [],
  total: 0,
  payerTotal: 0,
  patientTotal: 0,
  pendingOrders: 0,
};
const order = (id: string, code: string, status: Visit["orders"][number]["status"], extra = {}) => {
  const s = services.find((x) => x.code === code) ?? service(code, code, "Other", 1);
  return {
    id,
    serviceCode: code,
    serviceName: s.name,
    department: s.department as Visit["orders"][number]["department"],
    quantity: 1,
    instructions: null,
    status,
    orderedBy: "doctor",
    orderedAt: "2026-12-24T07:00:00Z",
    result: null,
    abnormal: null,
    resultBy: null,
    verifiedBy: null,
    ...extra,
  };
};
const waiting: QueueEntry = {
  visitNo: "V-000001",
  patientNo: "P001",
  patientName: "Grace Atieno",
  stage: "Triage",
  payerCode: "INS1",
  startedAt: "2026-12-24T06:00:00Z",
  gender: "F",
  pendingOrders: 0,
  inBed: false,
};
const lists = {
  "GET /api/v1/hms/choices": choices,
  "GET /api/v1/hms/payers": payers,
  "GET /api/v1/hms/services": services,
  "GET /api/v1/hms/wards": wards,
  "GET /api/v1/hms/wards/patients": [],
  "GET /api/v1/hms/visits/queue": [waiting],
};
const table = async (name: string) => within(await screen.findByRole("table", { name }));
const dialog = async () => within(await screen.findByRole("dialog"));

describe("patients", () => {
  it("shows the latest, searches at the server and registers with the next number", async () => {
    const user = userEvent.setup();
    answers({
      ...lists,
      "GET /api/v1/hms/patients": (q: URLSearchParams) => (q.get("q") === "otieno" ? [] : [grace]),
      "POST /api/v1/hms/patients": { ...grace, patientNo: "P0003" },
    });
    show(<PatientsScreen />);
    expect(await (await table("Patients")).findByText("0722000111")).toBeVisible();
    await user.type(screen.getByRole("searchbox"), "otieno");
    expect(await screen.findByText(/Nobody found/)).toBeVisible();
    await user.click(screen.getByRole("button", { name: "Register patient" }));
    const form = await dialog();
    await user.type(form.getByLabelText(/First name/), "Mercy");
    await user.type(form.getByLabelText(/Last name/), "Chebet");
    await user.selectOptions(form.getByLabelText(/Gender/), "F");
    await user.click(form.getByRole("button", { name: "Register patient" }));
    await waitFor(() => expect(tab.open).toHaveBeenCalledWith("/hospital/patients/P0003"));
    expect(sent("POST /api/v1/hms/patients")).toMatchObject({
      patientNo: null,
      firstName: "Mercy",
      gender: "F",
      dateOfBirth: null,
    });
  });

  it("starts a visit on the cover that is still valid", async () => {
    const user = userEvent.setup();
    tab.params = { no: "P001" };
    answers({
      ...lists,
      "GET /api/v1/hms/patients/P001": grace,
      "GET /api/v1/hms/patients/P001/visits": [],
      "GET /api/v1/edms/records/hms/hms.patient/P001": [],
      "GET /api/v1/edms/documents": [],
      "POST /api/v1/hms/visits": visit,
    });
    show(<PatientScreen />);
    expect(await (await table("Insurance and schemes")).findByText("Ended")).toBeVisible();
    await user.click(screen.getByRole("button", { name: "Start visit" }));
    const form = await dialog();
    await waitFor(() => expect(form.getByLabelText("Paid by")).toHaveDisplayValue("Afya Insurance, M-77"));
    expect(form.queryByText(/Social Health/)).toBeNull();
    await user.click(form.getByRole("button", { name: "Start visit" }));
    await waitFor(() => expect(tab.open).toHaveBeenCalledWith("/hospital/visits/V-000001"));
    expect(sent("POST /api/v1/hms/visits")).toEqual({
      patientNo: "P001",
      payerCode: "INS1",
      branch: null,
      preAuthNo: null,
    });
  });

  it("offers nothing to somebody who may only look", async () => {
    tab.params = { no: "P001" };
    tab.permissions = new Set(["hms.patients.view"]);
    answers({
      ...lists,
      "GET /api/v1/hms/patients/P001": grace,
      "GET /api/v1/hms/patients/P001/visits": [],
      "GET /api/v1/edms/documents": [],
    });
    show(<PatientScreen />);
    expect(await screen.findByText("No visits yet.")).toBeVisible();
    for (const name of ["Start visit", "Edit", "Record death", "Add cover"])
      expect(screen.queryByRole("button", { name })).toBeNull();
  });

  it("tells a small child's age in months", () => {
    expect(ageText("2025-11-30", "2026-12-24")).toBe("12 months");
    expect(ageText("1990-12-25", "2026-12-24")).toBe("35 years");
    expect(ageText("1990-12-24", "2026-12-24")).toBe("36 years");
  });
});

describe("appointments", () => {
  const booked = {
    id: "a1",
    patientNo: "P001",
    patientName: "Grace Atieno",
    clinician: "doctor",
    startsAt: `${today()}T08:30:00Z`,
    minutes: 20,
    reason: "Review",
    branch: null,
    status: "Booked",
    visitNo: null,
  };

  it("books a patient the server found", async () => {
    const user = userEvent.setup();
    answers({
      ...lists,
      "GET /api/v1/hms/appointments": [],
      "GET /api/v1/hms/patients": (q: URLSearchParams) => (q.get("q") === "grace" ? [grace] : []),
      "POST /api/v1/hms/appointments": booked,
    });
    show(<AppointmentsScreen />);
    await user.click(await screen.findByRole("button", { name: "Book appointment" }));
    const form = await dialog();
    await user.click(form.getByRole("combobox", { name: /Patient/ }));
    await user.keyboard("grace");
    await user.click(await screen.findByRole("option", { name: /Grace Atieno/ }));
    expect(form.getByRole("combobox", { name: /Patient/ })).toHaveTextContent("Grace Atieno");
    await pick(user, form.getByRole("combobox", { name: /Clinician/ }), "achieng");
    await user.type(form.getByLabelText(/^Time/), "11:30");
    await user.click(form.getByRole("button", { name: "Book" }));
    await waitFor(() => expect(calls()).toContain("POST /api/v1/hms/appointments"));
    expect(sent("POST /api/v1/hms/appointments")).toEqual({
      patientNo: "P001",
      clinician: "doctor",
      startsAt: new Date(`${today()}T11:30`).toISOString(),
      minutes: 20,
      reason: null,
      branch: null,
    });
  });

  it("receives the patient on their insurance", async () => {
    const user = userEvent.setup();
    answers({
      ...lists,
      "GET /api/v1/hms/appointments": [booked],
      "GET /api/v1/hms/patients/P001": grace,
      "POST /api/v1/hms/appointments/a1/arrive": { ...booked, status: "Arrived", visitNo: "V-000001" },
    });
    show(<AppointmentsScreen />);
    const list = await table("Appointments");
    expect(await list.findByText("Dr. Achieng")).toBeVisible();
    await user.click(list.getByRole("button", { name: "Grace Atieno has arrived" }));
    const form = await dialog();
    await waitFor(() => expect(form.getByLabelText("Paid by")).toHaveValue("INS1"));
    await user.click(form.getByRole("button", { name: "Arrived" }));
    await waitFor(() => expect(tab.open).toHaveBeenCalledWith("/hospital/visits/V-000001"));
    expect(calls()).toContain("POST /api/v1/hms/appointments/a1/arrive?payer=INS1");
  });
});

describe("queue and visit", () => {
  it("takes vital signs from the queue without opening the visit", async () => {
    const user = userEvent.setup();
    answers({ ...lists, "POST /api/v1/hms/visits/V-000001/vitals": visit });
    show(<QueueScreen />);
    const list = await table("Queue and triage");
    await user.click(await list.findByRole("button", { name: "Vital signs of Grace Atieno" }));
    const form = await dialog();
    expect(form.getByRole("button", { name: "Save" })).toBeDisabled();
    await user.type(form.getByLabelText(/Temperature/), "38.4");
    await user.type(form.getByLabelText(/upper/), "120");
    expect(form.getByLabelText(/lower/)).toBeRequired();
    await user.type(form.getByLabelText(/lower/), "80");
    await user.click(form.getByRole("button", { name: "Save" }));
    await waitFor(() => expect(calls()).toContain("POST /api/v1/hms/visits/V-000001/vitals"));
    expect(sent("POST /api/v1/hms/visits/V-000001/vitals")).toMatchObject({
      temperatureC: 38.4,
      systolic: 120,
      diastolic: 80,
      pulse: null,
    });
    expect(tab.open).not.toHaveBeenCalled();
  });

  it("orders at the payer's price and asks a dose for a medicine", async () => {
    const user = userEvent.setup();
    tab.params = { no: "V-000001" };
    answers({
      ...lists,
      "GET /api/v1/hms/visits/V-000001": visit,
      "POST /api/v1/hms/visits/V-000001/orders": order("o1", "AMOX", "Ordered"),
    });
    show(<VisitScreen />);
    await user.click(await screen.findByRole("tab", { name: "Orders" }));
    await user.click(screen.getByRole("button", { name: "Order" }));
    const form = await dialog();
    await pick(user, form.getByRole("combobox", { name: /Service/ }), "blood");
    expect(form.getByText("700.00 each.")).toBeVisible();
    await pick(user, form.getByRole("combobox", { name: /Service/ }), "amox");
    expect(form.getByText("50.00 each. 20 capsules in the store.")).toBeVisible();
    await user.clear(form.getByLabelText(/Quantity/));
    await user.type(form.getByLabelText(/Quantity/), "21");
    expect(form.getByText(/does not have enough/)).toBeVisible();
    expect(form.getByLabelText(/Dose/)).toBeRequired();
    await user.type(form.getByLabelText(/Dose/), "1 capsule 3 times a day");
    await user.click(form.getByRole("button", { name: "Order" }));
    await waitFor(() => expect(calls()).toContain("POST /api/v1/hms/visits/V-000001/orders"));
    expect(sent("POST /api/v1/hms/visits/V-000001/orders")).toEqual({
      serviceCode: "AMOX",
      quantity: 21,
      instructions: "1 capsule 3 times a day",
    });
  });

  it("keeps the record from the front desk", async () => {
    tab.params = { no: "V-000001" };
    tab.permissions = new Set(["hms.patients.view", "hms.patients.manage"]);
    answers({ ...lists, "GET /api/v1/hms/visits/V-000001": visit });
    show(<VisitScreen />);
    expect(await screen.findByRole("button", { name: "Send on" })).toBeVisible();
    expect(screen.queryByRole("tab")).toBeNull();
    expect(screen.queryByRole("button", { name: "Preview" })).toBeNull();
  });

  it("prints diagnoses, results and notes, and says when the visit is still open", () => {
    const seen: Visit = {
      ...visit,
      diagnoses: [
        {
          icd10Code: "B50.9",
          description: "Malaria",
          primary: true,
          diagnosedBy: "doctor",
        },
      ],
      orders: [
        order("o1", "FBC", "Verified", { result: "Hb 9.1", abnormal: true }),
        order("o2", "CONS", "Cancelled"),
      ],
    };
    const paper = visitPaper(seen, payers as never, null);
    expect(paper.mark).toBe("VISIT STILL OPEN");
    expect(paper.tables.map((t) => t.title)).toEqual(["Diagnoses", "Orders"]);
    expect(paper.tables[1]?.rows).toHaveLength(1);
    expect(paper.tables[1]?.rows[0]?.cells).toContain("Abnormal, Hb 9.1");
    expect(visitPaper({ ...seen, closedAt: "2026-12-24T09:00:00Z" }, payers as never, null).mark).toBeNull();
  });
});

describe("laboratory and pharmacy", () => {
  const work = (extra: Partial<Work>): Work => ({
    orderId: "o1",
    visitNo: "V-000001",
    patientNo: "P001",
    patientName: "Grace Atieno",
    serviceCode: "FBC",
    serviceName: "Full blood count",
    quantity: 1,
    instructions: null,
    status: "Ordered",
    orderedAt: "2026-12-24T07:00:00Z",
    result: null,
    abnormal: null,
    resultBy: null,
    ...extra,
  });

  it("enters a result; one's own result waits for somebody else", async () => {
    const user = userEvent.setup();
    answers({
      ...lists,
      "GET /api/v1/hms/orders/worklist": [
        work({}),
        work({
          orderId: "o2",
          patientName: "Peter Ouma",
          status: "Resulted",
          result: "Hb 13",
          resultBy: "AMINA",
        }),
        work({
          orderId: "o3",
          patientName: "Mercy Chebet",
          status: "Resulted",
          result: "Hb 9",
          abnormal: true,
          resultBy: "labtech",
        }),
      ],
      "POST /api/v1/hms/orders/o1/result": order("o1", "FBC", "Resulted"),
      "POST /api/v1/hms/orders/o3/verify": order("o3", "FBC", "Verified"),
    });
    show(<LabScreen />);
    const list = await table("Laboratory");
    expect(await list.findByText("Somebody else confirms it")).toBeVisible();
    expect(list.queryByRole("button", { name: "Confirm Full blood count of Peter Ouma" })).toBeNull();
    await user.click(list.getByRole("button", { name: "Full blood count of Grace Atieno" }));
    let form = await dialog();
    await user.type(form.getByLabelText(/^Result/), "Hb 9.1 g/dL");
    await user.click(form.getByRole("checkbox", { name: "Outside the normal range" }));
    await user.click(form.getByRole("button", { name: "Save" }));
    await waitFor(() => expect(calls()).toContain("POST /api/v1/hms/orders/o1/result"));
    expect(sent("POST /api/v1/hms/orders/o1/result")).toEqual({ result: "Hb 9.1 g/dL", abnormal: true });
    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    await user.click(list.getByRole("button", { name: "Confirm Full blood count of Mercy Chebet" }));
    form = await dialog();
    expect(form.getByText(/Entered by labtech/)).toBeVisible();
    await user.click(form.getByRole("button", { name: "Confirm" }));
    await waitFor(() => expect(calls()).toContain("POST /api/v1/hms/orders/o3/verify"));
  });

  it("dispenses what the store has", async () => {
    const user = userEvent.setup();
    const drug = { serviceCode: "AMOX", serviceName: "Amoxicillin 500mg" };
    answers({
      ...lists,
      "GET /api/v1/hms/orders/worklist": [
        work({ ...drug, quantity: 15, instructions: "1 three times a day" }),
        work({ ...drug, orderId: "o2", patientName: "Peter Ouma", quantity: 30 }),
      ],
      "POST /api/v1/hms/orders/o1/dispense": order("o1", "AMOX", "Dispensed"),
    });
    show(<PharmacyScreen />);
    const list = await table("Pharmacy");
    expect(await list.findByText("Only 20")).toBeVisible();
    expect(list.getByRole("button", { name: "Dispense Amoxicillin 500mg to Peter Ouma" })).toBeDisabled();
    await user.click(list.getByRole("button", { name: "Dispense Amoxicillin 500mg to Grace Atieno" }));
    const form = await dialog();
    expect(form.getByText("15 capsules")).toBeVisible();
    await user.click(form.getByRole("button", { name: "Dispense" }));
    await waitFor(() => expect(calls()).toContain("POST /api/v1/hms/orders/o1/dispense"));
  });
});

describe("wards", () => {
  const inpatient = {
    visitNo: "V-000009",
    patientNo: "P009",
    patientName: "Peter Ouma",
    gender: "M",
    wardCode: "GEN",
    wardName: "General ward",
    bedNo: "1",
    admittedAt: "2026-12-22T10:00:00Z",
    nights: 2,
    pendingOrders: 2,
  };

  it("admits from the queue into a free bed", async () => {
    const user = userEvent.setup();
    answers({
      ...lists,
      "GET /api/v1/hms/wards/patients": [inpatient],
      "POST /api/v1/hms/visits/V-000001/admit": visit,
    });
    show(<WardsScreen />);
    await user.click(await screen.findByRole("button", { name: "Admit" }));
    await pick(user, (await dialog()).getByRole("combobox", { name: /Patient/ }), "grace");
    await user.click(screen.getByRole("button", { name: "Next" }));
    const ward = await screen.findByRole("combobox", { name: /^Ward/ });
    await user.selectOptions(ward, "GEN");
    const beds = within(screen.getByLabelText("Bed")).getAllByRole("option");
    expect(beds.map((b) => b.textContent)).toEqual(["Any free bed", "2", "3"]);
    await user.selectOptions(screen.getByLabelText("Bed"), "3");
    await user.click(screen.getByRole("button", { name: "Admit" }));
    await waitFor(() => expect(calls()).toContain("POST /api/v1/hms/visits/V-000001/admit"));
    expect(sent("POST /api/v1/hms/visits/V-000001/admit")).toEqual({ wardCode: "GEN", bedNo: "3" });
  });

  it("offers a man no women's ward and warns about open orders at discharge", async () => {
    const user = userEvent.setup();
    answers({
      ...lists,
      "GET /api/v1/hms/wards/patients": [inpatient],
      "POST /api/v1/hms/visits/V-000009/discharge": visit,
    });
    show(<WardsScreen />);
    const list = await table("In bed now");
    await user.click(await list.findByRole("button", { name: "Another bed for Peter Ouma" }));
    let form = await dialog();
    await waitFor(() => expect(form.getByRole("option", { name: "General ward (2 free)" })).toBeVisible());
    expect(form.queryByRole("option", { name: /Maternity/ })).toBeNull();
    await user.click(form.getByRole("button", { name: "Cancel" }));
    await user.click(list.getByRole("button", { name: "Discharge Peter Ouma" }));
    form = await dialog();
    expect(form.getByText(/not finished yet: 2/)).toBeVisible();
    await user.click(form.getByRole("button", { name: "Discharge" }));
    await waitFor(() => expect(calls()).toContain("POST /api/v1/hms/visits/V-000009/discharge"));
  });
});

describe("billing", () => {
  const charged: Visit = {
    ...visit,
    stage: "Billing",
    total: 1000,
    payerTotal: 900,
    patientTotal: 100,
    pendingOrders: 1,
    charges: [
      {
        description: "Consultation",
        department: "Consultation",
        quantity: 1,
        unitPrice: 1000,
        amount: 1000,
        payerShare: 900,
        patientShare: 100,
        chargedOn: "2026-12-24",
      },
    ],
  };
  const noBill = { visitNo: "V-000001", total: 1000, payerTotal: 900, patientTotal: 100, invoices: [] };

  it("bills after a warning, then links both invoices' customers", async () => {
    const user = userEvent.setup();
    tab.params = { no: "V-000001" };
    let done = false;
    const invoices = [
      {
        party: "Patient",
        payerCode: "CASH",
        invoiceNumber: "INV-1",
        amount: 100,
        billedOn: "2026-12-24",
        claimStatus: "NotAClaim",
        state: "Waiting",
      },
      {
        party: "Payer",
        payerCode: "INS1",
        invoiceNumber: "INV-2",
        amount: 900,
        billedOn: "2026-12-24",
        claimStatus: "Pending",
        state: "Waiting",
      },
    ];
    answers({
      ...lists,
      "GET /api/v1/hms/patients/P001": grace,
      "GET /api/v1/hms/visits/V-000001": () =>
        done ? { ...charged, closedAt: "2026-12-24T09:00:00Z" } : charged,
      "GET /api/v1/hms/visits/V-000001/bill": () => (done ? { ...noBill, invoices } : noBill),
      "POST /api/v1/hms/visits/V-000001/bill": () => {
        done = true;
        return { ...noBill, invoices };
      },
    });
    show(<BillScreen />);
    const button = await screen.findByRole("button", { name: "Bill now" });
    await waitFor(() => expect(button).toBeEnabled());
    await user.click(button);
    const form = await dialog();
    expect(form.getByText(/not finished yet: 1/)).toBeVisible();
    await user.click(form.getByRole("button", { name: "Bill now" }));
    const made = await table("Invoices");
    expect(await made.findByRole("link", { name: "Afya Insurance" })).toHaveAttribute(
      "href",
      "/ledger/receivables/customers/PAY-INS1",
    );
    await waitFor(() =>
      expect(made.getByRole("link", { name: "Grace Atieno" })).toHaveAttribute(
        "href",
        "/ledger/receivables/customers/PT-P001",
      ),
    );
    expect(made.getByText("To send")).toBeVisible();
    expect(screen.queryByRole("button", { name: "Bill now" })).toBeNull();
  });

  it("opens a visit again after finance rejected its claim, and only then", async () => {
    const user = userEvent.setup();
    tab.params = { no: "V-000001" };
    const claim = {
      party: "Payer",
      payerCode: "INS1",
      invoiceNumber: "INV-2",
      amount: 900,
      billedOn: "2026-12-24",
      claimStatus: "Pending",
      state: "Rejected",
    };
    let invoices = [claim];
    answers({
      ...lists,
      "GET /api/v1/hms/patients/P001": grace,
      "GET /api/v1/hms/visits/V-000001": { ...charged, closedAt: "2026-12-24T09:00:00Z" },
      "GET /api/v1/hms/visits/V-000001/bill": () => ({ ...noBill, invoices }),
      "POST /api/v1/hms/visits/V-000001/reopen": () => {
        invoices = [claim, { ...claim, invoiceNumber: "INV-3", state: "Waiting" }];
        return { ...noBill, invoices };
      },
    });
    show(<BillScreen />);
    await user.click(await screen.findByRole("button", { name: "Open again" }));
    await user.click((await dialog()).getByRole("button", { name: "Open again" }));
    await waitFor(() => expect(calls()).toContain("POST /api/v1/hms/visits/V-000001/reopen"));
    await waitFor(() => expect(screen.queryByRole("button", { name: "Open again" })).toBeNull());
  });

  it("waits for the payer's number", async () => {
    tab.params = { no: "V-000001" };
    answers({
      ...lists,
      "GET /api/v1/hms/visits/V-000001": { ...charged, payerCode: "SHA" },
      "GET /api/v1/hms/visits/V-000001/bill": noBill,
    });
    show(<BillScreen />);
    expect(await screen.findByText(/Social Health Authority must approve/)).toBeVisible();
    expect(screen.getByRole("button", { name: "Bill now" })).toBeDisabled();
  });

  it("makes a paper that says it is not billed yet", () => {
    const paper = billPaper(charged, noBill, payers[1] as never, "KES");
    expect(paper.mark).toBe("NOT BILLED YET");
    expect(paper.sums?.map((s) => s.value)).toEqual([1000, 900, 100]);
  });

  it("marks a payer's month as sent", async () => {
    const user = userEvent.setup();
    tab.permissions = new Set(["hms.claims"]);
    answers({
      ...lists,
      "GET /api/v1/hms/claims": [
        {
          payerCode: "INS1",
          visitNo: "V-000001",
          patientNo: "P001",
          patientName: "Grace Atieno",
          memberNo: "M-77",
          invoiceNumber: "INV-2",
          amount: 900,
          billedOn: today(),
          status: "Pending",
          batch: null,
          preAuthNo: null,
        },
      ],
      "POST /api/v1/hms/claims/submit": { payerCode: "INS1", batch: "B-12", claims: 1, amount: 900 },
    });
    show(<BillingScreen />);
    expect(await (await table("Claims")).findByText("INV-2")).toBeVisible();
    expect(screen.queryByRole("tab", { name: "To bill" })).toBeNull();
    await user.click(screen.getByRole("button", { name: "Send claims" }));
    const form = await dialog();
    await user.selectOptions(form.getByLabelText(/^Payer/), "INS1");
    await user.type(form.getByLabelText(/Reference/), "B-12");
    await user.click(form.getByRole("button", { name: "Mark as sent" }));
    await waitFor(() => expect(calls()).toContain("POST /api/v1/hms/claims/submit"));
    expect(sent("POST /api/v1/hms/claims/submit")).toEqual({
      payerCode: "INS1",
      year: Number(today().slice(0, 4)),
      month: Number(today().slice(5, 7)),
      batch: "B-12",
    });
  });
});

describe("set-up", () => {
  it("shows an agreed price as it is and takes it away", async () => {
    const user = userEvent.setup();
    answers({ ...lists, "PUT /api/v1/hms/services/FBC/payer-price": services[1] });
    show(<HospitalSetupScreen />);
    await user.click(await screen.findByRole("tab", { name: "Services and prices" }));
    const list = await table("Services and prices");
    expect(await list.findByText("Afya Insurance 700.00")).toBeVisible();
    await user.click(list.getByRole("button", { name: "Agreed price for Full blood count" }));
    const form = await dialog();
    await user.selectOptions(form.getByLabelText(/^Payer/), "INS1");
    expect(form.getByLabelText(/^Price/)).toHaveValue("700.00");
    await user.selectOptions(form.getByLabelText("What it pays"), "normal");
    await user.click(form.getByRole("button", { name: "Save" }));
    await waitFor(() => expect(calls()).toContain("PUT /api/v1/hms/services/FBC/payer-price"));
    expect(sent("PUT /api/v1/hms/services/FBC/payer-price")).toEqual({
      payerCode: "INS1",
      price: null,
      excluded: false,
    });
  });

  it("asks which item in the store a medicine is", async () => {
    const user = userEvent.setup();
    answers({ ...lists, "POST /api/v1/hms/services": services[2] });
    show(<HospitalSetupScreen />);
    await user.click(await screen.findByRole("tab", { name: "Services and prices" }));
    await user.click(await screen.findByRole("button", { name: "Add" }));
    const form = await dialog();
    await user.type(form.getByLabelText(/^Name/), "Paracetamol");
    await user.type(form.getByLabelText(/^Code/), "PARA");
    expect(form.queryByRole("combobox", { name: /Medicine/ })).toBeNull();
    await user.selectOptions(form.getByLabelText(/^Department/), "Pharmacy");
    await pick(user, form.getByRole("combobox", { name: /Medicine/ }), "amox");
    await pick(user, form.getByRole("combobox", { name: /Income account/ }), "medical");
    await user.type(form.getByLabelText(/^Price/), "20");
    await user.click(form.getByRole("button", { name: "Save" }));
    await waitFor(() => expect(calls()).toContain("POST /api/v1/hms/services"));
    expect(sent("POST /api/v1/hms/services")).toEqual({
      code: "PARA",
      name: "Paracetamol",
      department: "Pharmacy",
      incomeAccountCode: "4000",
      price: 20,
      itemCode: "AMOX500",
    });
  });
});
