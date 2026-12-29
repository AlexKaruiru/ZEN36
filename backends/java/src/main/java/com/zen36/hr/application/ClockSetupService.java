package com.zen36.hr.application;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;

import com.zen36.hr.application.HrDtos.*;
import com.zen36.hr.domain.*;
import com.zen36.identity.contracts.UserDirectory.UserNameInfo;
import com.zen36.identity.contracts.UserDirectory;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.settings.Live;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.Comparator;
import java.util.List;
import java.util.UUID;
import java.util.stream.Collectors;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Work places, devices, and how the clock knows each employee. */
@Service
@Transactional
public class ClockSetupService {

    private final Store store;
    private final UserDirectory users;
    private final Live<HrOptions> options;

    ClockSetupService(Store store, UserDirectory users, Live<HrOptions> options) {
        this.store = store;
        this.users = users;
        this.options = options;
    }

    @Transactional(readOnly = true)
    public ClockChoicesDto choices() {
        return new ClockChoicesDto(users.activeUsers().stream().sorted(Comparator.comparing(UserNameInfo::displayName)).map(u -> new UserChoiceDto(u.userName(), u.displayName())).toList(),
            options.get().clockWith().enabled());
    }

    // ---- Places

    @Transactional(readOnly = true)
    public List<WorkPlaceDto> places() { return allPlaces().stream().map(WorkPlaceDto::of).toList(); }

    List<WorkPlace> allPlaces() { return store.list(WorkPlace.class, "select p from WorkPlace p order by p.name"); }

    public WorkPlaceDto createPlace(WorkPlaceRequest r) {
        var place = WorkPlace.create(r.code(), new WorkPlace.Details(r.name(), r.latitude(), r.longitude(), r.radiusMeters(), r.scanNeedsLocation(), true));
        store.add(place);
        store.flushOr(HrErrors.exists("Work place " + place.getCode()));
        return WorkPlaceDto.of(place);
    }

    public WorkPlaceDto updatePlace(String code, WorkPlaceRequest r) {
        var place = place(code);
        place.update(r.details());
        store.flush();
        return WorkPlaceDto.of(place);
    }

    WorkPlace place(String code) {
        var place = store.byCode(WorkPlace.class, code(code));
        if (place == null) {
            throw HrErrors.notFound("Work place " + code).toException();
        }
        return place;
    }

    WorkPlace activePlace(String code) {
        var place = place(code);
        if (!place.isActive()) {
            throw HrErrors.notFound("Work place " + code).toException();
        }
        return place;
    }

    // ---- Devices

    @Transactional(readOnly = true)
    public List<ClockDeviceDto> devices() {
        var last = store.list(Object[].class, "select e.deviceId, max(e.at) from ClockEvent e where e.deviceId is not null group by e.deviceId").stream()
            .collect(Collectors.toMap(r -> (UUID) r[0], r -> (OffsetDateTime) r[1]));
        return store.list(ClockDevice.class, "select d from ClockDevice d order by d.name").stream().map(d -> dto(d, last.get(d.getId()))).toList();
    }

    private ClockDeviceDto dto(ClockDevice d, OffsetDateTime last) {
        var place = store.find(WorkPlace.class, d.getPlaceId());
        return new ClockDeviceDto(d.getCode(), d.getName(), d.getKind(), place == null ? null : place.getCode(), place == null ? null : place.getName(), d.isActive(), last);
    }

    private ClockDeviceDto dto(ClockDevice d) {
        return dto(d, store.first(OffsetDateTime.class, "select max(e.at) from ClockEvent e where e.deviceId = ?1", d.getId()));
    }

    public ClockDeviceKeyDto createDevice(ClockDeviceRequest r) {
        var device = ClockDevice.create(r.code(), r.name(), r.kind(), placeOf(r));
        var key = device.newKey();
        store.add(device);
        store.flushOr(HrErrors.exists("Device " + device.getCode()));
        return new ClockDeviceKeyDto(dto(device, null), key);
    }

    /** What kind of device it is stays. */
    public ClockDeviceDto updateDevice(String code, ClockDeviceRequest r) {
        var place = placeOf(r);
        var device = device(code);
        device.update(r.name(), place, r.isActive());
        store.flush();
        return dto(device);
    }

    /** The old one stops working at once. */
    public ClockDeviceKeyDto newKey(String code) {
        var device = device(code);
        var key = device.newKey();
        store.flush();
        return new ClockDeviceKeyDto(dto(device), key);
    }

    private ClockDevice device(String code) {
        var device = store.byCode(ClockDevice.class, code(code));
        if (device == null) {
            throw HrErrors.notFound("Device " + code).toException();
        }
        return device;
    }

    private UUID placeOf(ClockDeviceRequest r) { return clean(r.placeCode()) == null || r.kind() == ClockDeviceKind.Ussd ? null : place(r.placeCode()).getId(); }

    // ---- Staff

    /** Everybody who has not left. */
    @Transactional(readOnly = true)
    public List<StaffSignInDto> staff() {
        var pins = store.list(ClockPin.class, "select p from ClockPin p").stream().map(ClockPin::getEmployeeId).collect(Collectors.toSet());
        var today = LocalDate.now(ZoneOffset.UTC);
        return HrSetupService.employees(store).stream().filter(e -> e.getExitDate() == null || !e.getExitDate().isBefore(today)).map(e -> StaffSignInDto.of(e, pins.contains(e.getId()))).toList();
    }

    public StaffSignInDto setStaff(String code, StaffSignInRequest r) {
        var employee = HrSetupService.employee(store, code);
        var others = HrSetupService.employees(store).stream().filter(e -> !e.getId().equals(employee.getId())).toList(); // read before the change: a query would save it first
        var pin = pinOf(store, employee);
        var before = employee.getUserName();
        employee.setSignIn(r.userName(), r.phone(), r.deviceNumber(), r.mayWorkRemotely());
        checkUser(employee.getUserName(), before);
        others.forEach(o -> checkFree(employee, o));
        if (r.pin() != null && !r.pin().isEmpty()) {
            if (pin == null) {
                pin = new ClockPin(employee.getId());
                pin.set(r.pin());
                store.add(pin);
            } else {
                pin.set(r.pin());
            }
        }
        store.flushOr(HrErrors.BUSY);
        return StaffSignInDto.of(employee, pin != null);
    }

    static ClockPin pinOf(Store store, Employee employee) { return store.first(ClockPin.class, "select p from ClockPin p where p.employeeId = ?1", employee.getId()); }

    /** No list: sign-in is by an outside provider. A link to a user who left may stay. */
    private void checkUser(String name, String before) {
        if (name == null || name.equals(before)) {
            return;
        }
        var known = users.activeUsers();
        if (!known.isEmpty() && known.stream().noneMatch(u -> u.userName().equalsIgnoreCase(name))) {
            throw HrErrors.notFound("User " + name).toException();
        }
    }

    private static void checkFree(Employee e, Employee other) {
        if (e.getUserName() != null && e.getUserName().equals(other.getUserName())) {
            throw HrErrors.taken("User " + e.getUserName(), other.getName()).toException();
        }
        if (e.getPhone() != null && e.getPhone().equals(other.getPhone())) {
            throw HrErrors.taken("Phone number " + e.getPhone(), other.getName()).toException();
        }
        if (e.getDeviceNumber() != null && e.getDeviceNumber().equals(other.clockNumber())) {
            throw HrErrors.taken("Device number " + e.getDeviceNumber(), other.getName()).toException();
        }
    }
}
