"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect } from "react";
import { ApprovalActions, approvalFacts } from "@/components/approval-actions";
import { CorrectButton } from "@/components/documents/correct";
import { EmailButton } from "@/components/documents/email";
import { PreviewButton } from "@/components/documents/preview";
import { CreditActions, CreditUses } from "@/components/ledger/credits";
import { Totals } from "@/components/ledger/document-lines";
import { JournalLink } from "@/components/ledger/links";
import { PartyLink, type Side, useParties } from "@/components/ledger/trade";
import { QueryState } from "@/components/query-state";
import { Card, CardBody, Facts, PageHeader, StatusBadge, TextLink } from "@/components/ui";
import { ScreenLink, useScreenTab } from "@/components/workspace/workspace";
import type { TradeNote } from "@/lib/api/ledger/trade";
import { markOf } from "@/lib/documents/approval";
import { formatDate, formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { LinesTable } from "./lines-table";
import { notePaper } from "./papers";

export function NoteScreen({ side }: { side: Side }) {
  const id = useScreenTab().params.id ?? "";
  const note = useQuery({
    queryKey: ["ledger", side.key, "note", id],
    queryFn: () => side.api.note(id),
  });
  return <QueryState query={note}>{(n) => <NotePage side={side} note={n} />}</QueryState>;
}

function NotePage({ side, note }: { side: Side; note: TradeNote }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(note.number), [setTitle, note.number]);
  const { data: parties = [] } = useParties(side);
  const party = parties.find((p) => p.code === note.partyCode);
  return (
    <>
      <PageHeader
        title={
          <span className="flex items-center gap-3">
            {note.number}
            <StatusBadge status={note.status} />
          </span>
        }
        description={note.description}
        actions={
          <>
            <PreviewButton of={() => notePaper(side, note, party)} />
            <EmailButton
              of={() => notePaper(side, note, party)}
              to={async () => party?.email}
              name={party?.name}
              mark={markOf(note)}
            />
            {/* Made by a return: it is corrected there, by another return. */}
            {!note.sourceModule && (
              <CorrectButton
                record={note}
                permission={`fin.${side.key}.edit`}
                path={`${side.paths.notes}/${note.id}`}
              />
            )}
            <CreditActions side={side} credit={{ ...note, kind: "Note" }} />
            <ApprovalActions
              name={note.number}
              record={note}
              permission={`fin.${side.key}.approve`}
              effect={msg(`${side.key}.approveNoteEffect`)}
              approve={(remarks) => side.api.decideNote(note, "approve", remarks)}
              reject={(remarks) => side.api.decideNote(note, "reject", remarks)}
              refresh={[["ledger"]]}
            />
          </>
        }
      />
      <div className="space-y-6">
        <Card>
          <CardBody>
            <Facts
              items={[
                {
                  label: msg(`${side.key}.party`),
                  value: <PartyLink side={side} code={note.partyCode} />,
                },
                {
                  label: msg(`${side.key}.forDocument`),
                  value: note.documentId && (
                    <TextLink asChild>
                      <ScreenLink href={`${side.paths.documents}/${note.documentId}`}>
                        {note.documentNumber}
                      </ScreenLink>
                    </TextLink>
                  ),
                },
                { label: msg("ap.partyNoteNumber"), value: note.partyNumber },
                { label: msg("ledger.journal.date"), value: formatDate(note.date) },
                { label: msg("ledger.journal.reference"), value: note.reference },
                {
                  label: msg("credit.left"),
                  value: note.journalId && `${formatMoney(note.available)} ${note.currencyCode}`,
                },
                {
                  label: msg("doc.rate"),
                  value: note.exchangeRate === 1 ? null : note.exchangeRate,
                },
                {
                  label: msg("ledger.journal.one"),
                  value: note.journalId && <JournalLink id={note.journalId} />,
                },
                ...approvalFacts(note),
              ]}
            />
          </CardBody>
        </Card>
        <LinesTable lines={note.lines} />
        <div className="flex justify-end px-4">
          <Totals
            net={note.netTotal}
            tax={note.taxTotal}
            gross={note.grossTotal}
            currency={note.currencyCode}
          />
        </div>
        <CreditUses side={side} recordId={note.id} />
      </div>
    </>
  );
}
