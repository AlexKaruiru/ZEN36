"""Makes Word and PDF files from the guides in docs/ (front matter, then Markdown).

    python tools/docs/build_docs.py                          every guide
    python tools/docs/build_docs.py docs/USER_GUIDE.md        only these

Files go to docs/out/ (not in git). Needs: pip install python-docx reportlab
The front matter has title, subtitle, prepared_for, classification, version, date and output_name. Colour: --colour 1D4ED8
"""
import argparse
import html
import re
import sys
from pathlib import Path

from docx import Document
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from docx.shared import Mm, Pt, RGBColor
from reportlab.lib import colors
from reportlab.lib.pagesizes import A4
from reportlab.lib.styles import ParagraphStyle
from reportlab.lib.units import mm
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.platypus import KeepTogether, PageBreak, Paragraph, Preformatted, SimpleDocTemplate, Spacer, Table, TableStyle

ROOT = Path(__file__).resolve().parents[2]
SPAN = re.compile(r"\*\*(.+?)\*\*|`([^`]+)`|\[([^\]]+)\]\(([^)]+)\)|(?<!\*)\*([^*\n]+)\*(?!\*)")
SPLIT = re.compile(r"(?<!\\)\|")


def spans(text):
    """(text, style, link); style is '', 'b', 'c' or 'i'."""
    out, at = [], 0
    for m in SPAN.finditer(text):
        if m.start() > at:
            out.append((text[at:m.start()], "", None))
        if m.group(1) is not None:
            out += [(t, "b" if not s else s, link) for t, s, link in spans(m.group(1))]
        elif m.group(2) is not None:
            out.append((m.group(2), "c", None))
        elif m.group(3) is not None:
            out.append((m.group(3).strip("`"), "", m.group(4) if m.group(4).startswith("http") else None))
        else:
            out.append((m.group(5), "i", None))
        at = m.end()
    if at < len(text):
        out.append((text[at:], "", None))
    return out


def parse(text):
    lines, meta, blocks, i = text.replace("\r\n", "\n").split("\n"), {}, [], 0
    if lines[0] == "---":
        i = 1
        while lines[i] != "---":
            key, _, value = lines[i].partition(":")
            meta[key.strip()] = value.strip()
            i += 1
        i += 1
    while i < len(lines):
        line = lines[i]
        if line.startswith("```"):
            end = next(j for j in range(i + 1, len(lines)) if lines[j].startswith("```"))
            blocks.append(("code", "\n".join(lines[i + 1:end])))
            i = end + 1
        elif line.startswith("|") and i + 1 < len(lines) and re.match(r"^\|[\s:|-]+\|$", lines[i + 1]):
            rows = []
            while i < len(lines) and lines[i].startswith("|"):
                rows.append([c.strip().replace("\\|", "|") for c in SPLIT.split(lines[i].strip())[1:-1]])
                i += 1
            blocks.append(("table", [rows[0]] + rows[2:]))
        elif m := re.match(r"^(#{1,3}) (.*)", line):
            blocks.append((f"h{len(m.group(1))}", m.group(2)))
            i += 1
        elif m := re.match(r"^(?:- (\[ \] )?|(\d+)\. )(.*)", line):
            blocks.append(("item", (f"{m.group(2)}." if m.group(2) else "\u2022", m.group(3))))
            i += 1
        elif line.startswith(">"):
            blocks.append(("note", line[1:].strip()))
            i += 1
        elif line.strip():
            text = [line.strip()]
            i += 1
            while i < len(lines) and lines[i].strip() and not re.match(r"^(#|\||>|- |\d+\. |```)", lines[i]):
                text.append(lines[i].strip())
                i += 1
            blocks.append(("para", " ".join(text)))
        else:
            i += 1
    return meta, blocks


def widths(rows, total):
    """Column widths by how much text they hold; no column under a tenth."""
    n = len(rows[0])
    cells = [["".join(t for t, _, _ in spans(r[c])) if c < len(r) else "" for r in rows] for c in range(n)]
    need = [max(max(len(w) for t in col for w in (t + " x").split()) * 1.3, min(60, sum(map(len, col)) / len(col))) + 4 for col in cells]
    share = [max(x / sum(need), 0.08) for x in need]
    return [total * s / sum(share) for s in share]


# ---- Word

def shade(cell, colour):
    el = OxmlElement("w:shd")
    for k, v in (("val", "clear"), ("color", "auto"), ("fill", colour)):
        el.set(qn(f"w:{k}"), v)
    cell._tc.get_or_add_tcPr().append(el)


def field(par, code):
    for kind, text in (("begin", None), (None, code), ("end", None)):
        run = par.add_run()._r
        el = OxmlElement("w:fldChar" if kind else "w:instrText")
        if kind:
            el.set(qn("w:fldCharType"), kind)
        else:
            el.text = text
        run.append(el)


def write(par, text, colour=None, bold=False):
    for t, style, link in spans(text):
        run = par.add_run(t)
        run.bold = bold or style == "b"
        run.italic = style == "i"
        if style == "c":
            run.font.name, run.font.size = "Consolas", Pt(9)
        if link:
            run.font.underline = True
        if colour:
            run.font.color.rgb = RGBColor.from_string(colour)


def word(meta, blocks, path, colour):
    d = Document()
    s = d.sections[0]
    s.page_width, s.page_height = Mm(210), Mm(297)
    s.left_margin = s.right_margin = s.top_margin = s.bottom_margin = Mm(22)
    base = d.styles["Normal"]
    base.font.name, base.font.size = "Calibri", Pt(10.5)
    base.paragraph_format.space_after = Pt(6)
    for level, size in ((1, 17), (2, 13), (3, 11)):
        h = d.styles[f"Heading {level}"]
        h.font.name, h.font.size, h.font.color.rgb = "Calibri", Pt(size), RGBColor.from_string(colour)
        h.element.rPr.rFonts.set(qn("w:asciiTheme"), "minorHAnsi")
    d.core_properties.title, d.core_properties.author = meta.get("title", ""), "ZEN36"
    d.add_paragraph().paragraph_format.space_after = Pt(150)
    p = d.add_paragraph()
    write(p, meta.get("title", path.stem), colour, True)
    p.runs[0].font.size = Pt(30)
    p = d.add_paragraph()
    write(p, meta.get("subtitle", ""), "475569")
    for r in p.runs:
        r.font.size = Pt(15)
    d.add_paragraph().paragraph_format.space_after = Pt(60)
    for name, key in (("For", "prepared_for"), ("Classification", "classification"), ("Version", "version"), ("Date", "date")):
        if meta.get(key):
            write(d.add_paragraph(), f"**{name}:** {meta[key]}")
    d.add_page_break()
    foot = s.footer.paragraphs[0]
    foot.alignment = WD_ALIGN_PARAGRAPH.CENTER
    foot.add_run(f"{meta.get('title', '')}  |  ")
    field(foot, "PAGE")
    for kind, value in blocks:
        if kind[0] == "h":
            d.add_heading("".join(t for t, _, _ in spans(value)), int(kind[1]))
        elif kind == "item":
            p = d.add_paragraph()
            p.paragraph_format.left_indent, p.paragraph_format.first_line_indent = Mm(8), Mm(-6)
            p.paragraph_format.space_after = Pt(3)
            p.paragraph_format.tab_stops.add_tab_stop(Mm(8))
            p.add_run(value[0] + "\t")
            write(p, value[1])
        elif kind == "note":
            t = d.add_table(1, 1)
            shade(t.cell(0, 0), "EEF2F7")
            write(t.cell(0, 0).paragraphs[0], value)
            d.add_paragraph().paragraph_format.space_after = Pt(2)
        elif kind == "code":
            t = d.add_table(1, 1)
            shade(t.cell(0, 0), "F3F4F6")
            run = t.cell(0, 0).paragraphs[0].add_run(value)
            run.font.name, run.font.size = "Consolas", Pt(8.5)
            d.add_paragraph().paragraph_format.space_after = Pt(2)
        elif kind == "table":
            t = d.add_table(0, len(value[0]))
            t.style, t.autofit = "Table Grid", False
            for n, row in enumerate(value):
                tr = t.add_row()
                for c, (cell, w) in enumerate(zip(tr.cells, widths(value, 166))):
                    cell.width = Mm(w)
                    cell.paragraphs[0].paragraph_format.space_after = Pt(1)
                    write(cell.paragraphs[0], row[c] if c < len(row) else "", "FFFFFF" if n == 0 else None, n == 0)
                    for r in cell.paragraphs[0].runs:
                        r.font.size = Pt(9)
                    if n == 0:
                        shade(cell, colour)
                if n == 0:
                    head = OxmlElement("w:tblHeader")
                    tr._tr.get_or_add_trPr().append(head)
            d.add_paragraph().paragraph_format.space_after = Pt(2)
        else:
            write(d.add_paragraph(), value)
    d.save(path)


# ---- PDF

FONT, BOLD, ITALIC, MONO = "Helvetica", "Helvetica-Bold", "Helvetica-Oblique", "Courier"
for name, file in (("Body", "calibri.ttf"), ("BodyB", "calibrib.ttf"), ("BodyI", "calibrii.ttf"), ("Mono", "consola.ttf")):
    f = Path("C:/Windows/Fonts") / file
    if not f.exists():
        break
    pdfmetrics.registerFont(TTFont(name, str(f)))
else:
    FONT, BOLD, ITALIC, MONO = "Body", "BodyB", "BodyI", "Mono"


def markup(text, white=False):
    out = ""
    for t, style, link in spans(text):
        t = html.escape(t)
        if style:
            t = f'<font name="{dict(b=BOLD, i=ITALIC, c=MONO)[style]}">{t}</font>'
        out += f'<a href="{html.escape(link)}" color="#1D4ED8">{t}</a>' if link else t
    return f'<font color="white" name="{BOLD}">{out}</font>' if white else out


def pdf(meta, blocks, path, colour):
    ink = colors.HexColor("#" + colour)
    body = ParagraphStyle("b", fontName=FONT, fontSize=10, leading=14, spaceAfter=6)
    cell = ParagraphStyle("c", parent=body, fontSize=8.6, leading=11, spaceAfter=0)
    item = ParagraphStyle("i", parent=body, leftIndent=16, bulletIndent=2, spaceAfter=3)
    heads = {f"h{n}": ParagraphStyle(f"h{n}", fontName=BOLD, fontSize=size, leading=size + 4, textColor=ink, spaceBefore=10, spaceAfter=5, keepWithNext=1) for n, size in ((1, 17), (2, 13), (3, 11))}
    title = meta.get("title", path.stem)
    story = [Spacer(1, 70 * mm), Paragraph(markup(title), ParagraphStyle("t", fontName=BOLD, fontSize=30, leading=36, textColor=ink)), Spacer(1, 4 * mm),
             Paragraph(markup(meta.get("subtitle", "")), ParagraphStyle("s", fontName=FONT, fontSize=15, leading=20, textColor=colors.HexColor("#475569"))), Spacer(1, 25 * mm)]
    for name, key in (("For", "prepared_for"), ("Classification", "classification"), ("Version", "version"), ("Date", "date")):
        if meta.get(key):
            story.append(Paragraph(markup(f"**{name}:** {meta[key]}"), body))
    story.append(PageBreak())

    def boxed(flow, fill, bar=None):
        style = [("BACKGROUND", (0, 0), (-1, -1), colors.HexColor(fill)), ("LEFTPADDING", (0, 0), (-1, -1), 8), ("TOPPADDING", (0, 0), (-1, -1), 6), ("BOTTOMPADDING", (0, 0), (-1, -1), 6)]
        return Table([[flow]], colWidths=[170 * mm], style=TableStyle(style + ([("LINEBEFORE", (0, 0), (0, -1), 3, bar)] if bar else [])), spaceAfter=8)
    for kind, value in blocks:
        if kind in heads:
            story.append(Paragraph(markup(value), heads[kind]))
        elif kind == "item":
            story.append(Paragraph(markup(value[1]), item, bulletText=value[0]))
        elif kind == "note":
            story.append(KeepTogether(boxed(Paragraph(markup(value), cell), "#EEF2F7", ink)))
        elif kind == "code":
            story.append(boxed(Preformatted(value, ParagraphStyle("m", fontName=MONO, fontSize=7.8, leading=10), maxLineLength=105, newLineChars=""), "#F3F4F6"))
        elif kind == "table":
            rows = [[Paragraph(markup(c, n == 0), cell) for c in (r + [""] * len(value[0]))[:len(value[0])]] for n, r in enumerate(value)]
            story.append(Table(rows, colWidths=[w * mm for w in widths(value, 170)], repeatRows=1, spaceAfter=8, style=TableStyle([
                ("BACKGROUND", (0, 0), (-1, 0), ink), ("GRID", (0, 0), (-1, -1), 0.4, colors.HexColor("#CBD5E1")), ("VALIGN", (0, 0), (-1, -1), "TOP"),
                ("ROWBACKGROUNDS", (0, 1), (-1, -1), [colors.white, colors.HexColor("#F8FAFC")]), ("TOPPADDING", (0, 0), (-1, -1), 4), ("BOTTOMPADDING", (0, 0), (-1, -1), 4)])))
        else:
            story.append(Paragraph(markup(value), body))

    def footer(canvas, doc):
        if doc.page > 1:
            canvas.setFont(FONT, 8)
            canvas.setFillColor(colors.HexColor("#64748B"))
            canvas.drawString(20 * mm, 11 * mm, f"{title}  |  {meta.get('classification', '')}")
            canvas.drawRightString(190 * mm, 11 * mm, str(doc.page))
    SimpleDocTemplate(str(path), pagesize=A4, leftMargin=20 * mm, rightMargin=20 * mm, topMargin=20 * mm, bottomMargin=20 * mm, title=title, author="ZEN36").build(story, onLaterPages=footer)


def main():
    a = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    a.add_argument("files", nargs="*", type=Path)
    a.add_argument("--colour", default="1E40AF")
    a = a.parse_args()
    out = ROOT / "docs" / "out"
    out.mkdir(exist_ok=True)
    for f in a.files or sorted((ROOT / "docs").rglob("*.md")):
        meta, blocks = parse(f.read_text(encoding="utf-8"))
        if not meta.get("output_name"):
            continue
        word(meta, blocks, out / (meta["output_name"] + ".docx"), a.colour)
        pdf(meta, blocks, out / (meta["output_name"] + ".pdf"), a.colour)
        print(meta["output_name"])


if __name__ == "__main__":
    sys.exit(main())
