package com.zen36.ledger.domain;

import com.zen36.infrastructure.auditing.ApprovableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import org.hibernate.annotations.SQLRestriction;

/** Base units per 1 unit of the currency on a date; maker-checker ("fin.exchange_rate"). Posted documents keep the rate they used. */
@Entity
@Table(name = "exchange_rates", schema = "ledger")
@SQLRestriction("is_deleted = false")
public class ExchangeRate extends ApprovableEntity {

    public static final String RECORD_TYPE = "fin.exchange_rate";

    @Column(name = "currency_code", nullable = false, length = 3)
    private String currencyCode;

    @Column(name = "rate_date", nullable = false)
    private LocalDate rateDate;

    @Column(name = "rate", nullable = false, precision = 18, scale = 8)
    private BigDecimal rate;

    protected ExchangeRate() { }

    public static ExchangeRate create(Currency currency, Currency base, LocalDate rateDate, BigDecimal rate) {
        if (currency.isBase() || currency.getCode().equals(base.getCode())) {
            throw LedgerErrors.rateForBaseCurrency(currency.getCode()).toException();
        }
        if (!currency.isActive()) {
            throw LedgerErrors.currencyInactive(currency.getCode()).toException();
        }
        var created = new ExchangeRate();
        created.currencyCode = currency.getCode();
        created.rateDate = rateDate;
        created.rate = checked(rate);
        return created;
    }

    /** Needs approval again (when the policy requires it). */
    public void correct(BigDecimal newRate) {
        rate = checked(newRate);
        markEdited();
    }

    private static BigDecimal checked(BigDecimal rate) {
        if (rate == null || rate.signum() <= 0 || !Rules.fits(rate, 8)) {
            throw LedgerErrors.RATE_INVALID.toException();
        }
        return rate;
    }

    public String getCurrencyCode() { return currencyCode; }
    public LocalDate getRateDate() { return rateDate; }
    public BigDecimal getRate() { return rate; }
}
