package com.zen36.sharedkernel;

/** Same codes and HTTP mapping as the .NET Error: VALIDATION 400, NOT_FOUND 404, CONFLICT 409, RULE 422, FAILURE 500. */
public record Error(String code, String message, Type type) {

    public enum Type { VALIDATION, NOT_FOUND, CONFLICT, RULE, FAILURE }
}
