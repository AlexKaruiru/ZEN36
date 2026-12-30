import type { ImportRows } from "@/lib/api/imports";
import type { MessageId } from "@/lib/i18n/msg";

export interface ImportColumn {
  key: string;
  label: MessageId;
  /** Other names files have for it, in lower case letters only (see columnsOf); the label itself always works. */
  names: string[];
  type?: "text" | "number" | "whole" | "day" | "yesNo";
  /** A fixed list: what is sent, and the words for it. The first word stands in the template. */
  choices?: Record<string, string[]>;
  required?: boolean;
  /** Often the same for everyone and missing in files of other systems: can be typed once for all rows. */
  shared?: boolean;
  example: string;
}

export interface ImportKind {
  route: keyof ImportRows;
  /** The list as webhooks know it (contracts/imports.json). */
  target: string;
  title: MessageId;
  /** The screen with the list. */
  list: string;
  listTitle: MessageId;
  /** What names a record when something is wrong with it. */
  id: string;
  columns: ImportColumn[];
}

/** Columns for exactly the fields the backend takes, so that a new field there is noticed here. */
type ColumnsFor<R extends keyof ImportRows> = {
  [K in keyof ImportRows[R]]-?: Omit<ImportColumn, "key">;
};

const kind = <R extends keyof ImportRows>(
  route: R,
  about: Omit<ImportKind, "route" | "columns">,
  columns: ColumnsFor<R>,
): ImportKind => ({
  ...about,
  route,
  columns: Object.entries(columns).map(([key, column]) => ({
    ...(column as Omit<ImportColumn, "key">),
    key,
  })),
});

const party = {
  currencyCode: {
    label: "doc.currency",
    names: ["currency code", "ccy"],
    required: true,
    shared: true,
    example: "KES",
  },
  paymentTermsDays: {
    label: "party.termsDays",
    names: ["payment terms", "terms", "credit days", "credit period", "payment terms days"],
    type: "whole",
    required: true,
    shared: true,
    example: "30",
  },
  taxNumber: {
    label: "party.taxNumber",
    names: ["pin", "kra pin", "pin number", "pin no", "tax id", "tax pin", "vat number"],
    example: "P051234567X",
  },
  email: {
    label: "school.email",
    names: ["email", "email address", "e mail address", "mail"],
    example: "accounts@example.com",
  },
} satisfies Record<string, Omit<ImportColumn, "key">>;

export const accountsImport = kind(
  "/v1/ledger/accounts/import",
  {
    target: "accounts",
    title: "import.accounts",
    list: "/ledger/accounts",
    listTitle: "menu.fin.accounts",
    id: "code",
  },
  {
    code: {
      label: "ledger.col.code",
      names: ["account code", "account number", "account no", "gl code", "number", "account"],
      required: true,
      example: "1210",
    },
    name: {
      label: "ledger.col.name",
      names: ["account name", "description", "account description"],
      required: true,
      example: "Staff advances",
    },
    type: {
      label: "ledger.col.type",
      names: ["account type", "category", "class", "account class"],
      choices: {
        Asset: ["Asset", "Assets", "Current asset", "Current assets", "Fixed asset", "Fixed assets", "Bank"],
        Liability: ["Liability", "Liabilities", "Current liability", "Current liabilities"],
        Equity: ["Equity", "Capital"],
        Income: ["Income", "Revenue", "Sales", "Other income"],
        Expense: ["Expense", "Expenses", "Expenditure", "Cost of sales", "Cost of goods sold"],
      },
      required: true,
      example: "Asset",
    },
  },
);

export const customersImport = kind(
  "/v1/ledger/ar/customers/import",
  {
    target: "customers",
    title: "import.customers",
    list: "/ledger/receivables/customers",
    listTitle: "menu.fin.receivables_customers",
    id: "code",
  },
  {
    code: {
      label: "ledger.col.code",
      names: [
        "customer code",
        "customer number",
        "customer no",
        "customer id",
        "account number",
        "account no",
      ],
      required: true,
      example: "MARA01",
    },
    name: {
      label: "ledger.col.name",
      names: ["customer name", "customer", "company", "company name"],
      required: true,
      example: "Mara Hotels Ltd",
    },
    ...party,
    receivableAccountCode: {
      label: "import.receivableAccount",
      names: ["receivable account code", "control account", "debtors account", "accounts receivable"],
      required: true,
      shared: true,
      example: "1200",
    },
    creditLimit: { label: "party.creditLimit", names: ["limit"], type: "number", example: "250000" },
  },
);

export const suppliersImport = kind(
  "/v1/ledger/ap/suppliers/import",
  {
    target: "suppliers",
    title: "import.suppliers",
    list: "/ledger/payables/suppliers",
    listTitle: "menu.fin.payables_suppliers",
    id: "code",
  },
  {
    code: {
      label: "ledger.col.code",
      names: [
        "supplier code",
        "supplier number",
        "supplier no",
        "supplier id",
        "vendor code",
        "vendor number",
        "vendor id",
        "account number",
        "account no",
      ],
      required: true,
      example: "UNGA01",
    },
    name: {
      label: "ledger.col.name",
      names: ["supplier name", "supplier", "vendor name", "vendor", "company", "company name"],
      required: true,
      example: "Unga Supplies Ltd",
    },
    ...party,
    payableAccountCode: {
      label: "import.payableAccount",
      names: ["payable account code", "control account", "creditors account", "accounts payable"],
      required: true,
      shared: true,
      example: "2100",
    },
  },
);

export const itemsImport = kind(
  "/v1/inv/items/import",
  { target: "items", title: "import.items", list: "/inv/items", listTitle: "menu.inv.items", id: "code" },
  {
    code: {
      label: "ledger.col.code",
      names: ["item code", "item number", "item no", "product code", "stock code", "sku", "part number"],
      required: true,
      example: "SUGAR-1KG",
    },
    name: {
      label: "ledger.col.name",
      names: ["item name", "item", "product", "product name", "description", "item description"],
      required: true,
      example: "Sugar 1 kg",
    },
    unit: {
      label: "stock.unit",
      names: ["unit of measure", "uom", "units", "measure"],
      required: true,
      shared: true,
      example: "pcs",
    },
    inventoryAccountCode: {
      label: "item.inventoryAccount",
      names: ["inventory account code", "stock account", "asset account"],
      required: true,
      shared: true,
      example: "1300",
    },
    adjustmentAccountCode: {
      label: "item.adjustmentAccount",
      names: ["adjustment account code", "stock adjustment account"],
      required: true,
      shared: true,
      example: "5100",
    },
    reorderLevel: {
      label: "stock.reorderLevel",
      names: ["reorder point", "re order level", "minimum stock", "min stock", "minimum quantity"],
      type: "number",
      example: "50",
    },
    weight: {
      label: "item.weight",
      names: ["weight", "weight kg", "unit weight", "net weight", "kg"],
      type: "number",
      example: "1",
    },
    groupCode: {
      label: "selling.group",
      names: ["group code", "item group", "category", "department"],
      shared: true,
      example: "DRINKS",
    },
    price: {
      label: "selling.price",
      names: ["price", "selling price", "retail price", "sale price", "unit price"],
      type: "number",
      example: "58.00",
    },
    taxCode: {
      label: "selling.tax",
      names: ["tax code", "vat code", "tax class"],
      shared: true,
      example: "V16",
    },
    barcode: {
      label: "import.barcode",
      names: ["bar code", "ean", "ean13", "gtin", "upc"],
      example: "6161100000017",
    },
    tracksBatches: {
      label: "import.batches",
      names: ["batches", "track batches", "batch tracking", "has expiry", "expiry", "perishable"],
      type: "yesNo",
      example: "No",
    },
  },
);

export const employeesImport = kind(
  "/v1/hr/employees/import",
  {
    target: "employees",
    title: "import.employees",
    list: "/hr/employees",
    listTitle: "menu.hr.employees",
    id: "code",
  },
  {
    code: {
      label: "hr.staffNo",
      names: [
        "staff no",
        "employee number",
        "employee no",
        "employee code",
        "employee id",
        "payroll number",
        "payroll no",
        "pf number",
        "code",
      ],
      required: true,
      example: "E101",
    },
    name: {
      label: "ledger.col.name",
      names: ["employee name", "full name", "staff name", "employee"],
      required: true,
      example: "Achieng Otieno",
    },
    department: { label: "hr.department", names: ["dept", "section"], example: "Finance" },
    jobTitle: {
      label: "hr.jobTitle",
      names: ["title", "position", "designation", "job"],
      example: "Accountant",
    },
    hireDate: {
      label: "hr.hired",
      names: [
        "hire date",
        "date hired",
        "start date",
        "date of employment",
        "employment date",
        "date joined",
        "joined",
      ],
      type: "day",
      required: true,
      example: "2024-03-01",
    },
    exitDate: {
      label: "hr.lastDay",
      names: ["exit date", "date left", "end date", "termination date"],
      type: "day",
      example: "",
    },
    basicSalary: {
      label: "hr.basic",
      names: ["basic", "basic pay", "salary", "monthly salary"],
      type: "number",
      required: true,
      example: "85000",
    },
  },
);

export const studentsImport = kind(
  "/v1/edu/students/import",
  {
    target: "students",
    title: "import.students",
    list: "/school/students",
    listTitle: "menu.edu.students",
    id: "admissionNo",
  },
  {
    admissionNo: {
      label: "school.admissionNo",
      names: ["admission no", "adm no", "adm number", "adm", "student number", "student no"],
      required: true,
      example: "S1001",
    },
    firstName: { label: "school.firstName", names: ["given name"], required: true, example: "Wanjiru" },
    otherNames: {
      label: "school.otherNames",
      names: ["middle name", "other name", "middle names"],
      example: "",
    },
    lastName: {
      label: "school.lastName",
      names: ["surname", "family name"],
      required: true,
      example: "Kamau",
    },
    streamCode: {
      label: "import.classCode",
      names: ["class", "stream", "stream code", "form"],
      required: true,
      shared: true,
      example: "G4E",
    },
    year: {
      label: "month.year",
      names: ["school year", "academic year"],
      type: "whole",
      required: true,
      shared: true,
      example: "2027",
    },
    admittedOn: {
      label: "school.admittedOn",
      names: ["admission date", "date of admission", "date admitted"],
      type: "day",
      required: true,
      shared: true,
      example: "2027-01-05",
    },
    gender: {
      label: "school.gender",
      names: ["sex"],
      choices: { F: ["Girl", "F", "Female"], M: ["Boy", "M", "Male"] },
      example: "Girl",
    },
    dateOfBirth: {
      label: "school.birth",
      names: ["birth date", "dob", "born", "birthday"],
      type: "day",
      example: "2016-08-21",
    },
    guardianName: {
      label: "school.guardian",
      names: ["guardian", "parent", "guardian name", "parent name", "parent guardian"],
      example: "Peter Kamau",
    },
    guardianPhone: {
      label: "import.guardianPhone",
      names: ["phone", "phone number", "guardian phone", "parent phone", "mobile", "telephone"],
      example: "0712 000 111",
    },
    guardianEmail: {
      label: "import.guardianEmail",
      names: ["email", "e mail", "email address", "guardian email", "parent email"],
      example: "parent@example.com",
    },
  },
);

export const importKinds = [
  accountsImport,
  customersImport,
  suppliersImport,
  itemsImport,
  employeesImport,
  studentsImport,
];
