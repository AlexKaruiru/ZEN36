package com.zen36.healthcare.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.util.Set;
import java.util.regex.Pattern;
import java.util.stream.IntStream;

/** A ward with numbered beds 1..bedCount and a daily bed charge (a service of the Ward department). */
@Entity
@Table(name = "wards", schema = "hms")
public class Ward extends AuditableEntity {

    private static final int MOST_BEDS = 500;
    private static final Pattern NUMBER = Pattern.compile("[1-9]\\d{0,3}");

    @Column(name = "code", nullable = false, length = 20)
    private String code;

    @Column(name = "name", nullable = false, length = 100)
    private String name;

    @Column(name = "gender", length = 1)
    private String gender;

    @Column(name = "bed_count", nullable = false)
    private int bedCount;

    @Column(name = "bed_service_code", nullable = false, length = 30)
    private String bedServiceCode;

    @Column(name = "branch", length = 50)
    private String branch;

    protected Ward() { }

    public Ward(String code, String name, String gender, int bedCount, String bedServiceCode, String branch) {
        var wanted = code(code);
        var only = clean(code(gender));
        if (HmsErrors.unfitCode(wanted, 20) || unfit(name, 100) || only != null && !Patient.GENDERS.contains(only) || unfitBeds(bedCount)) {
            throw HmsErrors.invalid("Ward: code, name, gender M/F or none, 1-500 beds.").toException();
        }
        this.code = wanted;
        this.name = name.strip();
        this.gender = only;
        this.bedCount = bedCount;
        this.bedServiceCode = bedServiceCode;
        this.branch = clean(branch);
    }

    private static boolean unfitBeds(int beds) { return beds < 1 || beds > MOST_BEDS; }

    /** highestTaken: number of the highest bed somebody lies in; the ward keeps at least that many. */
    public void change(String newName, int beds, String serviceCode, int highestTaken) {
        if (unfit(newName, 100) || unfitBeds(beds)) {
            throw HmsErrors.invalid("Ward: a name and 1-500 beds.").toException();
        }
        if (beds < highestTaken) {
            throw HmsErrors.rule("bed_in_use", "Somebody is in bed " + highestTaken + " of ward " + code + ": move them first.").toException();
        }
        name = newName.strip();
        bedCount = beds;
        bedServiceCode = serviceCode;
    }

    /** The bed asked for, or the first free one. */
    public String bed(String wanted, Set<String> taken) {
        var bed = clean(wanted);
        if (bed == null) {
            return IntStream.rangeClosed(1, bedCount).mapToObj(Integer::toString).filter(b -> !taken.contains(b)).findFirst()
                .orElseThrow(() -> HmsErrors.rule("ward_full", "Ward " + code + " has no free bed.").toException());
        }
        var number = numberOf(bed);
        if (number < 1 || number > bedCount || taken.contains(bed)) {
            throw HmsErrors.invalid("Bed " + bed + " is not a free bed of ward " + code + " (1-" + bedCount + ").").toException();
        }
        return bed;
    }

    /** 0 for a bed that is not a number. */
    public static int numberOf(String bed) { return NUMBER.matcher(bed).matches() ? Integer.parseInt(bed) : 0; }

    public String getCode() { return code; }

    public String getName() { return name; }

    public String getGender() { return gender; }

    public int getBedCount() { return bedCount; }

    public String getBedServiceCode() { return bedServiceCode; }

    public String getBranch() { return branch; }
}
