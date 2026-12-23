package com.zen36.identity.domain;

/** Text checks shared by users, roles and organisation units (same as the helpers in IdentityErrors in .NET). */
final class Texts {

    private Texts() { }

    static boolean code(String value, int min, int max, String extra) {
        if (value == null) {
            return false;
        }
        var v = value.trim();
        return v.length() >= min && v.length() <= max && v.chars().allMatch(c -> c < 128 && Character.isLetterOrDigit(c) || extra.indexOf(c) >= 0);
    }

    static boolean required(String value, int max) { return value != null && !value.isBlank() && value.trim().length() <= max; }

    static boolean email(String email) {
        if (email == null || email.length() > 254 || email.contains(" ") || email.endsWith(".")) {
            return false;
        }
        var at = email.indexOf('@');
        return at > 0 && at == email.lastIndexOf('@') && email.indexOf('.', at) > at + 1;
    }
}
