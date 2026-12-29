using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Education.Application;
using Zen36.SharedKernel;

namespace Zen36.Modules.Education.Api;

public abstract class EduControllerBase : ApiControllerBase
{
    protected ActionResult<T> Respond<T>(Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);

    protected IActionResult Removed(Result removed) => removed.IsSuccess ? NoContent() : ToProblem(removed.Error);

    protected ActionResult<T> Created<T>(Result<T> result) => result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
}

/// <summary>Terms, grades and streams, subjects, teacher assignments and grading scales.</summary>
[Route("edu")]
public sealed class SchoolSetupController(ISchoolService school) : EduControllerBase
{
    [HttpGet("terms")]
    [RequirePermission("edu.students.view", "edu.setup.manage", "edu.results.view", "edu.marks.enter", "edu.exams.manage", "edu.fees.manage", "edu.fees.bill",
        "edu.duty.manage", "edu.boarding.manage", "edu.timetable.manage", "edu.attendance.take")]
    public async Task<ActionResult<IReadOnlyList<TermDto>>> Terms(CancellationToken ct) => Ok(await school.ListTermsAsync(ct));

    [HttpPost("terms")]
    [RequirePermission("edu.setup.manage")]
    public async Task<ActionResult<TermDto>> CreateTerm(CreateTermRequest request, CancellationToken ct) => Created(await school.CreateTermAsync(request, ct));

    [HttpGet("grades")]
    [RequirePermission("edu.students.view", "edu.setup.manage", "edu.results.view", "edu.marks.enter", "edu.exams.manage", "edu.fees.manage", "edu.fees.bill",
        "edu.duty.manage", "edu.boarding.manage", "edu.timetable.manage", "edu.attendance.take")]
    public async Task<ActionResult<IReadOnlyList<GradeDto>>> Grades(CancellationToken ct) => Ok(await school.ListGradesAsync(ct));

    [HttpPost("grades")]
    [RequirePermission("edu.setup.manage")]
    public async Task<ActionResult<GradeDto>> CreateGrade(CreateGradeRequest request, CancellationToken ct) => Created(await school.CreateGradeAsync(request, ct));

    [HttpPost("streams")]
    [RequirePermission("edu.setup.manage")]
    public async Task<ActionResult<StreamDto>> CreateStream(CreateStreamRequest request, CancellationToken ct) => Created(await school.CreateStreamAsync(request, ct));

    [HttpGet("subjects")]
    [RequirePermission("edu.students.view", "edu.setup.manage", "edu.results.view", "edu.marks.enter", "edu.exams.manage", "edu.fees.manage", "edu.fees.bill",
        "edu.duty.manage", "edu.boarding.manage", "edu.timetable.manage", "edu.attendance.take")]
    public async Task<ActionResult<IReadOnlyList<SubjectDto>>> Subjects(CancellationToken ct) => Ok(await school.ListSubjectsAsync(ct));

    [HttpPost("subjects")]
    [RequirePermission("edu.setup.manage")]
    public async Task<ActionResult<SubjectDto>> CreateSubject(CreateSubjectRequest request, CancellationToken ct) => Created(await school.CreateSubjectAsync(request, ct));

    [HttpGet("teachers")]
    [RequirePermission("edu.students.view", "edu.setup.manage", "edu.results.view", "edu.marks.enter", "edu.exams.manage", "edu.fees.manage", "edu.fees.bill",
        "edu.duty.manage", "edu.boarding.manage", "edu.timetable.manage", "edu.attendance.take")]
    public async Task<ActionResult<IReadOnlyList<AssignmentDto>>> Teachers([FromQuery] int year, CancellationToken ct) => Ok(await school.ListAssignmentsAsync(year, ct));

    /// <summary>Subject teacher of a stream for a year (no subject = class teacher). Replaces the current one.</summary>
    [HttpPost("teachers")]
    [RequirePermission("edu.setup.manage")]
    public async Task<ActionResult<AssignmentDto>> Assign(AssignTeacherRequest request, CancellationToken ct) => Respond(await school.AssignTeacherAsync(request, ct));

    [HttpGet("grading-scales")]
    [RequirePermission("edu.students.view", "edu.setup.manage", "edu.results.view", "edu.marks.enter", "edu.exams.manage", "edu.fees.manage", "edu.fees.bill",
        "edu.duty.manage", "edu.boarding.manage", "edu.timetable.manage", "edu.attendance.take")]
    public async Task<ActionResult<IReadOnlyList<ScaleDto>>> Scales(CancellationToken ct) => Ok(await school.ListScalesAsync(ct));

    [HttpPost("grading-scales")]
    [RequirePermission("edu.setup.manage")]
    public async Task<ActionResult<ScaleDto>> CreateScale(CreateScaleRequest request, CancellationToken ct) => Created(await school.CreateScaleAsync(request, ct));
}

[Route("edu/students")]
public sealed class StudentsController(ISchoolService school) : EduControllerBase
{
    [HttpGet]
    [RequirePermission("edu.students.view", "edu.students.manage", "edu.fees.manage", "edu.fees.bill", "edu.boarding.manage")]
    public async Task<ActionResult<IReadOnlyList<StudentDto>>> List([FromQuery] int year, [FromQuery] string? stream, CancellationToken ct) =>
        Ok(await school.ListStudentsAsync(year, stream, ct));

    [HttpGet("{admissionNo}")]
    [RequirePermission("edu.students.view", "edu.students.manage", "edu.fees.manage", "edu.fees.bill", "edu.boarding.manage")]
    public async Task<ActionResult<StudentDto>> Get(string admissionNo, CancellationToken ct) => Respond(await school.GetStudentAsync(admissionNo, ct));

    [HttpPost]
    [RequirePermission("edu.students.manage")]
    public async Task<ActionResult<StudentDto>> Admit(AdmitStudentRequest request, CancellationToken ct) => Created(await school.AdmitAsync(request, ct));

    [RequirePermission("edu.students.manage")]
    [HttpPost("import")]
    public async Task<ActionResult<ImportResult>> Import(ImportRequest<AdmitStudentRequest> request, CancellationToken cancellationToken) =>
        OkOrProblem(await school.ImportStudentsAsync(request, cancellationToken));

    [HttpPut("{admissionNo}")]
    [RequirePermission("edu.students.manage")]
    public async Task<ActionResult<StudentDto>> Update(string admissionNo, UpdateStudentRequest request, CancellationToken ct) =>
        Respond(await school.UpdateStudentAsync(admissionNo, request, ct));

    [HttpPost("{admissionNo}/move")]
    [RequirePermission("edu.students.manage")]
    public async Task<ActionResult<StudentDto>> Move(string admissionNo, MoveStudentRequest request, CancellationToken ct) =>
        Respond(await school.MoveStudentAsync(admissionNo, request, ct));

    [HttpPost("{admissionNo}/leave")]
    [RequirePermission("edu.students.manage")]
    public async Task<ActionResult<StudentDto>> Leave(string admissionNo, LeaveStudentRequest request, CancellationToken ct) =>
        Respond(await school.LeaveAsync(admissionNo, request, ct));

    /// <summary>End of year: everyone moves up a grade (same stream name); the top grade graduates. Safe to rerun.</summary>
    [HttpPost("promote")]
    [RequirePermission("edu.students.manage")]
    public async Task<ActionResult<PromotionDto>> Promote(PromoteRequest request, CancellationToken ct) => Respond(await school.PromoteAsync(request, ct));
}

[Route("edu/fees")]
public sealed class FeesController(ISchoolService school, IFeeAccountService accounts) : EduControllerBase
{
    [HttpGet("structures")]
    [RequirePermission("edu.students.view", "edu.fees.manage", "edu.fees.bill")]
    public async Task<ActionResult<FeeStructureDto>> Get([FromQuery] string term, [FromQuery] string grade, CancellationToken ct) =>
        Respond(await school.GetFeeStructureAsync(term, grade, ct));

    [HttpPut("structures")]
    [RequirePermission("edu.fees.manage")]
    public async Task<ActionResult<FeeStructureDto>> Set(SetFeeStructureRequest request, CancellationToken ct) => Respond(await school.SetFeeStructureAsync(request, ct));

    /// <summary>A fee slab: the same lines for grades X to Y in a term.</summary>
    [HttpPut("structures/slab")]
    [RequirePermission("edu.fees.manage")]
    public async Task<ActionResult<IReadOnlyList<FeeStructureDto>>> SetSlab(SetFeeSlabRequest request, CancellationToken ct) => Respond(await school.SetFeeSlabAsync(request, ct));

    /// <summary>Starts a term's fees from another term's, optionally raised by a percentage.</summary>
    [HttpPost("structures/copy")]
    [RequirePermission("edu.fees.manage")]
    public async Task<ActionResult<IReadOnlyList<FeeStructureDto>>> Copy(CopyFeeStructuresRequest request, CancellationToken ct) => Respond(await school.CopyFeeStructuresAsync(request, ct));

    /// <summary>Bills each student what they owe for the term and were not yet charged (top-ups after the first run). Safe to rerun.</summary>
    [HttpPost("bill")]
    [RequirePermission("edu.fees.bill")]
    public async Task<ActionResult<BillingRunDto>> Bill(BillFeesRequest request, CancellationToken ct) => Respond(await school.BillFeesAsync(request, ct));

    [HttpGet("options")]
    [RequirePermission("edu.students.view", "edu.fees.manage", "edu.fees.bill")]
    public async Task<ActionResult<FeeOptionsDto>> Options([FromQuery] string term, [FromQuery] string student, CancellationToken ct) =>
        Respond(await accounts.GetOptionsAsync(term, student, ct));

    /// <summary>The student's optional items for the term (replaces the list). The next billing run charges the new ones.</summary>
    [HttpPut("options")]
    [RequirePermission("edu.fees.manage")]
    public async Task<ActionResult<FeeOptionsDto>> SetOptions(SetFeeOptionsRequest request, CancellationToken ct) => Respond(await accounts.SetOptionsAsync(request, ct));

    [HttpGet("bursaries")]
    [RequirePermission("edu.students.view", "edu.fees.manage", "edu.fees.bill")]
    public async Task<ActionResult<IReadOnlyList<BursaryDto>>> Bursaries([FromQuery] string term, CancellationToken ct) => Respond(await accounts.ListBursariesAsync(term, ct));

    [HttpPost("bursaries")]
    [RequirePermission("edu.fees.manage")]
    public async Task<ActionResult<BursaryDto>> AddBursary(AddBursaryRequest request, CancellationToken ct) => Created(await accounts.AddBursaryAsync(request, ct));

    [HttpDelete("bursaries/{term}/{student}/{name}")]
    [RequirePermission("edu.fees.manage")]
    public async Task<IActionResult> RemoveBursary(string term, string student, string name, CancellationToken ct)
    {
        var removed = await accounts.RemoveBursaryAsync(term, student, name, ct);
        return removed.IsSuccess ? NoContent() : ToProblem(removed.Error);
    }

    [HttpGet("statement/{student}")]
    [RequirePermission("edu.students.view", "edu.fees.manage", "edu.fees.bill")]
    public async Task<ActionResult<FeeStatementDto>> Statement(string student, CancellationToken ct) => Respond(await accounts.StatementAsync(student, ct));
}

/// <summary>Daily class registers: the class teacher (or edu.students.manage) takes them.</summary>
[Route("edu/attendance")]
public sealed class AttendanceController(IAttendanceService attendance) : EduControllerBase
{
    [HttpPost]
    [RequirePermission("edu.attendance.take")]
    public async Task<ActionResult<RegisterDto>> Take(TakeRegisterRequest request, CancellationToken ct) => Respond(await attendance.TakeAsync(request, ct));

    [HttpGet]
    [RequirePermission("edu.students.view", "edu.attendance.take")]
    public async Task<ActionResult<RegisterDto>> Register([FromQuery] string stream, [FromQuery] DateOnly date, CancellationToken ct) =>
        Respond(await attendance.RegisterAsync(stream, date, ct));

    [HttpGet("summary")]
    [RequirePermission("edu.students.view", "edu.attendance.take")]
    public async Task<ActionResult<IReadOnlyList<AttendanceSummaryDto>>> Summary([FromQuery] string term, [FromQuery] string? stream, [FromQuery] string? student, CancellationToken ct) =>
        Respond(await attendance.SummaryAsync(term, stream, student, ct));
}

[Route("edu")]
public sealed class ExamsController(IExamService exams) : EduControllerBase
{
    [HttpGet("exams")]
    [RequirePermission("edu.results.view", "edu.exams.manage", "edu.marks.enter")]
    public async Task<ActionResult<IReadOnlyList<ExamDto>>> List([FromQuery] int year, CancellationToken ct) => Ok(await exams.ListExamsAsync(year, ct));

    [HttpPost("exams")]
    [RequirePermission("edu.exams.manage")]
    public async Task<ActionResult<ExamDto>> Create(CreateExamRequest request, CancellationToken ct) => Created(await exams.CreateExamAsync(request, ct));

    [HttpPost("exams/{code}/marks")]
    [RequirePermission("edu.marks.enter", "edu.exams.manage")]
    public async Task<ActionResult<MarksSavedDto>> Marks(string code, EnterMarksRequest request, CancellationToken ct) => Respond(await exams.EnterMarksAsync(code, request, ct));

    [HttpPost("exams/{code}/publish")]
    [RequirePermission("edu.exams.publish")]
    public async Task<ActionResult<ExamDto>> Publish(string code, CancellationToken ct) => Respond(await exams.PublishAsync(code, ct));

    [HttpPost("exams/{code}/reopen")]
    [RequirePermission("edu.exams.publish")]
    public async Task<ActionResult<ExamDto>> Reopen(string code, CancellationToken ct) => Respond(await exams.ReopenAsync(code, ct));

    [HttpGet("combinations")]
    [RequirePermission("edu.results.view", "edu.exams.manage", "edu.marks.enter")]
    public async Task<ActionResult<IReadOnlyList<CombinationDto>>> Combinations([FromQuery] int year, CancellationToken ct) => Ok(await exams.ListCombinationsAsync(year, ct));

    [HttpPost("combinations")]
    [RequirePermission("edu.exams.manage")]
    public async Task<ActionResult<CombinationDto>> CreateCombination(CreateCombinationRequest request, CancellationToken ct) =>
        Created(await exams.CreateCombinationAsync(request, ct));

    /// <summary>Merit list of a grade for an exam or combination code.</summary>
    [HttpGet("results")]
    [RequirePermission("edu.results.view", "edu.exams.manage")]
    public async Task<ActionResult<IReadOnlyList<ResultRowDto>>> Results([FromQuery] string source, [FromQuery] string grade, [FromQuery] string? stream, CancellationToken ct) =>
        Respond(await exams.ResultsAsync(source, grade, stream, ct));

    [HttpGet("results/slip")]
    [RequirePermission("edu.results.view", "edu.exams.manage")]
    public async Task<ActionResult<ResultSlipDto>> Slip([FromQuery] string source, [FromQuery] string admissionNo, CancellationToken ct) =>
        Respond(await exams.SlipAsync(source, admissionNo, ct));
}

[Route("edu/duty-rosters")]
public sealed class DutyRostersController(IBoardingService boarding) : EduControllerBase
{
    /// <summary>Creates the roster and fills it: N teachers per school day or week, fewest duties first, skipping teachers away.</summary>
    [HttpPost]
    [RequirePermission("edu.duty.manage")]
    public async Task<ActionResult<DutyRosterDto>> Create(CreateDutyRosterRequest request, CancellationToken ct) => Created(await boarding.CreateRosterAsync(request, ct));

    [HttpGet("{code}")]
    [RequirePermission("edu.students.view", "edu.duty.manage")]
    public async Task<ActionResult<DutyRosterDto>> Get(string code, CancellationToken ct) => Respond(await boarding.GetRosterAsync(code, ct));

    [HttpPost("{code}/regenerate")]
    [RequirePermission("edu.duty.manage")]
    public async Task<ActionResult<DutyRosterDto>> Regenerate(string code, RegenerateRosterRequest request, CancellationToken ct) => Respond(await boarding.RegenerateAsync(code, request, ct));

    [HttpPost("{code}/swap")]
    [RequirePermission("edu.duty.manage")]
    public async Task<ActionResult<DutyRosterDto>> Swap(string code, SwapDutyRequest request, CancellationToken ct) => Respond(await boarding.SwapAsync(code, request, ct));

    [HttpGet("on-duty")]
    [RequirePermission("edu.students.view", "edu.duty.manage")]
    public async Task<ActionResult<IReadOnlyList<OnDutyDto>>> OnDuty([FromQuery] DateOnly date, CancellationToken ct) => Ok(await boarding.OnDutyAsync(date, ct));
}

[Route("edu/boarding")]
public sealed class BoardingController(IBoardingService boarding) : EduControllerBase
{
    [HttpGet("dormitories")]
    [RequirePermission("edu.students.view", "edu.boarding.manage")]
    public async Task<ActionResult<IReadOnlyList<DormitoryDto>>> Dormitories(CancellationToken ct) => Ok(await boarding.ListDormitoriesAsync(ct));

    [HttpPost("dormitories")]
    [RequirePermission("edu.boarding.manage")]
    public async Task<ActionResult<DormitoryDto>> CreateDormitory(CreateDormitoryRequest request, CancellationToken ct) => Created(await boarding.CreateDormitoryAsync(request, ct));

    [HttpPut("dormitories/{code}")]
    [RequirePermission("edu.boarding.manage")]
    public async Task<ActionResult<DormitoryDto>> ChangeDormitory(string code, ChangeDormitoryRequest request, CancellationToken ct) => Respond(await boarding.ChangeDormitoryAsync(code, request, ct));

    [HttpGet("boarders")]
    [RequirePermission("edu.students.view", "edu.boarding.manage")]
    public async Task<ActionResult<IReadOnlyList<BoarderDto>>> Boarders([FromQuery] string term, [FromQuery] string? dormitory, CancellationToken ct) =>
        Respond(await boarding.ListBoardersAsync(term, dormitory, ct));

    [HttpGet("occupancy")]
    [RequirePermission("edu.students.view", "edu.boarding.manage")]
    public async Task<ActionResult<IReadOnlyList<OccupancyDto>>> Occupancy([FromQuery] string term, CancellationToken ct) => Respond(await boarding.OccupancyAsync(term, ct));

    [HttpPost("allocations")]
    [RequirePermission("edu.boarding.manage")]
    public async Task<ActionResult<BoarderDto>> Allocate(AllocateBedRequest request, CancellationToken ct) => Respond(await boarding.AllocateAsync(request, ct));

    /// <summary>Removes the student's bed for the term (day scholar). Billed fees are not changed.</summary>
    [HttpDelete("allocations/{term}/{admissionNo}")]
    [RequirePermission("edu.boarding.manage")]
    public async Task<ActionResult<bool>> Remove(string term, string admissionNo, CancellationToken ct) => Respond(await boarding.MakeDayScholarAsync(admissionNo, term, ct));

    [HttpPost("roll-over")]
    [RequirePermission("edu.boarding.manage")]
    public async Task<ActionResult<RollOverDto>> RollOver(RollOverRequest request, CancellationToken ct) => Respond(await boarding.RollOverAsync(request, ct));

    [HttpGet("exeats")]
    [RequirePermission("edu.students.view", "edu.boarding.manage")]
    public async Task<ActionResult<IReadOnlyList<ExeatDto>>> OutNow(CancellationToken ct) => Ok(await boarding.OutNowAsync(ct));

    [HttpPost("exeats")]
    [RequirePermission("edu.boarding.manage")]
    public async Task<ActionResult<ExeatDto>> SendOut(CreateExeatRequest request, CancellationToken ct) => Created(await boarding.SendOutAsync(request, ct));

    [HttpPost("exeats/{id:guid}/return")]
    [RequirePermission("edu.boarding.manage")]
    public async Task<ActionResult<ExeatDto>> Return(Guid id, CancellationToken ct) => Respond(await boarding.ReturnAsync(id, ct));
}

[Route("edu/timetables")]
public sealed class TimetablesController(ITimetableService timetables) : EduControllerBase
{
    /// <summary>Settings, lessons per week per stream and subject, teacher unavailability; generated at once unless autoGenerate is false (build by hand).</summary>
    [HttpPost]
    [RequirePermission("edu.timetable.manage")]
    public async Task<ActionResult<TimetableDto>> Create(CreateTimetableRequest request, CancellationToken ct) => Created(await timetables.CreateAsync(request, ct));

    /// <summary>The whole week, or filtered by stream, grade, subject department, teacher or one slot. Drafts only for timetable managers.</summary>
    [HttpGet("{code}")]
    [RequirePermission("edu.students.view", "edu.timetable.manage")]
    public async Task<ActionResult<TimetableDto>> Get(
        string code, [FromQuery] string? stream, [FromQuery] string? grade, [FromQuery] string? department, [FromQuery] string? teacher,
        [FromQuery] int? day, [FromQuery] int? period, CancellationToken ct) =>
        Respond(await timetables.GetAsync(code, new(stream, grade, department, teacher, day, period), ct));

    /// <summary>The signed-in teacher's own week; with a date, also the cover they take and the cover for their lessons.</summary>
    [HttpGet("{code}/mine")]
    public async Task<ActionResult<MyTimetableDto>> Mine(string code, [FromQuery] DateOnly? date, CancellationToken ct) => Respond(await timetables.MineAsync(code, date, ct));

    [HttpPost("{code}/generate")]
    [RequirePermission("edu.timetable.manage")]
    public async Task<ActionResult<TimetableDto>> Generate(string code, GenerateTimetableRequest request, CancellationToken ct) => Respond(await timetables.GenerateAsync(code, request, ct));

    [HttpPost("{code}/lessons")]
    [RequirePermission("edu.timetable.manage")]
    public async Task<ActionResult<TimetableDto>> AddLesson(string code, AddLessonRequest request, CancellationToken ct) => Respond(await timetables.AddLessonAsync(code, request, ct));

    [HttpDelete("{code}/lessons/{stream}/{day:int}/{period:int}")]
    [RequirePermission("edu.timetable.manage")]
    public async Task<ActionResult<TimetableDto>> RemoveLesson(string code, string stream, int day, int period, CancellationToken ct) =>
        Respond(await timetables.RemoveLessonAsync(code, stream, day, period, ct));

    [HttpPost("{code}/move")]
    [RequirePermission("edu.timetable.manage")]
    public async Task<ActionResult<TimetableDto>> Move(string code, MoveLessonRequest request, CancellationToken ct) => Respond(await timetables.MoveAsync(code, request, ct));

    [HttpPost("{code}/publish")]
    [RequirePermission("edu.timetable.manage")]
    public async Task<ActionResult<TimetableDto>> Publish(string code, CancellationToken ct) => Respond(await timetables.PublishAsync(code, ct));

    /// <summary>Teacher away From..To: each of their lessons gets a free teacher (same subject first, fewest covers).</summary>
    [HttpPost("{code}/cover")]
    [RequirePermission("edu.timetable.manage")]
    public async Task<ActionResult<IReadOnlyList<CoverDto>>> Cover(string code, CoverRequest request, CancellationToken ct) => Respond(await timetables.PlanCoverAsync(code, request, ct));

    [HttpGet("{code}/cover")]
    [RequirePermission("edu.students.view", "edu.timetable.manage")]
    public async Task<ActionResult<IReadOnlyList<CoverDto>>> Covers(string code, [FromQuery] DateOnly date, CancellationToken ct) => Respond(await timetables.CoversAsync(code, date, ct));
}

/// <summary>Lists the screens choose from, corrections to the set-up, and removing what was never used.</summary>
[Route("edu")]
public sealed class SchoolDeskController(SchoolDeskService desk) : EduControllerBase
{
    /// <summary>Empty lists for what the user may not set up.</summary>
    [HttpGet("choices")]
    [RequirePermission("edu.students.view", "edu.setup.manage", "edu.results.view", "edu.marks.enter", "edu.exams.manage", "edu.fees.manage", "edu.fees.bill",
        "edu.duty.manage", "edu.boarding.manage", "edu.timetable.manage", "edu.attendance.take")]
    public async Task<ActionResult<SchoolChoicesDto>> Choices(CancellationToken ct) => Ok(await desk.ChoicesAsync(ct));

    [HttpPut("terms/{code}")]
    [RequirePermission("edu.setup.manage")]
    public async Task<ActionResult<TermDto>> ChangeTerm(string code, ChangeTermRequest request, CancellationToken ct) => Respond(await desk.ChangeTermAsync(code, request, ct));

    [HttpPut("grades/{code}")]
    [RequirePermission("edu.setup.manage")]
    public async Task<ActionResult<GradeDto>> ChangeGrade(string code, ChangeGradeRequest request, CancellationToken ct) => Respond(await desk.ChangeGradeAsync(code, request, ct));

    [HttpPut("streams/{code}")]
    [RequirePermission("edu.setup.manage")]
    public async Task<ActionResult<StreamDto>> ChangeStream(string code, ChangeStreamRequest request, CancellationToken ct) => Respond(await desk.ChangeStreamAsync(code, request, ct));

    [HttpPut("subjects/{code}")]
    [RequirePermission("edu.setup.manage")]
    public async Task<ActionResult<SubjectDto>> ChangeSubject(string code, ChangeSubjectRequest request, CancellationToken ct) => Respond(await desk.ChangeSubjectAsync(code, request, ct));

    /// <summary>Every grade's fees in a term.</summary>
    [HttpGet("fees/structures/list")]
    [RequirePermission("edu.students.view", "edu.fees.manage", "edu.fees.bill")]
    public async Task<ActionResult<IReadOnlyList<FeeStructureDto>>> FeeStructures([FromQuery] string term, CancellationToken ct) => Respond(await desk.FeeStructuresAsync(term, ct));

    [HttpGet("fees/billed")]
    [RequirePermission("edu.students.view", "edu.fees.manage", "edu.fees.bill")]
    public async Task<ActionResult<IReadOnlyList<BilledStudentDto>>> Billed([FromQuery] string term, CancellationToken ct) => Respond(await desk.BilledAsync(term, ct));

    [HttpGet("exams/{code}")]
    [RequirePermission("edu.results.view", "edu.exams.manage", "edu.marks.enter")]
    public async Task<ActionResult<ExamDetailDto>> Exam(string code, CancellationToken ct) => Respond(await desk.ExamAsync(code, ct));

    [HttpPut("exams/{code}")]
    [RequirePermission("edu.exams.manage")]
    public async Task<ActionResult<ExamDto>> ChangeExam(string code, ChangeExamRequest request, CancellationToken ct) => Respond(await desk.ChangeExamAsync(code, request, ct));

    [HttpDelete("exams/{code}")]
    [RequirePermission("edu.exams.manage")]
    public async Task<IActionResult> RemoveExam(string code, CancellationToken ct) => Removed(await desk.RemoveExamAsync(code, ct));

    /// <summary>For the subject's teacher (or an exam manager): the stream's students and their marks so far.</summary>
    [HttpGet("exams/{code}/marks")]
    [RequirePermission("edu.marks.enter", "edu.exams.manage")]
    public async Task<ActionResult<MarkSheetDto>> MarkSheet(string code, [FromQuery] string stream, [FromQuery] string subject, CancellationToken ct) =>
        Respond(await desk.MarkSheetAsync(code, stream, subject, ct));

    [HttpDelete("combinations/{code}")]
    [RequirePermission("edu.exams.manage")]
    public async Task<IActionResult> RemoveCombination(string code, CancellationToken ct) => Removed(await desk.RemoveCombinationAsync(code, ct));

    [HttpGet("duty-rosters")]
    [RequirePermission("edu.students.view", "edu.duty.manage")]
    public async Task<ActionResult<IReadOnlyList<DutyRosterSummaryDto>>> Rosters(CancellationToken ct) => Ok(await desk.RostersAsync(ct));

    [HttpDelete("duty-rosters/{code}")]
    [RequirePermission("edu.duty.manage")]
    public async Task<IActionResult> RemoveRoster(string code, CancellationToken ct) => Removed(await desk.RemoveRosterAsync(code, ct));

    /// <summary>Drafts only for those who make timetables.</summary>
    [HttpGet("timetables")]
    [RequirePermission("edu.students.view", "edu.timetable.manage")]
    public async Task<ActionResult<IReadOnlyList<TimetableSummaryDto>>> Timetables(CancellationToken ct) => Ok(await desk.TimetablesAsync(ct));

    [HttpDelete("timetables/{code}")]
    [RequirePermission("edu.timetable.manage")]
    public async Task<IActionResult> RemoveTimetable(string code, CancellationToken ct) => Removed(await desk.RemoveTimetableAsync(code, ct));
}
