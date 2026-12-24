import { lazy } from "react";
import type { Screen } from "./screens";

/**
 * Screens the backend is ready for but nobody has built yet, so the menu can be judged at full size. Shown in development
 * only. Building one: write it in src/screens, list it in screens.ts and delete its line here.
 */
const planned: [
  path: string,
  title: Screen["title"],
  module: string,
  /** Permissions, any one of them; "" when signing in is enough. */
  needs: string,
  section?: Screen["section"],
][] = [
  ["/fa/assets", "menu.fa.assets", "fa", "fa.assets.view"],
  ["/fa/depreciation-runs", "menu.fa.depreciation_runs", "fa", "fa.assets.view"],
  ["/fa/disposals", "menu.fa.disposals", "fa", "fa.assets.view"],
  ["/fa/adjustments", "menu.fa.adjustments", "fa", "fa.assets.view"],
  ["/hr/employees", "menu.hr.employees", "hr", "hr.employees.view"],
  ["/hr/pay-items", "menu.hr.pay_items", "hr", "hr.pay_items.edit hr.payroll.view"],
  ["/hr/payroll-runs", "menu.hr.payroll_runs", "hr", "hr.payroll.view"],
  ["/projects", "menu.prj.projects", "prj", "prj.projects.view"],
  ["/projects/time", "menu.prj.time", "prj", "prj.time.log"],
  ["/projects/approvals", "menu.prj.approvals", "prj", "prj.time.approve"],
  ["/projects/billing", "menu.prj.billing", "prj", "prj.billing"],
  ["/crm/accounts", "menu.crm.accounts", "crm", "crm.accounts.view"],
  ["/crm/leads", "menu.crm.leads", "crm", "crm.leads.manage"],
  ["/crm/opportunities", "menu.crm.opportunities", "crm", "crm.opportunities.manage"],
  ["/crm/pipeline", "menu.crm.pipeline", "crm", "crm.opportunities.manage"],
  ["/crm/activities", "menu.crm.activities", "crm", "crm.activities.manage"],
  ["/crm/tickets", "menu.crm.tickets", "crm", "crm.tickets.manage"],
  ["/pos/till", "menu.pos.till", "pos", "pos.sales.create"],
  ["/pos/shifts", "menu.pos.shifts", "pos", "pos.view"],
  ["/pos/tills", "menu.pos.tills", "pos", "pos.setup.manage"],
  ["/pos/payment-methods", "menu.pos.payment_methods", "pos", "pos.setup.manage"],
  ["/school/setup", "menu.edu.setup", "edu", "edu.setup.manage", "section.set_up"],
  ["/school/students", "menu.edu.students", "edu", "edu.students.view", "section.learning"],
  ["/school/fees", "menu.edu.fees", "edu", "edu.fees.manage edu.fees.bill", "section.money_and_care"],
  ["/school/exams", "menu.edu.exams", "edu", "edu.exams.manage edu.marks.enter", "section.learning"],
  ["/school/results", "menu.edu.results", "edu", "edu.results.view", "section.learning"],
  ["/school/duty", "menu.edu.duty", "edu", "edu.duty.manage", "section.money_and_care"],
  ["/school/boarding", "menu.edu.boarding", "edu", "edu.boarding.manage", "section.money_and_care"],
  [
    "/school/timetable",
    "menu.edu.timetable",
    "edu",
    "edu.timetable.manage edu.students.view",
    "section.learning",
  ],
  ["/hospital/patients", "menu.hms.patients", "hms", "hms.patients.view", "section.patients"],
  ["/hospital/appointments", "menu.hms.appointments", "hms", "hms.appointments", "section.patients"],
  ["/hospital/queue", "menu.hms.queue", "hms", "hms.triage hms.clinical", "section.patients"],
  ["/hospital/lab", "menu.hms.lab", "hms", "hms.lab hms.clinical", "section.services"],
  ["/hospital/pharmacy", "menu.hms.pharmacy", "hms", "hms.pharmacy", "section.services"],
  ["/hospital/wards", "menu.hms.wards", "hms", "hms.wards", "section.patients"],
  ["/hospital/billing", "menu.hms.billing", "hms", "hms.billing", "section.services"],
  ["/hospital/setup", "menu.hms.setup", "hms", "hms.setup.manage", "section.set_up"],
  ["/banking/access", "menu.bnk.access", "bnk", "bnk.access.view"],
  ["/banking/approvals", "menu.bnk.approvals", "bnk", "bnk.access.approve"],
  ["/banking/gl", "menu.bnk.gl", "bnk", "bnk.gl.import bnk.gl.post"],
  ["/banking/maps", "menu.bnk.maps", "bnk", "bnk.setup.manage"],
  ["/tax/calendar", "menu.tax.calendar", "tax", "tax.view"],
  ["/tax/returns", "menu.tax.returns", "tax", "tax.view"],
  ["/tax/certificates", "menu.tax.certificates", "tax", "tax.view"],
  ["/tax/etims", "menu.tax.etims", "tax", "tax.view"],
  ["/legal/contracts", "menu.legal.contracts", "legal", "legal.contracts.view"],
  ["/legal/cases", "menu.legal.cases", "legal", "legal.cases.view"],
  ["/legal/obligations", "menu.legal.obligations", "legal", "legal.obligations.manage legal.contracts.view"],
  ["/legal/reminders", "menu.legal.reminders", "legal", "legal.contracts.view"],
  ["/edms/documents", "menu.edms.documents", "edms", "edms.documents.view"],
  ["/reports", "menu.rpt.reports", "rpt", ""],
  ["/reports/runs", "menu.rpt.runs", "rpt", ""],
  ["/reports/schedules", "menu.rpt.schedules", "rpt", "rpt.schedules.manage"],
  ["/settings", "menu.core.settings", "core", "core.settings.view"],
];

const component = lazy(() => import("@/screens/planned"));

export const plannedScreens: Screen[] = planned.map(([path, title, module, needs, section]) => ({
  path,
  title,
  module,
  section,
  needs: needs ? needs.split(" ") : undefined,
  menu: true,
  planned: true,
  component,
}));
