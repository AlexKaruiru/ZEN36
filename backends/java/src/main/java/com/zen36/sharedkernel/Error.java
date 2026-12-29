package com.zen36.sharedkernel;

import java.util.Map;

/** Same codes and HTTP mapping as the .NET Error: VALIDATION 400, UNAUTHORIZED 401, FORBIDDEN 403, NOT_FOUND 404, CONFLICT 409, RULE 422, FAILURE 500. */
public record Error(String code, String message, Type type, Map<String, String[]> details) {

    public enum Type { VALIDATION, UNAUTHORIZED, FORBIDDEN, NOT_FOUND, CONFLICT, RULE, FAILURE }

    public Error(String code, String message, Type type) {
        this(code, message, type, Map.of());
    }

    public static Error validation(String code, String message) { return new Error(code, message, Type.VALIDATION); }

    public static Error notFound(String code, String message) { return new Error(code, message, Type.NOT_FOUND); }

    public static Error conflict(String code, String message) { return new Error(code, message, Type.CONFLICT); }

    public static Error rule(String code, String message) { return new Error(code, message, Type.RULE); }

    public static Error unauthorized(String code, String message) { return new Error(code, message, Type.UNAUTHORIZED); }

    public static Error forbidden(String code, String message) { return new Error(code, message, Type.FORBIDDEN); }

    /** Thrown by services; the API turns it into the same problem+json as .NET. */
    public DomainException toException() {
        return new DomainException(this);
    }

    public static final class DomainException extends RuntimeException {
        private final Error error;

        public DomainException(Error error) {
            super(error.message());
            this.error = error;
        }

        public Error error() {
            return error;
        }
    }
}
