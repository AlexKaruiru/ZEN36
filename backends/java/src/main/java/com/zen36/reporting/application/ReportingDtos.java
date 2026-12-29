package com.zen36.reporting.application;

import com.zen36.infrastructure.reports.ReportDefinition;
import com.zen36.reporting.domain.*;
import com.zen36.sharedkernel.Weekday;
import jakarta.validation.constraints.*;
import jakarta.validation.constraints.NotNull;
import java.time.LocalTime;
import java.time.OffsetDateTime;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.UUID;
import tools.jackson.core.type.TypeReference;
import tools.jackson.databind.json.JsonMapper;

/** Bodies and answers of the report routes, as in the contract. */
public final class ReportingDtos {

    private ReportingDtos() { }

    public record RunReportRequest(Map<String, String> parameters) { }

    public record ExportReportRequest(@NotNull String format, Map<String, String> parameters) { }

    public record ReportResultDto(ReportDefinition report, Map<String, Object> parameters, List<List<Object>> rows, List<Object> totals, List<String> notes, int totalRows, boolean truncated) { }

    public record ReportRunDto(UUID id, String reportCode, String format, Map<String, String> parameters, UUID scheduleId, String requestedBy, ReportRunStatus status, int rowCount, String error,
                               String fileName, String contentType, int sizeBytes, String sha256, OffsetDateTime startedAt, OffsetDateTime finishedAt) {
        static ReportRunDto of(ReportRun r) {
            return new ReportRunDto(r.getId(), r.getReportCode(), r.getFormat(), Json.read(r.getParametersJson()), r.getScheduleId(), r.getRequestedBy(), r.getStatus(), r.getRowCount(), r.getError(),
                r.getFileName(), r.getContentType(), r.getSizeBytes(), r.getSha256(), r.getStartedAt(), r.getFinishedAt());
        }
    }

    public record CreateReportScheduleRequest(@NotNull String name, @NotNull String reportCode, @NotNull String format, Map<String, String> parameters, ScheduleFrequency frequency, LocalTime timeOfDayUtc,
                                        Weekday dayOfWeek, Integer dayOfMonth) { }

    /** The report, the format and the owner stay: earlier runs belong to them. */
    public record UpdateReportScheduleRequest(@NotNull String name, Map<String, String> parameters, ScheduleFrequency frequency, LocalTime timeOfDayUtc, Weekday dayOfWeek, Integer dayOfMonth) { }

    public record SetScheduleActiveRequest(boolean isActive) { }

    public record ReportScheduleDto(UUID id, String name, String reportCode, String format, Map<String, String> parameters, ScheduleFrequency frequency, LocalTime timeOfDayUtc, Weekday dayOfWeek,
                              Integer dayOfMonth, String owner, boolean isActive, OffsetDateTime nextRunAt, OffsetDateTime lastRunAt, UUID lastRunId) {
        static ReportScheduleDto of(ReportSchedule s) {
            return new ReportScheduleDto(s.getId(), s.getName(), s.getReportCode(), s.getFormat(), Json.read(s.getParametersJson()), s.getFrequency(), s.getTimeOfDayUtc(), s.getDayOfWeek(), s.getDayOfMonth(),
                s.getOwner(), s.isActive(), s.getNextRunAt(), s.getLastRunAt(), s.getLastRunId());
        }
    }

    public record KeptFile(String fileName, String contentType, byte[] content) { }

    /** Parameters are kept as a JSON object in the database. */
    static final class Json {

        private Json() { }

        static String write(Map<String, String> parameters) { return JsonMapper.shared().writeValueAsString(parameters); }

        static Map<String, String> read(String text) { return JsonMapper.shared().readValue(text, new TypeReference<LinkedHashMap<String, String>>() { }); }
    }
}
