package com.zen36.infrastructure.security;

import java.lang.annotation.ElementType;
import java.lang.annotation.Retention;
import java.lang.annotation.RetentionPolicy;
import java.lang.annotation.Target;

/** 403 unless the signed-in user holds the permission; same as [RequirePermission] in .NET. */
@Retention(RetentionPolicy.RUNTIME)
@Target({ElementType.METHOD, ElementType.TYPE})
public @interface RequirePermission {
    /** Several: any one of them is enough. */
    String[] value();
}
