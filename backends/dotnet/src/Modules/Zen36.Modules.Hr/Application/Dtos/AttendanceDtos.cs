using Zen36.Modules.Hr.Domain;

namespace Zen36.Modules.Hr.Application.Dtos;

public sealed record WorkPlaceRequest(string Code, string Name, double? Latitude, double? Longitude, int RadiusMeters, bool ScanNeedsLocation, bool IsActive = true);

public sealed record WorkPlaceDto(string Code, string Name, double? Latitude, double? Longitude, int RadiusMeters, bool ScanNeedsLocation, bool IsActive);

public sealed record ClockDeviceRequest(string Code, string Name, ClockDeviceKind Kind, string? PlaceCode, bool IsActive = true);

public sealed record ClockDeviceDto(string Code, string Name, ClockDeviceKind Kind, string? PlaceCode, string? PlaceName, bool IsActive, DateTimeOffset? LastEventAt);

/// <param name="Key">Shown this once: only its hash is kept.</param>
public sealed record ClockDeviceKeyDto(ClockDeviceDto Device, string Key);

public sealed record StaffSignInDto(
    string EmployeeCode, string EmployeeName, string? Department, string? UserName, string? Phone, string? DeviceNumber, bool MayWorkRemotely, bool HasPin);

/// <param name="Pin">Null: the PIN stays as it is.</param>
public sealed record StaffSignInRequest(string? UserName, string? Phone, string? DeviceNumber, bool MayWorkRemotely, string? Pin = null);

/// <summary>Where things can be chosen from: users to link, and the ways of clocking in that are switched on.</summary>
public sealed record ClockChoicesDto(IReadOnlyList<UserChoiceDto> Users, IReadOnlyList<ClockMethod> Methods);

public sealed record UserChoiceDto(string Code, string Name);

/// <summary>What the screen at a work place shows. No code: scanning is off. </summary>
public sealed record ClockScreenDto(string PlaceCode, string PlaceName, string? Code, DateTimeOffset? Until, int CodeSeconds, bool Pin);

/// <param name="PlaceCode">With <paramref name="Code"/>: a scan.</param>
public sealed record ClockRequest(
    ClockDirection Direction, string? PlaceCode = null, string? Code = null, double? Latitude = null, double? Longitude = null, double? AccuracyMeters = null, string? Note = null);

public sealed record PinClockRequest(string PlaceCode, string StaffNumber, string Pin, ClockDirection Direction);

/// <summary>Said back on the shared tablet and by USSD.</summary>
public sealed record ClockedDto(string EmployeeName, ClockDirection Direction, DateTimeOffset At);

/// <param name="StaffNumber">Their number on the device, else the staff number.</param>
/// <param name="Direction">Null when the device cannot tell: the first is in, the next is out.</param>
/// <param name="ExternalId">The device's own number of it; sent again it is not counted twice.</param>
public sealed record DeviceEventRequest(string StaffNumber, DateTimeOffset At, ClockDirection? Direction = null, string? ExternalId = null);

public sealed record DeviceEventsRequest(IReadOnlyList<DeviceEventRequest> Events);

public sealed record DeviceRefusalDto(int Index, string StaffNumber, string Reason);

public sealed record DeviceEventsResultDto(int Accepted, int Repeated, IReadOnlyList<DeviceRefusalDto> Refused);

public sealed record ClockEventDto(
    Guid Id, DateTimeOffset At, ClockDirection Direction, ClockMethod Method, string? PlaceName, string? DeviceName, double? Latitude, double? Longitude,
    int? AccuracyMeters, int? DistanceMeters, string? Note, string EnteredBy, DateTimeOffset? VoidedAt, string? VoidedBy, string? VoidReason);

public sealed record AttendanceDayDto(
    DateOnly Day, DayStatus Status, DateTimeOffset? FirstIn, DateTimeOffset? LastOut, decimal Hours, decimal LeaveDays, bool MissingOut, IReadOnlyList<ClockMethod> Methods,
    AttendanceMark? Mark, string? Note);

public sealed record AttendanceRowDto(string EmployeeCode, string EmployeeName, string? Department, AttendanceDayDto Day);

public sealed record AttendanceRegisterDto(DateOnly Day, string? Holiday, IReadOnlyList<AttendanceRowDto> Rows);

public sealed record AttendanceMonthRowDto(
    string EmployeeCode, string EmployeeName, string? Department, int Present, int Late, int Absent, int Excused, decimal LeaveDays, decimal Hours, IReadOnlyList<AttendanceDayDto> Days);

public sealed record AttendanceOneDto(string EmployeeCode, string EmployeeName, AttendanceDayDto Day, IReadOnlyList<ClockEventDto> Events);

/// <param name="Methods">The ways this person can clock in with on their own phone or computer.</param>
public sealed record MyAttendanceDto(
    string EmployeeCode, string EmployeeName, bool ClockedIn, DateTimeOffset? Since, IReadOnlyList<ClockMethod> Methods, IReadOnlyList<AttendanceDayDto> Days);

/// <param name="Mark">Null: what HR said before is taken away and the clock counts again.</param>
public sealed record MarkDayRequest(AttendanceMark? Mark, string? Note);

public sealed record AddClockEventRequest(DateTimeOffset At, ClockDirection Direction, string Note);

public sealed record VoidClockEventRequest(string Reason);
