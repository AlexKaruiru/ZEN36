"use client";

import { useMutation, useQuery } from "@tanstack/react-query";
import { Download } from "lucide-react";
import { useState } from "react";
import { PreviewButton } from "@/components/documents/preview";
import { QueryState } from "@/components/query-state";
import {
  Badge,
  Button,
  type Column,
  DataTable,
  EmptyState,
  PageHeader,
  Select,
  toast,
} from "@/components/ui";
import { useCan } from "@/components/workspace/workspace";
import { toProblem } from "@/lib/api/problem";
import { type ReportRun, reportsApi } from "@/lib/api/reports/reports";
import { formatDateTime, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { runPaper } from "./paper";
import { sayValues } from "./parameters";
import { formatName, reportName, runsKey, useReports } from "./shared";

const most = 500;

/** The files made so far, by hand or on a timetable, to download again. */
export default function ReportRunsScreen() {
  const seesAll = useCan("rpt.runs.view_all");
  const [code, setCode] = useState("");
  const reports = useReports().data;
  const runs = useQuery({ queryKey: runsKey, queryFn: () => reportsApi.runs(most) });
  const download = useMutation({
    mutationFn: reportsApi.download,
    onError: (error) => toast.error(toProblem(error).detail ?? toProblem(error).title ?? ""),
  });
  const columns: Column<ReportRun>[] = [
    {
      id: "report",
      accessorFn: (r) => reportName(reports, r.reportCode),
      header: msg("rpt.report"),
      meta: { primary: true },
    },
    {
      id: "for",
      accessorFn: (r) =>
        sayValues(
          reports?.find((d) => d.code === r.reportCode),
          r.parameters,
        ),
      header: msg("rpt.for"),
      enableSorting: false,
    },
    {
      accessorKey: "startedAt",
      header: msg("rpt.made"),
      cell: ({ row: { original: r } }) => (
        <>
          <span className="whitespace-nowrap">{formatDateTime(r.startedAt)}</span>
          <span className="block text-muted text-xs">
            {[seesAll && r.requestedBy, r.scheduleId && msg("rpt.byItself")].filter(Boolean).join(", ")}
          </span>
        </>
      ),
    },
    {
      accessorKey: "rowCount",
      header: msg("rpt.rowCount"),
      meta: { numeric: true },
      cell: ({ row: { original: r } }) => r.status === "Succeeded" && formatNumber(r.rowCount),
    },
    {
      id: "file",
      header: msg("rpt.file"),
      enableSorting: false,
      cell: ({ row: { original: r } }) =>
        r.status === "Failed" ? (
          <>
            <Badge tone="danger">{msg("rpt.failed")}</Badge>
            <span className="block text-danger text-xs">{r.error}</span>
          </>
        ) : r.format === "csv" ? (
          <PreviewButton
            variant="ghost"
            size="sm"
            of={() =>
              runPaper(
                r,
                reports?.find((d) => d.code === r.reportCode),
              )
            }
          />
        ) : (
          <Button
            variant="ghost"
            size="sm"
            loading={download.isPending && download.variables?.id === r.id}
            onClick={() => download.mutate(r)}
          >
            <Download aria-hidden />
            {formatName(r.format)}
          </Button>
        ),
    },
  ];
  return (
    <>
      <PageHeader title={msg("menu.rpt.runs")} description={msg("rpt.runs.intro")} />
      <QueryState query={runs}>
        {(all) => (
          <>
            <DataTable
              label={msg("menu.rpt.runs")}
              columns={columns}
              rows={all.filter((r) => !code || r.reportCode === code)}
              rowId={(r) => r.id}
              toolbar={
                <Select aria-label={msg("rpt.report")} value={code} onChange={(e) => setCode(e.target.value)}>
                  <option value="">{msg("rpt.allReports")}</option>
                  {[...new Set(all.map((r) => r.reportCode))].map((c) => (
                    <option key={c} value={c}>
                      {reportName(reports, c)}
                    </option>
                  ))}
                </Select>
              }
              empty={<EmptyState title={msg("rpt.runs.empty")} />}
            />
            {all.length === most && (
              <p className="mt-3 text-muted text-sm">{msg("rpt.runs.newest", { count: most })}</p>
            )}
          </>
        )}
      </QueryState>
    </>
  );
}
