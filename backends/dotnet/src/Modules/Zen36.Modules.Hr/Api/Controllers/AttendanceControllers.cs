using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Hr.Application.Dtos;
using Zen36.Modules.Hr.Application.Services;

namespace Zen36.Modules.Hr.Api.Controllers;

[Route("hr/attendance")]
public sealed class AttendanceController(AttendanceService attendance, ClockService clocking) : HrControllerBase
{
    /// <summary>The signed-in person's own month.</summary>
    [RequirePermission("hr.attendance.clock")]
    [HttpGet("mine")]
    public async Task<ActionResult<MyAttendanceDto>> Mine([FromQuery] DateOnly period, CancellationToken ct) => Respond(await attendance.MineAsync(period, ct));

    /// <summary>In or out, for oneself: with the code on the screen at a work place, or by location.</summary>
    [RequirePermission("hr.attendance.clock")]
    [HttpPost("mine")]
    public async Task<ActionResult<ClockedDto>> Clock(ClockRequest request, CancellationToken ct) => Created(await clocking.ClockMineAsync(request, ct));

    /// <summary>Everybody's day.</summary>
    [RequirePermission("hr.attendance.view")]
    [HttpGet("days/{day}")]
    public async Task<ActionResult<AttendanceRegisterDto>> Day(DateOnly day, CancellationToken ct) => Respond(await attendance.DayAsync(day, ct));

    /// <summary>Everybody's month, given by its first day.</summary>
    [RequirePermission("hr.attendance.view")]
    [HttpGet("months/{period}")]
    public async Task<ActionResult<IReadOnlyList<AttendanceMonthRowDto>>> Month(DateOnly period, CancellationToken ct) => Respond(await attendance.MonthAsync(period, ct));

    /// <summary>One person's day with every clocking and where it was made.</summary>
    [RequirePermission("hr.attendance.view")]
    [HttpGet("days/{day}/employees/{employeeCode}")]
    public async Task<ActionResult<AttendanceOneDto>> One(DateOnly day, string employeeCode, CancellationToken ct) => Respond(await attendance.OneAsync(employeeCode, day, ct));

    /// <summary>What HR says about a day wins over the clock; without a mark the clock counts again. Not for oneself.</summary>
    [RequirePermission("hr.attendance.manage")]
    [HttpPut("days/{day}/employees/{employeeCode}/mark")]
    public async Task<ActionResult<AttendanceOneDto>> Mark(DateOnly day, string employeeCode, MarkDayRequest request, CancellationToken ct) =>
        Respond(await attendance.MarkAsync(employeeCode, day, request, ct));

    /// <summary>A clocking that was missed. Not for oneself.</summary>
    [RequirePermission("hr.attendance.manage")]
    [HttpPost("employees/{employeeCode}/events")]
    public async Task<ActionResult<AttendanceOneDto>> Add(string employeeCode, AddClockEventRequest request, CancellationToken ct) => Created(await attendance.AddAsync(employeeCode, request, ct));

    /// <summary>A wrong clocking no longer counts, but stays in view. Not for oneself.</summary>
    [RequirePermission("hr.attendance.manage")]
    [HttpPost("events/{id:guid}/void")]
    public async Task<ActionResult<AttendanceOneDto>> Void(Guid id, VoidClockEventRequest request, CancellationToken ct) => Respond(await attendance.VoidAsync(id, request.Reason, ct));
}

[Route("hr/clock")]
public sealed class ClockController(ClockSetupService setup, ClockService clocking) : HrControllerBase
{
    /// <summary>Users to link employees to, and the ways of clocking in that are switched on.</summary>
    [RequirePermission("hr.attendance.manage")]
    [HttpGet("choices")]
    public async Task<ActionResult<ClockChoicesDto>> Choices(CancellationToken ct) => Ok(await setup.ChoicesAsync(ct));

    [RequirePermission("hr.attendance.manage", "hr.attendance.screen")]
    [HttpGet("places")]
    public async Task<ActionResult<IReadOnlyList<WorkPlaceDto>>> Places(CancellationToken ct) => Ok(await setup.PlacesAsync(ct));

    [RequirePermission("hr.attendance.manage")]
    [HttpPost("places")]
    public async Task<ActionResult<WorkPlaceDto>> CreatePlace(WorkPlaceRequest request, CancellationToken ct) => Created(await setup.CreatePlaceAsync(request, ct));

    [RequirePermission("hr.attendance.manage")]
    [HttpPut("places/{code}")]
    public async Task<ActionResult<WorkPlaceDto>> UpdatePlace(string code, WorkPlaceRequest request, CancellationToken ct) => Respond(await setup.UpdatePlaceAsync(code, request, ct));

    /// <summary>What the screen at a work place shows now: the code to scan (new every half minute) and whether a PIN can be typed.</summary>
    [RequirePermission("hr.attendance.screen")]
    [HttpGet("places/{code}/screen")]
    public async Task<ActionResult<ClockScreenDto>> Screen(string code, CancellationToken ct) => Respond(await clocking.ScreenAsync(code, ct));

    /// <summary>In or out with staff number and PIN, on the shared tablet.</summary>
    [RequirePermission("hr.attendance.screen")]
    [HttpPost("pin")]
    public async Task<ActionResult<ClockedDto>> Pin(PinClockRequest request, CancellationToken ct) => Created(await clocking.ClockWithPinAsync(request, ct));

    [RequirePermission("hr.attendance.manage")]
    [HttpGet("devices")]
    public async Task<ActionResult<IReadOnlyList<ClockDeviceDto>>> Devices(CancellationToken ct) => Ok(await setup.DevicesAsync(ct));

    /// <summary>The key is in the answer this once.</summary>
    [RequirePermission("hr.attendance.manage")]
    [HttpPost("devices")]
    public async Task<ActionResult<ClockDeviceKeyDto>> CreateDevice(ClockDeviceRequest request, CancellationToken ct) => Created(await setup.CreateDeviceAsync(request, ct));

    [RequirePermission("hr.attendance.manage")]
    [HttpPut("devices/{code}")]
    public async Task<ActionResult<ClockDeviceDto>> UpdateDevice(string code, ClockDeviceRequest request, CancellationToken ct) => Respond(await setup.UpdateDeviceAsync(code, request, ct));

    /// <summary>A new key; the old one stops working at once.</summary>
    [RequirePermission("hr.attendance.manage")]
    [HttpPost("devices/{code}/key")]
    public async Task<ActionResult<ClockDeviceKeyDto>> NewKey(string code, CancellationToken ct) => Respond(await setup.NewKeyAsync(code, ct));

    /// <summary>How the clock knows each employee: user, phone, number on the reader, PIN, and whether they may work remotely.</summary>
    [RequirePermission("hr.attendance.manage")]
    [HttpGet("staff")]
    public async Task<ActionResult<IReadOnlyList<StaffSignInDto>>> Staff(CancellationToken ct) => Ok(await setup.StaffAsync(ct));

    [RequirePermission("hr.attendance.manage")]
    [HttpPut("staff/{employeeCode}")]
    public async Task<ActionResult<StaffSignInDto>> SetStaff(string employeeCode, StaffSignInRequest request, CancellationToken ct) => Respond(await setup.SetStaffAsync(employeeCode, request, ct));

    /// <summary>For fingerprint, face and card readers: what they saw, with the device's key in the X-Device-Key header.</summary>
    [AllowAnonymous]
    [HttpPost("devices/{code}/events")]
    public async Task<ActionResult<DeviceEventsResultDto>> FromDevice(string code, DeviceEventsRequest request, [FromHeader(Name = "X-Device-Key")] string? key, CancellationToken ct) =>
        Respond(await clocking.FromDeviceAsync(code, key, request, ct));

    /// <summary>For the USSD gateway (Africa's Talking form). It cannot send headers, so the key is in the address, which is not logged.</summary>
    [AllowAnonymous]
    [HttpPost("ussd/{code}")]
    [Consumes("application/x-www-form-urlencoded")]
    public async Task<ActionResult> Ussd(string code, [FromQuery] string? key, [FromForm] string? phoneNumber, [FromForm] string? text, CancellationToken ct)
    {
        var said = await clocking.UssdAsync(code, key, phoneNumber, text, ct);
        return said.IsSuccess ? Content(said.Value, "text/plain") : ToProblem(said.Error);
    }
}
