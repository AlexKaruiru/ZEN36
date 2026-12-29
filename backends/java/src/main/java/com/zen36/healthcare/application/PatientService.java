package com.zen36.healthcare.application;

import static com.zen36.healthcare.application.HospitalRecords.found;
import static com.zen36.healthcare.application.HospitalRecords.today;
import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;

import com.zen36.healthcare.application.HospitalDtos.*;
import com.zen36.healthcare.domain.*;
import com.zen36.infrastructure.persistence.DocumentNumbers;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.settings.Live;
import java.time.LocalDate;
import java.util.Comparator;
import java.util.List;
import java.util.regex.Pattern;
import java.util.stream.Collectors;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** The register of patients. */
@Service
@Transactional
public class PatientService {

    private static final int MOST_FOUND = 50;
    private static final Pattern NUMBER = Pattern.compile("P\\d{1,9}");

    private final Store store;
    private final HospitalRecords records;
    private final DocumentNumbers numbers;
    private final Live<HealthcareOptions> options;

    PatientService(Store store, HospitalRecords records, DocumentNumbers numbers, Live<HealthcareOptions> options) {
        this.store = store;
        this.records = records;
        this.numbers = numbers;
        this.options = options;
    }

    public PatientDto register(RegisterPatientRequest r) {
        numbers.lock("hms.patients");
        checkPerson(r.dateOfBirth(), r.nationalId(), "");
        var number = clean(r.patientNo()) == null ? nextNumber() : r.patientNo();
        var patient = new Patient(number, new Patient.Details(r.firstName(), r.lastName(), r.gender(), r.dateOfBirth(), r.nationalId(), r.phone(), r.nextOfKinName(), r.nextOfKinPhone()),
            options.get().patientPrefix());
        store.add(patient);
        store.flushOr(HmsErrors.exists("Patient", patient.getPatientNo()));
        return dto(patient, null);
    }

    /** exceptNo: the patient that is changed. */
    private void checkPerson(LocalDate born, String nationalId, String exceptNo) {
        if (born != null && born.isAfter(today())) {
            throw HmsErrors.invalid("Date of birth cannot be in the future.").toException();
        }
        var same = clean(nationalId) == null ? null
            : store.first(Patient.class, "select p from Patient p where upper(p.nationalId) = ?1 and p.patientNo <> ?2", code(nationalId), exceptNo);
        if (same != null) {
            throw HmsErrors.exists("A patient with this ID", nationalId.strip() + " (" + same.getPatientNo() + ")").toException();
        }
    }

    /** P0001, P0002, ... after the latest number of that kind. */
    private String nextNumber() {
        var last = store.list(String.class, "select p.patientNo from Patient p where p.patientNo like 'P%'").stream().filter(n -> NUMBER.matcher(n).matches())
            .mapToInt(n -> Integer.parseInt(n.substring(1))).max().orElse(0);
        return "P%04d".formatted(last + 1);
    }

    @Transactional(readOnly = true)
    public PatientDto get(String patientNo) { return dto(records.patient(patientNo)); }

    public PatientDto update(String patientNo, UpdatePatientRequest r) {
        var patient = records.lockedPatient(patientNo);
        checkPerson(r.dateOfBirth(), r.nationalId(), patient.getPatientNo());
        patient.change(new Patient.Details(r.firstName(), r.lastName(), r.gender(), r.dateOfBirth(), r.nationalId(), r.phone(), r.nextOfKinName(), r.nextOfKinPhone()));
        store.flush();
        return dto(patient);
    }

    /** By patient number, name, phone or national ID; nothing typed: the latest registered (up to 50). */
    @Transactional(readOnly = true)
    public List<PatientDto> search(String text) {
        var t = code(text);
        var found = t.isEmpty() ? store.top(Patient.class, MOST_FOUND, "select p from Patient p order by p.createdAt desc")
            : store.top(Patient.class, MOST_FOUND, "select p from Patient p where locate(?1, p.patientNo) > 0 or locate(?1, upper(concat(p.firstName, ' ', p.lastName))) > 0"
                + " or locate(?1, p.phone) > 0 or upper(p.nationalId) = ?1 order by p.createdAt desc", t).stream().sorted(Comparator.comparing(Patient::getPatientNo)).toList();
        var open = store.list(Visit.class, "select v from Visit v where v.patientId in ?1 and v.closedAt is null", found.stream().map(Patient::getId).toList()).stream()
            .collect(Collectors.toMap(Visit::getPatientId, Visit::getVisitNo));
        return found.stream().map(p -> dto(p, open.get(p.getId()))).toList();
    }

    public PatientDto setCover(String patientNo, SetCoverRequest r) {
        var patient = records.lockedPatient(patientNo);
        var payer = records.payer(r.payerCode());
        found(payer != null && !payer.isCash() && payer.isActive() ? payer : null, "Active payer (insurer, scheme or corporate)", r.payerCode());
        patient.setCover(payer.getCode(), r.memberNo(), r.validTo());
        store.flush();
        return dto(patient);
    }

    public PatientDto recordDeath(String patientNo, LocalDate on) {
        var patient = records.findPatient(patientNo);
        found(patient != null && patient.isAlive() && !on.isAfter(today()) ? patient : null, "Living patient (date not in the future)", patientNo);
        patient.died(on);
        store.flush();
        return dto(patient);
    }

    private PatientDto dto(Patient p) {
        var open = records.openVisitOf(p);
        return dto(p, open == null ? null : open.getVisitNo());
    }

    private static PatientDto dto(Patient p, String openVisitNo) {
        return new PatientDto(p.getPatientNo(), p.getFirstName(), p.getLastName(), p.fullName(), p.getGender(), p.getDateOfBirth(), p.getNationalId(), p.getPhone(), p.getNextOfKinName(),
            p.getNextOfKinPhone(), p.getCustomerCode(), p.getStatus(), p.getDiedOn(),
            p.getCovers().stream().sorted(Comparator.comparing(PatientCover::getPayerCode)).map(c -> new CoverDto(c.getPayerCode(), c.getMemberNo(), c.getValidTo())).toList(), openVisitNo);
    }
}
