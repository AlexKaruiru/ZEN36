package com.zen36.hr.application;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.longer;
import static com.zen36.sharedkernel.Checks.plain;

import com.zen36.hr.application.HrDtos.*;
import com.zen36.hr.domain.*;
import com.zen36.infrastructure.persistence.OwnTransaction;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.infrastructure.settings.Live;
import com.zen36.sharedkernel.Error.DomainException;
import java.time.Duration;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.time.format.DateTimeFormatter;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.List;
import java.util.UUID;
import java.util.stream.Collectors;
import java.util.stream.IntStream;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Clocking in and out, by every way there is. The time is the server's, except for readers that send later what they saw. */
@Service
@Transactional
public class ClockService {

    /** A finger held twice on a reader is one clocking. */
    private static final Duration SAME_TOUCH = Duration.ofMinutes(2);
    private static final Duration OLDEST_FROM_DEVICE = Duration.ofDays(62);
    private static final Duration CLOCK_SKEW = Duration.ofMinutes(5);
    private static final int MAX_BATCH = 1000;
    private static final int MAX_NOTE = 300;
    private static final int MAX_EXTERNAL_ID = 100;
    private static final DateTimeFormatter HOURS = DateTimeFormatter.ofPattern("HH:mm");

    private final Store store;
    private final ClockSetupService setup;
    private final LeaveService leave;
    private final OwnTransaction own;
    private final Live<HrOptions> options;

    ClockService(Store store, ClockSetupService setup, LeaveService leave, OwnTransaction own, Live<HrOptions> options) {
        this.store = store;
        this.setup = setup;
        this.leave = leave;
        this.own = own;
        this.options = options;
    }

    private boolean isOn(ClockMethod method) { return options.get().clockWith().enabled().contains(method); }

    /** The ways this person can use by themselves in the app. */
    List<ClockMethod> ownMethods(Employee employee) {
        return options.get().clockWith().enabled().stream().filter(m -> switch (m) {
            case Scan, AtPlace, App -> true;
            case Remote -> employee.isMayWorkRemotely();
            default -> false;
        }).toList();
    }

    /** The in that has no out yet; null when there is none. */
    ClockEvent open(UUID employeeId) {
        var last = last(employeeId, now());
        return last != null && last.isIn() ? last : null;
    }

    /** What the screen at a work place shows now. */
    @Transactional(readOnly = true)
    public ClockScreenDto screen(String placeCode) {
        var place = setup.activePlace(placeCode);
        var code = isOn(ClockMethod.Scan) ? place.codeAt(now()) : null;
        return new ClockScreenDto(place.getCode(), place.getName(), code == null ? null : code.code(), code == null ? null : code.until(), WorkPlace.CODE_SECONDS, isOn(ClockMethod.Pin));
    }

    // ---- People

    /** The signed-in person: with the code at a work place, or by where their phone is. */
    public ClockedDto clockMine(ClockRequest r) {
        var me = leave.linked();
        var note = clean(r.note());
        if (longer(note, MAX_NOTE)) {
            throw HrErrors.invalid("The note is at most 300 characters.").toException();
        }
        var point = GeoPoint.of(r.latitude(), r.longitude());
        if ((point != null && !point.isValid()) || (r.accuracyMeters() != null && r.accuracyMeters() < 0)) {
            throw HrErrors.LOCATION_NEEDED.toException();
        }
        var source = clean(r.code()) != null ? scanned(r, point) : inApp(me, point, r.accuracyMeters());
        return clock(me, r.direction(), source.noted(note));
    }

    private ClockSource scanned(ClockRequest r, GeoPoint point) {
        if (!isOn(ClockMethod.Scan)) {
            throw HrErrors.METHOD_OFF.toException();
        }
        var place = store.byCode(WorkPlace.class, code(r.placeCode()));
        if (place == null || !place.isActive() || !place.accepts(r.code(), now())) {
            throw HrErrors.CODE_EXPIRED.toException();
        }
        var away = point == null || place.point() == null ? null : point.metersTo(place.point());
        if (place.isScanNeedsLocation()) {
            if (away == null) {
                throw HrErrors.LOCATION_NEEDED.toException();
            }
            if (!place.isWithin(away, r.accuracyMeters())) {
                throw HrErrors.tooFar(place.getName(), away.intValue()).toException();
            }
        }
        return ClockSource.at(ClockMethod.Scan, place.getId()).seen(point, r.accuracyMeters(), away);
    }

    private record Near(WorkPlace place, double away) { }

    private ClockSource inApp(Employee me, GeoPoint point, Double accuracy) {
        var methods = ownMethods(me);
        var byLocation = methods.contains(ClockMethod.AtPlace) || methods.contains(ClockMethod.Remote);
        if (point != null && byLocation) {
            var near = setup.allPlaces().stream().filter(p -> p.isActive() && p.point() != null).map(p -> new Near(p, point.metersTo(p.point())))
                .min(Comparator.comparingDouble(n -> n.away() - n.place().getRadiusMeters())).orElse(null);
            if (near != null && methods.contains(ClockMethod.AtPlace) && near.place().isWithin(near.away(), accuracy)) {
                return ClockSource.at(ClockMethod.AtPlace, near.place().getId()).seen(point, accuracy, near.away());
            }
            if (methods.contains(ClockMethod.Remote)) {
                return ClockSource.at(ClockMethod.Remote, null).seen(point, accuracy, near == null ? null : near.away());
            }
            if (!methods.contains(ClockMethod.App)) {
                throw (near == null ? HrErrors.notFound("A work place with a location") : HrErrors.tooFar(near.place().getName(), (int) near.away())).toException();
            }
        }
        if (!methods.contains(ClockMethod.App)) {
            throw (byLocation ? HrErrors.LOCATION_NEEDED : HrErrors.METHOD_OFF).toException();
        }
        return ClockSource.at(ClockMethod.App, null); // the plain button takes no location, and keeps none
    }

    /** On a shared tablet at a work place. */
    public ClockedDto clockWithPin(PinClockRequest r) {
        if (!isOn(ClockMethod.Pin)) {
            throw HrErrors.METHOD_OFF.toException();
        }
        var place = setup.activePlace(r.placeCode());
        var employee = byNumber(HrSetupService.employees(store), r.staffNumber());
        if (employee == null || !own.run(() -> isRightPin(employee, r.pin()))) { // by itself: a wrong one counts although the call is refused
            throw HrErrors.PIN_WRONG.toException();
        }
        return clock(employee, r.direction(), ClockSource.at(ClockMethod.Pin, place.getId()));
    }

    private boolean isRightPin(Employee employee, String typed) {
        store.lock(Employee.class, employee.getId()); // guesses at the same time all count
        var pin = ClockSetupService.pinOf(store, employee);
        if (pin == null) {
            return false;
        }
        if (pin.isClosed(now())) {
            throw HrErrors.PIN_CLOSED.toException();
        }
        return pin.check(typed, now());
    }

    private static Employee byNumber(List<Employee> staff, String number) {
        var clean = code(number);
        return clean.isEmpty() ? null : staff.stream().filter(e -> e.clockNumber().equals(clean)).findFirst().orElse(null);
    }

    // ---- Devices

    private ClockDevice device(String code, String key) {
        var device = store.byCode(ClockDevice.class, code(code));
        if (device == null || !device.knows(key)) {
            throw HrErrors.DEVICE_UNKNOWN.toException();
        }
        return device;
    }

    private record Seen(int index, DeviceEventRequest event) { }

    /** A reader sends what it saw, now or after it was cut off. What was taken stays taken when others are refused. */
    public DeviceEventsResultDto fromDevice(String deviceCode, String key, DeviceEventsRequest r) {
        var device = device(deviceCode, key);
        if (device.getKind() == ClockDeviceKind.Ussd) {
            throw HrErrors.DEVICE_UNKNOWN.toException();
        }
        if (!isOn(device.getKind().method())) {
            throw HrErrors.METHOD_OFF.toException();
        }
        if (r.events() == null || r.events().isEmpty() || r.events().size() > MAX_BATCH) {
            throw HrErrors.invalid("Send 1 to " + MAX_BATCH + " events at a time.").toException();
        }
        return CurrentUser.runAs("device:" + device.getCode(), () -> take(device, r.events()));
    }

    private DeviceEventsResultDto take(ClockDevice device, List<DeviceEventRequest> events) {
        var staff = HrSetupService.employees(store);
        var inOrder = IntStream.range(0, events.size()).mapToObj(i -> new Seen(i, events.get(i))).sorted(Comparator.comparing(s -> s.event().at().toInstant())).toList();
        var accepted = 0;
        var repeated = 0;
        var refused = new ArrayList<DeviceRefusalDto>();
        for (var seen : inOrder) {
            var e = seen.event();
            var employee = byNumber(staff, e.staffNumber());
            var reason = refusal(employee, e);
            if (reason != null) {
                refused.add(new DeviceRefusalDto(seen.index(), e.staffNumber() == null ? "" : e.staffNumber(), reason));
            } else if (save(employee, e.at(), e.direction(), ClockSource.device(device.getKind().method(), device, clean(e.externalId())), false) == null) {
                repeated++;
            } else {
                accepted++;
            }
        }
        refused.sort(Comparator.comparing(DeviceRefusalDto::index));
        return new DeviceEventsResultDto(accepted, repeated, refused);
    }

    /** Null when it can be taken. */
    private String refusal(Employee employee, DeviceEventRequest e) {
        if (employee == null) {
            return "This number belongs to nobody.";
        }
        if (e.at().isAfter(now().plus(CLOCK_SKEW))) {
            return "The time is in the future: check the clock of the device.";
        }
        if (e.at().isBefore(now().minus(OLDEST_FROM_DEVICE))) {
            return "It is too long ago.";
        }
        if (!employee.isEmployedOn(options.get().dayOf(e.at()))) {
            return "This person did not work here on that day.";
        }
        return longer(e.externalId(), MAX_EXTERNAL_ID) ? "The external id is longer than 100 characters." : null;
    }

    /**
     * One step of a USSD session, as the gateway of Africa's Talking sends it (others are alike): text has all answers so far, joined by "*". "CON" asks
     * on, "END" is the last word.
     */
    public String ussd(String deviceCode, String key, String phone, String text) {
        var device = device(deviceCode, key);
        if (device.getKind() != ClockDeviceKind.Ussd) {
            throw HrErrors.DEVICE_UNKNOWN.toException();
        }
        if (!isOn(ClockMethod.Ussd)) {
            return "END This service is switched off.";
        }
        var number = phone == null ? "" : phone.trim();
        var employee = store.first(Employee.class, "select e from Employee e where e.phone = ?1", number.startsWith("+") ? number : "+" + number);
        if (employee == null || !employee.isEmployedOn(options.get().dayOf(now()))) {
            return "END This phone number is not registered. Ask HR to add it.";
        }
        return CurrentUser.runAs("device:" + device.getCode(), () -> answer(device, employee, text == null ? "" : text.trim()));
    }

    private String answer(ClockDevice device, Employee employee, String text) {
        return switch (text) {
            case "" -> "CON Hello " + employee.getName() + "\n1. Clock in\n2. Clock out\n3. Leave days left";
            case "1" -> byPhone(device, employee, ClockDirection.In);
            case "2" -> byPhone(device, employee, ClockDirection.Out);
            case "3" -> {
                var left = leave.of(employee.getCode(), options.get().dayOf(now()).getYear()).balances().stream().filter(b -> b.left() != null)
                    .map(b -> "\n" + b.typeName() + ": " + plain(b.left())).collect(Collectors.joining());
                yield left.isEmpty() ? "END There are no leave days to show." : "END Days left" + left;
            }
            default -> "END Choose 1, 2 or 3.";
        };
    }

    private String byPhone(ClockDevice device, Employee employee, ClockDirection direction) {
        try {
            var done = clock(employee, direction, ClockSource.device(ClockMethod.Ussd, device, null));
            return "END Clocked " + (direction == ClockDirection.In ? "in" : "out") + " at " + time(done.at()) + ".";
        } catch (DomainException refused) {
            return "END " + refused.error().message();
        }
    }

    // ---- Saving

    /** HR enters what the clock missed. */
    ClockEvent enter(Employee employee, OffsetDateTime at, ClockDirection direction, String note) {
        var saved = save(employee, at, direction, ClockSource.at(ClockMethod.Manual, null).noted(note), false);
        if (saved == null) {
            throw HrErrors.exists("This clocking").toException();
        }
        return saved;
    }

    private ClockedDto clock(Employee employee, ClockDirection direction, ClockSource source) {
        var now = now();
        if (!employee.isEmployedOn(options.get().dayOf(now))) {
            throw HrErrors.leaveNotEmployed(employee.getName()).toException();
        }
        if (direction == ClockDirection.In && store.list(Suspension.class, "select s from Suspension s where s.employeeId = ?1 and s.cancelledAt is null", employee.getId()).stream()
            .anyMatch(s -> s.covers(options.get().dayOf(now)))) {
            throw HrErrors.SUSPENDED.toException();
        }
        var saved = save(employee, now, direction, source, true);
        return new ClockedDto(employee.getName(), saved.getDirection(), saved.getAt());
    }

    /**
     * Null: seen before. direction null: the first is in, the next is out.
     *
     * @param strict a person is told that they are in already; a reader is not argued with
     */
    private ClockEvent save(Employee employee, OffsetDateTime at, ClockDirection direction, ClockSource source, boolean strict) {
        return own.run(() -> {
            store.lock(Employee.class, employee.getId());
            if (source.externalId() != null && store.first(ClockEvent.class, "select e from ClockEvent e where e.deviceId = ?1 and e.externalId = ?2", source.deviceId(), source.externalId()) != null) {
                return null;
            }
            var last = last(employee.getId(), at);
            var isIn = last != null && last.isIn();
            var wanted = direction != null ? direction : isIn ? ClockDirection.Out : ClockDirection.In;
            if (strict && (wanted == ClockDirection.In) == isIn) {
                throw HrErrors.alreadyClocked(wanted, last == null ? "" : time(last.getAt())).toException();
            }
            if (!strict && last != null && Duration.between(last.getAt(), at).compareTo(SAME_TOUCH) < 0 && (direction == null || direction == last.getDirection())) {
                return null;
            }
            var event = new ClockEvent(employee.getId(), wanted == ClockDirection.Out && isIn ? last.getDay() : options.get().dayOf(at), at, wanted, source);
            store.add(event);
            store.flush();
            return event;
        });
    }

    /** The one before, unless so long ago that it was another shift. */
    private ClockEvent last(UUID employeeId, OffsetDateTime at) {
        return store.first(ClockEvent.class, "select e from ClockEvent e where e.employeeId = ?1 and e.voidedAt is null and e.at <= ?2 and e.at > ?3 order by e.at desc", employeeId, at,
            at.minus(ClockEvent.LONGEST_SHIFT));
    }

    private String time(OffsetDateTime at) { return HOURS.format(at.withOffsetSameInstant(options.get().wallClock())); }

    private static OffsetDateTime now() { return OffsetDateTime.now(ZoneOffset.UTC); }
}
