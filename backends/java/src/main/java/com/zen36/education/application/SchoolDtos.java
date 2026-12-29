package com.zen36.education.application;

import com.zen36.education.domain.*;
import jakarta.validation.Valid;
import jakarta.validation.constraints.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.util.List;
import java.util.UUID;

/** Bodies and answers of the school routes, as in the contract. */
public final class SchoolDtos {

    private SchoolDtos() { }

    public record CreateTermRequest(@NotNull String code, int year, int number, @NotNull String name, @NotNull LocalDate startDate, @NotNull LocalDate endDate) { }

    public record TermDto(UUID id, String code, int year, int number, String name, LocalDate startDate, LocalDate endDate) { }

    public record CreateGradeRequest(@NotNull String code, @NotNull String name, int level) { }

    public record GradeDto(UUID id, String code, String name, int level, boolean isActive, List<StreamDto> streams) { }

    public record CreateStreamRequest(@NotNull String code, @NotNull String gradeCode, @NotNull String name, String campus) { }

    public record StreamDto(UUID id, String code, String gradeCode, String name, String campus, boolean isActive) { }

    public record SetActiveRequest(boolean isActive) { }

    public record CreateSubjectRequest(@NotNull String code, @NotNull String name, String department) { }

    public record SubjectDto(UUID id, String code, String name, boolean isActive, String department) { }

    /** SubjectCode null = class teacher of the stream. */
    public record AssignTeacherRequest(int year, @NotNull String streamCode, String subjectCode, @NotNull String staffNo, @NotNull String teacherName, String userName) { }

    public record AssignmentDto(int year, String streamCode, String subjectCode, String staffNo, String teacherName, String userName) { }

    public record GradeBandInput(BigDecimal min, String grade, BigDecimal points, String remark) { }

    public record CreateScaleRequest(@NotNull String code, @NotNull String name, List<@NotNull @Valid GradeBandInput> bands) { }

    public record ScaleDto(String code, String name, List<GradeBandInput> bands) { }

    public record AdmitStudentRequest(@NotNull String admissionNo, @NotNull String streamCode, int year, @NotNull LocalDate admittedOn, @NotNull String firstName,
                           @NotNull String lastName, String otherNames, String gender, LocalDate dateOfBirth, String guardianName, String guardianPhone, String guardianEmail) { }

    public record UpdateStudentRequest(@NotNull String firstName, @NotNull String lastName, String otherNames, String gender, LocalDate dateOfBirth, String guardianName,
                           String guardianPhone, String guardianEmail) { }

    public record MoveStudentRequest(int year, @NotNull String streamCode) { }

    public record LeaveStudentRequest(StudentStatus status, @NotNull LocalDate on) { }

    public record StudentDto(UUID id, String admissionNo, String fullName, String firstName, String lastName, String otherNames, String gender, LocalDate dateOfBirth,
                           String guardianName, String guardianPhone, String guardianEmail, LocalDate admittedOn, StudentStatus status, LocalDate leftOn, String customerCode,
                           Integer year, String gradeCode, String streamCode) { }

    public record PromoteRequest(int fromYear) { }

    public record PromotionDto(int toYear, int promoted, int graduated, List<String> unplaced) { }

    public record FeeLineInput(String description, String incomeAccountCode, BigDecimal amount, boolean boardersOnly, boolean optional) { }

    public record SetFeeStructureRequest(@NotNull String termCode, @NotNull String gradeCode, List<@NotNull @Valid FeeLineInput> lines) { }

    public record FeeStructureDto(String termCode, String gradeCode, boolean billed, BigDecimal total, List<FeeLineInput> lines) { }

    /** GradeCode null = every grade that has a structure for the term. */
    public record SetFeeSlabRequest(@NotNull String termCode, @NotNull String fromGradeCode, @NotNull String toGradeCode, List<@NotNull @Valid FeeLineInput> lines) { }

    public record CopyFeeStructuresRequest(@NotNull String fromTermCode, @NotNull String toTermCode, BigDecimal increasePercent) { }

    public record BillFeesRequest(@NotNull String termCode, String gradeCode) { }

    public record BillingFailure(String admissionNo, String code, String message) { }

    public record BillingRunDto(int billed, int alreadyBilled, BigDecimal amount, List<BillingFailure> failed, BigDecimal discount) { }

    public record CreateExamRequest(@NotNull String code, @NotNull String name, @NotNull String termCode, @NotNull LocalDate satOn, BigDecimal outOf, @NotNull String scaleCode) { }

    public record ExamDto(UUID id, String code, String name, String termCode, int year, LocalDate satOn, BigDecimal outOf, String scaleCode, boolean published,
                           String publishedBy) { }

    /** Score null removes the mark (e.g. entered for the wrong student). */
    public record MarkInput(String admissionNo, BigDecimal score) { }

    public record EnterMarksRequest(@NotNull String subjectCode, @NotNull String streamCode, List<@NotNull @Valid MarkInput> marks) { }

    public record MarksSavedDto(int saved, int removed) { }

    public record CombinationPartInput(String examCode, BigDecimal weight) { }

    /** TermCode null = a whole-year combination. */
    public record CreateCombinationRequest(@NotNull String code, @NotNull String name, int year, String termCode, @NotNull String scaleCode,
                           List<@NotNull @Valid CombinationPartInput> parts) { }

    public record CombinationDto(String code, String name, int year, String termCode, String scaleCode, List<CombinationPartInput> parts) { }

    public record ResultRowDto(int gradePosition, int gradeCount, int streamPosition, int streamCount, String admissionNo, String name, String streamCode, int subjects,
                           BigDecimal total, BigDecimal mean, String meanGrade, BigDecimal meanPoints) { }

    public record SlipSubjectDto(String subjectCode, String subjectName, BigDecimal score, String grade, BigDecimal points, String remark, int streamPosition,
                           int gradePosition, String teacher) { }

    /** Result slip: per-subject scores and the student's position in the stream and in the grade. */
    public record ResultSlipDto(String source, String sourceName, int year, String termCode, String admissionNo, String name, String gradeName, String streamName,
                           String classTeacher, List<SlipSubjectDto> subjects, BigDecimal total, BigDecimal mean, String meanGrade, BigDecimal meanPoints, String remark,
                           int streamPosition, int streamCount, int gradePosition, int gradeCount) { }

    public record SchoolChoiceDto(String code, String name) { }

    public record SchoolAccountDto(String code, String name, String type) { }

    /** What the forms offer. FeesReady false: the currency or receivable account is not set, so fees cannot be billed. */
    public record SchoolChoicesDto(boolean feesReady, String currencyCode, List<SchoolChoiceDto> users, List<SchoolChoiceDto> campuses, List<SchoolAccountDto> incomeAccounts) { }

    public record ChangeTermRequest(@NotNull String name, @NotNull LocalDate startDate, @NotNull LocalDate endDate) { }

    public record ChangeGradeRequest(@NotNull String name, int level, boolean isActive) { }

    public record ChangeStreamRequest(@NotNull String name, String campus, boolean isActive) { }

    public record ChangeSubjectRequest(@NotNull String name, String department, boolean isActive) { }

    public record ChangeExamRequest(@NotNull String name, @NotNull LocalDate satOn, @NotNull String scaleCode) { }

    /** A fee invoice raised for a student in a term. No number when bursaries covered it all. */
    public record BilledStudentDto(String admissionNo, String name, String streamCode, String invoiceNumber, OffsetDateTime billedAt, BigDecimal amount, BigDecimal discount) { }

    /** The marks of one subject in one stream. CanEnter: the signed-in user may enter them (while the exam is not published). */
    public record ExamSheetDto(String streamCode, String gradeCode, String subjectCode, String teacherName, int entered, int students, boolean canEnter) { }

    public record ExamDetailDto(ExamDto exam, List<ExamSheetDto> sheets) { }

    public record MarkLineDto(String admissionNo, String name, BigDecimal score) { }

    public record MarkSheetDto(String examCode, String streamCode, String subjectCode, BigDecimal outOf, boolean published, List<MarkLineDto> students) { }

    public record DutyRosterSummaryDto(String code, String name, String termCode, LocalDate startDate, LocalDate endDate, int teachersPerSlot, DutySlotLength slotLength) { }

    public record TimetableSummaryDto(String code, String name, String termCode, boolean published, int lessons, int required) { }

    public record DutyTeacherInput(String staffNo, String name) { }

    public record AwayInput(String staffNo, @NotNull LocalDate from, @NotNull LocalDate to) { }

    /** Teachers null = every teacher with a teaching assignment in the term's year. Away: leave, courses, sick days. */
    public record CreateDutyRosterRequest(@NotNull String code, @NotNull String name, @NotNull String termCode, LocalDate startDate, LocalDate endDate, int teachersPerSlot,
                           DutySlotLength slotLength, List<@NotNull @Valid DutyTeacherInput> teachers, List<@NotNull @Valid AwayInput> away) { }

    /** Replans every slot from FromDate (e.g. a teacher went on leave); earlier slots stay and count towards fairness. */
    public record RegenerateRosterRequest(@NotNull LocalDate fromDate, List<@NotNull @Valid DutyTeacherInput> teachers, List<@NotNull @Valid AwayInput> away) { }

    public record SwapDutyRequest(@NotNull LocalDate date, @NotNull String fromStaffNo, @NotNull String toStaffNo, @NotNull String toName) { }

    public record DutySlotDto(LocalDate from, LocalDate to, List<DutyTeacherInput> teachers) { }

    public record DutyRosterDto(String code, String name, String termCode, LocalDate startDate, LocalDate endDate, int teachersPerSlot, DutySlotLength slotLength,
                           List<DutySlotDto> slots, List<LocalDate> shortSlots) { }

    public record OnDutyDto(String rosterCode, String rosterName, LocalDate from, LocalDate to, String staffNo, String teacherName) { }

    public record CreateDormitoryRequest(@NotNull String code, @NotNull String name, String gender, int capacity, String campus) { }

    public record ChangeDormitoryRequest(int capacity, boolean isActive) { }

    public record DormitoryDto(UUID id, String code, String name, String gender, int capacity, String campus, boolean isActive) { }

    public record AllocateBedRequest(@NotNull String admissionNo, @NotNull String termCode, @NotNull String dormitoryCode, String bedNo) { }

    public record RollOverRequest(@NotNull String fromTermCode, @NotNull String toTermCode) { }

    public record RollOverDto(int copied, int alreadyAllocated, List<String> notCopied) { }

    public record BoarderDto(String admissionNo, String name, String gender, String dormitoryCode, String dormitoryName, String bedNo) { }

    public record OccupancyDto(String dormitoryCode, String dormitoryName, String gender, int capacity, int occupied, int free) { }

    public record CreateExeatRequest(@NotNull String admissionNo, @NotNull OffsetDateTime expectedBack, @NotNull String reason, String collectedBy) { }

    public record ExeatDto(UUID id, String admissionNo, String name, OffsetDateTime leftAt, OffsetDateTime expectedBack, String reason, String collectedBy,
                           OffsetDateTime returnedAt, boolean overdue) { }

    public record SetFeeOptionsRequest(@NotNull String termCode, @NotNull String admissionNo, List<String> items) { }

    public record FeeOptionsDto(String termCode, String admissionNo, List<String> available, List<String> taken) { }

    public record AddBursaryRequest(@NotNull String termCode, @NotNull String admissionNo, @NotNull String name, BigDecimal percent, BigDecimal amount) { }

    public record BursaryDto(String termCode, String admissionNo, String studentName, String name, BigDecimal percent, BigDecimal amount) { }

    public record StatementItemDto(String description, BigDecimal charged) { }

    public record StatementInvoiceDto(String termCode, int sequence, String invoiceNumber, OffsetDateTime billedAt, BigDecimal amount, BigDecimal discount,
                           List<StatementItemDto> items) { }

    /** What the school billed the student (payments and balances are in AR under the student's customer code). */
    public record FeeStatementDto(String admissionNo, String name, String customerCode, BigDecimal billed, BigDecimal discount, List<StatementInvoiceDto> invoices) { }

    public record AttendanceInput(String admissionNo, AttendanceStatus status, String note) { }

    public record TakeRegisterRequest(@NotNull String streamCode, @NotNull LocalDate date, List<@NotNull @Valid AttendanceInput> marks) { }

    public record RegisterLineDto(String admissionNo, String name, AttendanceStatus status, String note) { }

    public record RegisterDto(String streamCode, LocalDate date, int present, int absent, int late, int excused, int notMarked, List<RegisterLineDto> students) { }

    public record AttendanceSummaryDto(String admissionNo, String name, String streamCode, int days, int present, int late, int absent, int excused, BigDecimal rate) { }

    public record RequirementInput(String streamCode, String subjectCode, int lessonsPerWeek) { }

    /** Day 1 = Monday; Period null = the whole day. */
    public record UnavailableInput(String staffNo, int day, Integer period) { }

    public record CreateTimetableRequest(@NotNull String code, @NotNull String name, @NotNull String termCode, int daysPerWeek, int periodsPerDay, int maxSubjectPerDay,
                           int teacherMaxPerDay, List<@NotNull @Valid RequirementInput> requirements, List<@NotNull @Valid UnavailableInput> unavailable, Boolean autoGenerate) { }

    /** KeepExisting: lessons already in the timetable (e.g. placed by hand) stay; only the missing ones are added. */
    public record GenerateTimetableRequest(Integer seed, boolean keepExisting) { }

    /** StaffNo null = the teacher assigned to the subject in that stream for the year. */
    public record AddLessonRequest(@NotNull String streamCode, @NotNull String subjectCode, int day, int period, String staffNo) { }

    public record MoveLessonRequest(@NotNull String streamCode, int day, int period, int toDay, int toPeriod) { }

    public record CoverRequest(@NotNull String staffNo, @NotNull LocalDate from, @NotNull LocalDate to) { }

    public record LessonDto(int day, int period, String streamCode, String subjectCode, String staffNo, String teacherName) { }

    public record UnplacedDto(String streamCode, String subjectCode, String staffNo, int lessons) { }

    public record TimetableDto(String code, String name, String termCode, int daysPerWeek, int periodsPerDay, int maxSubjectPerDay, int teacherMaxPerDay, boolean published,
                           List<RequirementInput> requirements, List<UnavailableInput> unavailable, List<LessonDto> lessons, List<UnplacedDto> unplaced) { }

    /** A teacher's own week, and for a date: the cover lessons they take and their own lessons others cover. */
    public record MyTimetableDto(String timetableCode, String staffNo, String teacherName, List<LessonDto> lessons, LocalDate date, List<CoverDto> covering,
                           List<CoverDto> coveredForMe) { }

    public record CoverDto(LocalDate date, int period, String streamCode, String subjectCode, String absentStaffNo, String coverStaffNo, String coverName) { }
}
