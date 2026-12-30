using System.Security.Cryptography;
using System.Text;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Hr.Domain;

public enum ClockDirection
{
    In,
    Out,
}

/// <summary>How somebody clocked in or out. A client switches on the ones they use (Hr:ClockWith); Manual always works.</summary>
public enum ClockMethod
{
    /// <summary>With the changing code on the screen at a work place.</summary>
    Scan,

    /// <summary>In the app, at a work place by the location of the phone.</summary>
    AtPlace,

    /// <summary>In the app, somewhere else, by staff who may.</summary>
    Remote,

    /// <summary>A button in the app, without looking where they are.</summary>
    App,

    /// <summary>Staff number and PIN on a shared tablet at a work place.</summary>
    Pin,
    Biometric,
    Card,
    Ussd,

    /// <summary>Entered by HR.</summary>
    Manual,
}

public enum ClockDeviceKind
{
    /// <summary>A fingerprint or face reader.</summary>
    Biometric,

    /// <summary>A reader of staff cards.</summary>
    Card,
    Ussd,
}

public readonly record struct GeoPoint(double Latitude, double Longitude)
{
    public bool IsValid => Latitude is >= -90 and <= 90 && Longitude is >= -180 and <= 180;

    public double MetersTo(GeoPoint other)
    {
        static double Rad(double degrees) => degrees * Math.PI / 180;
        var (dLat, dLon) = (Rad(other.Latitude - Latitude), Rad(other.Longitude - Longitude));
        var a = Math.Pow(Math.Sin(dLat / 2), 2) + (Math.Cos(Rad(Latitude)) * Math.Cos(Rad(other.Latitude)) * Math.Pow(Math.Sin(dLon / 2), 2));
        return 2 * 6_371_000 * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }
}

/// <summary>An office, shop or site: where it is, and the secret behind the changing code on its screen.</summary>
public sealed class WorkPlace : AuditableEntity
{
    public static readonly TimeSpan CodeLife = TimeSpan.FromSeconds(30);

    private const string Letters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // 32, without what looks alike

    private WorkPlace() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public double? Latitude { get; private set; }

    public double? Longitude { get; private set; }

    /// <summary>Within so many metres somebody is there.</summary>
    public int RadiusMeters { get; private set; }

    /// <summary>A scan counts only together with a location inside the radius, so a photo of the code is of no use elsewhere.</summary>
    public bool ScanNeedsLocation { get; private set; }

    public bool IsActive { get; private set; } = true;

    [NotLogged]
    public string ScanSecret { get; private set; } = string.Empty;

    public GeoPoint? Point => Latitude is { } lat && Longitude is { } lon ? new GeoPoint(lat, lon) : null;

    public static Result<WorkPlace> Create(string? code, string? name, double? latitude, double? longitude, int radius, bool scanNeedsLocation)
    {
        var clean = code?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!PayItem.CodePattern().IsMatch(clean))
        {
            return HrErrors.CodeInvalid;
        }

        var place = new WorkPlace { Code = clean, ScanSecret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)) };
        var set = place.Update(name, latitude, longitude, radius, scanNeedsLocation, true);
        return set.IsFailure ? set.Error : place;
    }

    public Result Update(string? name, double? latitude, double? longitude, int radius, bool scanNeedsLocation, bool isActive)
    {
        if (name?.Trim() is not { Length: > 0 and <= 100 } cleanName || radius is < 20 or > 5000)
        {
            return HrErrors.Invalid("Give the place a name of up to 100 characters and a radius of 20 to 5,000 metres.");
        }

        if (latitude is null != longitude is null || (latitude is { } lat && !new GeoPoint(lat, longitude!.Value).IsValid) || (scanNeedsLocation && latitude is null))
        {
            return HrErrors.Invalid("Give both latitude and longitude; scans can only need a location when the place has one.");
        }

        (Name, Latitude, Longitude, RadiusMeters, ScanNeedsLocation, IsActive) = (cleanName, latitude, longitude, radius, scanNeedsLocation, isActive);
        return Result.Success();
    }

    /// <summary>What the screen shows now, and when it changes.</summary>
    public (string Code, DateTimeOffset Until) CodeAt(DateTimeOffset now)
    {
        var step = now.ToUnixTimeSeconds() / (long)CodeLife.TotalSeconds;
        return (CodeOf(step), DateTimeOffset.FromUnixTimeSeconds((step + 1) * (long)CodeLife.TotalSeconds));
    }

    /// <summary>The code of now or the one just before: opening the page takes a moment.</summary>
    public bool Accepts(string code, DateTimeOffset now)
    {
        var step = now.ToUnixTimeSeconds() / (long)CodeLife.TotalSeconds;
        var given = Encoding.UTF8.GetBytes(code.Trim().ToUpperInvariant());
        return CryptographicOperations.FixedTimeEquals(given, Encoding.UTF8.GetBytes(CodeOf(step)))
            | CryptographicOperations.FixedTimeEquals(given, Encoding.UTF8.GetBytes(CodeOf(step - 1)));
    }

    private string CodeOf(long step)
    {
        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(ScanSecret), BitConverter.GetBytes(step));
        return string.Concat(hash.Take(8).Select(b => Letters[b % Letters.Length]));
    }
}

/// <summary>A fingerprint, face or card reader, or the USSD gateway: signs its calls with a key that is shown once and kept as a hash.</summary>
public sealed class ClockDevice : AuditableEntity
{
    private ClockDevice() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public ClockDeviceKind Kind { get; private set; }

    /// <summary>Where a reader hangs.</summary>
    public Guid? PlaceId { get; private set; }

    [NotLogged]
    public string KeyHash { get; private set; } = string.Empty;

    public bool IsActive { get; private set; } = true;

    public static Result<(ClockDevice Device, string Key)> Create(string? code, string? name, ClockDeviceKind kind, Guid? placeId)
    {
        var clean = code?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!PayItem.CodePattern().IsMatch(clean))
        {
            return HrErrors.CodeInvalid;
        }

        var device = new ClockDevice { Code = clean, Kind = kind };
        var set = device.Update(name, placeId, true);
        return set.IsFailure ? set.Error : (device, device.NewKey());
    }

    public Result Update(string? name, Guid? placeId, bool isActive)
    {
        if (name?.Trim() is not { Length: > 0 and <= 100 } cleanName)
        {
            return HrErrors.Invalid("Give the device a name of up to 100 characters.");
        }

        (Name, PlaceId, IsActive) = (cleanName, Kind == ClockDeviceKind.Ussd ? null : placeId, isActive);
        return Result.Success();
    }

    /// <summary>The old key stops working.</summary>
    public string NewKey()
    {
        var key = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        KeyHash = Hash(key);
        return key;
    }

    public bool Knows(string? key) =>
        IsActive && key is { Length: > 0 and <= 200 } && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Hash(key)), Encoding.ASCII.GetBytes(KeyHash));

    private static string Hash(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
}

/// <summary>What somebody types on a shared tablet. Five wrong ones in a row close it for a quarter of an hour.</summary>
public sealed class ClockPin : AuditableEntity
{
    private const int MaxFailures = 5;
    private static readonly TimeSpan Pause = TimeSpan.FromMinutes(15);

    private ClockPin() { } // EF Core

    public Guid EmployeeId { get; private set; }

    [NotLogged]
    public string Hash { get; private set; } = string.Empty;

    public int Failures { get; private set; }

    public DateTimeOffset? ClosedUntil { get; private set; }

    public static ClockPin For(Guid employeeId) => new() { EmployeeId = employeeId };

    public Result Set(string? pin)
    {
        if (pin is not { Length: >= 4 and <= 8 } || !pin.All(char.IsAsciiDigit) || pin.Distinct().Count() == 1)
        {
            return HrErrors.Invalid("A PIN is 4 to 8 digits, not all the same.");
        }

        (Hash, Failures, ClosedUntil) = (HashOf(pin), 0, null);
        return Result.Success();
    }

    public bool IsClosed(DateTimeOffset now) => ClosedUntil > now;

    public bool Check(string? pin, DateTimeOffset now)
    {
        if (CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(HashOf(pin ?? string.Empty)), Encoding.ASCII.GetBytes(Hash)))
        {
            (Failures, ClosedUntil) = (0, null);
            return true;
        }

        if (++Failures >= MaxFailures)
        {
            (Failures, ClosedUntil) = (0, now + Pause);
        }

        return false;
    }

    // A PIN is short: slow hashing, and the employee's id as salt.
    private string HashOf(string pin) => Convert.ToHexString(Rfc2898DeriveBytes.Pbkdf2(pin, EmployeeId.ToByteArray(), 100_000, HashAlgorithmName.SHA256, 32));
}

/// <summary>Where a clocking was made from and with what.</summary>
public sealed record ClockSource(
    ClockMethod Method, Guid? PlaceId = null, Guid? DeviceId = null, string? ExternalId = null, GeoPoint? Point = null, double? AccuracyMeters = null, double? DistanceMeters = null, string? Note = null);

/// <summary>Somebody clocked in or out. Never changed; a wrong one is taken out with a reason and stays in view.</summary>
public sealed class ClockEvent : AuditableEntity
{
    /// <summary>An out belongs to an in of at most so long before, also over midnight.</summary>
    public static readonly TimeSpan LongestShift = TimeSpan.FromHours(16);

    private ClockEvent() { } // EF Core

    public ClockEvent(Guid employeeId, DateOnly day, DateTimeOffset at, ClockDirection direction, ClockSource source)
    {
        (EmployeeId, Day, At, Direction, Method) = (employeeId, day, at, direction, source.Method);
        (PlaceId, DeviceId, ExternalId, Note) = (source.PlaceId, source.DeviceId, source.ExternalId, source.Note);
        (Latitude, Longitude) = (source.Point?.Latitude, source.Point?.Longitude);
        AccuracyMeters = Meters(source.AccuracyMeters);
        DistanceMeters = Meters(source.DistanceMeters);
    }

    public Guid EmployeeId { get; private set; }

    /// <summary>The working day it belongs to: of the in, for an out after midnight.</summary>
    public DateOnly Day { get; private set; }

    public DateTimeOffset At { get; private set; }

    public ClockDirection Direction { get; private set; }

    public ClockMethod Method { get; private set; }

    public Guid? PlaceId { get; private set; }

    public Guid? DeviceId { get; private set; }

    /// <summary>The device's own number of it, so that sending it twice does no harm.</summary>
    public string? ExternalId { get; private set; }

    public double? Latitude { get; private set; }

    public double? Longitude { get; private set; }

    public int? AccuracyMeters { get; private set; }

    /// <summary>From the nearest work place.</summary>
    public int? DistanceMeters { get; private set; }

    public string? Note { get; private set; }

    public DateTimeOffset? VoidedAt { get; private set; }

    public string? VoidedBy { get; private set; }

    public string? VoidReason { get; private set; }

    public Result Void(string by, string? reason, DateTimeOffset now)
    {
        if (VoidedAt is not null || reason?.Trim() is not { Length: > 0 and <= 300 } why)
        {
            return HrErrors.Invalid("Say why it is taken out, in up to 300 characters; it can be taken out once.");
        }

        (VoidedAt, VoidedBy, VoidReason) = (now, by, why);
        return Result.Success();
    }

    private static int? Meters(double? value) => value is { } m && double.IsFinite(m) ? (int)Math.Clamp(Math.Round(m), 0, 50_000_000) : null;
}

public enum AttendanceMark
{
    Present,
    Absent,

    /// <summary>Not there, with a good reason: a course, a funeral, work outside.</summary>
    Excused,
}

/// <summary>What HR says about somebody's day, whatever the clock says.</summary>
public sealed class AttendanceNote : AuditableEntity
{
    private AttendanceNote() { } // EF Core

    public Guid EmployeeId { get; private set; }

    public DateOnly Day { get; private set; }

    public AttendanceMark Mark { get; private set; }

    public string? Note { get; private set; }

    public static AttendanceNote For(Guid employeeId, DateOnly day) => new() { EmployeeId = employeeId, Day = day };

    public Result Set(AttendanceMark mark, string? note)
    {
        if (note?.Trim().Length > 300 || (mark == AttendanceMark.Excused && string.IsNullOrWhiteSpace(note)))
        {
            return HrErrors.Invalid("An excused day needs a note; notes are at most 300 characters.");
        }

        (Mark, Note) = (mark, string.IsNullOrWhiteSpace(note) ? null : note.Trim());
        return Result.Success();
    }
}

public enum DayStatus
{
    Present,
    Late,
    Absent,
    Excused,
    OnLeave,
    Holiday,
    RestDay,

    /// <summary>Today, not here yet; or a day still to come.</summary>
    Expected,

    /// <summary>Before the first or after the last day of work here.</summary>
    NotEmployed,

    /// <summary>A working day from before attendance was kept here: nobody was absent then.</summary>
    NotKept,

    /// <summary>May not work: <see cref="Suspension"/>.</summary>
    Suspended,
}

/// <param name="LeaveDays">Of that day: 1, or a part.</param>
/// <param name="MissingOut">Clocked in and never out.</param>
public sealed record DayResult(DayStatus Status, DateTimeOffset? FirstIn, DateTimeOffset? LastOut, decimal Hours, decimal LeaveDays, bool MissingOut)
{
    /// <summary>What a day was, from the clock, the leave, the calendar and what HR says (which wins).</summary>
    /// <param name="keptFrom">First day with any attendance, of anybody; null when there is none yet.</param>
    public static DayResult Of(
        Employee employee, DateOnly day, WorkCalendar calendar, IEnumerable<ClockEvent> events, IEnumerable<LeaveRequest> leave, AttendanceNote? note,
        DateOnly? keptFrom, DateTimeOffset now, TimeSpan utcOffset, int lateAfterMinutes, bool suspended = false)
    {
        var today = DateOnly.FromDateTime(now.ToOffset(utcOffset).DateTime);
        var clocked = events.Where(e => e.EmployeeId == employee.Id && e.Day == day && e.VoidedAt is null).OrderBy(e => e.At).ToList();
        var onLeave = Math.Min(1, leave.Where(l => l.EmployeeId == employee.Id && l.IsGiven && l.FromDate <= day && l.ToDate >= day).Sum(l => l.Portion));
        var firstIn = clocked.FirstOrDefault(e => e.Direction == ClockDirection.In)?.At;
        var lastOut = clocked.LastOrDefault(e => e.Direction == ClockDirection.Out)?.At;

        var worked = TimeSpan.Zero;
        DateTimeOffset? open = null;
        foreach (var e in clocked)
        {
            if (e.Direction == ClockDirection.In)
            {
                open ??= e.At;
            }
            else if (open is { } start)
            {
                worked += e.At - start;
                open = null;
            }
        }

        // Still at work is not a missing out.
        var missingOut = open is { } since && now - since > ClockEvent.LongestShift;
        var hours = calendar.HoursOn(day);
        DayStatus status;
        if (day < employee.HireDate || day > employee.ExitDate)
        {
            status = DayStatus.NotEmployed;
        }
        else if (note is not null)
        {
            status = note.Mark switch { AttendanceMark.Present => DayStatus.Present, AttendanceMark.Absent => DayStatus.Absent, _ => DayStatus.Excused };
        }
        else if (clocked.Count > 0)
        {
            var late = hours is { } h && onLeave == 0 && firstIn is { } at
                && at > new DateTimeOffset(day.ToDateTime(h.From), utcOffset).AddMinutes(lateAfterMinutes);
            status = late ? DayStatus.Late : DayStatus.Present;
        }
        else if (hours is null)
        {
            // Leave that counts all days covers rest days too, but nobody would have worked then.
            status = calendar.HolidayOn(day) is null ? DayStatus.RestDay : DayStatus.Holiday;
        }
        else
        {
            status = onLeave == 1 ? DayStatus.OnLeave : suspended ? DayStatus.Suspended : day >= today ? DayStatus.Expected : keptFrom is null || day < keptFrom ? DayStatus.NotKept : DayStatus.Absent;
        }

        return new(status, firstIn, lastOut, Math.Round((decimal)worked.TotalHours, 2), hours is null ? 0 : onLeave, missingOut);
    }
}
