import type { Content, TableCell, TDocumentDefinitions } from "pdfmake/interfaces";
import { formatDateTime } from "../format";
import { msg } from "../i18n/msg";
import { type Doc, type DocTable, filledFacts, isNumeric, printing } from "./document";
import { cellText } from "./sheet";

/** More rows take the browser too long; Excel and CSV have no such limit. */
export const pdfRowLimit = 3000;
export const fitsPdf = (doc: Doc) => doc.tables.reduce((sum, t) => sum + t.rows.length, 0) <= pdfRowLimit;

const line = "#D1D5DB";
const muted = "#6B7280";

function tableContent(table: DocTable, slip: boolean): Content {
  const { columns } = table;
  const kinds = columns.map((c) => c.kind);
  const align = (i: number) => (isNumeric(kinds[i]) ? ("right" as const) : ("left" as const));
  const cells = (values: DocTable["rows"][number]["cells"], bold = false): TableCell[] =>
    columns.map((_, i) => ({
      text: cellText(values[i], kinds[i]),
      alignment: align(i),
      bold,
      noWrap: kinds[i] !== undefined && kinds[i] !== "text",
    }));
  const texts = kinds.filter((k) => !k || k === "text").length;
  return [
    ...(table.title ? [{ text: table.title, bold: true, margin: [0, 8, 0, 4] } as Content] : []),
    {
      margin: [0, 0, 0, 8],
      table: {
        headerRows: 1,
        dontBreakRows: true,
        // The words share what the numbers and days leave.
        widths: kinds.map((k) => (texts > 0 && (!k || k === "text") ? "*" : "auto")),
        body: [
          columns.map((c, i) => ({ text: c.label, bold: true, alignment: align(i) })),
          ...table.rows.map((r) => cells(r.cells, r.strong)),
          ...(table.total ? [cells(table.total, true)] : []),
        ],
      },
      layout: {
        fillColor: (row) => (row === 0 && !slip ? "#F3F4F6" : null),
        vLineWidth: () => 0,
        hLineWidth: (i, node) =>
          i === 0 || (slip && i > 1 && i < (node.table.body?.length ?? 0))
            ? 0
            : table.total && i === node.table.body.length - 1
              ? 1
              : 0.5,
        hLineColor: () => line,
        paddingLeft: () => (slip ? 1 : 4),
        paddingRight: () => (slip ? 1 : 4),
        paddingTop: () => (slip ? 1.5 : 3),
        paddingBottom: () => (slip ? 1.5 : 3),
      },
    },
  ];
}

/** The logo, the name and how to reach them. */
function letterhead(slip: boolean): Content[] {
  const { name, address, phone, email, website, taxPin, logo } = printing.company;
  const alignment = slip ? ("center" as const) : ("left" as const);
  const lines = [
    address,
    [phone, email, website].filter(Boolean).join(slip ? "\n" : "  |  "),
    taxPin && msg("file.taxPin", { pin: taxPin }),
  ].filter(Boolean);
  return [
    ...(logo
      ? [{ image: logo, fit: slip ? [130, 50] : [180, 60], alignment, margin: [0, 0, 0, 6] } as Content]
      : []),
    { text: name ?? "", bold: true, fontSize: slip ? 11 : 13, alignment },
    ...(lines.length
      ? [
          {
            text: lines.join("\n"),
            alignment,
            color: slip ? undefined : muted,
            margin: [0, 2, 0, 0],
          } as Content,
        ]
      : []),
  ];
}

export function pdfDefinition(doc: Doc, now = new Date().toISOString()): TDocumentDefinitions {
  const slip = doc.slip ?? false;
  const widest = Math.max(0, ...doc.tables.map((t) => t.columns.length));
  const facts = filledFacts(doc).map(({ label, value }) => ({
    text: [{ text: `${label}  `, color: muted }, { text: cellText(value, "date") }],
    margin: [0, 0, 8, 3] as [number, number, number, number],
  }));
  const half = Math.ceil(facts.length / 2);
  const notes = (doc.notes ?? []).filter((n): n is string => Boolean(n));
  const heading: Content[] = slip
    ? [
        ...letterhead(true),
        {
          text: [doc.title, doc.number].filter(Boolean).join(" "),
          bold: true,
          alignment: "center",
          margin: [0, 6, 0, 6],
        },
        { stack: facts },
      ]
    : [
        {
          columns: [
            { stack: letterhead(false) },
            {
              width: "auto",
              alignment: "right",
              stack: [
                { text: doc.title, bold: true, fontSize: 15 },
                ...(doc.number ? [{ text: doc.number, color: muted, fontSize: 11 }] : []),
              ],
            },
          ],
          columnGap: 16,
          margin: [0, 0, 0, 10],
        },
        ...(facts.length
          ? [
              {
                columns: [{ stack: facts.slice(0, half) }, { stack: facts.slice(half) }],
                margin: [0, 0, 0, 8],
              } as Content,
            ]
          : []),
      ];
  return {
    pageSize: slip ? { width: 226, height: "auto" } : "A4", // 80 mm paper roll
    pageOrientation: !slip && widest > 7 ? "landscape" : "portrait",
    pageMargins: slip ? [12, 12, 12, 12] : [36, 36, 36, 44],
    info: {
      title: [doc.title, doc.number].filter(Boolean).join(" "),
      author: printing.company.name || "ZEN36",
    },
    defaultStyle: { fontSize: slip || widest > 9 ? 8 : 9, color: "#111827" },
    ...(doc.mark && !slip ? { watermark: { text: doc.mark, opacity: 0.12, bold: true } } : {}),
    content: [
      ...heading,
      ...(doc.mark
        ? [{ text: doc.mark, bold: true, color: "#B91C1C", margin: [0, 0, 0, 8] } as Content]
        : []),
      ...doc.tables.map((t) => tableContent(t, slip)),
      ...(doc.sums?.length
        ? [
            {
              unbreakable: true,
              columns: [
                { text: "", width: "*" },
                {
                  width: slip ? "*" : "auto",
                  layout: "noBorders",
                  table: {
                    widths: slip ? ["*", "auto"] : [130, "auto"],
                    body: doc.sums.map((s) => [
                      { text: s.label, bold: s.strong, fontSize: s.strong ? 11 : undefined },
                      {
                        text: cellText(s.value, "money"),
                        bold: s.strong,
                        fontSize: s.strong ? 11 : undefined,
                        alignment: "right",
                      },
                    ]),
                  },
                },
              ].slice(slip ? 1 : 0),
            } as Content,
          ]
        : []),
      ...(doc.toPay && printing.company.paymentDetails
        ? [
            {
              unbreakable: true,
              margin: [0, 12, 0, 0],
              stack: [
                { text: msg("file.howToPay"), bold: true, margin: [0, 0, 0, 2] },
                { text: printing.company.paymentDetails },
              ],
            } as Content,
          ]
        : []),
      ...notes.map((n) => ({ text: n, color: muted, margin: [0, 8, 0, 0] }) as Content),
      ...(doc.sign?.length
        ? [
            {
              unbreakable: true,
              margin: [0, 40, 0, 0],
              columnGap: 24,
              columns: doc.sign.map((who) => ({
                stack: [
                  {
                    canvas: [
                      { type: "line", x1: 0, y1: 0, x2: 150, y2: 0, lineWidth: 0.5, lineColor: muted },
                    ],
                  },
                  { text: who, color: muted, margin: [0, 3, 0, 0] },
                ],
              })),
            } as Content,
          ]
        : []),
    ],
    ...(slip
      ? {}
      : {
          footer: (page, pages) => ({
            margin: [36, 12, 36, 0],
            fontSize: 7.5,
            color: muted,
            columns: [
              { text: msg("file.printed", { at: formatDateTime(now), user: printing.user }) },
              { text: msg("file.page", { page, pages }), alignment: "right", width: "auto" },
            ],
          }),
        }),
  };
}

export async function toPdf(doc: Doc): Promise<Blob> {
  // Big, so only fetched when someone opens a preview.
  const [{ default: pdfMake }, { default: fonts }] = await Promise.all([
    import("pdfmake/build/pdfmake"),
    import("pdfmake/build/vfs_fonts"),
  ]);
  pdfMake.addVirtualFileSystem(fonts);
  return pdfMake.createPdf(pdfDefinition(doc)).getBlob();
}
