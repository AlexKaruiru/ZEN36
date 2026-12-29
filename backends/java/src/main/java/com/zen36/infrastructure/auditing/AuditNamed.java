package com.zen36.infrastructure.auditing;

/** An entity that the audit log calls something else than its class: one class here, several in .NET. */
public interface AuditNamed {

    String auditName();
}
