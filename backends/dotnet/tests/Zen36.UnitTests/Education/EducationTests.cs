using System.Linq.Expressions;
using Microsoft.Extensions.Options;
using Zen36.Modules.Education;
using Zen36.Modules.Education.Application;
using Zen36.Modules.Education.Domain;
using Zen36.Modules.Identity.Contracts;
using Zen36.Modules.Ledger.Contracts;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Reporting;

namespace Zen36.UnitTests.Education;

/// <summary>
/// School pack with in-memory fakes: Grade 6 East/West, a CAT (out of 50) and an end-term exam, a 30/70 term
/// combination, positions in stream and grade, reports, fee billing per student and promotion. SQL needs PostgreSQL (TEST_LOG).
/// </summary>
public sealed class EducationTests
{
    private readonly Store store = new();
    private readonly Ledger ledger = new();
    private readonly User user = new() { Name = "registrar", Permissions = { ExamService.ManageExams } };
    private readonly EducationOptions options = new() { CurrencyCode = "KES", ReceivableAccountCode = "1110" };

    private static CancellationToken Ct => CancellationToken.None;

    private SchoolService School => new(store, store, ledger, ledger, user, new Clock(), Options.Create(options));

    private ExamService Exams => new(store, store, user, new Clock(), Options.Create(options));

    private BoardingService Boarding => new(store, store, user, new Clock());

    private TimetableService Timetables => new(store, store, user, new Clock());

    private FeeAccountService Accounts => new(store, store, user);

    private AttendanceService Attendance => new(store, store, user, new Clock());

    private SchoolDeskService Desk => new(store, store, new Names(), new Names(), new Names(), user, new Clock(), Options.Create(options));

    private static T Ok<T>(Result<T> result)
    {
        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null);
        return result.Value;
    }

    private async Task SetUpAsync()
    {
        var s = School;
        Ok(await s.CreateTermAsync(new("2027-T1", 2027, 1, "Term 1 2027", new(2027, 1, 6), new(2027, 4, 4)), Ct));
        Ok(await s.CreateGradeAsync(new("G6", "Grade 6", 6), Ct));
        Ok(await s.CreateGradeAsync(new("G7", "Grade 7", 7), Ct));
        Ok(await s.CreateStreamAsync(new("G6E", "G6", "East", null), Ct));
        Ok(await s.CreateStreamAsync(new("G6W", "G6", "West", null), Ct));
        Ok(await s.CreateStreamAsync(new("G7E", "G7", "East", null), Ct));
        Assert.Equal("edu.exists", (await s.CreateStreamAsync(new("G6E", "G6", "North", null), Ct)).Error.Code);
        Ok(await s.CreateSubjectAsync(new("MATH", "Mathematics"), Ct));
        Ok(await s.CreateSubjectAsync(new("ENG", "English"), Ct));
        Ok(await s.CreateScaleAsync(new("STD", "Standard", [new(80, "A", 12, "Excellent"), new(70, "B", 9, "Good"), new(60, "C", 6, null), new(50, "D", 3, null), new(0, "E", 1, "Improve")]), Ct));
        foreach (var (adm, stream, first) in new[] { ("A1", "G6E", "Amina"), ("A2", "G6E", "Brian"), ("B1", "G6W", "Chao"), ("B2", "G6W", "Dida") })
        {
            Ok(await s.AdmitAsync(new(adm, stream, 2027, new(2027, 1, 6), first, "Otieno", null, "F", null, "Parent", "0700000000", null), Ct));
        }

        Ok(await s.AssignTeacherAsync(new(2027, "G6E", "MATH", "T01", "Mary W", "mary"), Ct));
        Ok(await s.AssignTeacherAsync(new(2027, "G6W", "MATH", "T01", "Mary W", "mary"), Ct));
        Ok(await s.AssignTeacherAsync(new(2027, "G6E", "ENG", "T02", "John K", "john"), Ct));
        Ok(await s.AssignTeacherAsync(new(2027, "G6W", "ENG", "T04", "Ruth N", null), Ct));
        Ok(await s.AssignTeacherAsync(new(2027, "G6E", null, "T03", "Peter O", null), Ct));
        Ok(await s.AssignTeacherAsync(new(2027, "G6W", null, "T04", "Ruth N", null), Ct));

        var e = Exams;
        Ok(await e.CreateExamAsync(new("CAT1", "CAT 1", "2027-T1", new(2027, 2, 10), 50, "STD"), Ct));
        Ok(await e.CreateExamAsync(new("END1", "End of term 1", "2027-T1", new(2027, 3, 30), 100, "STD"), Ct));
        Ok(await e.EnterMarksAsync("CAT1", new("MATH", "G6E", [new("A1", 40), new("A2", 30)]), Ct));
        Ok(await e.EnterMarksAsync("CAT1", new("MATH", "G6W", [new("B1", 45), new("B2", 30)]), Ct));
        Ok(await e.EnterMarksAsync("CAT1", new("ENG", "G6E", [new("A1", 35), new("A2", 25)]), Ct));
        Ok(await e.EnterMarksAsync("CAT1", new("ENG", "G6W", [new("B1", 40)]), Ct)); // B2 missed it
        Ok(await e.EnterMarksAsync("END1", new("MATH", "G6E", [new("A1", 70), new("A2", 70)]), Ct));
        Ok(await e.EnterMarksAsync("END1", new("MATH", "G6W", [new("B1", 70), new("B2", 70)]), Ct));
        Ok(await e.EnterMarksAsync("END1", new("ENG", "G6E", [new("A1", 70), new("A2", 50)]), Ct));
        Ok(await e.EnterMarksAsync("END1", new("ENG", "G6W", [new("B1", 70), new("B2", 70)]), Ct));
        Ok(await e.CreateCombinationAsync(new("T1-2027", "Term 1 2027", 2027, "2027-T1", "STD", [new("CAT1", 30), new("END1", 70)]), Ct));
    }

    [Fact]
    public async Task Positions_in_stream_and_grade_with_ties_and_publishing()
    {
        await SetUpAsync();
        var cat = Ok(await Exams.ResultsAsync("cat1", "G6", null, Ct));
        Assert.Equal(["B1", "A1", "B2", "A2"], cat.Select(r => r.AdmissionNo));
        Assert.Equal((75m, "B", 2, 1), (cat[1].Mean, cat[1].MeanGrade, cat[1].GradePosition, cat[1].StreamPosition)); // A1: (80 + 70) / 2
        Assert.Equal((60m, 1), (cat[2].Mean, cat[2].Subjects)); // B2: average of the one subject sat

        var end = Ok(await Exams.ResultsAsync("END1", "G6", null, Ct));
        Assert.Equal([1, 1, 1, 4], end.Select(r => r.GradePosition)); // three tie at 70: 1, 1, 1, 4

        user.Permissions.Clear(); // a teacher, not an exam manager
        Assert.Equal("edu.not_published", (await Exams.ResultsAsync("CAT1", "G6", null, Ct)).Error.Code);
        user.Permissions.Add(ExamService.ManageExams);
        Ok(await Exams.PublishAsync("CAT1", Ct));
        Assert.Equal("edu.exam_not_open", (await Exams.EnterMarksAsync("CAT1", new("ENG", "G6W", [new("B2", 20)]), Ct)).Error.Code);
        user.Permissions.Clear();
        Assert.Equal(4, Ok(await Exams.ResultsAsync("CAT1", "G6", null, Ct)).Count);
        Assert.Equal("edu.not_published", (await Exams.ResultsAsync("T1-2027", "G6", null, Ct)).Error.Code); // END1 still open
    }

    [Fact]
    public async Task Only_the_subject_teacher_enters_their_marks()
    {
        await SetUpAsync();
        user.Permissions.Clear();
        user.Name = "john";
        Assert.Equal("edu.not_your_class", (await Exams.EnterMarksAsync("END1", new("MATH", "G6E", [new("A1", 71)]), Ct)).Error.Code);
        Ok(await Exams.EnterMarksAsync("END1", new("ENG", "G6E", [new("A1", 72)]), Ct));
        Ok(await Exams.EnterMarksAsync("END1", new("ENG", "G6W", [new("B1", 72)]), Ct)); // Ruth has no sign-in: anyone with marks.enter
        Assert.Equal("edu.invalid", (await Exams.EnterMarksAsync("END1", new("ENG", "G6E", [new("B1", 50)]), Ct)).Error.Code); // not in East
        Assert.Equal("edu.invalid", (await Exams.EnterMarksAsync("END1", new("ENG", "G6E", [new("A2", 101)]), Ct)).Error.Code);
        Assert.Equal((0, 1), Ok(await Exams.EnterMarksAsync("END1", new("ENG", "G6E", [new("A1", null)]), Ct)) is var r ? (r.Saved, r.Removed) : default);
    }

    [Fact]
    public async Task Term_combination_slip_and_reports()
    {
        await SetUpAsync();
        Ok(await Exams.PublishAsync("CAT1", Ct));
        Ok(await Exams.PublishAsync("END1", Ct));

        var combo = Ok(await Exams.ResultsAsync("T1-2027", "G6", null, Ct));
        Assert.Equal(["B1", "A1", "B2", "A2"], combo.Select(r => r.AdmissionNo));
        Assert.Equal([74.5m, 71.5m, 68.5m, 58.5m], combo.Select(r => r.Mean)); // B2's English is END1 alone (missed CAT1)

        var slip = Ok(await Exams.SlipAsync("T1-2027", "a1", Ct));
        Assert.Equal(("East", "Peter O", 1, 2, 2, 4), (slip.StreamName, slip.ClassTeacher, slip.StreamPosition, slip.StreamCount, slip.GradePosition, slip.GradeCount));
        var math = slip.Subjects.Single(s => s.SubjectCode == "MATH");
        Assert.Equal((73m, "B", "Mary W", 2), (math.Score, math.Grade, math.Teacher, math.GradePosition)); // 0.3 x 80 + 0.7 x 70

        var reports = new EduReportSource(Exams, store, Boarding, Timetables, Attendance);
        var streams = Ok(await reports.RunAsync("edu.stream_ranking", Args(("source", "T1-2027"), ("grade", "G6")), Ct));
        Assert.Equal(new object?[] { 1, "West", "Ruth N", 2, 71.5m, "B", 3.25m }, streams.Rows[0]); // leading stream; grade mean 68.25
        Assert.Equal(new object?[] { 2, "East", "Peter O", 2, 65m, "C", -3.25m }, streams.Rows[1]);

        var teachers = Ok(await reports.RunAsync("edu.teacher_performance", Args(("source", "T1-2027")), Ct));
        var mary = teachers.Rows.Single(r => (string?)r[2] == "Mary W");
        Assert.Equal(new object?[] { "G6", "Mathematics", "Mary W", "T01", "East, West", 4, 70.75m, "B", 0m, 1 }, mary); // both streams together
        var english = teachers.Rows.Where(r => (string?)r[1] == "English").ToList();
        Assert.Equal(["Ruth N", "John K"], english.Select(r => (string?)r[2])); // West 71.5 beats East 60

        var classTeachers = Ok(await reports.RunAsync("edu.class_teacher_performance", Args(("source", "T1-2027"), ("grade", "G6")), Ct));
        Assert.Equal((object)"Ruth N", classTeachers.Rows[0][3]);

        var trend = Ok(await reports.RunAsync("edu.student_trend", Args(("admissionNo", "A1"), ("year", 2027m)), Ct));
        Assert.Equal(["CAT 1", "End of term 1", "Term 1 2027"], trend.Rows.Select(r => (string?)r[0]));
        Assert.Equal([75m, 70m, 71.5m], trend.Rows.Select(r => (decimal)r[2]!));
        Assert.Equal((object)(-5m), trend.Rows[1][8]);

        var gradeTrend = Ok(await reports.RunAsync("edu.grade_trend", Args(("grade", "G6"), ("year", 2027m)), Ct));
        Assert.Equal((object)"West", gradeTrend.Rows[0][5]); // CAT 1: West 72.5 vs East 65
    }

    [Fact]
    public async Task Fees_bill_each_student_once_and_lock_the_structure()
    {
        await SetUpAsync();
        Assert.Equal("edu.not_found", (await School.BillFeesAsync(new("2027-T1", null), Ct)).Error.Code); // no structure yet
        Ok(await School.SetFeeStructureAsync(new("2027-T1", "G6", [new("Tuition", "4100", 25_000), new("Lunch", "4110", 6_500)]), Ct));

        options.ReceivableAccountCode = "";
        Assert.Equal("edu.fees_not_configured", (await School.BillFeesAsync(new("2027-T1", "G6"), Ct)).Error.Code);
        options.ReceivableAccountCode = "1110";

        var run = Ok(await School.BillFeesAsync(new("2027-T1", "G6"), Ct));
        Assert.Equal((4, 0, 126_000m), (run.Billed, run.AlreadyBilled, run.Amount));
        Assert.Equal(["SA1", "SA2", "SB1", "SB2"], ledger.Customers.Order());
        var invoice = ledger.Invoices.Single(i => i.CustomerCode == "SA1");
        Assert.Equal(("FEES-2027-T1-A1", 2, "edu"), (invoice.Reference, invoice.Lines.Count, invoice.SourceModule));

        Assert.Equal((0, 4), Ok(await School.BillFeesAsync(new("2027-T1", null), Ct)) is var again ? (again.Billed, again.AlreadyBilled) : default);
        Assert.Equal(4, ledger.Invoices.Count);
        Assert.Equal("edu.structure_billed", (await School.SetFeeStructureAsync(new("2027-T1", "G6", [new("Tuition", "4100", 1)]), Ct)).Error.Code);

        // AR has the invoice but our record was lost (crash after CreateInvoice): found by reference, not billed twice.
        Ok(await School.AdmitAsync(new("A3", "G6E", 2027, new(2027, 1, 20), "Esi", "Mwangi", null, "F", null, null, null, null), Ct));
        ledger.Invoices.Add(new("SA3", new(2027, 1, 20), "FEES-2027-T1-A3", "earlier", [], "edu"));
        Assert.Equal(1, Ok(await School.BillFeesAsync(new("2027-T1", "G6"), Ct)).Billed);
        Assert.Equal(5, ledger.Invoices.Count);
    }

    [Fact]
    public async Task Promotion_moves_up_by_stream_name_and_graduates_the_top_grade()
    {
        await SetUpAsync();
        Ok(await School.AdmitAsync(new("C1", "G7E", 2027, new(2027, 1, 6), "Faith", "Njeri", null, "F", null, null, null, null), Ct));
        Ok(await School.LeaveAsync("A2", new(StudentStatus.Left, new(2027, 6, 1)), Ct));

        var p = Ok(await School.PromoteAsync(new(2027), Ct));
        Assert.Equal((2028, 1, 1), (p.ToYear, p.Promoted, p.Graduated)); // A1 to G7 East; C1 graduates
        Assert.Equal(["B1", "B2"], p.Unplaced); // no Grade 7 West stream
        Assert.Equal("G7E", Ok(await School.GetStudentAsync("A1", Ct)).StreamCode);
        Assert.Equal(StudentStatus.Graduated, Ok(await School.GetStudentAsync("C1", Ct)).Status);
        Assert.Equal(0, Ok(await School.PromoteAsync(new(2027), Ct)).Promoted); // rerun changes nothing
    }

    [Fact]
    public async Task Duty_roster_rotates_fairly_around_leave_and_swaps()
    {
        await SetUpAsync();
        var roster = Ok(await Boarding.CreateRosterAsync(new("TOD-T1", "Teacher on duty T1", "2027-T1", new(2027, 1, 11), new(2027, 1, 22), 2, DutySlotLength.Day,
            null, [new("t02", new(2027, 1, 11), new(2027, 1, 15))]), Ct)); // pool = the 4 teachers assigned in 2027
        Assert.Equal(10, roster.Slots.Count); // two school weeks
        Assert.Empty(roster.ShortSlots);
        Assert.All(roster.Slots.Take(5), s => Assert.DoesNotContain(s.Teachers, t => t.StaffNo == "T02"));
        var counts = roster.Slots.SelectMany(s => s.Teachers).GroupBy(t => t.StaffNo).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal([5, 5, 5, 5], counts.Values); // T02 catches up in week two

        var replanned = Ok(await Boarding.RegenerateAsync("TOD-T1", new(new(2027, 1, 18), null, [new("T01", new(2027, 1, 18), new(2027, 1, 22))]), Ct));
        Assert.All(replanned.Slots.Skip(5), s => Assert.DoesNotContain(s.Teachers, t => t.StaffNo == "T01"));
        Assert.Equal(10, replanned.Slots.Count);

        Ok(await Boarding.SwapAsync("TOD-T1", new(new(2027, 1, 19), replanned.Slots[6].Teachers[0].StaffNo, "T09", "Guest Teacher"), Ct));
        Assert.Contains(await Boarding.OnDutyAsync(new(2027, 1, 19), Ct), d => d.StaffNo == "T09");
        Assert.Equal("edu.invalid", (await Boarding.SwapAsync("TOD-T1", new(new(2027, 1, 19), "T09", replanned.Slots[6].Teachers[1].StaffNo, "X"), Ct)).Error.Code);

        var weekly = Ok(await Boarding.CreateRosterAsync(new("TOD-W", "Weekly", "2027-T1", null, null, 4, DutySlotLength.Week, null, null), Ct));
        Assert.Equal((new DateOnly(2027, 1, 6), new DateOnly(2027, 1, 10)), (weekly.Slots[0].From, weekly.Slots[0].To)); // Wed to Sun, then Mon-Sun
        Assert.Equal(new DateOnly(2027, 4, 4), weekly.Slots[^1].To);
        Assert.Equal("edu.invalid", (await Boarding.CreateRosterAsync(new("TOD-X", "Too many", "2027-T1", null, null, 5, DutySlotLength.Day, null, null), Ct)).Error.Code);

        var report = Ok(await new EduReportSource(Exams, store, Boarding, Timetables, Attendance).RunAsync("edu.duty_roster", Args(("roster", "TOD-T1")), Ct));
        Assert.Equal(10, report.Rows.Count);
    }

    [Fact]
    public async Task Boarding_beds_boarders_only_fees_and_exeats()
    {
        await SetUpAsync();
        Ok(await School.CreateTermAsync(new("2027-T2", 2027, 2, "Term 2 2027", new(2027, 5, 3), new(2027, 8, 6)), Ct));
        Ok(await Boarding.CreateDormitoryAsync(new("KIL", "Kilimanjaro", "F", 2, null), Ct));
        Ok(await Boarding.CreateDormitoryAsync(new("SIM", "Simba", "M", 40, null), Ct));
        Ok(await Boarding.AllocateAsync(new("A1", "2027-T1", "KIL", "1"), Ct));
        Assert.Equal("edu.invalid", (await Boarding.AllocateAsync(new("B1", "2027-T1", "KIL", "1"), Ct)).Error.Code); // bed taken
        Ok(await Boarding.AllocateAsync(new("B1", "2027-T1", "KIL", "2"), Ct));
        Assert.Equal("edu.invalid", (await Boarding.AllocateAsync(new("A2", "2027-T1", "KIL", null), Ct)).Error.Code); // full
        Assert.Equal("edu.invalid", (await Boarding.AllocateAsync(new("A2", "2027-T1", "SIM", null), Ct)).Error.Code); // boys only
        Ok(await Boarding.AllocateAsync(new("A1", "2027-T1", "KIL", "3"), Ct)); // moving bed in a full dorm is fine
        Assert.Equal([("KIL", 2, 0)], Ok(await Boarding.OccupancyAsync("2027-T1", Ct)).Where(o => o.DormitoryCode == "KIL").Select(o => (o.DormitoryCode, o.Occupied, o.Free)));

        Ok(await School.SetFeeStructureAsync(new("2027-T1", "G6", [new("Tuition", "4100", 25_000), new("Boarding", "4120", 20_000, BoardersOnly: true)]), Ct));
        Assert.Equal(140_000m, Ok(await School.BillFeesAsync(new("2027-T1", "G6"), Ct)).Amount); // 4 x 25,000 + 2 boarders x 20,000
        Assert.Single(ledger.Invoices.Single(i => i.CustomerCode == "SA2").Lines);

        var exeat = Ok(await Boarding.SendOutAsync(new("A1", new(2027, 1, 12, 17, 0, 0, TimeSpan.Zero), "Dental appointment", "Mother"), Ct));
        Assert.Equal("edu.invalid", (await Boarding.SendOutAsync(new("A1", new(2027, 1, 13, 17, 0, 0, TimeSpan.Zero), "Again", null), Ct)).Error.Code);
        Assert.Equal("edu.invalid", (await Boarding.SendOutAsync(new("A2", new(2027, 1, 12, 17, 0, 0, TimeSpan.Zero), "Day scholar", null), Ct)).Error.Code);
        Assert.False(Assert.Single(await Boarding.OutNowAsync(Ct)).Overdue);
        Assert.NotNull(Ok(await Boarding.ReturnAsync(exeat.Id, Ct)).ReturnedAt);
        Assert.Empty(await Boarding.OutNowAsync(Ct));

        Ok(await School.LeaveAsync("B1", new(StudentStatus.Left, new(2027, 4, 1)), Ct));
        var roll = Ok(await Boarding.RollOverAsync(new("2027-T1", "2027-T2"), Ct));
        Assert.Equal((1, 0), (roll.Copied, roll.AlreadyAllocated));
        Assert.Equal(["B1"], roll.NotCopied); // left the school
        Assert.Equal("3", Assert.Single(Ok(await Boarding.ListBoardersAsync("2027-T2", null, Ct))).BedNo);
        Ok(await Boarding.MakeDayScholarAsync("A1", "2027-T2", Ct));
        Assert.Empty(Ok(await Boarding.ListBoardersAsync("2027-T2", null, Ct)));
    }

    [Fact]
    public async Task Fee_slabs_optional_bus_bursaries_and_top_ups()
    {
        await SetUpAsync();
        var slab = Ok(await School.SetFeeSlabAsync(new("2027-T1", "G7", "G6", [new("Tuition", "4100", 25_000), new("Bus - Route A", "4130", 8_000, Optional: true),
            new("Bus - Route B", "4130", 10_000, Optional: true), new("Boarding", "4120", 20_000, BoardersOnly: true)]), Ct));
        Assert.Equal(["G6", "G7"], slab.Select(f => f.GradeCode));

        Assert.Equal("edu.invalid", (await Accounts.SetOptionsAsync(new("2027-T1", "A1", ["Swimming"]), Ct)).Error.Code);
        Assert.Equal(["BUS - ROUTE A"], Ok(await Accounts.SetOptionsAsync(new("2027-T1", "A1", ["bus - route a"]), Ct)).Taken);
        Assert.Equal("edu.invalid", (await Accounts.AddBursaryAsync(new("2027-T1", "A2", "Both", 10, 100), Ct)).Error.Code);
        Ok(await Accounts.AddBursaryAsync(new("2027-T1", "A2", "County bursary", 50, null), Ct));
        Ok(await Accounts.AddBursaryAsync(new("2027-T1", "B1", "Full scholarship", null, 30_000), Ct));
        Ok(await Accounts.AddBursaryAsync(new("2027-T1", "B2", "Sibling", 10, null), Ct));
        Assert.Equal(3, Ok(await Accounts.ListBursariesAsync("2027-T1", Ct)).Count);

        // A1 25,000 + bus 8,000; A2 half of 25,000; B1 fully covered (no invoice, 5,000 of the scholarship left); B2 22,500.
        var run = Ok(await School.BillFeesAsync(new("2027-T1", "G6"), Ct));
        Assert.Equal((4, 0, 68_000m, 40_000m), (run.Billed, run.AlreadyBilled, run.Amount, run.Discount));
        Assert.Equal(3, ledger.Invoices.Count);
        Assert.Equal(2, ledger.Invoices.Single(i => i.CustomerCode == "SA1").Lines.Count);

        // After billing: B1 becomes a boarder, A2 takes the Route B bus. The next run bills only that, as top-ups.
        Ok(await Boarding.CreateDormitoryAsync(new("KIL", "Kilimanjaro", "F", 40, null), Ct));
        Ok(await Boarding.AllocateAsync(new("B1", "2027-T1", "KIL", null), Ct));
        Ok(await Accounts.SetOptionsAsync(new("2027-T1", "A2", ["Bus - Route B"]), Ct));
        var topUp = Ok(await School.BillFeesAsync(new("2027-T1", null), Ct));
        Assert.Equal((2, 2, 20_000m), (topUp.Billed, topUp.AlreadyBilled, topUp.Amount)); // B1 20,000 - 5,000 left; A2 half of 10,000
        Assert.Equal(15_000m, Assert.Single(ledger.Invoices.Single(i => i.Reference == "FEES-2027-T1-B1-2").Lines).UnitPrice);
        Assert.Equal(0, Ok(await School.BillFeesAsync(new("2027-T1", null), Ct)).Billed);
        Assert.Equal("edu.item_billed", (await Accounts.SetOptionsAsync(new("2027-T1", "A2", []), Ct)).Error.Code);

        var statement = Ok(await Accounts.StatementAsync("B1", Ct));
        Assert.Equal((2, 15_000m, 30_000m), (statement.Invoices.Count, statement.Billed, statement.Discount));
        Assert.Null(statement.Invoices[0].InvoiceNumber);
        Assert.Equal(["TUITION"], statement.Invoices[0].Items.Select(i => i.Description.ToUpperInvariant()));

        Assert.Equal("edu.structure_billed", (await School.SetFeeSlabAsync(new("2027-T1", "G6", "G7", [new("Tuition", "4100", 1)]), Ct)).Error.Code);
        Ok(await School.CreateTermAsync(new("2027-T2", 2027, 2, "Term 2 2027", new(2027, 5, 3), new(2027, 8, 6)), Ct));
        var copied = Ok(await School.CopyFeeStructuresAsync(new("2027-T1", "2027-T2", 10), Ct));
        Assert.Equal(2, copied.Count);
        Assert.Equal([27_500m, 22_000m, 11_000m, 8_800m], copied[0].Lines.Select(l => l.Amount));
        Assert.True(copied[0].Lines[3].Optional);
        Assert.Empty(Ok(await School.CopyFeeStructuresAsync(new("2027-T1", "2027-T2", null), Ct))); // already there
    }

    [Fact]
    public async Task Attendance_register_by_the_class_teacher_and_term_summary()
    {
        await SetUpAsync();
        TakeRegisterRequest Day(int day, params (string Adm, AttendanceStatus Status)[] marks) =>
            new("G6E", new(2027, 1, day), [.. marks.Select(m => new AttendanceInput(m.Adm, m.Status, m.Status == AttendanceStatus.Absent ? "Sick" : null))]);

        Assert.Equal("edu.not_class_teacher", (await Attendance.TakeAsync(Day(8, ("A1", AttendanceStatus.Present)), Ct)).Error.Code);
        user.Permissions.Add(AttendanceService.ManageStudents);
        Assert.Equal("edu.invalid", (await Attendance.TakeAsync(Day(11, ("A1", AttendanceStatus.Present)), Ct)).Error.Code); // future
        Assert.Equal("edu.invalid", (await Attendance.TakeAsync(Day(8, ("B1", AttendanceStatus.Present)), Ct)).Error.Code); // other stream

        var register = Ok(await Attendance.TakeAsync(Day(8, ("A1", AttendanceStatus.Present)), Ct));
        Assert.Equal((1, 0, 1), (register.Present, register.Absent, register.NotMarked));
        register = Ok(await Attendance.TakeAsync(Day(8, ("A2", AttendanceStatus.Absent)), Ct));
        Assert.Equal((1, 1, 0, "Sick"), (register.Present, register.Absent, register.NotMarked, register.Students[1].Note));
        Ok(await Attendance.TakeAsync(Day(8, ("A2", AttendanceStatus.Late)), Ct)); // retaken: updated, not doubled
        Ok(await Attendance.TakeAsync(Day(7, ("A1", AttendanceStatus.Present), ("A2", AttendanceStatus.Absent)), Ct));

        var summary = Ok(await Attendance.SummaryAsync("2027-T1", "G6E", null, Ct));
        Assert.Equal([("A1", 2, 100m), ("A2", 2, 50m)], summary.Select(a => (a.AdmissionNo, a.Days, a.Rate)));
        Assert.Equal((1, 1), (summary[1].Late, summary[1].Absent));
        Assert.Single(Ok(await Attendance.SummaryAsync("2027-T1", null, "A2", Ct)));

        var report = Ok(await new EduReportSource(Exams, store, Boarding, Timetables, Attendance).RunAsync("edu.attendance", Args(("term", "2027-T1")), Ct));
        Assert.Equal("A2", report.Rows[0][1]);
    }

    private async Task TimetableSetUpAsync()
    {
        await SetUpAsync();
        Ok(await School.CreateSubjectAsync(new("SCI", "Science", "Sciences"), Ct));
        Ok(await School.AssignTeacherAsync(new(2027, "G6E", "SCI", "T03", "Peter O", "peter"), Ct));
        Ok(await School.AssignTeacherAsync(new(2027, "G6W", "SCI", "T03", "Peter O", "peter"), Ct));
        user.Permissions.Add(TimetableService.ManageTimetables);
    }

    private static void AssertNoClashes(IReadOnlyList<LessonDto> lessons)
    {
        Assert.Equal(lessons.Count, lessons.Select(l => (l.Day, l.Period, l.StreamCode)).Distinct().Count());
        Assert.Equal(lessons.Count, lessons.Select(l => (l.Day, l.Period, l.StaffNo)).Distinct().Count());
        Assert.All(lessons.GroupBy(l => (l.Day, l.StreamCode, l.SubjectCode)), g => Assert.True(g.Count() <= 2));
    }

    [Fact]
    public async Task Timetable_generates_a_clash_free_week_and_moves_by_hand()
    {
        await TimetableSetUpAsync();
        var tt = Ok(await Timetables.CreateAsync(new("TT-T1", "Term 1 timetable", "2027-T1", 5, 4, 2, 0,
            [new("G6E", "MATH", 6), new("G6E", "ENG", 5), new("G6E", "SCI", 4), new("G6W", "MATH", 6), new("G6W", "ENG", 5), new("G6W", "SCI", 4)],
            [new("T01", 5, null), new("T03", 1, 1)]), Ct)); // Mary off on Fridays; Peter busy Monday first period
        Assert.Empty(tt.Unplaced);
        Assert.Equal(30, tt.Lessons.Count);
        AssertNoClashes(tt.Lessons);
        Assert.DoesNotContain(tt.Lessons, l => l.StaffNo == "T01" && l.Day == 5);
        Assert.DoesNotContain(tt.Lessons, l => l.StaffNo == "T03" && l.Day == 1 && l.Period == 1);
        Assert.Equal(8, Ok(await Timetables.GetAsync("TT-T1", new(Department: "sciences"), Ct)).Lessons.Count);
        Assert.Equal(15, Ok(await Timetables.GetAsync("TT-T1", new(Stream: "G6W"), Ct)).Lessons.Count);
        Assert.Equal(30, Ok(await Timetables.GetAsync("TT-T1", new(Grade: "G6"), Ct)).Lessons.Count);
        Assert.Equal(2, Ok(await Timetables.GetAsync("TT-T1", new(Day: 1, Period: 2), Ct)).Lessons.Count);

        var maths = tt.Lessons.First(l => l.StreamCode == "G6E" && l.StaffNo == "T01");
        Assert.Equal("edu.invalid", (await Timetables.MoveAsync("TT-T1", new("G6E", maths.Day, maths.Period, 5, 1), Ct)).Error.Code); // Mary is off on Friday

        var moved = false;
        foreach (var target in tt.Lessons.Where(l => l.StreamCode == "G6E" && l.Day != maths.Day))
        {
            if ((await Timetables.MoveAsync("TT-T1", new("G6E", maths.Day, maths.Period, target.Day, target.Period), Ct)) is { IsSuccess: true } swapped)
            {
                AssertNoClashes(swapped.Value.Lessons);
                Assert.Equal("MATH", swapped.Value.Lessons.Single(l => l.StreamCode == "G6E" && l.Day == target.Day && l.Period == target.Period).SubjectCode);
                Assert.Equal(target.SubjectCode, swapped.Value.Lessons.Single(l => l.StreamCode == "G6E" && l.Day == maths.Day && l.Period == maths.Period).SubjectCode);
                moved = true;
                break;
            }
        }

        Assert.True(moved);
        Assert.Equal(30, Ok(await Timetables.GenerateAsync("TT-T1", new(7), Ct)).Lessons.Count); // another seed, another valid week
    }

    [Fact]
    public async Task Timetable_built_by_hand_then_the_rest_filled_in()
    {
        await TimetableSetUpAsync();
        var tt = Ok(await Timetables.CreateAsync(new("TT-M", "By hand", "2027-T1", 5, 4, 2, 0, [new("G6E", "MATH", 3)], null, AutoGenerate: false), Ct));
        Assert.Empty(tt.Lessons);
        Assert.Equal(3, Assert.Single(tt.Unplaced).Lessons);

        Ok(await Timetables.AddLessonAsync("TT-M", new("G6E", "MATH", 1, 1, null), Ct));
        Assert.Equal("edu.invalid", (await Timetables.AddLessonAsync("TT-M", new("G6W", "MATH", 1, 1, null), Ct)).Error.Code); // Mary is busy
        Assert.Equal("edu.invalid", (await Timetables.AddLessonAsync("TT-M", new("G6E", "ENG", 1, 1, null), Ct)).Error.Code); // G6E is busy
        var withExtra = Ok(await Timetables.AddLessonAsync("TT-M", new("G6W", "SCI", 1, 1, null), Ct)); // not required, still allowed
        Assert.Equal(2, Assert.Single(withExtra.Unplaced).Lessons);

        var filled = Ok(await Timetables.GenerateAsync("TT-M", new(null, KeepExisting: true), Ct));
        Assert.Empty(filled.Unplaced);
        Assert.Equal(4, filled.Lessons.Count);
        Assert.Contains(filled.Lessons, l => l is { StreamCode: "G6E", Day: 1, Period: 1, SubjectCode: "MATH" }); // hand-placed lesson kept
        Assert.Equal(3, Ok(await Timetables.RemoveLessonAsync("TT-M", "G6W", 1, 1, Ct)).Lessons.Count);
    }

    [Fact]
    public async Task Teachers_see_their_published_week_and_cover_for_a_colleague_away()
    {
        await TimetableSetUpAsync();
        Ok(await Timetables.CreateAsync(new("TT-T1", "Term 1", "2027-T1", 5, 4, 2, 0,
            [new("G6E", "MATH", 6), new("G6E", "ENG", 5), new("G6E", "SCI", 4), new("G6W", "MATH", 6), new("G6W", "ENG", 5), new("G6W", "SCI", 4)], null), Ct));
        user.Permissions.Clear();
        user.Name = "mary";
        Assert.Equal("edu.not_published", (await Timetables.MineAsync("TT-T1", null, Ct)).Error.Code);
        user.Permissions.Add(TimetableService.ManageTimetables);
        Ok(await Timetables.PublishAsync("TT-T1", Ct));
        user.Permissions.Clear();
        var mine = Ok(await Timetables.MineAsync("TT-T1", null, Ct));
        Assert.Equal(("T01", 12), (mine.StaffNo, mine.Lessons.Count));
        Assert.All(mine.Lessons, l => Assert.Equal("MATH", l.SubjectCode));

        var monday = new DateOnly(2027, 1, 11);
        var covers = Ok(await Timetables.PlanCoverAsync("TT-T1", new("T01", monday, monday), Ct));
        var all = Ok(await Timetables.GetAsync("TT-T1", new(), Ct)).Lessons;
        Assert.Equal(all.Count(l => l.StaffNo == "T01" && l.Day == 1), covers.Count);
        Assert.All(covers, c =>
        {
            Assert.NotNull(c.CoverStaffNo);
            Assert.DoesNotContain(all, l => l.Day == 1 && l.Period == c.Period && l.StaffNo == c.CoverStaffNo); // free that period
        });
        Assert.Equal(covers.Count, Ok(await Timetables.MineAsync("TT-T1", monday, Ct)).CoveredForMe.Count);

        user.Name = covers[0].CoverStaffNo switch { "T02" => "john", "T03" => "peter", _ => "nobody" };
        if (user.Name != "nobody")
        {
            Assert.Contains(Ok(await Timetables.MineAsync("TT-T1", monday, Ct)).Covering, c => c.Period == covers[0].Period);
        }

        Assert.Equal(covers.Count, Ok(await Timetables.PlanCoverAsync("TT-T1", new("T01", monday, monday), Ct)).Count); // replanning replaces, not doubles
        Assert.Equal(covers.Count, Ok(await Timetables.CoversAsync("TT-T1", monday, Ct)).Count);
        var report = Ok(await new EduReportSource(Exams, store, Boarding, Timetables, Attendance).RunAsync("edu.timetable", Args(("timetable", "TT-T1"), ("teacher", "T01")), Ct));
        Assert.Equal(12, report.Rows.Count);
    }

    [Fact]
    public async Task Set_up_is_corrected_but_an_exam_stays_inside_its_term()
    {
        await SetUpAsync();
        Assert.Equal("edu.invalid", (await Desk.ChangeTermAsync("2027-t1", new("Term 1", new(2027, 3, 1), new(2027, 4, 4)), Ct)).Error.Code);
        Assert.Equal(new DateOnly(2027, 4, 9), Ok(await Desk.ChangeTermAsync("2027-t1", new("Term 1", new(2027, 1, 6), new(2027, 4, 9)), Ct)).EndDate);

        Assert.Equal("edu.exists", (await Desk.ChangeStreamAsync("G6E", new("West", null, true), Ct)).Error.Code);
        Assert.False(Ok(await Desk.ChangeStreamAsync("G6E", new("Eastern", null, false), Ct)).IsActive);
        Assert.Equal(2, Ok(await Desk.ChangeGradeAsync("G6", new("Class 6", 6, true), Ct)).Streams.Count);
        Assert.Equal("Sciences", Ok(await Desk.ChangeSubjectAsync("MATH", new("Maths", "Sciences", true), Ct)).Department);

        Assert.Equal("edu.invalid", (await Desk.ChangeExamAsync("CAT1", new("Cat", new(2027, 6, 1), "STD"), Ct)).Error.Code);
        Assert.Equal("Opener", Ok(await Desk.ChangeExamAsync("CAT1", new("Opener", new(2027, 1, 20), "std"), Ct)).Name);
        Ok(await Exams.PublishAsync("CAT1", Ct));
        Assert.Equal("edu.exam_not_open", (await Desk.ChangeExamAsync("CAT1", new("Late", new(2027, 1, 20), "STD"), Ct)).Error.Code);
    }

    [Fact]
    public async Task Mark_sheets_count_what_is_entered_and_open_for_their_teacher_only()
    {
        await SetUpAsync();
        Ok(await School.CreateSubjectAsync(new("ART", "Art"), Ct));
        Ok(await Exams.CreateExamAsync(new("CAT3", "Cat 3", "2027-T1", new(2027, 2, 10), 50, "STD"), Ct));
        Ok(await Exams.EnterMarksAsync("CAT3", new("MATH", "G6E", [new("A1", 40)]), Ct));
        Ok(await Exams.EnterMarksAsync("CAT3", new("ART", "G6W", [new("B1", 30)]), Ct)); // nobody teaches it: listed because it has marks

        user.Permissions.Clear();
        user.Permissions.Add("edu.marks.enter");
        user.Name = "mary";
        var sheets = Ok(await Desk.ExamAsync("cat3", Ct)).Sheets;
        Assert.Equal([("G6E", "ENG", 0, 2, false), ("G6E", "MATH", 1, 2, true), ("G6W", "ART", 1, 2, true), ("G6W", "ENG", 0, 2, true), ("G6W", "MATH", 0, 2, true)],
            sheets.Select(s => (s.StreamCode, s.SubjectCode, s.Entered, s.Students, s.CanEnter)));
        var sheet = Ok(await Desk.MarkSheetAsync("CAT3", "g6e", "math", Ct));
        Assert.Equal([("A1", 40m), ("A2", null)], sheet.Students.Select(s => (s.AdmissionNo, s.Score)));
        Assert.Equal("edu.not_your_class", (await Desk.MarkSheetAsync("CAT3", "G6E", "ENG", Ct)).Error.Code);
    }

    [Fact]
    public async Task Only_what_was_never_used_can_be_removed()
    {
        await SetUpAsync();
        user.Permissions.Add(TimetableService.ManageTimetables);
        foreach (var code in new[] { "CAT2", "WRONG" })
        {
            Ok(await Exams.CreateExamAsync(new(code, code, "2027-T1", new(2027, 2, 10), 50, "STD"), Ct));
        }

        Ok(await Exams.CreateCombinationAsync(new("T1", "Term 1", 2027, "2027-T1", "STD", [new("CAT1", 50), new("CAT2", 50)]), Ct));
        Assert.Equal("edu.in_use", (await Desk.RemoveExamAsync("CAT1", Ct)).Error.Code);
        Assert.True((await Desk.RemoveExamAsync("WRONG", Ct)).IsSuccess);
        Assert.True((await Desk.RemoveCombinationAsync("T1", Ct)).IsSuccess);
        Assert.Equal(["CAT1", "CAT2", "END1"], (await Exams.ListExamsAsync(2027, Ct)).Select(e => e.Code).Order());

        // Today is 10 January: the first roster has started, the second has not.
        Ok(await Boarding.CreateRosterAsync(new("DUTY1", "Now", "2027-T1", null, null, 1, DutySlotLength.Week, [new("T1", "Mary")], null), Ct));
        Ok(await Boarding.CreateRosterAsync(new("DUTY2", "Later", "2027-T1", new(2027, 2, 1), null, 1, DutySlotLength.Week, [new("T1", "Mary")], null), Ct));
        Assert.Equal("edu.in_use", (await Desk.RemoveRosterAsync("DUTY1", Ct)).Error.Code);
        Assert.True((await Desk.RemoveRosterAsync("DUTY2", Ct)).IsSuccess);
        Assert.Equal("DUTY1", Assert.Single(await Desk.RostersAsync(Ct)).Code);

        Ok(await School.AssignTeacherAsync(new(2027, "G6E", "MATH", "T1", "Mary", "mary"), Ct));
        Ok(await Timetables.CreateAsync(new("TT1", "Draft", "2027-T1", 5, 6, 2, 6, [new("G6E", "MATH", 5)], null), Ct));
        Ok(await Timetables.CreateAsync(new("TT2", "Final", "2027-T1", 5, 6, 2, 6, [new("G6E", "MATH", 5)], null), Ct));
        Ok(await Timetables.PublishAsync("TT2", Ct));
        Assert.Equal("edu.in_use", (await Desk.RemoveTimetableAsync("TT2", Ct)).Error.Code);
        user.Permissions.Remove(TimetableService.ManageTimetables);
        Assert.Equal(("TT2", 5, 5), Assert.Single((await Desk.TimetablesAsync(Ct)).Select(t => (t.Code, t.Lessons, t.Required)))); // no drafts
        Assert.True((await Desk.RemoveTimetableAsync("TT1", Ct)).IsSuccess);
    }

    [Fact]
    public async Task Choices_only_for_what_the_user_sets_up()
    {
        user.Permissions.Clear();
        var none = await Desk.ChoicesAsync(Ct);
        Assert.True(none.FeesReady);
        Assert.Empty(none.Users);
        Assert.Empty(none.Campuses);
        Assert.Empty(none.IncomeAccounts);
        user.Permissions.UnionWith(["edu.setup.manage", "edu.fees.manage"]);
        options.ReceivableAccountCode = "";
        var all = await Desk.ChoicesAsync(Ct);
        Assert.False(all.FeesReady);
        Assert.Equal(("mary", "NRB", "4800"), (Assert.Single(all.Users).Code, Assert.Single(all.Campuses).Code, Assert.Single(all.IncomeAccounts).Code));
    }

    [Fact]
    public void Combine_weights_parts_and_skips_missed_ones()
    {
        var (s1, math, cat, end) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var scores = ResultsEngine.Combine([new(cat, 30, 50), new(end, 70, 100)], [new Mark(cat, s1, math, 40), new Mark(end, s1, math, 70)]);
        Assert.Equal(73m, Assert.Single(scores).Score);
        Assert.Equal(70m, Assert.Single(ResultsEngine.Combine([new(cat, 30, 50), new(end, 70, 100)], [new Mark(end, s1, math, 70)])).Score);
    }

    private static ReportArgs Args(params (string Key, object Value)[] values) => new(values.ToDictionary(v => v.Key, v => (object?)v.Value));

    private sealed class Store : IEducationRepository, IEducationUnitOfWork
    {
        private readonly List<Entity> rows = [];

        public Task<List<T>> ListAsync<T>(Expression<Func<T, bool>>? where, CancellationToken cancellationToken)
            where T : Entity
        {
            var test = where?.Compile() ?? (_ => true);
            return Task.FromResult(rows.OfType<T>().Where(test).ToList());
        }

        public void Add<T>(T entity)
            where T : Entity => rows.Add(entity);

        public void Remove<T>(T entity)
            where T : Entity => rows.Remove(entity);

        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<Result<T>> InTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken cancellationToken) => work(cancellationToken);

        public Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken) => Task.FromResult(true);
    }

    private sealed class Ledger : IReceivablesService, ICustomerDirectory
    {
        public List<string> Customers { get; } = [];

        public List<CreateArInvoiceCommand> Invoices { get; } = [];

        public Task<Result> EnsureCustomerAsync(EnsureCustomerCommand command, CancellationToken cancellationToken)
        {
            if (!Customers.Contains(command.Code))
            {
                Customers.Add(command.Code);
            }

            return Task.FromResult(Result.Success());
        }

        public Task<Result<ArInvoiceCreated>> CreateInvoiceAsync(CreateArInvoiceCommand command, CancellationToken cancellationToken)
        {
            Invoices.Add(command);
            return Task.FromResult(Result<ArInvoiceCreated>.Success(new(Guid.NewGuid(), $"INV-{Invoices.Count:000}", command.Lines.Sum(l => l.Quantity * l.UnitPrice), false)));
        }

        public Task<CustomerInfo?> GetCustomerAsync(string customerCode, CancellationToken cancellationToken) => Task.FromResult<CustomerInfo?>(null);

        public Task<CustomerCredit?> GetCreditAsync(string customerCode, CancellationToken cancellationToken) => Task.FromResult<CustomerCredit?>(null);

        public Task<ExistingArInvoice?> FindInvoiceAsync(string customerCode, string reference, CancellationToken cancellationToken) =>
            Task.FromResult(Invoices.FirstOrDefault(i => i.CustomerCode == customerCode && i.Reference == reference) is { } i
                ? new ExistingArInvoice(Guid.NewGuid(), "INV-OLD", i.Lines.Sum(l => l.Quantity * l.UnitPrice), false)
                : null);
    }

    private sealed class Names : IUserDirectory, IOrganisation, IAccountList
    {
        private static readonly OrgUnitInfo[] units = [new("NRB", "Nairobi", "Branch", null, true), new("OPS", "Operations", "Department", "NRB", true)];

        Task<IReadOnlyList<UserNameInfo>> IUserDirectory.ListActiveAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<UserNameInfo>>([new("mary", "Mary Teacher")]);

        Task<IReadOnlyList<LedgerAccountInfo>> IAccountList.ListActiveAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<LedgerAccountInfo>>([new("4800", "School fees", "Income", true), new("1100", "Receivables", "Asset", true)]);

        public Task<IReadOnlyList<OrgUnitInfo>> ListAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<OrgUnitInfo>>(units);

        public Task<OrgUnitInfo?> FindAsync(string code, CancellationToken cancellationToken) => Task.FromResult(units.FirstOrDefault(u => u.Code == code));

        public Task<IReadOnlyList<string>> WithDescendantsAsync(string code, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<string>>([code]);
    }

    private sealed class User : ICurrentUser
    {
        public string Name { get; set; } = string.Empty;

        public HashSet<string> Permissions { get; } = [];

        public string? UserName => Name;

        public bool HasPermission(string permission) => Permissions.Contains(permission);
    }

    private sealed class Clock : IClock
    {
        public DateTimeOffset UtcNow => new(2027, 1, 10, 9, 0, 0, TimeSpan.Zero);
    }
}
