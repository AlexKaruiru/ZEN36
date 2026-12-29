package com.zen36.infrastructure.reports;

import java.util.List;

/** The reports of a module: a bean in any module, found by Reporting (IReportSource in .NET). */
public interface ReportSource {

    List<ReportDefinition> reports();

    /** code: one of its reports. */
    ReportDataset run(String code, ReportArgs args);
}
