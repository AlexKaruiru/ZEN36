package com.zen36.desk.application;

import com.zen36.sharedkernel.Weekday;
import com.zen36.desk.domain.*;
import jakarta.validation.Valid;
import jakarta.validation.constraints.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.LocalTime;
import java.time.OffsetDateTime;
import java.util.List;
import java.util.UUID;

/** Bodies and answers of the staff ticket routes, as in the contract. */
public final class DeskDtos {

    private DeskDtos() { }

    public record DeskPersonDto(String code, String name) { }

    public record DeskCategoryDto(UUID id, String name, String escalateTo, boolean isActive) {
        static DeskCategoryDto of(TicketCategory c) {
            return new DeskCategoryDto(c.getId(), c.getName(), c.getEscalateTo(), c.isActive());
        }
    }

    public record SeverityLevelDto(Severity severity, String meaning, int answerHours, int resolveHours) {
        static SeverityLevelDto of(SeverityLevel s) {
            return new SeverityLevelDto(s.getSeverity(), s.getMeaning(), s.getAnswerHours(), s.getResolveHours());
        }
    }

    /** What the ticket forms offer. */
    public record DeskChoicesDto(List<DeskPersonDto> people, List<DeskCategoryDto> categories, List<SeverityLevelDto> severities, int maxFileMegabytes) { }

    /** isActive: yes when left out. */
    public record DeskCategoryRequest(@NotNull String name, @NotNull String escalateTo, Boolean isActive) {
        boolean inUse() { return isActive == null || isActive; }
    }

    public record SeverityLevelRequest(@NotNull String meaning, int answerHours, int resolveHours) { }

    public record WorkingDayDto(Weekday day, LocalTime from, LocalTime to) { }

    public record ClosedDayDto(LocalDate date, String name) { }

    public record WorkingHoursDto(String timeZone, List<WorkingDayDto> days, List<ClosedDayDto> closedDays) { }

    public record WorkingHoursRequest(List<@NotNull @Valid WorkingDayDto> days, List<@NotNull @Valid ClosedDayDto> closedDays) { }

    public record StaffTicketRequest(@NotNull String title, String description, @NotNull UUID categoryId, @NotNull Severity severity, String assignedTo) { }

    public record AssignStaffTicketRequest(@NotNull String assignedTo, String note) { }

    public record StaffTicketTextRequest(@NotNull String text) { }

    /** text: What was done when this solves it, what is still wrong when it opens it again; otherwise a note, if any. */
    public record MoveStaffTicketRequest(@NotNull UUID stageId, String text) { }

    public record TicketStageDto(UUID id, String name, StageKind kind, boolean isActive) {
        static TicketStageDto of(TicketStage s) {
            return new TicketStageDto(s.getId(), s.getName(), s.getKind(), s.isActive());
        }
    }

    /** id: null = a new one. kind: cannot change later. isActive: yes when left out. */
    public record TicketStageRequest(UUID id, String name, StageKind kind, Boolean isActive) {
        boolean inUse() { return isActive == null || isActive; }
    }

    public record StaffTicketSummaryDto(UUID id, String number, String title, String category, Severity severity, TicketStatus status, String stage, String createdBy,
                           String assignedTo, OffsetDateTime openedAt, OffsetDateTime answerBy, OffsetDateTime dueAt, OffsetDateTime answeredAt, OffsetDateTime resolvedAt,
                           boolean late, boolean escalated) { }

    public record StaffTicketEventDto(UUID id, TicketEventKind kind, String by, OffsetDateTime at, String from, String to, String note) {
        static StaffTicketEventDto of(TicketEvent e) {
            return new StaffTicketEventDto(e.getId(), e.getKind(), e.getDoneBy(), e.getDoneAt(), e.getFromValue(), e.getToValue(), e.getNote());
        }
    }

    public record StaffTicketCommentDto(UUID id, String body, String writtenBy, OffsetDateTime writtenAt) {
        static StaffTicketCommentDto of(TicketComment c) {
            return new StaffTicketCommentDto(c.getId(), c.getBody(), c.getWrittenBy(), c.getWrittenAt());
        }
    }

    public record StaffTicketFileDto(UUID id, UUID commentId, String fileName, long sizeBytes, String addedBy, OffsetDateTime addedAt, boolean canRemove) { }

    /** What the signed-in user may do with it now. */
    public record StaffTicketRightsDto(boolean edit, boolean assign, boolean delete) { }

    /** A stage the signed-in user can move it to now. */
    public record StaffTicketMoveDto(UUID stageId, String name, StageKind kind) { }

    public record StaffTicketDto(UUID id, String number, String title, String description, UUID categoryId, String category, String escalateTo, Severity severity,
                           TicketStatus status, String stage, String createdBy, String assignedTo, OffsetDateTime openedAt, OffsetDateTime answerBy, OffsetDateTime dueAt,
                           OffsetDateTime answeredAt, OffsetDateTime resolvedAt, String resolvedBy, String resolution, boolean late, boolean escalated,
                           List<StaffTicketCommentDto> comments, List<StaffTicketFileDto> files, List<StaffTicketEventDto> events, StaffTicketRightsDto can,
                           List<StaffTicketMoveDto> moves) { }

    /** One person's tickets solved in a time. Rank: the share on time, then how many; null without any. Hours are working hours on average. */
    public record StaffPerformanceDto(Integer rank, String person, String name, int solved, int onTime, int late, BigDecimal onTimePercent, BigDecimal answerHours,
                           BigDecimal solveHours, int reopened, int openNow, int lateNow) { }
}
