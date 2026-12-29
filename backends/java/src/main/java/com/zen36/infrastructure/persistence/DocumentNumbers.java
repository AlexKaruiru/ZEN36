package com.zen36.infrastructure.persistence;

import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Component;

/** Numbers without gaps (the counter row stays locked until the transaction ends), and locks by name. */
@Component
public class DocumentNumbers {

    private final JdbcClient jdbc;

    public DocumentNumbers(JdbcClient jdbc) { this.jdbc = jdbc; }

    /** PREFIX-000123 from schema.document_counters; schema and series come from code, never from input. */
    public String next(String schema, String series, String prefix) {
        var number = jdbc.sql("INSERT INTO " + schema + ".document_counters (series, last_number) VALUES (?, 1) ON CONFLICT (series) DO UPDATE SET last_number = " + schema
            + ".document_counters.last_number + 1 RETURNING last_number").param(series).query(Long.class).single();
        return prefix + "-" + "%06d".formatted(number);
    }

    /** The same from a sequence of the module: quicker, and a number is lost when what it was for fails. */
    public String nextOf(String sequence, String prefix) { return prefix + "-" + "%06d".formatted(jdbc.sql("SELECT nextval('" + sequence + "')").query(Long.class).single()); }

    /** One at a time for everything that takes the same name, until the transaction ends. */
    public void lock(String name) { jdbc.sql("SELECT 1 FROM (SELECT pg_advisory_xact_lock(hashtext(?))) l").param(name).query(Integer.class).single(); }
}
