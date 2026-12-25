import { Badge } from "@/components/ui";
import type { StoredDocument } from "@/lib/api/edms/documents";
import { formatDate, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

export const isKept = (d: StoredDocument) => Boolean(d.retainUntil && d.retainUntil >= today());

/** What keeps a document from being archived, or that it is. */
export function DocumentBadges({ document: d }: { document: StoredDocument }) {
  return (
    <span className="flex flex-wrap gap-1">
      {d.archivedAt && <Badge>{msg("edms.archived")}</Badge>}
      {d.legalHold && <Badge tone="danger">{msg("edms.held")}</Badge>}
      {!d.archivedAt && isKept(d) && d.retainUntil && (
        <Badge tone="warning">{msg("edms.keptUntil", { date: formatDate(d.retainUntil) })}</Badge>
      )}
    </span>
  );
}

/** The pages of records that documents are attached to, by record type. Add a line when a module gets attachments. */
export const recordPages = {
  "legal.contract": { path: "/legal/contracts", text: "legal.contract.one" },
  "legal.case": { path: "/legal/cases", text: "legal.case.one" },
  "edu.student": { path: "/school/students", text: "school.student" },
  "hms.patient": { path: "/hospital/patients", text: "hospital.patient" },
  "legal.obligation": { path: "/legal/obligations", text: "legal.obligation.one" },
} as const;
