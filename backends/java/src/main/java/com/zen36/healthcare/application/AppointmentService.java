package com.zen36.healthcare.application;

import static com.zen36.healthcare.application.HospitalRecords.found;
import static com.zen36.healthcare.application.HospitalRecords.now;
import static com.zen36.healthcare.application.HospitalRecords.startOf;
import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.longer;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.healthcare.application.HospitalDtos.*;
import com.zen36.healthcare.domain.*;
import com.zen36.infrastructure.persistence.DocumentNumbers;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.sharedkernel.BusinessTime;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.time.format.DateTimeFormatter;
import java.util.List;
import java.util.UUID;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Booked slots with clinicians. */
@Service
@Transactional
public class AppointmentService {

    private static final DateTimeFormatter CLOCK = DateTimeFormatter.ofPattern("HH:mm");
    private static final int SHORTEST = 5;
    private static final int LONGEST = 480;

    private final Store store;
    private final HospitalRecords records;
    private final VisitService visits;
    private final DocumentNumbers numbers;

    AppointmentService(Store store, HospitalRecords records, VisitService visits, DocumentNumbers numbers) {
        this.store = store;
        this.records = records;
        this.visits = visits;
        this.numbers = numbers;
    }

    public AppointmentDto book(BookAppointmentRequest r) {
        var patient = records.findPatient(r.patientNo());
        found(patient != null && patient.isAlive() ? patient : null, "Patient", r.patientNo());
        if (unfit(r.clinician(), 100) || r.minutes() < SHORTEST || r.minutes() > LONGEST || longer(clean(r.reason()), 500) || r.startsAt() == null || r.startsAt().isBefore(now())) {
            throw HmsErrors.invalid("Appointment: a clinician, 5-480 minutes, a reason up to 500 characters, not in the past.").toException();
        }
        var starts = r.startsAt().withOffsetSameInstant(ZoneOffset.UTC);
        var appointment = new Appointment(patient.getId(), r.clinician().strip(), starts, r.minutes(), r.reason(), r.branch());
        numbers.lock("hms.appointments." + appointment.getClinician());
        store.list(Appointment.class, "select a from Appointment a where a.status = ?1 and a.clinician = ?2 and a.startsAt < ?3 order by a.startsAt", AppointmentStatus.Booked,
            appointment.getClinician(), appointment.endsAt()).stream().filter(a -> starts.isBefore(a.endsAt())).findFirst().ifPresent(a -> {
                throw HmsErrors.rule("slot_taken", a.getClinician() + " is booked from " + clock(a.getStartsAt()) + " to " + clock(a.endsAt()) + " that day.").toException();
            });
        store.add(appointment);
        store.flush();
        return dto(appointment, patient);
    }

    private static String clock(OffsetDateTime at) { return CLOCK.format(BusinessTime.local(at)); }

    /** One day, or every day up to and with until: a month as a calendar shows it, with the weeks around it. clinician null: everyone's. */
    @Transactional(readOnly = true)
    public List<AppointmentDto> list(LocalDate date, LocalDate until, String clinician) {
        var last = until == null ? date : until;
        if (last.isBefore(date) || !last.isBefore(date.plusDays(62))) {
            throw HmsErrors.invalid("Appointments: the last day is not before the first, and at most 62 days at once.").toException();
        }
        var caller = CurrentUser.get();
        var found = store.list(Appointment.class, "select a from Appointment a where a.startsAt >= ?1 and a.startsAt < ?2 order by a.startsAt", startOf(date), startOf(last.plusDays(1))).stream()
            .filter(a -> (clean(clinician) == null || a.getClinician().equalsIgnoreCase(clinician.strip())) && caller.seesUnit(a.getBranch())).toList();
        var patients = records.patients(found.stream().map(Appointment::getPatientId));
        return found.stream().map(a -> dto(a, patients.get(a.getPatientId()))).toList();
    }

    private Appointment booked(UUID id) {
        var appointment = store.lock(Appointment.class, id);
        return found(appointment != null && appointment.getStatus() == AppointmentStatus.Booked ? appointment : null, "Booked appointment", id.toString());
    }

    /** The patient arrived: opens their visit (or uses the one already open), paid by the payer given or cash. */
    public AppointmentDto arrive(UUID id, String payerCode) {
        var appointment = booked(id);
        var patient = store.find(Patient.class, appointment.getPatientId());
        var open = records.openVisitOf(patient);
        appointment.arrived(open != null ? open.getVisitNo() : visits.open(new OpenVisitRequest(patient.getPatientNo(), payerCode, appointment.getBranch(), null)).visitNo());
        store.flush();
        return dto(appointment, patient);
    }

    public AppointmentDto close(UUID id, boolean noShow) {
        var appointment = booked(id);
        appointment.close(noShow);
        store.flush();
        return dto(appointment, store.find(Patient.class, appointment.getPatientId()));
    }

    private static AppointmentDto dto(Appointment a, Patient p) {
        return new AppointmentDto(a.getId(), p.getPatientNo(), p.fullName(), a.getClinician(), a.getStartsAt(), a.getMinutes(), a.getReason(), a.getBranch(), a.getStatus(), a.getVisitNo());
    }
}
