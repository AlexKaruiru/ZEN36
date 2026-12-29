package com.zen36.reporting.api;

import com.zen36.infrastructure.api.FileAnswer;
import com.zen36.infrastructure.reports.ReportDefinition;
import com.zen36.infrastructure.security.RequirePermission;
import com.zen36.reporting.application.ReportService;
import com.zen36.reporting.application.ReportingDtos.*;
import jakarta.validation.Valid;
import java.util.List;
import java.util.UUID;
import org.springframework.core.io.ByteArrayResource;
import org.springframework.core.io.Resource;
import org.springframework.http.HttpStatus;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.*;

/** The report routes of the contract. */
public final class ReportingControllers {

    private ReportingControllers() { }

    /** Each report needs its own permission, from its module; the list shows only those the user may run. */
    @RestController
    @RequestMapping("/api/v1/rpt/reports")
    public static class ReportList {

        private final ReportService reports;

        public ReportList(ReportService reports) { this.reports = reports; }

        @GetMapping
        public List<ReportDefinition> list() { return reports.reports(); }

        @GetMapping("/{code}")
        public ReportDefinition get(@PathVariable String code) { return reports.report(code); }

        /** Rows for the screen; nothing is kept. */
        @PostMapping("/{code}/run")
        public ReportResultDto run(@PathVariable String code, @Valid @RequestBody RunReportRequest request) { return reports.preview(code, request); }

        /** Makes a file (csv, html) and keeps it as a run. */
        @PostMapping("/{code}/export")
        @ResponseStatus(HttpStatus.CREATED)
        public ReportRunDto export(@PathVariable String code, @Valid @RequestBody ExportReportRequest request) { return reports.export(code, request); }
    }

    /** One's own runs; everyone's with rpt.runs.view_all. */
    @RestController
    @RequestMapping("/api/v1/rpt/runs")
    public static class ReportRuns {

        private final ReportService reports;

        public ReportRuns(ReportService reports) { this.reports = reports; }

        @GetMapping
        public List<ReportRunDto> list(@RequestParam(required = false) String reportCode, @RequestParam(required = false) Integer take) { return reports.runs(reportCode, take); }

        @GetMapping("/{id}")
        public ReportRunDto get(@PathVariable UUID id) { return reports.run(id); }

        @GetMapping("/{id}/file")
        public ResponseEntity<Resource> file(@PathVariable UUID id) {
            var file = reports.file(id);
            return FileAnswer.of(new ByteArrayResource(file.content()), file.contentType(), file.fileName());
        }
    }

    @RestController
    @RequestMapping("/api/v1/rpt/schedules")
    public static class ReportSchedules {

        private final ReportService reports;

        public ReportSchedules(ReportService reports) { this.reports = reports; }

        @GetMapping
        public List<ReportScheduleDto> list() { return reports.schedules(); }

        /** Runs for the user who made it, with that user's permissions each time. */
        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission(ReportService.MANAGE_SCHEDULES)
        public ReportScheduleDto create(@Valid @RequestBody CreateReportScheduleRequest request) { return reports.createSchedule(request); }

        /** Only the owner. The next run follows the new timetable. */
        @PutMapping("/{id}")
        @RequirePermission(ReportService.MANAGE_SCHEDULES)
        public ReportScheduleDto update(@PathVariable UUID id, @Valid @RequestBody UpdateReportScheduleRequest request) { return reports.updateSchedule(id, request); }

        @PostMapping("/{id}/active")
        @RequirePermission(ReportService.MANAGE_SCHEDULES)
        public ReportScheduleDto setActive(@PathVariable UUID id, @RequestBody SetScheduleActiveRequest request) { return reports.setScheduleActive(id, request.isActive()); }
    }
}
