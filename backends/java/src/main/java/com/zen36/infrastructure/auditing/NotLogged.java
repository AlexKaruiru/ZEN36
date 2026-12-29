package com.zen36.infrastructure.auditing;

import java.lang.annotation.ElementType;
import java.lang.annotation.Retention;
import java.lang.annotation.RetentionPolicy;
import java.lang.annotation.Target;

/** On a field that must not appear in the audit log: a hash, a key. The change itself is logged. Same as [NotLogged] in .NET. */
@Target(ElementType.FIELD)
@Retention(RetentionPolicy.RUNTIME)
public @interface NotLogged { }
