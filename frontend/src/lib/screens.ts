import {
  ArrowDownToLine,
  ArrowLeftRight,
  ArrowRightLeft,
  ArrowUpFromLine,
  Banknote,
  BarChart3,
  BellRing,
  BookOpenText,
  Boxes,
  BriefcaseBusiness,
  Building2,
  CalendarCheck,
  CalendarRange,
  ClipboardCheck,
  ClipboardList,
  Clock,
  Coins,
  Columns2,
  ContactRound,
  CreditCard,
  Diff,
  Factory,
  FileInput,
  FileOutput,
  Files,
  FileText,
  GraduationCap,
  HandCoins,
  Handshake,
  History,
  Home,
  Hourglass,
  KeyRound,
  Landmark,
  ListChecks,
  type LucideIcon,
  NotebookPen,
  Package,
  PackageCheck,
  PackageX,
  Palette,
  Percent,
  ReceiptText,
  Scale,
  ScrollText,
  Send,
  Settings,
  ShieldCheck,
  ShoppingBasket,
  ShoppingCart,
  Stethoscope,
  Store,
  Tags,
  Target,
  TrendingDown,
  TrendingUp,
  Truck,
  UserRound,
  Users,
  UsersRound,
  Vault,
  Warehouse,
  Workflow,
} from "lucide-react";
import { type ComponentType, type LazyExoticComponent, lazy } from "react";
import type { ModuleEntitlement } from "./api/types";
import { msg } from "./i18n/msg";
import { plannedScreens } from "./planned-screens";

type MessageId = Parameters<typeof msg>[0];

export interface Screen {
  /** ":name" matches one part of the address, e.g. "/ledger/journals/:id"; read it with useScreenTab().params. */
  path: string;
  title: MessageId;
  /** On its tab; the module's icon when left out. */
  icon?: LucideIcon;
  /** Licence code. The screen is offered only when the backend says the module is on (the backend enforces). */
  module?: string;
  /** Shown in the side menu under its module. */
  menu?: boolean;
  /** Heading above it inside the module's submenu. Screens with the same heading stand together. */
  section?: MessageId;
  /** Other words people look for it by, for the menu search. */
  find?: MessageId;
  /** Permissions that let a user in; any one is enough. The names the backend checks (modules/*.json). */
  needs?: string[];
  /** Not built yet: development only. */
  planned?: boolean;
  component: LazyExoticComponent<ComponentType>;
}

/** Names and icons. Same codes as modules/*.json; which ones a client has, and their order, comes from the backend. */
export const modules: Record<string, { title: MessageId; group: MessageId; icon: LucideIcon }> = {
  fin: { title: "module.fin", group: "group.money", icon: Landmark },
  proc: { title: "module.proc", group: "group.operations", icon: Truck },
  sales: { title: "module.sales", group: "group.operations", icon: ShoppingCart },
  inv: { title: "module.inv", group: "group.operations", icon: Package },
  fa: { title: "module.fa", group: "group.money", icon: Building2 },
  hr: { title: "module.hr", group: "group.people", icon: Users },
  prj: { title: "module.prj", group: "group.operations", icon: BriefcaseBusiness },
  crm: { title: "module.crm", group: "group.people", icon: Handshake },
  pos: { title: "module.pos", group: "group.operations", icon: Store },
  edu: { title: "module.edu", group: "group.industry", icon: GraduationCap },
  hms: { title: "module.hms", group: "group.industry", icon: Stethoscope },
  bnk: { title: "module.bnk", group: "group.industry", icon: Banknote },
  tax: { title: "module.tax", group: "group.money", icon: ReceiptText },
  legal: { title: "module.legal", group: "group.office", icon: Scale },
  edms: { title: "module.edms", group: "group.office", icon: Files },
  rpt: { title: "module.rpt", group: "group.office", icon: BarChart3 },
  core: { title: "module.core", group: "group.system", icon: Settings },
};

/** A module's name from its code ("hr"), for records that say where they came from. */
export const moduleName = (code: string) => (modules[code] ? msg(modules[code].title) : code);

export const homePath = "/";

/**
 * EVERY SCREEN OF THE APP. Each opens in its own tab and stays alive while the user works in another. To add one: write
 * the component in src/screens and list it here; the menu, the tabs and the address follow. More exact paths come first.
 */
const built: Screen[] = [
  { path: homePath, title: "nav.home", icon: Home, component: lazy(() => import("@/screens/home")) },
  {
    path: "/ledger/accounts",
    title: "menu.fin.accounts",
    icon: BookOpenText,
    module: "fin",
    menu: true,
    section: "section.general_ledger",
    find: "find.fin.accounts",
    needs: ["fin.accounts.view"],
    component: lazy(() => import("@/screens/ledger/general/accounts")),
  },
  {
    path: "/ledger/journals",
    title: "menu.fin.journal_list",
    icon: ScrollText,
    module: "fin",
    menu: true,
    section: "section.general_ledger",
    find: "find.fin.journal_list",
    needs: ["fin.accounts.view"],
    component: lazy(() => import("@/screens/ledger/general/journals")),
  },
  {
    path: "/ledger/journals/new",
    title: "menu.fin.journals",
    icon: NotebookPen,
    module: "fin",
    menu: true,
    section: "section.general_ledger",
    find: "find.fin.journals",
    needs: ["fin.journals.post"],
    component: lazy(() => import("@/screens/ledger/general/journal-new")),
  },
  {
    path: "/ledger/journals/:id",
    title: "ledger.journal.one",
    icon: ScrollText,
    module: "fin",
    needs: ["fin.accounts.view"],
    component: lazy(() => import("@/screens/ledger/general/journal")),
  },
  {
    path: "/ledger/periods",
    title: "menu.fin.periods",
    icon: CalendarRange,
    module: "fin",
    menu: true,
    section: "section.general_ledger",
    find: "find.fin.periods",
    needs: ["fin.accounts.view"],
    component: lazy(() => import("@/screens/ledger/general/periods")),
  },
  {
    path: "/ledger/receivables/invoices",
    title: "menu.fin.receivables_invoices",
    icon: FileText,
    module: "fin",
    menu: true,
    section: "section.receivables",
    find: "find.fin.receivables_invoices",
    needs: ["fin.ar.view"],
    component: lazy(() => import("@/screens/ledger/receivables").then((m) => ({ default: m.Invoices }))),
  },
  {
    path: "/ledger/receivables/invoices/new",
    title: "ar.newDocument",
    icon: FileText,
    module: "fin",
    find: "find.fin.invoice_new",
    needs: ["fin.ar.edit"],
    component: lazy(() => import("@/screens/ledger/receivables").then((m) => ({ default: m.NewInvoice }))),
  },
  {
    path: "/ledger/receivables/invoices/:id",
    title: "ar.document",
    icon: FileText,
    module: "fin",
    needs: ["fin.ar.view"],
    component: lazy(() => import("@/screens/ledger/receivables").then((m) => ({ default: m.Invoice }))),
  },
  {
    path: "/ledger/receivables/receipts",
    title: "menu.fin.receivables_receipts",
    icon: HandCoins,
    module: "fin",
    menu: true,
    section: "section.receivables",
    find: "find.fin.receivables_receipts",
    needs: ["fin.ar.view"],
    component: lazy(() => import("@/screens/ledger/receivables").then((m) => ({ default: m.Receipts }))),
  },
  {
    path: "/ledger/receivables/receipts/new",
    title: "ar.newSettlement",
    icon: HandCoins,
    module: "fin",
    find: "find.fin.receipt_new",
    needs: ["fin.ar.edit"],
    component: lazy(() => import("@/screens/ledger/receivables").then((m) => ({ default: m.NewReceipt }))),
  },
  {
    path: "/ledger/receivables/receipts/:id",
    title: "ar.settlement",
    icon: HandCoins,
    module: "fin",
    needs: ["fin.ar.view"],
    component: lazy(() => import("@/screens/ledger/receivables").then((m) => ({ default: m.Receipt }))),
  },
  {
    path: "/ledger/receivables/customers",
    title: "menu.fin.receivables_customers",
    icon: ContactRound,
    module: "fin",
    menu: true,
    section: "section.receivables",
    find: "find.fin.receivables_customers",
    needs: ["fin.ar.view"],
    component: lazy(() => import("@/screens/ledger/receivables").then((m) => ({ default: m.Customers }))),
  },
  {
    path: "/ledger/receivables/customers/:code",
    title: "ar.party",
    icon: ContactRound,
    module: "fin",
    needs: ["fin.ar.view"],
    component: lazy(() => import("@/screens/ledger/receivables").then((m) => ({ default: m.Customer }))),
  },
  {
    path: "/ledger/receivables/aging",
    title: "menu.fin.receivables_aging",
    icon: Hourglass,
    module: "fin",
    menu: true,
    section: "section.receivables",
    find: "find.fin.receivables_aging",
    needs: ["fin.ar.view"],
    component: lazy(() => import("@/screens/ledger/receivables").then((m) => ({ default: m.Aging }))),
  },
  {
    path: "/ledger/payables/bills",
    title: "menu.fin.payables_bills",
    icon: FileInput,
    module: "fin",
    menu: true,
    section: "section.payables",
    find: "find.fin.payables_bills",
    needs: ["fin.ap.view"],
    component: lazy(() => import("@/screens/ledger/payables").then((m) => ({ default: m.Bills }))),
  },
  {
    path: "/ledger/payables/bills/new",
    title: "ap.newDocument",
    icon: FileInput,
    module: "fin",
    find: "find.fin.bill_new",
    needs: ["fin.ap.edit"],
    component: lazy(() => import("@/screens/ledger/payables").then((m) => ({ default: m.NewBill }))),
  },
  {
    path: "/ledger/payables/bills/:id",
    title: "ap.document",
    icon: FileInput,
    module: "fin",
    needs: ["fin.ap.view"],
    component: lazy(() => import("@/screens/ledger/payables").then((m) => ({ default: m.Bill }))),
  },
  {
    path: "/ledger/payables/payments",
    title: "menu.fin.payables_payments",
    icon: Send,
    module: "fin",
    menu: true,
    section: "section.payables",
    find: "find.fin.payables_payments",
    needs: ["fin.ap.view"],
    component: lazy(() => import("@/screens/ledger/payables").then((m) => ({ default: m.Payments }))),
  },
  {
    path: "/ledger/payables/payments/new",
    title: "ap.newSettlement",
    icon: Send,
    module: "fin",
    find: "find.fin.payment_new",
    needs: ["fin.ap.edit"],
    component: lazy(() => import("@/screens/ledger/payables").then((m) => ({ default: m.NewPayment }))),
  },
  {
    path: "/ledger/payables/payments/:id",
    title: "ap.settlement",
    icon: Send,
    module: "fin",
    needs: ["fin.ap.view"],
    component: lazy(() => import("@/screens/ledger/payables").then((m) => ({ default: m.Payment }))),
  },
  {
    path: "/ledger/payables/suppliers",
    title: "menu.fin.payables_suppliers",
    icon: Factory,
    module: "fin",
    menu: true,
    section: "section.payables",
    find: "find.fin.payables_suppliers",
    needs: ["fin.ap.view"],
    component: lazy(() => import("@/screens/ledger/payables").then((m) => ({ default: m.Suppliers }))),
  },
  {
    path: "/ledger/payables/suppliers/:code",
    title: "ap.party",
    icon: Factory,
    module: "fin",
    needs: ["fin.ap.view"],
    component: lazy(() => import("@/screens/ledger/payables").then((m) => ({ default: m.Supplier }))),
  },
  {
    path: "/ledger/payables/aging",
    title: "menu.fin.payables_aging",
    icon: Hourglass,
    module: "fin",
    menu: true,
    section: "section.payables",
    find: "find.fin.payables_aging",
    needs: ["fin.ap.view"],
    component: lazy(() => import("@/screens/ledger/payables").then((m) => ({ default: m.Aging }))),
  },
  {
    path: "/ledger/bank/accounts",
    title: "menu.fin.bank_accounts",
    icon: Vault,
    module: "fin",
    menu: true,
    section: "section.cash_and_bank",
    find: "find.fin.bank_accounts",
    needs: ["fin.bank.view"],
    component: lazy(() => import("@/screens/ledger/bank/accounts")),
  },
  {
    path: "/ledger/bank/accounts/:code",
    title: "bank.account",
    icon: Vault,
    module: "fin",
    needs: ["fin.bank.view"],
    component: lazy(() => import("@/screens/ledger/bank/account")),
  },
  {
    path: "/ledger/bank/entries",
    title: "menu.fin.bank_entries",
    icon: ArrowLeftRight,
    module: "fin",
    menu: true,
    section: "section.cash_and_bank",
    find: "find.fin.bank_entries",
    needs: ["fin.bank.view"],
    component: lazy(() => import("@/screens/ledger/bank/entries")),
  },
  {
    path: "/ledger/bank/entries/new",
    title: "bank.newEntry",
    icon: ArrowLeftRight,
    module: "fin",
    find: "find.fin.bank_entry_new",
    needs: ["fin.bank.edit"],
    component: lazy(() => import("@/screens/ledger/bank/entry-new")),
  },
  {
    path: "/ledger/bank/entries/:id",
    title: "bank.entry",
    icon: ArrowLeftRight,
    module: "fin",
    needs: ["fin.bank.view"],
    component: lazy(() => import("@/screens/ledger/bank/entry")),
  },
  {
    path: "/ledger/bank/reconciliation",
    title: "menu.fin.bank_reconciliation",
    icon: ListChecks,
    module: "fin",
    menu: true,
    section: "section.cash_and_bank",
    find: "find.fin.bank_reconciliation",
    needs: ["fin.bank.view"],
    component: lazy(() => import("@/screens/ledger/bank/reconciliation")),
  },
  {
    path: "/ledger/bank/reconciliation/:code",
    title: "bank.reconcile",
    icon: ListChecks,
    module: "fin",
    needs: ["fin.bank.view"],
    component: lazy(() => import("@/screens/ledger/bank/reconciliation")),
  },
  {
    path: "/ledger/reports/trial-balance",
    title: "menu.fin.reports_trial_balance",
    icon: Scale,
    module: "fin",
    menu: true,
    section: "section.reports_and_budgets",
    find: "find.fin.reports_trial_balance",
    needs: ["fin.reports.view"],
    component: lazy(() =>
      import("@/screens/ledger/reports/statements").then((m) => ({ default: m.TrialBalance })),
    ),
  },
  {
    path: "/ledger/reports/profit-and-loss",
    title: "menu.fin.reports_profit_and_loss",
    icon: TrendingUp,
    module: "fin",
    menu: true,
    section: "section.reports_and_budgets",
    find: "find.fin.reports_profit_and_loss",
    needs: ["fin.reports.view"],
    component: lazy(() =>
      import("@/screens/ledger/reports/statements").then((m) => ({ default: m.ProfitAndLoss })),
    ),
  },
  {
    path: "/ledger/reports/balance-sheet",
    title: "menu.fin.reports_balance_sheet",
    icon: Columns2,
    module: "fin",
    menu: true,
    section: "section.reports_and_budgets",
    find: "find.fin.reports_balance_sheet",
    needs: ["fin.reports.view"],
    component: lazy(() =>
      import("@/screens/ledger/reports/statements").then((m) => ({ default: m.BalanceSheet })),
    ),
  },
  {
    path: "/ledger/budgets",
    title: "menu.fin.budgets",
    icon: Target,
    module: "fin",
    menu: true,
    section: "section.reports_and_budgets",
    find: "find.fin.budgets",
    needs: ["fin.budgets.view"],
    component: lazy(() => import("@/screens/ledger/budgets/budgets")),
  },
  {
    path: "/ledger/budgets/new",
    title: "budget.new",
    icon: Target,
    module: "fin",
    find: "find.fin.budget_new",
    needs: ["fin.budgets.edit"],
    component: lazy(() => import("@/screens/ledger/budgets/budget-new")),
  },
  {
    path: "/ledger/budgets/:code",
    title: "budget.one",
    icon: Target,
    module: "fin",
    needs: ["fin.budgets.view"],
    component: lazy(() => import("@/screens/ledger/budgets/budget")),
  },
  {
    path: "/ledger/year-end",
    title: "menu.fin.year_end",
    icon: CalendarCheck,
    module: "fin",
    menu: true,
    section: "section.reports_and_budgets",
    find: "find.fin.year_end",
    needs: ["fin.periods.close"],
    component: lazy(() => import("@/screens/ledger/reports/year-end")),
  },
  {
    path: "/ledger/setup/tax-codes",
    title: "menu.fin.setup_tax_codes",
    icon: Percent,
    module: "fin",
    menu: true,
    section: "section.set_up",
    find: "find.fin.setup_tax_codes",
    needs: ["fin.setup.edit", "fin.setup.approve"],
    component: lazy(() => import("@/screens/ledger/setup/tax-codes")),
  },
  {
    path: "/ledger/setup/tax-codes/:code",
    title: "tax.one",
    icon: Percent,
    module: "fin",
    needs: ["fin.setup.edit", "fin.setup.approve"],
    component: lazy(() => import("@/screens/ledger/setup/tax-code")),
  },
  {
    path: "/ledger/setup/currencies",
    title: "menu.fin.setup_currencies",
    icon: Coins,
    module: "fin",
    menu: true,
    section: "section.set_up",
    find: "find.fin.setup_currencies",
    needs: ["fin.setup.edit", "fin.setup.approve"],
    component: lazy(() => import("@/screens/ledger/setup/currencies")),
  },
  {
    path: "/ledger/setup/posting-rules",
    title: "menu.fin.setup_posting_rules",
    icon: Workflow,
    module: "fin",
    menu: true,
    section: "section.set_up",
    find: "find.fin.setup_posting_rules",
    needs: ["fin.setup.edit", "fin.setup.approve"],
    component: lazy(() => import("@/screens/ledger/setup/posting-rules")),
  },
  {
    path: "/ledger/setup/posting-rules/new",
    title: "rule.new",
    icon: Workflow,
    module: "fin",
    find: "find.fin.posting_rule_new",
    needs: ["fin.setup.edit"],
    component: lazy(() => import("@/screens/ledger/setup/posting-rule-new")),
  },
  {
    path: "/ledger/setup/posting-rules/:code",
    title: "rule.one",
    icon: Workflow,
    module: "fin",
    needs: ["fin.setup.edit", "fin.setup.approve"],
    component: lazy(() => import("@/screens/ledger/setup/posting-rule")),
  },
  {
    path: "/proc/purchase-orders",
    title: "menu.proc.purchase_orders",
    icon: ShoppingCart,
    module: "proc",
    menu: true,
    find: "find.proc.orders",
    needs: ["proc.orders.view"],
    component: lazy(() => import("@/screens/procurement/orders")),
  },
  {
    path: "/proc/purchase-orders/new",
    title: "po.new",
    icon: ShoppingCart,
    module: "proc",
    find: "find.proc.order_new",
    needs: ["proc.orders.edit"],
    component: lazy(() => import("@/screens/procurement/order-new")),
  },
  {
    path: "/proc/purchase-orders/:id",
    title: "po.one",
    icon: ShoppingCart,
    module: "proc",
    needs: ["proc.orders.view"],
    component: lazy(() => import("@/screens/procurement/order")),
  },
  {
    path: "/proc/purchase-orders/:id/receive",
    title: "grn.forOrder",
    icon: PackageCheck,
    module: "proc",
    needs: ["proc.receipts.edit"],
    component: lazy(() => import("@/screens/procurement/receipt-new")),
  },
  {
    path: "/proc/purchase-orders/:id/invoice",
    title: "pi.forOrder",
    icon: FileInput,
    module: "proc",
    needs: ["proc.invoices.match"],
    component: lazy(() => import("@/screens/procurement/invoice-new")),
  },
  {
    path: "/proc/goods-receipts",
    title: "menu.proc.goods_receipts",
    icon: PackageCheck,
    module: "proc",
    menu: true,
    find: "find.proc.receipts",
    needs: ["proc.orders.view"],
    component: lazy(() => import("@/screens/procurement/receipts")),
  },
  {
    path: "/proc/goods-receipts/new",
    title: "grn.new",
    icon: PackageCheck,
    module: "proc",
    find: "find.proc.receipt_new",
    needs: ["proc.receipts.edit"],
    component: lazy(() => import("@/screens/procurement/receipt-new")),
  },
  {
    path: "/proc/goods-receipts/:id",
    title: "grn.one",
    icon: PackageCheck,
    module: "proc",
    needs: ["proc.orders.view"],
    component: lazy(() => import("@/screens/procurement/receipt")),
  },
  {
    path: "/proc/supplier-invoices",
    title: "menu.proc.supplier_invoices",
    icon: FileInput,
    module: "proc",
    menu: true,
    find: "find.proc.invoices",
    needs: ["proc.orders.view"],
    component: lazy(() => import("@/screens/procurement/invoices")),
  },
  {
    path: "/proc/supplier-invoices/new",
    title: "pi.new",
    icon: FileInput,
    module: "proc",
    find: "find.proc.invoice_new",
    needs: ["proc.invoices.match"],
    component: lazy(() => import("@/screens/procurement/invoice-new")),
  },
  {
    path: "/proc/supplier-invoices/:id",
    title: "pi.one",
    icon: FileInput,
    module: "proc",
    needs: ["proc.orders.view"],
    component: lazy(() => import("@/screens/procurement/invoice")),
  },
  {
    path: "/inv/items",
    title: "menu.inv.items",
    icon: Package,
    module: "inv",
    menu: true,
    find: "find.inv.items",
    needs: ["inv.stock.view"],
    component: lazy(() => import("@/screens/inventory/items")),
  },
  {
    path: "/inv/items/:code",
    title: "item.one",
    icon: Package,
    module: "inv",
    needs: ["inv.stock.view"],
    component: lazy(() => import("@/screens/inventory/item")),
  },
  {
    path: "/inv/warehouses",
    title: "menu.inv.warehouses",
    icon: Warehouse,
    module: "inv",
    menu: true,
    find: "find.inv.warehouses",
    needs: ["inv.stock.view"],
    component: lazy(() => import("@/screens/inventory/warehouses")),
  },
  {
    path: "/inv/stock-documents",
    title: "menu.inv.stock_documents",
    icon: ArrowRightLeft,
    module: "inv",
    menu: true,
    find: "find.inv.documents",
    needs: ["inv.stock.view"],
    component: lazy(() => import("@/screens/inventory/documents")),
  },
  {
    path: "/inv/stock-documents/new/receipt",
    title: "stock.new.Receipt",
    icon: ArrowDownToLine,
    module: "inv",
    find: "find.inv.receipt",
    needs: ["inv.receipts.edit"],
    component: lazy(() =>
      import("@/screens/inventory/document-new").then((m) => ({ default: m.ReceiveStock })),
    ),
  },
  {
    path: "/inv/stock-documents/new/issue",
    title: "stock.new.Issue",
    icon: ArrowUpFromLine,
    module: "inv",
    find: "find.inv.issue",
    needs: ["inv.issues.edit"],
    component: lazy(() =>
      import("@/screens/inventory/document-new").then((m) => ({ default: m.IssueStock })),
    ),
  },
  {
    path: "/inv/stock-documents/new/transfer",
    title: "stock.new.Transfer",
    icon: ArrowRightLeft,
    module: "inv",
    find: "find.inv.transfer",
    needs: ["inv.transfers.edit"],
    component: lazy(() => import("@/screens/inventory/document-new").then((m) => ({ default: m.MoveStock }))),
  },
  {
    path: "/inv/stock-documents/new/count",
    title: "stock.new.Count",
    icon: ClipboardCheck,
    module: "inv",
    find: "find.inv.count",
    needs: ["inv.counts.edit"],
    component: lazy(() =>
      import("@/screens/inventory/document-new").then((m) => ({ default: m.CountStock })),
    ),
  },
  {
    path: "/inv/stock-documents/:id",
    title: "stock.document",
    icon: ArrowRightLeft,
    module: "inv",
    needs: ["inv.stock.view"],
    component: lazy(() => import("@/screens/inventory/document")),
  },
  {
    path: "/inv/balances",
    title: "menu.inv.balances",
    icon: Boxes,
    module: "inv",
    menu: true,
    find: "find.inv.balances",
    needs: ["inv.stock.view"],
    component: lazy(() => import("@/screens/inventory/balances")),
  },
  {
    path: "/inv/reorder",
    title: "menu.inv.reorder",
    icon: BellRing,
    module: "inv",
    menu: true,
    find: "find.inv.reorder",
    needs: ["inv.stock.view"],
    component: lazy(() => import("@/screens/inventory/reorder")),
  },
  {
    path: "/sales/sales-orders",
    title: "menu.sales.sales_orders",
    icon: ClipboardList,
    module: "sales",
    menu: true,
    find: "find.sales.orders",
    needs: ["sales.orders.view"],
    component: lazy(() => import("@/screens/sales/orders")),
  },
  {
    path: "/sales/sales-orders/new",
    title: "so.new",
    icon: ClipboardList,
    module: "sales",
    find: "find.sales.order_new",
    needs: ["sales.orders.edit"],
    component: lazy(() => import("@/screens/sales/order-new")),
  },
  {
    path: "/sales/sales-orders/:id",
    title: "so.one",
    icon: ClipboardList,
    module: "sales",
    needs: ["sales.orders.view"],
    component: lazy(() => import("@/screens/sales/order")),
  },
  {
    path: "/sales/sales-orders/:id/deliver",
    title: "dn.forOrder",
    icon: Truck,
    module: "sales",
    needs: ["sales.deliveries.edit"],
    component: lazy(() => import("@/screens/sales/delivery-new")),
  },
  {
    path: "/sales/sales-orders/:id/invoice",
    title: "si.forOrder",
    icon: FileOutput,
    module: "sales",
    needs: ["sales.invoices.create"],
    component: lazy(() => import("@/screens/sales/invoice-new")),
  },
  {
    path: "/sales/deliveries",
    title: "menu.sales.deliveries",
    icon: Truck,
    module: "sales",
    menu: true,
    find: "find.sales.deliveries",
    needs: ["sales.orders.view"],
    component: lazy(() => import("@/screens/sales/deliveries")),
  },
  {
    path: "/sales/deliveries/new",
    title: "dn.new",
    icon: Truck,
    module: "sales",
    find: "find.sales.delivery_new",
    needs: ["sales.deliveries.edit"],
    component: lazy(() => import("@/screens/sales/delivery-new")),
  },
  {
    path: "/sales/deliveries/:id",
    title: "dn.one",
    icon: Truck,
    module: "sales",
    needs: ["sales.orders.view"],
    component: lazy(() => import("@/screens/sales/delivery")),
  },
  {
    path: "/sales/sales-invoices",
    title: "menu.sales.sales_invoices",
    icon: FileOutput,
    module: "sales",
    menu: true,
    find: "find.sales.invoices",
    needs: ["sales.orders.view"],
    component: lazy(() => import("@/screens/sales/invoices")),
  },
  {
    path: "/sales/sales-invoices/new",
    title: "si.new",
    icon: FileOutput,
    module: "sales",
    find: "find.sales.invoice_new",
    needs: ["sales.invoices.create"],
    component: lazy(() => import("@/screens/sales/invoice-new")),
  },
  {
    path: "/sales/sales-invoices/:id",
    title: "si.one",
    icon: FileOutput,
    module: "sales",
    needs: ["sales.orders.view"],
    component: lazy(() => import("@/screens/sales/invoice")),
  },
  {
    path: "/pos/till",
    title: "menu.pos.till",
    icon: ShoppingBasket,
    module: "pos",
    menu: true,
    find: "find.pos.till",
    needs: ["pos.sales.create"],
    component: lazy(() => import("@/screens/pos/till")),
  },
  {
    path: "/pos/shifts",
    title: "menu.pos.shifts",
    icon: Clock,
    module: "pos",
    menu: true,
    find: "find.pos.shifts",
    needs: ["pos.view"],
    component: lazy(() => import("@/screens/pos/shifts")),
  },
  {
    path: "/pos/shifts/:id",
    title: "shift.one",
    icon: Clock,
    module: "pos",
    needs: ["pos.view"],
    component: lazy(() => import("@/screens/pos/shift")),
  },
  {
    path: "/pos/tills",
    title: "menu.pos.tills",
    icon: Store,
    module: "pos",
    menu: true,
    find: "find.pos.tills",
    needs: ["pos.setup.manage"],
    component: lazy(() => import("@/screens/pos/tills")),
  },
  {
    path: "/pos/payment-methods",
    title: "menu.pos.payment_methods",
    icon: CreditCard,
    module: "pos",
    menu: true,
    find: "find.pos.payment_methods",
    needs: ["pos.setup.manage"],
    component: lazy(() => import("@/screens/pos/payment-methods")),
  },
  {
    path: "/fa/assets",
    title: "menu.fa.assets",
    icon: Building2,
    module: "fa",
    menu: true,
    find: "find.fa.assets",
    needs: ["fa.assets.view"],
    component: lazy(() => import("@/screens/assets/assets")),
  },
  {
    path: "/fa/assets/new",
    title: "asset.new",
    icon: Building2,
    module: "fa",
    needs: ["fa.assets.edit"],
    component: lazy(() => import("@/screens/assets/asset-new")),
  },
  {
    path: "/fa/assets/:id",
    title: "asset.one",
    icon: Building2,
    module: "fa",
    needs: ["fa.assets.view"],
    component: lazy(() => import("@/screens/assets/asset")),
  },
  {
    path: "/fa/depreciation-runs",
    title: "menu.fa.depreciation_runs",
    icon: TrendingDown,
    module: "fa",
    menu: true,
    find: "find.fa.depreciation_runs",
    needs: ["fa.assets.view"],
    component: lazy(() => import("@/screens/assets/depreciation-runs")),
  },
  {
    path: "/fa/depreciation-runs/new",
    title: "asset.run.new",
    icon: TrendingDown,
    module: "fa",
    needs: ["fa.depreciation.run"],
    component: lazy(() => import("@/screens/assets/depreciation-new")),
  },
  {
    path: "/fa/depreciation-runs/:id",
    title: "asset.run.one",
    icon: TrendingDown,
    module: "fa",
    needs: ["fa.assets.view"],
    component: lazy(() => import("@/screens/assets/depreciation-run")),
  },
  {
    path: "/fa/adjustments",
    title: "menu.fa.adjustments",
    icon: Diff,
    module: "fa",
    menu: true,
    find: "find.fa.adjustments",
    needs: ["fa.assets.view"],
    component: lazy(() => import("@/screens/assets/adjustments")),
  },
  {
    path: "/fa/adjustments/:id",
    title: "asset.adjustment",
    icon: Diff,
    module: "fa",
    needs: ["fa.assets.view"],
    component: lazy(() => import("@/screens/assets/adjustment")),
  },
  {
    path: "/fa/disposals",
    title: "menu.fa.disposals",
    icon: PackageX,
    module: "fa",
    menu: true,
    find: "find.fa.disposals",
    needs: ["fa.assets.view"],
    component: lazy(() => import("@/screens/assets/disposals")),
  },
  {
    path: "/fa/disposals/:id",
    title: "asset.disposal",
    icon: PackageX,
    module: "fa",
    needs: ["fa.assets.view"],
    component: lazy(() => import("@/screens/assets/disposal")),
  },
  {
    path: "/fa/categories",
    title: "menu.fa.categories",
    icon: Tags,
    module: "fa",
    menu: true,
    find: "find.fa.categories",
    needs: ["fa.assets.view"],
    component: lazy(() => import("@/screens/assets/categories")),
  },
  {
    path: "/hr/employees",
    title: "menu.hr.employees",
    icon: UsersRound,
    module: "hr",
    menu: true,
    find: "find.hr.employees",
    needs: ["hr.employees.view"],
    component: lazy(() => import("@/screens/hr/employees")),
  },
  {
    path: "/hr/employees/:code",
    title: "hr.employee.one",
    icon: UserRound,
    module: "hr",
    needs: ["hr.employees.view"],
    component: lazy(() => import("@/screens/hr/employee")),
  },
  {
    path: "/hr/payroll-runs",
    title: "menu.hr.payroll_runs",
    icon: Banknote,
    module: "hr",
    menu: true,
    find: "find.hr.payroll_runs",
    needs: ["hr.payroll.view"],
    component: lazy(() => import("@/screens/hr/payroll-runs")),
  },
  {
    path: "/hr/payroll-runs/new",
    title: "pay.run.new",
    icon: Banknote,
    module: "hr",
    needs: ["hr.payroll.run"],
    component: lazy(() => import("@/screens/hr/payroll-new")),
  },
  {
    path: "/hr/payroll-runs/:id",
    title: "pay.run.one",
    icon: Banknote,
    module: "hr",
    needs: ["hr.payroll.view"],
    component: lazy(() => import("@/screens/hr/payroll-run")),
  },
  {
    path: "/hr/payroll-runs/:id/payslips/:code",
    title: "pay.payslip",
    icon: ReceiptText,
    module: "hr",
    needs: ["hr.payroll.view"],
    component: lazy(() => import("@/screens/hr/payslip")),
  },
  {
    path: "/hr/pay-items",
    title: "menu.hr.pay_items",
    icon: Percent,
    module: "hr",
    menu: true,
    find: "find.hr.pay_items",
    needs: ["hr.payroll.view"],
    component: lazy(() => import("@/screens/hr/pay-items")),
  },
  {
    path: "/hr/pay-items/:code",
    title: "pay.item",
    icon: Percent,
    module: "hr",
    needs: ["hr.payroll.view"],
    component: lazy(() => import("@/screens/hr/pay-item")),
  },
  {
    path: "/projects",
    title: "menu.prj.projects",
    icon: BriefcaseBusiness,
    module: "prj",
    menu: true,
    find: "find.prj.projects",
    needs: ["prj.projects.view"],
    component: lazy(() => import("@/screens/projects/projects")),
  },
  {
    path: "/projects/time",
    title: "menu.prj.time",
    icon: Clock,
    module: "prj",
    menu: true,
    find: "find.prj.time",
    needs: ["prj.time.log"],
    component: lazy(() => import("@/screens/projects/time")),
  },
  {
    path: "/projects/approvals",
    title: "menu.prj.approvals",
    icon: ClipboardCheck,
    module: "prj",
    menu: true,
    find: "find.prj.approvals",
    needs: ["prj.time.approve", "prj.projects.manage"],
    component: lazy(() => import("@/screens/projects/approvals")),
  },
  {
    path: "/projects/billing",
    title: "menu.prj.billing",
    icon: ReceiptText,
    module: "prj",
    menu: true,
    find: "find.prj.billing",
    needs: ["prj.billing"],
    component: lazy(() => import("@/screens/projects/billing-list")),
  },
  {
    path: "/projects/billing/:code",
    title: "prj.billing.one",
    icon: ReceiptText,
    module: "prj",
    needs: ["prj.billing"],
    component: lazy(() => import("@/screens/projects/billing-project")),
  },
  {
    path: "/projects/:code",
    title: "prj.project.one",
    icon: BriefcaseBusiness,
    module: "prj",
    needs: ["prj.projects.view"],
    component: lazy(() => import("@/screens/projects/project")),
  },
  {
    path: "/settings/users",
    title: "menu.core.users",
    icon: UsersRound,
    module: "core",
    menu: true,
    find: "find.core.users",
    needs: ["core.users.view"],
    component: lazy(() => import("@/screens/settings/users/users")),
  },
  {
    path: "/settings/users/:id",
    title: "user.one",
    icon: UserRound,
    module: "core",
    needs: ["core.users.view"],
    component: lazy(() => import("@/screens/settings/users/user")),
  },
  {
    path: "/settings/roles",
    title: "menu.core.roles",
    icon: ShieldCheck,
    module: "core",
    menu: true,
    find: "find.core.roles",
    needs: ["core.roles.view"],
    component: lazy(() => import("@/screens/settings/roles/roles")),
  },
  {
    path: "/settings/roles/new",
    title: "role.new",
    icon: ShieldCheck,
    module: "core",
    find: "find.core.role_new",
    needs: ["core.roles.manage"],
    component: lazy(() => import("@/screens/settings/roles/role-new")),
  },
  {
    path: "/settings/roles/:id",
    title: "role.one",
    icon: ShieldCheck,
    module: "core",
    needs: ["core.roles.view"],
    component: lazy(() => import("@/screens/settings/roles/role")),
  },
  {
    path: "/settings/organisation",
    title: "menu.core.organisation",
    icon: Building2,
    module: "core",
    menu: true,
    find: "find.core.organisation",
    needs: ["core.org.view"],
    component: lazy(() => import("@/screens/settings/organisation")),
  },
  {
    path: "/settings/security-events",
    title: "menu.core.security_events",
    icon: History,
    module: "core",
    menu: true,
    find: "find.core.security_events",
    needs: ["core.security.view"],
    component: lazy(() => import("@/screens/settings/security-events")),
  },
  {
    path: "/settings/appearance",
    title: "appearance.title",
    icon: Palette,
    find: "find.appearance",
    component: lazy(() => import("@/screens/settings/appearance")),
  },
  {
    path: "/settings/password",
    title: "password.title",
    icon: KeyRound,
    component: lazy(() => import("@/screens/settings/password")),
  },
];

export const screens = process.env.NODE_ENV === "production" ? built : [...built, ...plannedScreens];

/** The screen at an address, with the values of its ":name" parts; null when there is none. */
export function matchScreen(
  path: string,
  all = screens,
): { screen: Screen; params: Record<string, string> } | null {
  const parts = path.split("/");
  for (const screen of all) {
    const wanted = screen.path.split("/");
    if (wanted.length !== parts.length) continue;
    const params: Record<string, string> = {};
    const fits = wanted.every((w, i) => {
      const part = parts[i] ?? "";
      if (!w.startsWith(":")) return w === part;
      params[w.slice(1)] = part;
      return part !== "";
    });
    if (fits) return { screen, params };
  }
  return null;
}

export const iconOf = (screen: Screen): LucideIcon =>
  screen.icon ?? modules[screen.module ?? ""]?.icon ?? Files;

export interface MenuModule {
  code: string;
  title: MessageId;
  /** Heading above it in a long menu; modules with the same one stand together. */
  group: MessageId;
  icon: LucideIcon;
  sections: { title?: MessageId; screens: Screen[] }[];
}

/** What this user may use here. From the backend; null as a whole when it cannot be reached. */
export interface Access {
  /** The client's modules in menu order -> the only menu entries it sees there, or null for all (Licensing, Menu). */
  modules: ReadonlyMap<string, readonly string[] | null>;
  /** What the user's roles allow. */
  permissions: ReadonlySet<string>;
  /** The client has branches, and users can be limited to some of them. */
  branches: boolean;
}

export const toAccess = (modules: ModuleEntitlement[], permissions: string[], branches = false): Access => ({
  modules: new Map(modules.map((m) => [m.code, m.screens ?? null])),
  permissions: new Set(permissions),
  branches,
});

/**
 * May this user open the screen: the client has the module, shows the entry, and a role allows it. Only so nobody walks
 * into a refusal; the backend checks every call. Screens that are never in the menu (one record, say) follow their module.
 */
export function isOffered(screen: Screen, access: Access | null): boolean {
  if (!screen.module) return true;
  if (!access?.modules.has(screen.module)) return false;
  const only = access.modules.get(screen.module);
  if (only && screen.menu && !only.includes(screen.path)) return false;
  return !screen.needs || screen.needs.some((p) => access.permissions.has(p));
}

/**
 * What the screen search lists. Screens outside the menu, such as "New invoice", are there only when the list they belong to
 * is: a client whose set-up leaves out invoices does not find it.
 */
export function searchable(access: Access | null, all = screens): Screen[] {
  const offered = all.filter((s) => !s.path.includes(":") && isOffered(s, access));
  const paths = new Set(offered.map((s) => s.path));
  return offered.filter((s) => s.menu || !s.module || paths.has(s.path.slice(0, s.path.lastIndexOf("/"))));
}

/** The side menu: the client's modules in its order, each with the screens this user may open, under headings. */
export function menuOf(access: Access | null, all = screens): MenuModule[] {
  return [...(access?.modules ?? [])].flatMap(([code, only]) => {
    const module = modules[code];
    if (!module) return [];
    const offered = all.filter((s) => s.menu && s.module === code && isOffered(s, access));
    if (only) offered.sort((a, b) => only.indexOf(a.path) - only.indexOf(b.path));
    const sections: MenuModule["sections"] = [];
    for (const screen of offered) {
      const section = sections.find((s) => s.title === screen.section);
      if (section) section.screens.push(screen);
      else sections.push({ title: screen.section, screens: [screen] });
    }
    return sections.length > 0 ? [{ code, ...module, sections }] : [];
  });
}

/** With fewer modules than this, headings above them only take room. */
const groupFrom = 7;

/** The modules under their group headings, groups in the order their first module has; one group without heading if few. */
export function groupMenu(menu: MenuModule[]): { title?: MessageId; modules: MenuModule[] }[] {
  if (menu.length < groupFrom) return [{ modules: menu }];
  const titles = [...new Set(menu.map((m) => m.group))];
  return titles.map((title) => ({ title, modules: menu.filter((m) => m.group === title) }));
}
