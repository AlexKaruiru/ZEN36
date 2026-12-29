using Microsoft.Extensions.Options;
using Zen36.Modules.Hr.Application.Dtos;
using Zen36.Modules.Hr.Application.Interfaces;
using Zen36.Modules.Hr.Domain;
using Zen36.Modules.Identity.Contracts;
using Zen36.SharedKernel;

namespace Zen36.Modules.Hr.Application.Services;

/// <summary>Work places, devices, and how the clock knows each employee.</summary>
public sealed class ClockSetupService(IHrRepository store, IHrRecords records, IHrUnitOfWork unitOfWork, IUserDirectory users, IClock clock, IOptions<HrOptions> options)
{
    public async Task<ClockChoicesDto> ChoicesAsync(CancellationToken ct) => new(
        [.. (await users.ListActiveAsync(ct)).OrderBy(u => u.DisplayName).Select(u => new UserChoiceDto(u.UserName, u.DisplayName))], options.Value.ClockWith.Enabled);

    public async Task<IReadOnlyList<WorkPlaceDto>> PlacesAsync(CancellationToken ct) =>
        [.. (await records.ListAsync<WorkPlace>(null, ct)).OrderBy(p => p.Name).Select(Dto)];

    public async Task<Result<WorkPlaceDto>> CreatePlaceAsync(WorkPlaceRequest r, CancellationToken ct)
    {
        var made = WorkPlace.Create(r.Code, r.Name, r.Latitude, r.Longitude, r.RadiusMeters, r.ScanNeedsLocation);
        if (made.IsFailure)
        {
            return made.Error;
        }

        records.Add(made.Value);
        return await unitOfWork.TrySaveChangesAsync(ct) ? Dto(made.Value) : HrErrors.Exists($"Work place {made.Value.Code}");
    }

    public async Task<Result<WorkPlaceDto>> UpdatePlaceAsync(string code, WorkPlaceRequest r, CancellationToken ct)
    {
        if (await PlaceAsync(code, ct) is not { } place)
        {
            return HrErrors.NotFound($"Work place {code}");
        }

        if (place.Update(r.Name, r.Latitude, r.Longitude, r.RadiusMeters, r.ScanNeedsLocation, r.IsActive) is { IsFailure: true } bad)
        {
            return bad.Error;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return Dto(place);
    }

    public async Task<IReadOnlyList<ClockDeviceDto>> DevicesAsync(CancellationToken ct)
    {
        var places = await records.ListAsync<WorkPlace>(null, ct);
        var last = await records.LastDeviceEventsAsync(ct);
        return [.. (await records.ListAsync<ClockDevice>(null, ct)).OrderBy(d => d.Name).Select(d => Dto(d, places, last))];
    }

    public async Task<Result<ClockDeviceKeyDto>> CreateDeviceAsync(ClockDeviceRequest r, CancellationToken ct)
    {
        var place = await DevicePlaceAsync(r, ct);
        if (place.IsFailure)
        {
            return place.Error;
        }

        var made = ClockDevice.Create(r.Code, r.Name, r.Kind, place.Value?.Id);
        if (made.IsFailure)
        {
            return made.Error;
        }

        records.Add(made.Value.Device);
        return await unitOfWork.TrySaveChangesAsync(ct)
            ? new ClockDeviceKeyDto(Dto(made.Value.Device, place.Value is null ? [] : [place.Value], NoEvents), made.Value.Key)
            : HrErrors.Exists($"Device {made.Value.Device.Code}");
    }

    /// <summary>What kind of device it is stays.</summary>
    public async Task<Result<ClockDeviceDto>> UpdateDeviceAsync(string code, ClockDeviceRequest r, CancellationToken ct)
    {
        var place = await DevicePlaceAsync(r, ct);
        if (place.IsFailure)
        {
            return place.Error;
        }

        if (await DeviceAsync(code, ct) is not { } device)
        {
            return HrErrors.NotFound($"Device {code}");
        }

        if (device.Update(r.Name, place.Value?.Id, r.IsActive) is { IsFailure: true } bad)
        {
            return bad.Error;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return Dto(device, await records.ListAsync<WorkPlace>(null, ct), await records.LastDeviceEventsAsync(ct));
    }

    public async Task<Result<ClockDeviceKeyDto>> NewKeyAsync(string code, CancellationToken ct)
    {
        if (await DeviceAsync(code, ct) is not { } device)
        {
            return HrErrors.NotFound($"Device {code}");
        }

        var key = device.NewKey();
        await unitOfWork.SaveChangesAsync(ct);
        return new ClockDeviceKeyDto(Dto(device, await records.ListAsync<WorkPlace>(null, ct), await records.LastDeviceEventsAsync(ct)), key);
    }

    /// <summary>Everybody who has not left.</summary>
    public async Task<IReadOnlyList<StaffSignInDto>> StaffAsync(CancellationToken ct)
    {
        var pins = (await records.ListAsync<ClockPin>(null, ct)).Select(p => p.EmployeeId).ToHashSet();
        return [.. (await store.ListEmployeesAsync(ct)).Where(e => e.ExitDate is null || e.ExitDate >= clock.Today).Select(e => Dto(e, pins.Contains(e.Id)))];
    }

    public async Task<Result<StaffSignInDto>> SetStaffAsync(string code, StaffSignInRequest r, CancellationToken ct)
    {
        var clean = (code ?? string.Empty).Trim().ToUpperInvariant();
        if (await store.GetEmployeeAsync(clean, true, ct) is not { } employee)
        {
            return HrErrors.EmployeeNotFound(clean);
        }

        var before = employee.UserName;
        if (employee.SetSignIn(r.UserName, r.Phone, r.DeviceNumber, r.MayWorkRemotely) is { IsFailure: true } bad)
        {
            return bad.Error;
        }

        // No list: sign-in is by an outside provider. A link to a user who left may stay.
        if (employee.UserName is { } name && name != before && await users.ListActiveAsync(ct) is { Count: > 0 } known
            && !known.Any(u => string.Equals(u.UserName, name, StringComparison.OrdinalIgnoreCase)))
        {
            return HrErrors.NotFound($"User {name}");
        }

        foreach (var other in (await store.ListEmployeesAsync(ct)).Where(e => e.Id != employee.Id))
        {
            var taken = employee.UserName is { } u && other.UserName == u ? $"User {u}"
                : employee.Phone is { } p && other.Phone == p ? $"Phone number {p}"
                : employee.DeviceNumber is { } n && (other.DeviceNumber ?? other.Code) == n ? $"Device number {n}"
                : null;
            if (taken is not null)
            {
                return HrErrors.Taken(taken, other.Name);
            }
        }

        var pin = (await records.ListAsync<ClockPin>(p => p.EmployeeId == employee.Id, ct)).SingleOrDefault();
        if (!string.IsNullOrEmpty(r.Pin))
        {
            if (pin is null)
            {
                records.Add(pin = ClockPin.For(employee.Id));
            }

            if (pin.Set(r.Pin) is { IsFailure: true } badPin)
            {
                return badPin.Error;
            }
        }

        return await unitOfWork.TrySaveChangesAsync(ct) ? Dto(employee, pin is not null) : HrErrors.Busy;
    }

    internal async Task<WorkPlace?> PlaceAsync(string? code, CancellationToken ct)
    {
        var clean = (code ?? string.Empty).Trim().ToUpperInvariant();
        return (await records.ListAsync<WorkPlace>(p => p.Code == clean, ct)).SingleOrDefault();
    }

    internal async Task<ClockDevice?> DeviceAsync(string? code, CancellationToken ct)
    {
        var clean = (code ?? string.Empty).Trim().ToUpperInvariant();
        return (await records.ListAsync<ClockDevice>(d => d.Code == clean, ct)).SingleOrDefault();
    }

    private static readonly Dictionary<Guid, DateTimeOffset> NoEvents = [];

    private async Task<Result<WorkPlace?>> DevicePlaceAsync(ClockDeviceRequest r, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(r.PlaceCode) || r.Kind == ClockDeviceKind.Ussd)
        {
            return Result<WorkPlace?>.Success(null);
        }

        return await PlaceAsync(r.PlaceCode, ct) is { } place ? Result<WorkPlace?>.Success(place) : HrErrors.NotFound($"Work place {r.PlaceCode}");
    }

    private static WorkPlaceDto Dto(WorkPlace p) => new(p.Code, p.Name, p.Latitude, p.Longitude, p.RadiusMeters, p.ScanNeedsLocation, p.IsActive);

    private static ClockDeviceDto Dto(ClockDevice d, IEnumerable<WorkPlace> places, IReadOnlyDictionary<Guid, DateTimeOffset> last)
    {
        var place = places.FirstOrDefault(p => p.Id == d.PlaceId);
        return new(d.Code, d.Name, d.Kind, place?.Code, place?.Name, d.IsActive, last.TryGetValue(d.Id, out var at) ? at : null);
    }

    private static StaffSignInDto Dto(Employee e, bool hasPin) => new(e.Code, e.Name, e.Department, e.UserName, e.Phone, e.DeviceNumber, e.MayWorkRemotely, hasPin);
}
