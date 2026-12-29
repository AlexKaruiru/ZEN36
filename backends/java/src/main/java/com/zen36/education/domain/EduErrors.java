package com.zen36.education.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.fits;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.sharedkernel.Error;
import java.math.BigDecimal;
import java.util.regex.Pattern;

/** Same codes and messages as EduErrors in .NET. */
public final class EduErrors {

    private static final Pattern CODE = Pattern.compile("[A-Z0-9/_-]+");

    private EduErrors() { }

    public static final Error FEES_NOT_CONFIGURED = Error.rule("edu.fees_not_configured", "Set Education:CurrencyCode and Education:ReceivableAccountCode before billing fees.");

    public static Error invalid(String message) { return Error.validation("edu.invalid", message); }

    public static Error notFound(String what, String key) { return Error.notFound("edu.not_found", what + " '" + key + "' was not found."); }

    public static Error exists(String what, String key) { return Error.conflict("edu.exists", what + " '" + key + "' already exists."); }

    public static Error examNotOpen(String code) { return Error.rule("edu.exam_not_open", "Exam " + code + " is published: marks are locked."); }

    public static Error notPublished(String code) { return Error.rule("edu.not_published", "Results of " + code + " are not published yet."); }

    public static Error notYourClass(String subject, String stream) {
        return Error.forbidden("edu.not_your_class", "Only the teacher assigned to " + subject + " in " + stream + " (or an exam manager) can enter these marks.");
    }

    public static Error notClassTeacher(String stream) { return Error.forbidden("edu.not_class_teacher", "Only the class teacher of " + stream + " takes its register."); }

    public static Error studentInactive(String admissionNo) { return Error.rule("edu.student_inactive", "Student " + admissionNo + " has left or graduated."); }

    public static Error structureBilled(String term, String grade) { return Error.rule("edu.structure_billed", "Fees for " + grade + " in " + term + " are already billed: the structure cannot change."); }

    public static Error itemBilled(String item, String admissionNo) {
        return Error.rule("edu.item_billed", item + " is already billed to " + admissionNo + ": credit it in receivables instead.");
    }

    public static Error timetablePublished(String code) { return Error.rule("edu.timetable_published", "Timetable " + code + " is published: move lessons by hand, or create a new timetable."); }

    public static Error inUse(String why) { return Error.rule("edu.in_use", why + ", so it cannot be removed."); }

    public static boolean unfitCode(String code, int max) { return code.length() > max || !CODE.matcher(code).matches(); }

    /** In capitals, or refused. */
    static String checkedCode(String value, int max, String what) {
        var code = code(value);
        if (unfitCode(code, max)) {
            throw invalid(what + ": 1 to " + max + " letters, digits, '-', '/' or '_'.").toException();
        }
        return code;
    }

    /** Without spaces around it, or refused. */
    static String checkedText(String value, int max, String what) {
        if (unfit(value, max)) {
            throw invalid(what + ": 1 to " + max + " characters.").toException();
        }
        return value.strip();
    }

    static boolean unfitMoney(BigDecimal amount) { return amount == null || amount.signum() <= 0 || !fits(amount, 2); }

    /** Null for none. */
    static String unit(String campus) { return clean(code(campus)); }
}
