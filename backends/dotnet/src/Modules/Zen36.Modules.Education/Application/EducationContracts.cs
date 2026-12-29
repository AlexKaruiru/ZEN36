using System.Linq.Expressions;
using Zen36.Modules.Education.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Education.Application;

public sealed record CreateTermRequest(string Code, int Year, int Number, string Name, DateOnly StartDate, DateOnly EndDate);

public sealed record TermDto(Guid Id, string Code, int Year, int Number, string Name, DateOnly StartDate, DateOnly EndDate);

public sealed record CreateGradeRequest(string Code, string Name, int Level);

public sealed record GradeDto(Guid Id, string Code, string Name, int Level, bool IsActive, IReadOnlyList<StreamDto> Streams);

public sealed record CreateStreamRequest(string Code, string GradeCode, string Name, string? Campus);

public sealed record StreamDto(Guid Id, string Code, string GradeCode, string Name, string? Campus, bool IsActive);

public sealed record SetActiveRequest(bool IsActive);

public sealed record CreateSubjectRequest(string Code, string Name, string? Department = null);

public sealed record SubjectDto(Guid Id, string Code, string Name, bool IsActive, string? Department = null);

/// <summary>SubjectCode null = class teacher of the stream.</summary>
public sealed record AssignTeacherRequest(int Year, string StreamCode, string? SubjectCode, string StaffNo, string TeacherName, string? UserName);

public sealed record AssignmentDto(int Year, string StreamCode, string? SubjectCode, string StaffNo, string TeacherName, string? UserName);

public sealed record GradeBandInput(decimal Min, string Grade, decimal Points, string? Remark);

public sealed record CreateScaleRequest(string Code, string Name, IReadOnlyList<GradeBandInput> Bands);

public sealed record ScaleDto(string Code, string Name, IReadOnlyList<GradeBandInput> Bands);

public sealed record AdmitStudentRequest(
    string AdmissionNo, string StreamCode, int Year, DateOnly AdmittedOn, string FirstName, string LastName, string? OtherNames, string? Gender,
    DateOnly? DateOfBirth, string? GuardianName, string? GuardianPhone, string? GuardianEmail);

public sealed record UpdateStudentRequest(
    string FirstName, string LastName, string? OtherNames, string? Gender, DateOnly? DateOfBirth, string? GuardianName, string? GuardianPhone, string? GuardianEmail);

public sealed record MoveStudentRequest(int Year, string StreamCode);

public sealed record LeaveStudentRequest(StudentStatus Status, DateOnly On);

public sealed record StudentDto(
    Guid Id, string AdmissionNo, string FullName, string FirstName, string LastName, string? OtherNames, string? Gender, DateOnly? DateOfBirth,
    string? GuardianName, string? GuardianPhone, string? GuardianEmail, DateOnly AdmittedOn, StudentStatus Status, DateOnly? LeftOn, string CustomerCode,
    int? Year, string? GradeCode, string? StreamCode);

public sealed record PromoteRequest(int FromYear);

public sealed record PromotionDto(int ToYear, int Promoted, int Graduated, IReadOnlyList<string> Unplaced);

public sealed record FeeLineInput(string Description, string IncomeAccountCode, decimal Amount, bool BoardersOnly = false, bool Optional = false);

public sealed record SetFeeStructureRequest(string TermCode, string GradeCode, IReadOnlyList<FeeLineInput> Lines);

public sealed record FeeStructureDto(string TermCode, string GradeCode, bool Billed, decimal Total, IReadOnlyList<FeeLineInput> Lines);

/// <summary>GradeCode null = every grade that has a structure for the term.</summary>
/// <summary>One set of lines for every grade from FromGradeCode to ToGradeCode (by level).</summary>
public sealed record SetFeeSlabRequest(string TermCode, string FromGradeCode, string ToGradeCode, IReadOnlyList<FeeLineInput> Lines);

public sealed record CopyFeeStructuresRequest(string FromTermCode, string ToTermCode, decimal? IncreasePercent);

public sealed record BillFeesRequest(string TermCode, string? GradeCode);

public sealed record BillingFailure(string AdmissionNo, string Code, string Message);

public sealed record BillingRunDto(int Billed, int AlreadyBilled, decimal Amount, IReadOnlyList<BillingFailure> Failed, decimal Discount = 0);

public sealed record CreateExamRequest(string Code, string Name, string TermCode, DateOnly SatOn, decimal OutOf, string ScaleCode);

public sealed record ExamDto(Guid Id, string Code, string Name, string TermCode, int Year, DateOnly SatOn, decimal OutOf, string ScaleCode, bool Published, string? PublishedBy);

/// <summary>Score null removes the mark (e.g. entered for the wrong student).</summary>
public sealed record MarkInput(string AdmissionNo, decimal? Score);

public sealed record EnterMarksRequest(string SubjectCode, string StreamCode, IReadOnlyList<MarkInput> Marks);

public sealed record MarksSavedDto(int Saved, int Removed);

public sealed record CombinationPartInput(string ExamCode, decimal Weight);

/// <summary>TermCode null = a whole-year combination.</summary>
public sealed record CreateCombinationRequest(string Code, string Name, int Year, string? TermCode, string ScaleCode, IReadOnlyList<CombinationPartInput> Parts);

public sealed record CombinationDto(string Code, string Name, int Year, string? TermCode, string ScaleCode, IReadOnlyList<CombinationPartInput> Parts);

public sealed record ResultRowDto(
    int GradePosition, int GradeCount, int StreamPosition, int StreamCount, string AdmissionNo, string Name, string StreamCode,
    int Subjects, decimal Total, decimal Mean, string MeanGrade, decimal MeanPoints);

public sealed record SlipSubjectDto(string SubjectCode, string SubjectName, decimal Score, string Grade, decimal Points, string? Remark, int StreamPosition, int GradePosition, string? Teacher);

/// <summary>Result slip: per-subject scores and the student's position in the stream and in the grade.</summary>
public sealed record ResultSlipDto(
    string Source, string SourceName, int Year, string? TermCode, string AdmissionNo, string Name, string GradeName, string StreamName, string? ClassTeacher,
    IReadOnlyList<SlipSubjectDto> Subjects, decimal Total, decimal Mean, string MeanGrade, decimal MeanPoints, string? Remark,
    int StreamPosition, int StreamCount, int GradePosition, int GradeCount);

public interface IEducationRepository
{
    /// <summary>Tracked rows (changes are saved by the unit of work). Child collections (bands, parts, fee lines) are always loaded.</summary>
    Task<List<T>> ListAsync<T>(Expression<Func<T, bool>>? where, CancellationToken cancellationToken)
        where T : Entity;

    void Add<T>(T entity)
        where T : Entity;

    void Remove<T>(T entity)
        where T : Entity;
}

public interface IEducationUnitOfWork : IRowImportUnit
{
    Task SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>False on a unique-key clash (someone else saved the same code first).</summary>
    Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken);
}

public interface ISchoolService
{
    Task<IReadOnlyList<TermDto>> ListTermsAsync(CancellationToken cancellationToken);

    Task<Result<TermDto>> CreateTermAsync(CreateTermRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<GradeDto>> ListGradesAsync(CancellationToken cancellationToken);

    Task<Result<GradeDto>> CreateGradeAsync(CreateGradeRequest request, CancellationToken cancellationToken);

    Task<Result<StreamDto>> CreateStreamAsync(CreateStreamRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<SubjectDto>> ListSubjectsAsync(CancellationToken cancellationToken);

    Task<Result<SubjectDto>> CreateSubjectAsync(CreateSubjectRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<AssignmentDto>> ListAssignmentsAsync(int year, CancellationToken cancellationToken);

    Task<Result<AssignmentDto>> AssignTeacherAsync(AssignTeacherRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<ScaleDto>> ListScalesAsync(CancellationToken cancellationToken);

    Task<Result<ScaleDto>> CreateScaleAsync(CreateScaleRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<StudentDto>> ListStudentsAsync(int year, string? streamCode, CancellationToken cancellationToken);

    Task<Result<StudentDto>> GetStudentAsync(string admissionNo, CancellationToken cancellationToken);

    Task<Result<StudentDto>> AdmitAsync(AdmitStudentRequest request, CancellationToken cancellationToken);

    Task<Result<ImportResult>> ImportStudentsAsync(ImportRequest<AdmitStudentRequest> request, CancellationToken cancellationToken);

    Task<Result<StudentDto>> UpdateStudentAsync(string admissionNo, UpdateStudentRequest request, CancellationToken cancellationToken);

    Task<Result<StudentDto>> MoveStudentAsync(string admissionNo, MoveStudentRequest request, CancellationToken cancellationToken);

    Task<Result<StudentDto>> LeaveAsync(string admissionNo, LeaveStudentRequest request, CancellationToken cancellationToken);

    Task<Result<PromotionDto>> PromoteAsync(PromoteRequest request, CancellationToken cancellationToken);

    Task<Result<FeeStructureDto>> GetFeeStructureAsync(string termCode, string gradeCode, CancellationToken cancellationToken);

    Task<Result<FeeStructureDto>> SetFeeStructureAsync(SetFeeStructureRequest request, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<FeeStructureDto>>> SetFeeSlabAsync(SetFeeSlabRequest request, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<FeeStructureDto>>> CopyFeeStructuresAsync(CopyFeeStructuresRequest request, CancellationToken cancellationToken);

    Task<Result<BillingRunDto>> BillFeesAsync(BillFeesRequest request, CancellationToken cancellationToken);
}

public interface IExamService
{
    Task<IReadOnlyList<ExamDto>> ListExamsAsync(int year, CancellationToken cancellationToken);

    Task<Result<ExamDto>> CreateExamAsync(CreateExamRequest request, CancellationToken cancellationToken);

    Task<Result<MarksSavedDto>> EnterMarksAsync(string examCode, EnterMarksRequest request, CancellationToken cancellationToken);

    Task<Result<ExamDto>> PublishAsync(string examCode, CancellationToken cancellationToken);

    Task<Result<ExamDto>> ReopenAsync(string examCode, CancellationToken cancellationToken);

    Task<IReadOnlyList<CombinationDto>> ListCombinationsAsync(int year, CancellationToken cancellationToken);

    Task<Result<CombinationDto>> CreateCombinationAsync(CreateCombinationRequest request, CancellationToken cancellationToken);

    /// <summary>Merit list of a grade for an exam or combination code.</summary>
    Task<Result<IReadOnlyList<ResultRowDto>>> ResultsAsync(string source, string gradeCode, string? streamCode, CancellationToken cancellationToken);

    Task<Result<ResultSlipDto>> SlipAsync(string source, string admissionNo, CancellationToken cancellationToken);
}
