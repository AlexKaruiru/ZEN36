using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Ledger.Infrastructure;

namespace Zen36.IntegrationTests;

/// <summary>
/// The schools pack through the API on PostgreSQL: term, grade and streams, admissions, a boarder, a fee structure with
/// boarders-only and optional lines, a bursary, billing into AR (safe to rerun), fee statements; an exam with marks,
/// ranked results and a result slip, publish locks the marks; attendance; and the SQL guards.
/// </summary>
[Trait("Category", "Integration")]
public sealed class EducationApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Maker => As("maker");

    private HttpClient As(string user)
    {
        var client = fixture.Factory.CreateClient();
        client.DefaultRequestHeaders.Add(HttpCurrentUser.DevUserHeader, user);
        return client;
    }

    private static async Task<JsonElement> Expect(HttpResponseMessage response, params HttpStatusCode[] status)
    {
        var text = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(status.Contains(response.StatusCode), $"{(int)response.StatusCode} {response.StatusCode}: {text}");
        return text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone();
    }

    private static readonly HttpStatusCode[] Saved = [HttpStatusCode.OK, HttpStatusCode.Created];

    private async Task<bool> SqlRefused(string sql)
    {
        using var scope = fixture.Factory.Services.CreateScope();
        try
        {
            await scope.ServiceProvider.GetRequiredService<LedgerDbContext>().Database.ExecuteSqlRawAsync(sql, Ct);
            return false;
        }
        catch (PostgresException)
        {
            return true;
        }
    }

    private async Task Admit(string no, string stream, string first, string last, string gender) =>
        await Expect(await Maker.PostAsJsonAsync("/api/v1/edu/students", new
        {
            admissionNo = no, streamCode = stream, year = 2026, admittedOn = "2026-09-01", firstName = first, lastName = last, otherNames = (string?)null, gender,
            dateOfBirth = (string?)"2014-03-01", guardianName = "Parent", guardianPhone = "+254700000000", guardianEmail = (string?)null,
        }, Ct), Saved);

    private async Task Marks(string subject, string stream, params (string No, decimal? Score)[] marks) =>
        await Expect(await Maker.PostAsJsonAsync("/api/v1/edu/exams/MID1/marks", new
        {
            subjectCode = subject, streamCode = stream, marks = marks.Select(x => new { admissionNo = x.No, score = x.Score }).ToArray(),
        }, Ct), Saved);

    [Fact]
    public async Task School_term_from_admission_to_fees_results_and_attendance()
    {
        var m = Maker;
        foreach (var (code, type) in new[] { ("1100", "Asset"), ("4100", "Income"), ("4110", "Income"), ("4120", "Income") })
        {
            await Expect(await m.PostAsJsonAsync("/api/v1/ledger/accounts", new { code, name = $"Account {code}", type }, Ct), HttpStatusCode.Created);
        }

        await Expect(await m.PostAsJsonAsync("/api/v1/ledger/currencies", new { code = "KES", name = "Kenya shilling", decimalPlaces = 2, isBase = true }, Ct), HttpStatusCode.Created);

        await Expect(await m.PostAsJsonAsync("/api/v1/edu/terms", new { code = "2026-T3", year = 2026, number = 3, name = "Term 3 2026", startDate = "2026-09-01", endDate = "2026-12-31" }, Ct), Saved);
        await Expect(await m.PostAsJsonAsync("/api/v1/edu/grades", new { code = "G7", name = "Grade 7", level = 7 }, Ct), Saved);
        await Expect(await m.PostAsJsonAsync("/api/v1/edu/streams", new { code = "7E", gradeCode = "G7", name = "7 East", campus = (string?)null }, Ct), Saved);
        await Expect(await m.PostAsJsonAsync("/api/v1/edu/streams", new { code = "7W", gradeCode = "G7", name = "7 West", campus = (string?)null }, Ct), Saved);
        await Expect(await m.PostAsJsonAsync("/api/v1/edu/subjects", new { code = "MAT", name = "Mathematics", department = "Sciences" }, Ct), Saved);
        await Expect(await m.PostAsJsonAsync("/api/v1/edu/subjects", new { code = "ENG", name = "English", department = "Languages" }, Ct), Saved);
        await Admit("A001", "7E", "Amina", "Hassan", "F");
        await Admit("A002", "7E", "Brian", "Kip", "M");
        await Admit("A003", "7W", "Carol", "Njeri", "F");
        Assert.False((await m.PostAsJsonAsync("/api/v1/edu/students", new
        {
            admissionNo = "a001", streamCode = "7W", year = 2026, admittedOn = "2026-09-01", firstName = "Dup", lastName = "Licate", otherNames = (string?)null, gender = (string?)null,
            dateOfBirth = (string?)null, guardianName = (string?)null, guardianPhone = (string?)null, guardianEmail = (string?)null,
        }, Ct)).IsSuccessStatusCode);

        // ---- Boarding: A001 boards this term.
        await Expect(await m.PostAsJsonAsync("/api/v1/edu/boarding/dormitories", new { code = "D1", name = "Elgon", gender = (string?)"F", capacity = 1, campus = (string?)null }, Ct), Saved);
        await Expect(await m.PostAsJsonAsync("/api/v1/edu/boarding/allocations", new { admissionNo = "A001", termCode = "2026-T3", dormitoryCode = "D1", bedNo = (string?)"1" }, Ct), Saved);
        Assert.False((await m.PostAsJsonAsync("/api/v1/edu/boarding/allocations", new { admissionNo = "A003", termCode = "2026-T3", dormitoryCode = "D1", bedNo = (string?)"2" }, Ct))
            .IsSuccessStatusCode); // full

        // ---- Fees: tuition for all, boarding for boarders, transport for those who opt in; a 50% bursary for A003.
        await Expect(await m.PutAsJsonAsync("/api/v1/edu/fees/structures", new
        {
            termCode = "2026-T3", gradeCode = "G7", lines = new object[]
            {
                new { description = "Tuition", incomeAccountCode = "4100", amount = 20_000m, boardersOnly = false, optional = false },
                new { description = "Boarding", incomeAccountCode = "4110", amount = 15_000m, boardersOnly = true, optional = false },
                new { description = "Transport", incomeAccountCode = "4120", amount = 5_000m, boardersOnly = false, optional = true },
            },
        }, Ct), Saved);
        await Expect(await m.PutAsJsonAsync("/api/v1/edu/fees/options", new { termCode = "2026-T3", admissionNo = "A002", items = new[] { "Transport" } }, Ct), Saved);
        await Expect(await m.PostAsJsonAsync("/api/v1/edu/fees/bursaries", new { termCode = "2026-T3", admissionNo = "A003", name = "County bursary", percent = (decimal?)50m, amount = (decimal?)null }, Ct), Saved);

        var billed = await Expect(await m.PostAsJsonAsync("/api/v1/edu/fees/bill", new { termCode = "2026-T3", gradeCode = (string?)null }, Ct), Saved);
        Assert.True(billed.GetProperty("failed").GetArrayLength() == 0, billed.GetRawText());
        Assert.Equal((3, 10_000m), (billed.GetProperty("billed").GetInt32(), billed.GetProperty("discount").GetDecimal()));
        var rerun = await Expect(await m.PostAsJsonAsync("/api/v1/edu/fees/bill", new { termCode = "2026-T3", gradeCode = (string?)null }, Ct), Saved);
        Assert.Equal((0, 3), (rerun.GetProperty("billed").GetInt32(), rerun.GetProperty("alreadyBilled").GetInt32()));

        var a1 = await Expect(await m.GetAsync("/api/v1/edu/fees/statement/A001", Ct), HttpStatusCode.OK);
        var a2 = await Expect(await m.GetAsync("/api/v1/edu/fees/statement/A002", Ct), HttpStatusCode.OK);
        var a3 = await Expect(await m.GetAsync("/api/v1/edu/fees/statement/A003", Ct), HttpStatusCode.OK);
        Assert.Equal(35_000m, a1.GetProperty("billed").GetDecimal()); // tuition + boarding
        Assert.Equal(25_000m, a2.GetProperty("billed").GetDecimal()); // tuition + transport
        Assert.Equal(10_000m, a3.GetProperty("discount").GetDecimal());
        var customer = a1.GetProperty("customerCode").GetString();
        await Expect(await m.GetAsync($"/api/v1/ledger/ar/customers/{customer}", Ct), HttpStatusCode.OK); // the student is an AR customer

        // ---- Exam: marks, ranking, slip; publishing locks the marks.
        await Expect(await m.PostAsJsonAsync("/api/v1/edu/grading-scales", new
        {
            code = "STD", name = "Standard", bands = new[]
            {
                new { min = 80m, grade = "A", points = 12m, remark = (string?)"Excellent" }, new { min = 60m, grade = "B", points = 9m, remark = (string?)"Good" },
                new { min = 40m, grade = "C", points = 6m, remark = (string?)"Fair" }, new { min = 0m, grade = "E", points = 1m, remark = (string?)"Weak" },
            },
        }, Ct), Saved);
        await Expect(await m.PostAsJsonAsync("/api/v1/edu/exams", new { code = "MID1", name = "Mid term", termCode = "2026-T3", satOn = "2026-11-20", outOf = 100m, scaleCode = "STD" }, Ct), Saved);
        await Marks("MAT", "7E", ("A001", 90m), ("A002", 55m));
        await Marks("ENG", "7E", ("A001", 70m), ("A002", 65m));
        await Marks("MAT", "7W", ("A003", 85m));
        await Marks("ENG", "7W", ("A003", 81m));
        Assert.False((await m.PostAsJsonAsync("/api/v1/edu/exams/MID1/marks", new
        {
            subjectCode = "MAT", streamCode = "7E", marks = new[] { new { admissionNo = "A001", score = (decimal?)120m } },
        }, Ct)).IsSuccessStatusCode); // above out-of

        var results = await Expect(await m.GetAsync("/api/v1/edu/results?source=MID1&grade=G7", Ct), HttpStatusCode.OK);
        var order = results.EnumerateArray().OrderBy(r => r.GetProperty("gradePosition").GetInt32()).Select(r => r.GetProperty("admissionNo").GetString()).ToList();
        Assert.Equal(["A003", "A001", "A002"], order); // means 83, 80, 60
        var top = results.EnumerateArray().Single(r => r.GetProperty("admissionNo").GetString() == "A003");
        Assert.Equal((83m, "A"), (top.GetProperty("mean").GetDecimal(), top.GetProperty("meanGrade").GetString()));
        var slip = await Expect(await m.GetAsync("/api/v1/edu/results/slip?source=MID1&admissionNo=A002", Ct), HttpStatusCode.OK);
        Assert.Equal((2, 2), (slip.GetProperty("streamPosition").GetInt32(), slip.GetProperty("streamCount").GetInt32()));

        await Expect(await m.PostAsync("/api/v1/edu/exams/MID1/publish", null, Ct), Saved);
        Assert.False((await m.PostAsJsonAsync("/api/v1/edu/exams/MID1/marks", new
        {
            subjectCode = "MAT", streamCode = "7E", marks = new[] { new { admissionNo = "A002", score = (decimal?)95m } },
        }, Ct)).IsSuccessStatusCode);
        Assert.True(await SqlRefused("UPDATE edu.marks SET score = 99"));

        // ---- Lists and corrections for the screens; only what was never used can be removed.
        const string edu = "/api/v1/edu";
        Assert.True((await Expect(await m.GetAsync($"{edu}/choices", Ct), HttpStatusCode.OK)).GetProperty("incomeAccounts").GetArrayLength() >= 3);
        Assert.Equal(3, (await Expect(await m.GetAsync($"{edu}/fees/billed?term=2026-T3", Ct), HttpStatusCode.OK)).GetArrayLength());
        Assert.Equal(1, (await Expect(await m.GetAsync($"{edu}/fees/structures/list?term=2026-T3", Ct), HttpStatusCode.OK)).GetArrayLength());
        var sheets = (await Expect(await m.GetAsync($"{edu}/exams/MID1", Ct), HttpStatusCode.OK)).GetProperty("sheets");
        Assert.Equal(4, sheets.GetArrayLength());
        var sheet = await Expect(await m.GetAsync($"{edu}/exams/MID1/marks?stream=7E&subject=MAT", Ct), HttpStatusCode.OK);
        Assert.Equal([90m, 55m], sheet.GetProperty("students").EnumerateArray().Select(s => s.GetProperty("score").GetDecimal()));
        await Expect(await m.PutAsJsonAsync($"{edu}/terms/2026-T3", new { name = "Third term", startDate = "2026-09-01", endDate = "2026-12-31" }, Ct), HttpStatusCode.OK);
        await Expect(await m.PutAsJsonAsync($"{edu}/grades/G7", new { name = "Grade seven", level = 7, isActive = true }, Ct), HttpStatusCode.OK);
        await Expect(await m.PutAsJsonAsync($"{edu}/streams/7E", new { name = "East", campus = (string?)null, isActive = true }, Ct), HttpStatusCode.OK);
        await Expect(await m.PutAsJsonAsync($"{edu}/subjects/ENG", new { name = "English", department = "Languages", isActive = true }, Ct), HttpStatusCode.OK);
        await Expect(await m.PostAsJsonAsync($"{edu}/exams", new { code = "CAT9", name = "Cat", termCode = "2026-T3", satOn = "2026-11-21", outOf = 30m, scaleCode = "STD" }, Ct), Saved);
        await Expect(await m.PostAsJsonAsync($"{edu}/combinations", new
        {
            code = "TERM3", name = "Term 3", year = 2026, termCode = "2026-T3", scaleCode = "STD", parts = new[] { new { examCode = "MID1", weight = 70m }, new { examCode = "CAT9", weight = 30m } },
        }, Ct), Saved);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await m.DeleteAsync($"{edu}/exams/CAT9", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await m.DeleteAsync($"{edu}/exams/MID1", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await m.DeleteAsync($"{edu}/combinations/TERM3", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await m.DeleteAsync($"{edu}/exams/CAT9", Ct)).StatusCode);
        Assert.True(await SqlRefused("DELETE FROM edu.exams WHERE code = 'MID1'"));

        await Expect(await m.PostAsJsonAsync($"{edu}/teachers", new { year = 2026, streamCode = "7E", subjectCode = "MAT", staffNo = "T1", teacherName = "Mary", userName = (string?)null }, Ct), Saved);
        foreach (var code in new[] { "TT1", "TT2" })
        {
            await Expect(await m.PostAsJsonAsync($"{edu}/timetables", new
            {
                code, name = code, termCode = "2026-T3", daysPerWeek = 5, periodsPerDay = 6, maxSubjectPerDay = 1, teacherMaxPerDay = 6,
                requirements = new[] { new { streamCode = "7E", subjectCode = "MAT", lessonsPerWeek = 5 } }, unavailable = new[] { new { staffNo = "T1", day = 1, period = 1 } },
            }, Ct), Saved);
        }

        await Expect(await m.PostAsync($"{edu}/timetables/TT2/publish", null, Ct), HttpStatusCode.OK);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await m.DeleteAsync($"{edu}/timetables/TT2", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await m.DeleteAsync($"{edu}/timetables/TT1", Ct)).StatusCode);
        Assert.Equal(5, (await Expect(await m.GetAsync($"{edu}/timetables", Ct), HttpStatusCode.OK)).EnumerateArray().Single().GetProperty("lessons").GetInt32());
        Assert.True(await SqlRefused("DELETE FROM edu.timetable_requirements"));
        Assert.True(await SqlRefused("DELETE FROM edu.timetables"));

        await Expect(await m.PostAsJsonAsync($"{edu}/terms", new { code = "2099-T1", year = 2099, number = 1, name = "Far", startDate = "2099-01-05", endDate = "2099-04-03" }, Ct), Saved);
        foreach (var (code, term) in new[] { ("D3", "2026-T3"), ("DFAR", "2099-T1") })
        {
            await Expect(await m.PostAsJsonAsync($"{edu}/duty-rosters", new { code, name = code, termCode = term, teachersPerSlot = 1, slotLength = "Week", teachers = new[] { new { staffNo = "T1", name = "Mary" } } }, Ct), Saved);
        }

        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await m.DeleteAsync($"{edu}/duty-rosters/D3", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await m.DeleteAsync($"{edu}/duty-rosters/DFAR", Ct)).StatusCode);
        Assert.Equal(1, (await Expect(await m.GetAsync($"{edu}/duty-rosters", Ct), HttpStatusCode.OK)).GetArrayLength());

        // ---- Attendance.
        await Expect(await m.PostAsJsonAsync("/api/v1/edu/attendance", new
        {
            streamCode = "7E", date = "2026-12-07", marks = new[] { new { admissionNo = "A001", status = "Present", note = (string?)null }, new { admissionNo = "A002", status = "Late", note = (string?)"Bus" } },
        }, Ct), Saved);
        await Expect(await m.PostAsJsonAsync("/api/v1/edu/attendance", new
        {
            streamCode = "7E", date = "2026-12-08", marks = new[] { new { admissionNo = "A001", status = "Present", note = (string?)null }, new { admissionNo = "A002", status = "Absent", note = (string?)null } },
        }, Ct), Saved);
        var summary = await Expect(await m.GetAsync("/api/v1/edu/attendance/summary?term=2026-T3&stream=7E", Ct), HttpStatusCode.OK);
        var brian = summary.EnumerateArray().Single(s => s.GetProperty("admissionNo").GetString() == "A002");
        Assert.Equal((2, 1, 1), (brian.GetProperty("days").GetInt32(), brian.GetProperty("late").GetInt32(), brian.GetProperty("absent").GetInt32()));

        // ---- Updates on tables behind the shared key guards (these failed on PostgreSQL before edu/009).
        await Expect(await m.PutAsJsonAsync("/api/v1/edu/boarding/dormitories/D1", new { capacity = 40, isActive = true }, Ct), HttpStatusCode.OK);
        var exeat = await Expect(await m.PostAsJsonAsync("/api/v1/edu/boarding/exeats", new
        {
            admissionNo = "A001", expectedBack = "2027-02-01T18:00:00+03:00", reason = "Medical", collectedBy = (string?)"Mother",
        }, Ct), Saved);
        var returned = await Expect(await m.PostAsync($"/api/v1/edu/boarding/exeats/{exeat.GetProperty("id").GetGuid()}/return", null, Ct), HttpStatusCode.OK);
        Assert.NotEqual(JsonValueKind.Null, returned.GetProperty("returnedAt").ValueKind);
        Assert.True(await SqlRefused("UPDATE edu.exeats SET reason = 'changed'")); // returned: kept as is
        Assert.True(await SqlRefused("UPDATE edu.dormitories SET code = 'D9'"));
        Assert.True(await SqlRefused("UPDATE edu.exams SET out_of = 50"));
        Assert.False(await SqlRefused("UPDATE edu.subjects SET name = 'Maths' WHERE code = 'MAT'"));

        Assert.True(await SqlRefused("UPDATE edu.students SET admission_no = 'Z001' WHERE admission_no = 'A001'"));
        Assert.True(await SqlRefused("DELETE FROM edu.students WHERE admission_no = 'A003'"));
        Assert.True(await SqlRefused("UPDATE edu.fee_lines SET amount = 1"));
        Assert.True(await SqlRefused("DELETE FROM edu.fee_billings"));
        Assert.True(await SqlRefused("UPDATE edu.grade_bands SET points = 0"));
    }
}
