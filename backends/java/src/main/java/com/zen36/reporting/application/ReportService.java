package com.zen36.reporting.application;

import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.reports.ReportDefinition;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.infrastructure.settings.Live;
import com.zen36.reporting.application.ReportingDtos.*;
import com.zen36.reporting.domain.*;
import com.zen36.reporting.domain.ReportSchedule.Timetable;
import com.zen36.sharedkernel.Weekday;
import java.time.LocalTime;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.time.format.DateTimeFormatter;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.UUID;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Reports on the screen, as kept files, and the schedules; each report needs its own permission, from its module. */
@Service
@Transactional
public class ReportService {

    public static final String MANAGE_SCHEDULES = "rpt.schedules.manage";

    private static final String VIEW_ALL = "rpt.runs.view_all";
    private static final int USUAL_RUNS = 100;
    private static final int MOST_RUNS = 1000;
    private static final DateTimeFormatter STAMP = DateTimeFormatter.ofPattern("yyyyMMdd-HHmmss");

    private final Store store;
    private final ReportCatalogue catalogue;
    private final List<ReportEngine> engines;
    private final Live<ReportingOptions> options;

    ReportService(Store store, ReportCatalogue catalogue, List<ReportEngine> engines, Live<ReportingOptions> options) {
        this.store = store;
        this.catalogue = catalogue;
        this.engines = engines;
        this.options = options;
    }

    private static OffsetDateTime now() { return OffsetDateTime.now(ZoneOffset.UTC); }

    public List<ReportDefinition> reports() { return catalogue.list(CurrentUser.get()::has); }

    public ReportDefinition report(String code) { return catalogue.find(code, CurrentUser.get()::has); }

    /** The first rows for the screen; nothing is kept. */
    @Transactional(readOnly = true)
    public ReportResultDto preview(String code, RunReportRequest request) {
        var report = report(code);
        var found = catalogue.run(report, given(request.parameters()));
        var rows = found.data().rows();
        var shown = Math.clamp(options.get().previewRows(), 1, options.get().maxRows());
        return new ReportResultDto(report, found.args().values(), rows.stream().limit(shown).toList(), found.data().totals(), found.data().notes(), rows.size(), rows.size() > shown);
    }

    private static Map<String, String> given(Map<String, String> parameters) { return parameters == null ? Map.of() : parameters; }

    public ReportRunDto export(String code, ExportReportRequest request) { return ReportRunDto.of(keep(report(code), request.format(), given(request.parameters()), null, CurrentUser.userName())); }

    /** Runs the report and keeps the file. scheduleId: null when asked for. */
    ReportRun keep(ReportDefinition report, String format, Map<String, String> given, UUID scheduleId, String requestedBy) {
        var engine = engine(format);
        var started = now();
        var found = catalogue.run(report, given);
        var used = new LinkedHashMap<String, String>(); // the days it used, not "@today"
        var labels = new LinkedHashMap<String, String>();
        report.parameters().stream().filter(p -> found.args().values().get(p.name()) != null).forEach(p -> {
            used.put(p.name(), ReportEngine.text(found.args().values().get(p.name())));
            labels.put(p.label(), used.get(p.name()));
        });
        var content = engine.render(new ReportEngine.Sheet(report, found.data(), labels, started, requestedBy));
        if (content.length > options.get().maxFileBytes()) {
            throw ReportingErrors.fileTooLarge(options.get().maxFileBytes()).toException();
        }
        var name = report.code().replace('.', '-') + "-" + STAMP.format(started) + "." + engine.format();
        var run = ReportRun.succeeded(new ReportRun.Request(report.code(), engine.format(), Json.write(used), scheduleId, requestedBy, started), found.data().rows().size(), name, engine.contentType(),
            content);
        store.add(run);
        store.flush();
        store.add(new ReportFile(run, content));
        return run;
    }

    private ReportEngine engine(String format) {
        return engines.stream().filter(e -> e.format().equalsIgnoreCase(format.strip())).findFirst().orElseThrow(() -> ReportingErrors.formatUnknown(format).toException());
    }

    // ---- Kept runs: one's own, or everyone's with the permission

    /** Null: everyone's. */
    private static String onlyOf() { return CurrentUser.get().has(VIEW_ALL) ? null : CurrentUser.userName(); }

    @Transactional(readOnly = true)
    public List<ReportRunDto> runs(String reportCode, Integer take) {
        return store.top(ReportRun.class, Math.clamp(take == null ? USUAL_RUNS : take, 1, MOST_RUNS),
            "select r from ReportRun r where (cast(?1 as String) is null or r.requestedBy = ?1) and (cast(?2 as String) is null or r.reportCode = ?2) order by r.startedAt desc", onlyOf(), reportCode)
            .stream().map(ReportRunDto::of).toList();
    }

    @Transactional(readOnly = true)
    public ReportRunDto run(UUID id) { return ReportRunDto.of(visible(id)); }

    private ReportRun visible(UUID id) {
        var run = store.find(ReportRun.class, id);
        if (run == null || onlyOf() != null && !run.getRequestedBy().equals(onlyOf())) {
            throw ReportingErrors.RUN_NOT_FOUND.toException();
        }
        return run;
    }

    @Transactional(readOnly = true)
    public KeptFile file(UUID id) {
        var run = visible(id);
        var file = run.getStatus() == ReportRunStatus.Succeeded ? store.find(ReportFile.class, id) : null;
        if (file == null) {
            throw ReportingErrors.NO_FILE.toException();
        }
        return new KeptFile(run.getFileName(), run.getContentType(), file.getContent());
    }

    // ---- Schedules

    @Transactional(readOnly = true)
    public List<ReportScheduleDto> schedules() {
        return store.top(ReportSchedule.class, Store.LIST_LIMIT, "select s from ReportSchedule s where cast(?1 as String) is null or s.owner = ?1 order by s.name", onlyOf()).stream()
            .map(ReportScheduleDto::of).toList();
    }

    public ReportScheduleDto createSchedule(CreateReportScheduleRequest r) {
        var report = report(r.reportCode());
        ReportCatalogue.args(report, given(r.parameters()));
        var format = engine(r.format()).format();
        var schedule = new ReportSchedule(r.name(), report.code(), format, Json.write(given(r.parameters())), timetable(r.frequency(), r.timeOfDayUtc(), r.dayOfWeek(), r.dayOfMonth()),
            CurrentUser.userName(), now());
        store.add(schedule);
        store.flush();
        return ReportScheduleDto.of(schedule);
    }

    /** Left out: every day at midnight, as in .NET. */
    private static Timetable timetable(ScheduleFrequency frequency, LocalTime time, Weekday day, Integer dayOfMonth) {
        return new Timetable(frequency == null ? ScheduleFrequency.Daily : frequency, time == null ? LocalTime.MIDNIGHT : time, day, dayOfMonth);
    }

    /** Only its owner: it runs with what the owner may see, so nobody else says on what. */
    public ReportScheduleDto updateSchedule(UUID id, UpdateReportScheduleRequest r) {
        var schedule = schedule(id, false);
        ReportCatalogue.args(report(schedule.getReportCode()), given(r.parameters()));
        schedule.change(r.name(), Json.write(given(r.parameters())), timetable(r.frequency(), r.timeOfDayUtc(), r.dayOfWeek(), r.dayOfMonth()), now());
        store.flush();
        return ReportScheduleDto.of(schedule);
    }

    public ReportScheduleDto setScheduleActive(UUID id, boolean active) {
        var schedule = schedule(id, true);
        schedule.setActive(active, now());
        store.flush();
        return ReportScheduleDto.of(schedule);
    }

    private ReportSchedule schedule(UUID id, boolean othersToo) {
        var schedule = store.lock(ReportSchedule.class, id);
        if (schedule == null || !schedule.getOwner().equals(CurrentUser.userName()) && !(othersToo && CurrentUser.get().has(VIEW_ALL))) {
            throw ReportingErrors.SCHEDULE_NOT_FOUND.toException();
        }
        return schedule;
    }
}
