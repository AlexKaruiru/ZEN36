using Microsoft.Extensions.Options;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Hr.Application.Dtos;
using Zen36.Modules.Hr.Application.Interfaces;
using Zen36.Modules.Hr.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Hr.Application.Services;

/// <summary>Clocking in and out, by every way there is. The time is the server's, except for readers that send later what they saw.</summary>
public sealed class ClockService(
    IHrRepository store, IHrRecords records, IHrUnitOfWork unitOfWork, ClockSetupService setup, LeaveService leave, IClock clock, IOptions<HrOptions> options)
{
    /// <summary>A finger held twice on a reader is one clocking.</summary>
    private static readonly TimeSpan SameTouch = TimeSpan.FromMinutes(2);

    private static readonly TimeSpan OldestFromDevice = TimeSpan.FromDays(62);

    private const int MaxBatch = 1000;

    private IReadOnlyList<ClockMethod> Enabled => options.Value.ClockWith.Enabled;

    /// <summary>The ways this person can use by themselves in the app.</summary>
    internal IReadOnlyList<ClockMethod> OwnMethods(Employee employee) =>
        [.. Enabled.Where(m => m is ClockMethod.Scan or ClockMethod.AtPlace or ClockMethod.App || (m == ClockMethod.Remote && employee.MayWorkRemotely))];

    /// <summary>The in that has no out yet.</summary>
    internal async Task<ClockEvent?> OpenAsync(Guid employeeId, DateTimeOffset now, CancellationToken ct) =>
        (await LastAsync(employeeId, now, ct)) is { Direction: ClockDirection.In } last ? last : null;

    public async Task<Result<ClockScreenDto>> ScreenAsync(string placeCode, CancellationToken ct)
    {
        if (await setup.PlaceAsync(placeCode, ct) is not { IsActive: true } place)
        {
            return HrErrors.NotFound($"Work place {placeCode}");
        }

        (string Code, DateTimeOffset Until)? code = Enabled.Contains(ClockMethod.Scan) ? place.CodeAt(clock.UtcNow) : null;
        return new ClockScreenDto(place.Code, place.Name, code?.Code, code?.Until, (int)WorkPlace.CodeLife.TotalSeconds, Enabled.Contains(ClockMethod.Pin));
    }

    /// <summary>The signed-in person: with the code at a work place, or by where their phone is.</summary>
    public async Task<Result<ClockedDto>> ClockMineAsync(ClockRequest r, CancellationToken ct)
    {
        if (await leave.MeAsync(ct) is not { } me)
        {
            return HrErrors.NotLinked;
        }

        if (r.Note?.Trim().Length > 300)
        {
            return HrErrors.Invalid("The note is at most 300 characters.");
        }

        GeoPoint? point = r.Latitude is { } lat && r.Longitude is { } lon ? new GeoPoint(lat, lon) : null;
        if (point is { IsValid: false } || r.AccuracyMeters is < 0)
        {
            return HrErrors.LocationNeeded;
        }

        var source = await SourceAsync(me, r, point, ct);
        return source.IsFailure ? source.Error : await ClockAsync(me, r.Direction, source.Value with { Note = string.IsNullOrWhiteSpace(r.Note) ? null : r.Note.Trim() }, ct);
    }

    /// <summary>On a shared tablet at a work place.</summary>
    public async Task<Result<ClockedDto>> ClockWithPinAsync(PinClockRequest r, CancellationToken ct)
    {
        if (!Enabled.Contains(ClockMethod.Pin))
        {
            return HrErrors.MethodOff;
        }

        if (await setup.PlaceAsync(r.PlaceCode, ct) is not { IsActive: true } place)
        {
            return HrErrors.NotFound($"Work place {r.PlaceCode}");
        }

        var employee = await ByNumberAsync(r.StaffNumber, ct);
        var checkedPin = await unitOfWork.InTransactionAsync<bool>(async token =>
        {
            if (employee is null)
            {
                return HrErrors.PinWrong;
            }

            await unitOfWork.LockAsync<Employee>([employee.Id], token); // guesses at the same time all count
            if ((await records.ListAsync<ClockPin>(p => p.EmployeeId == employee.Id, token)).SingleOrDefault() is not { } pin)
            {
                return HrErrors.PinWrong;
            }

            if (pin.IsClosed(clock.UtcNow))
            {
                return HrErrors.PinClosed;
            }

            var right = pin.Check(r.Pin, clock.UtcNow);
            await unitOfWork.SaveChangesAsync(token); // also the wrong one
            return right;
        }, ct);
        return checkedPin.IsFailure ? checkedPin.Error
            : !checkedPin.Value ? HrErrors.PinWrong
            : await ClockAsync(employee!, r.Direction, new(ClockMethod.Pin, place.Id), ct);
    }

    /// <summary>A reader sends what it saw, now or after it was cut off. What was taken stays taken when others are refused.</summary>
    public async Task<Result<DeviceEventsResultDto>> FromDeviceAsync(string deviceCode, string? key, DeviceEventsRequest r, CancellationToken ct)
    {
        var known = await DeviceAsync(deviceCode, key, ct);
        if (known.IsFailure)
        {
            return known.Error;
        }

        var device = known.Value;
        if (device.Kind == ClockDeviceKind.Ussd)
        {
            return HrErrors.DeviceUnknown;
        }

        if (r.Events is not { Count: > 0 and <= MaxBatch } events)
        {
            return HrErrors.Invalid($"Send 1 to {MaxBatch} events at a time.");
        }

        using var actor = SystemActor.Begin($"device:{device.Code}");
        var method = device.Kind == ClockDeviceKind.Card ? ClockMethod.Card : ClockMethod.Biometric;
        var staff = await store.ListEmployeesAsync(ct);
        var now = clock.UtcNow;
        var (accepted, repeated) = (0, 0);
        var refused = new List<DeviceRefusalDto>();
        foreach (var (e, index) in events.Select((e, i) => (e, i)).OrderBy(x => x.e.At))
        {
            var employee = Match(staff, e.StaffNumber);
            var reason = employee is null ? "This number belongs to nobody."
                : e.At > now.AddMinutes(5) ? "The time is in the future: check the clock of the device."
                : e.At < now - OldestFromDevice ? "It is too long ago."
                : employee.HireDate > Local(e.At) || employee.ExitDate < Local(e.At) ? "This person did not work here on that day."
                : e.ExternalId?.Length > 100 ? "The external id is longer than 100 characters."
                : null;
            if (reason is not null)
            {
                refused.Add(new(index, e.StaffNumber ?? string.Empty, reason));
                continue;
            }

            var source = new ClockSource(method, device.PlaceId, device.Id, string.IsNullOrWhiteSpace(e.ExternalId) ? null : e.ExternalId.Trim());
            var saved = await SaveAsync(employee!, e.At, e.Direction, source, strict: false, ct);
            if (saved.IsFailure)
            {
                return saved.Error;
            }

            (accepted, repeated) = saved.Value is null ? (accepted, repeated + 1) : (accepted + 1, repeated);
        }

        return new DeviceEventsResultDto(accepted, repeated, [.. refused.OrderBy(x => x.Index)]);
    }

    /// <summary>
    /// One step of a USSD session, as the gateway of Africa's Talking sends it (others are alike): <paramref name="text"/> has all
    /// answers so far, joined by "*". "CON" asks on, "END" is the last word.
    /// </summary>
    public async Task<Result<string>> UssdAsync(string deviceCode, string? key, string? phone, string? text, CancellationToken ct)
    {
        var known = await DeviceAsync(deviceCode, key, ct);
        if (known.IsFailure || known.Value.Kind != ClockDeviceKind.Ussd)
        {
            return HrErrors.DeviceUnknown;
        }

        if (!Enabled.Contains(ClockMethod.Ussd))
        {
            return "END This service is switched off.";
        }

        var number = phone?.Trim() ?? string.Empty;
        number = number.StartsWith('+') ? number : "+" + number;
        var today = Local(clock.UtcNow);
        var employee = (await records.ListAsync<Employee>(e => e.Phone == number, ct)).SingleOrDefault();
        if (employee is null || employee.HireDate > today || employee.ExitDate < today)
        {
            return "END This phone number is not registered. Ask HR to add it.";
        }

        using var actor = SystemActor.Begin($"device:{known.Value.Code}");
        switch (text?.Trim())
        {
            case null or "":
                return $"CON Hello {employee.Name}\n1. Clock in\n2. Clock out\n3. Leave days left";
            case "1" or "2":
                var direction = text.Trim() == "1" ? ClockDirection.In : ClockDirection.Out;
                var done = await ClockAsync(employee, direction, new(ClockMethod.Ussd, DeviceId: known.Value.Id), ct);
                return done.IsFailure ? $"END {done.Error.Message}" : $"END Clocked {(direction == ClockDirection.In ? "in" : "out")} at {Time(done.Value.At)}.";
            case "3":
                var year = await leave.OfAsync(employee.Code, today.Year, ct);
                var lines = year.IsFailure ? [] : year.Value.Balances.Where(b => b.Left is not null).Select(b => $"{b.TypeName}: {b.Left:0.##}").ToList();
                return lines.Count == 0 ? "END There are no leave days to show." : $"END Days left\n{string.Join('\n', lines)}";
            default:
                return "END Choose 1, 2 or 3.";
        }
    }

    /// <summary>HR enters what the clock missed.</summary>
    internal async Task<Result<ClockEvent>> EnterAsync(Employee employee, DateTimeOffset at, ClockDirection direction, string note, CancellationToken ct)
    {
        var saved = await SaveAsync(employee, at, direction, new(ClockMethod.Manual, Note: note), strict: false, ct);
        return saved.IsFailure ? saved.Error : saved.Value is { } e ? e : HrErrors.Exists("This clocking");
    }

    internal DateOnly Local(DateTimeOffset at) => DateOnly.FromDateTime(at.ToOffset(options.Value.UtcOffset).DateTime);

    private string Time(DateTimeOffset at) => at.ToOffset(options.Value.UtcOffset).ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);

    private async Task<Result<ClockSource>> SourceAsync(Employee me, ClockRequest r, GeoPoint? point, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(r.Code))
        {
            if (!Enabled.Contains(ClockMethod.Scan))
            {
                return HrErrors.MethodOff;
            }

            if (await setup.PlaceAsync(r.PlaceCode, ct) is not { IsActive: true } place || !place.Accepts(r.Code, clock.UtcNow))
            {
                return HrErrors.CodeExpired;
            }

            double? away = point is { } here && place.Point is { } there ? here.MetersTo(there) : null;
            if (place.ScanNeedsLocation)
            {
                if (away is null)
                {
                    return HrErrors.LocationNeeded;
                }

                if (!IsWithin(place, away.Value, r.AccuracyMeters))
                {
                    return HrErrors.TooFar(place.Name, (int)away.Value);
                }
            }

            return new ClockSource(ClockMethod.Scan, place.Id, Point: point, AccuracyMeters: r.AccuracyMeters, DistanceMeters: away);
        }

        var methods = OwnMethods(me);
        var byLocation = methods.Contains(ClockMethod.AtPlace) || methods.Contains(ClockMethod.Remote);
        if (point is { } p && byLocation)
        {
            var nearest = (await records.ListAsync<WorkPlace>(w => w.IsActive && w.Latitude != null, ct))
                .Select(w => (Place: w, Away: p.MetersTo(w.Point!.Value))).OrderBy(w => w.Away - w.Place.RadiusMeters).FirstOrDefault();
            if (nearest.Place is { } near && methods.Contains(ClockMethod.AtPlace) && IsWithin(near, nearest.Away, r.AccuracyMeters))
            {
                return new ClockSource(ClockMethod.AtPlace, near.Id, Point: p, AccuracyMeters: r.AccuracyMeters, DistanceMeters: nearest.Away);
            }

            if (methods.Contains(ClockMethod.Remote))
            {
                return new ClockSource(ClockMethod.Remote, Point: p, AccuracyMeters: r.AccuracyMeters, DistanceMeters: nearest.Place is null ? null : nearest.Away);
            }

            if (!methods.Contains(ClockMethod.App))
            {
                return nearest.Place is null ? HrErrors.NotFound("A work place with a location") : HrErrors.TooFar(nearest.Place.Name, (int)nearest.Away);
            }
        }

        // The plain button takes no location, and keeps none.
        return methods.Contains(ClockMethod.App) ? new ClockSource(ClockMethod.App) : byLocation ? HrErrors.LocationNeeded : HrErrors.MethodOff;
    }

    /// <summary>A phone indoors is off by some tens of metres; one that is off by kilometres proves nothing.</summary>
    private static bool IsWithin(WorkPlace place, double away, double? accuracy) => away <= place.RadiusMeters + Math.Min(accuracy ?? 0, 100);

    private async Task<Result<ClockedDto>> ClockAsync(Employee employee, ClockDirection direction, ClockSource source, CancellationToken ct)
    {
        var now = clock.UtcNow;
        if (employee.HireDate > Local(now) || employee.ExitDate < Local(now))
        {
            return HrErrors.LeaveNotEmployed(employee.Name);
        }

        if (direction == ClockDirection.In && (await records.ListAsync<Suspension>(s => s.EmployeeId == employee.Id && s.CancelledAt == null, ct)).Any(s => s.Covers(Local(now))))
        {
            return HrErrors.Suspended;
        }

        var saved = await SaveAsync(employee, now, direction, source, strict: true, ct);
        return saved.IsFailure ? saved.Error : new ClockedDto(employee.Name, saved.Value!.Direction, saved.Value.At);
    }

    /// <param name="strict">A person is told that they are in already; a reader is not argued with.</param>
    /// <returns>Null: seen before.</returns>
    private Task<Result<ClockEvent?>> SaveAsync(Employee employee, DateTimeOffset at, ClockDirection? direction, ClockSource source, bool strict, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<ClockEvent?>(async ct =>
        {
            await unitOfWork.LockAsync<Employee>([employee.Id], ct);
            if (source is { DeviceId: { } device, ExternalId: { } external }
                && (await records.ListAsync<ClockEvent>(e => e.DeviceId == device && e.ExternalId == external, ct)).Count > 0)
            {
                return Result<ClockEvent?>.Success(null);
            }

            var last = await LastAsync(employee.Id, at, ct);
            var wanted = direction ?? (last?.Direction == ClockDirection.In ? ClockDirection.Out : ClockDirection.In);
            if (strict && (wanted == ClockDirection.In) == (last?.Direction == ClockDirection.In))
            {
                return HrErrors.AlreadyClocked(wanted, last is null ? string.Empty : Time(last.At));
            }

            if (!strict && last is not null && at - last.At < SameTouch && (direction is null || direction == last.Direction))
            {
                return Result<ClockEvent?>.Success(null);
            }

            var day = wanted == ClockDirection.Out && last?.Direction == ClockDirection.In ? last.Day : Local(at);
            var made = new ClockEvent(employee.Id, day, at, wanted, source);
            records.Add(made);
            await unitOfWork.SaveChangesAsync(ct);
            return Result<ClockEvent?>.Success(made);
        }, cancellationToken);

    /// <summary>The one before, unless so long ago that it was another shift.</summary>
    private async Task<ClockEvent?> LastAsync(Guid employeeId, DateTimeOffset at, CancellationToken ct)
    {
        var since = at - ClockEvent.LongestShift;
        return (await records.ListAsync<ClockEvent>(e => e.EmployeeId == employeeId && e.VoidedAt == null && e.At <= at && e.At > since, ct)).MaxBy(e => e.At);
    }

    private async Task<Result<ClockDevice>> DeviceAsync(string code, string? key, CancellationToken ct)
    {
        if (await setup.DeviceAsync(code, ct) is not { } device || !device.Knows(key))
        {
            return HrErrors.DeviceUnknown;
        }

        var method = device.Kind switch { ClockDeviceKind.Card => ClockMethod.Card, ClockDeviceKind.Ussd => ClockMethod.Ussd, _ => ClockMethod.Biometric };
        return method == ClockMethod.Ussd || Enabled.Contains(method) ? device : HrErrors.MethodOff;
    }

    private async Task<Employee?> ByNumberAsync(string? number, CancellationToken ct) => Match(await store.ListEmployeesAsync(ct), number);

    private static Employee? Match(IEnumerable<Employee> staff, string? number)
    {
        var clean = number?.Trim().ToUpperInvariant();
        return string.IsNullOrEmpty(clean) ? null : staff.FirstOrDefault(e => (e.DeviceNumber ?? e.Code) == clean);
    }
}
