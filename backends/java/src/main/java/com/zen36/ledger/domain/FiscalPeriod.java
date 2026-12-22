package com.zen36.ledger.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.EnumType;
import jakarta.persistence.Enumerated;
import jakarta.persistence.Table;
import java.time.LocalDate;
import java.util.LinkedHashMap;
import java.util.Map;

@Entity
@Table(name = "fiscal_periods", schema = "ledger")
public class FiscalPeriod extends AuditableEntity {

    public enum Status { Open, Closed }

    @Column(name = "code", nullable = false, length = 20)
    private String code;

    @Column(name = "start_date", nullable = false)
    private LocalDate startDate;

    @Column(name = "end_date", nullable = false)
    private LocalDate endDate;

    @Enumerated(EnumType.STRING)
    @Column(name = "status", nullable = false, length = 20)
    private Status status;

    protected FiscalPeriod() { }

    public static FiscalPeriod create(String code, LocalDate start, LocalDate end) {
        if (code == null || code.isBlank()) {
            throw LedgerErrors.PERIOD_CODE_REQUIRED.toException();
        }
        if (end.isBefore(start)) {
            throw LedgerErrors.PERIOD_DATES_INVALID.toException();
        }
        var period = new FiscalPeriod();
        period.code = code.trim();
        period.startDate = start;
        period.endDate = end;
        period.status = Status.Open;
        return period;
    }

    public void close() {
        if (status == Status.Closed) {
            throw LedgerErrors.periodAlreadyClosed(code).toException();
        }
        status = Status.Closed;
    }

    public void reopen() {
        if (status == Status.Open) {
            throw LedgerErrors.periodAlreadyOpen(code).toException();
        }
        status = Status.Open;
    }

    public String getCode() { return code; }

    public LocalDate getStartDate() { return startDate; }

    public LocalDate getEndDate() { return endDate; }

    public Status getStatus() { return status; }

    public Map<String, Object> auditValues() {
        var v = new LinkedHashMap<String, Object>();
        v.put("Id", id);
        v.put("Code", code);
        v.put("Status", status.ordinal());
        v.put("EndDate", endDate.toString());
        v.put("StartDate", startDate.toString());
        return v;
    }
}
