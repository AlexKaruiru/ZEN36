"use client";

import { type QueryKey, useQuery } from "@tanstack/react-query";
import type { Report, ReportFormat } from "@/lib/api/reports/reports";
import { reportsApi } from "@/lib/api/reports/reports";
import { msg } from "@/lib/i18n/msg";

export const paths = { report: (code: string) => `/reports/${code}`, runs: "/reports/runs" };
export const runsKey: QueryKey = ["rpt", "runs"];
export const schedulesKey: QueryKey = ["rpt", "schedules"];

export const useReports = () => useQuery({ queryKey: ["rpt", "reports"], queryFn: reportsApi.list });

export const formatName = (format: string) => msg(`rpt.format.${format as ReportFormat}`);

/** A report the user may no longer run is not in the list: its code then. */
export const reportName = (reports: Report[] | undefined, code: string) =>
  reports?.find((r) => r.code === code)?.name ?? code;
