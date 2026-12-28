"use client";

import { useQuery } from "@tanstack/react-query";
import { Mail as MailIcon } from "lucide-react";
import { useState } from "react";
import { toProblem } from "@/lib/api/problem";
import { mailApi } from "@/lib/api/settings/mail";
import { type Doc, fileNameOf, printing } from "@/lib/documents/document";
import { loadLetterhead } from "@/lib/documents/letterhead";
import { toPdf } from "@/lib/documents/pdf";
import { formatDateTime } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { ActionDialog } from "../action-dialog";
import { Alert, Button, Field, Input, Textarea, toast } from "../ui";
import { useCan } from "../workspace/workspace";

interface Made {
  doc: Doc;
  to: string;
  setup: Awaited<ReturnType<typeof mailApi.setup>>;
}

/**
 * "Email": sends a document as a PDF. Like PreviewButton, `of` is asked when it is pressed. A paper with a mark across it (not
 * approved, rejected, cancelled) is for nobody outside, so there is no button for it.
 */
export function EmailButton({
  of,
  to,
  name,
  mark,
}: {
  of: () => Doc | Promise<Doc>;
  /** The address on record, when there is one. */
  to: () => Promise<string | null | undefined>;
  /** Whom to greet. */
  name?: string;
  /** What is printed across the paper; see markOf. */
  mark: string | null;
}) {
  const maySend = useCan("core.mail.send");
  const [made, setMade] = useState<Made | null>(null);
  const [busy, setBusy] = useState(false);
  if (!maySend || mark) return null;
  const make = async () => {
    setBusy(true);
    try {
      const [doc, address, setup] = await Promise.all([of(), to(), mailApi.setup(), loadLetterhead()]);
      setMade({ doc, to: address ?? "", setup });
    } catch (error) {
      const { detail, title } = toProblem(error);
      toast.error(detail ?? title ?? "");
    } finally {
      setBusy(false);
    }
  };
  return (
    <>
      <Button variant="secondary" className="print:hidden" loading={busy} onClick={make}>
        <MailIcon aria-hidden />
        {msg("mail.email")}
      </Button>
      {made && <EmailDialog {...made} name={name} onClose={() => setMade(null)} />}
    </>
  );
}

function EmailDialog({ doc, to, setup, name, onClose }: Made & { name?: string; onClose: () => void }) {
  const reference = doc.number ?? doc.fileName ?? doc.title;
  const what = [doc.title, doc.number].filter(Boolean).join(" ");
  const company = printing.company.name ?? "";
  const [form, setForm] = useState({
    to,
    subject: company ? msg("mail.subjectFrom", { what, company }) : what,
    body: [
      name ? msg("mail.dear", { name }) : msg("mail.hello"),
      msg("mail.attachedText", { what }),
      [msg("mail.regards"), company].filter(Boolean).join("\n"),
    ].join("\n\n"),
  });
  const set = (change: Partial<typeof form>) => setForm((f) => ({ ...f, ...change }));
  const { data: before = [] } = useQuery({
    queryKey: ["iam", "mail", { reference }],
    queryFn: () => mailApi.list({ reference }),
    staleTime: 0,
  });
  const last = before[0];
  const fileName = `${fileNameOf(doc)}.pdf`;
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("mail.title", { what })}
      description={msg("mail.attached", { file: fileName })}
      submitLabel={msg("mail.send")}
      disabled={!setup.ready}
      action={async () =>
        mailApi.send({
          ...form,
          reference,
          file: new File([await toPdf(doc)], fileName, { type: "application/pdf" }),
        })
      }
      refresh={[["iam", "mail"]]}
      onDone={(sent) => toast.success(msg("mail.queued", { to: sent.to }))}
    >
      {!setup.ready && <Alert tone="danger">{msg("mail.notSetUp")}</Alert>}
      {setup.toFolder && <Alert>{msg("mail.testMode")}</Alert>}
      {setup.onlyTo && <Alert>{msg("mail.onlyTo", { to: setup.onlyTo })}</Alert>}
      {last && (
        <Alert>
          {msg(`mail.before.${last.status}`, {
            to: last.to,
            at: formatDateTime(last.sentAt ?? last.createdAt),
          })}
        </Alert>
      )}
      <Field label={msg("mail.to")} required hint={msg("mail.toHint")}>
        <Input value={form.to} maxLength={1000} onChange={(e) => set({ to: e.target.value })} />
      </Field>
      <Field label={msg("mail.subject")} required>
        <Input value={form.subject} maxLength={200} onChange={(e) => set({ subject: e.target.value })} />
      </Field>
      <Field label={msg("mail.body")} required hint={msg("mail.replyHint")}>
        <Textarea
          rows={8}
          maxLength={5000}
          value={form.body}
          onChange={(e) => set({ body: e.target.value })}
        />
      </Field>
    </ActionDialog>
  );
}
