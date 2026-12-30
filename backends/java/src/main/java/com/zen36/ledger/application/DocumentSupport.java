package com.zen36.ledger.application;

import com.zen36.infrastructure.settings.Live;
import com.zen36.infrastructure.persistence.DocumentNumbers;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.ledger.contracts.PostingService.PostingLine;
import com.zen36.ledger.domain.Account;
import com.zen36.ledger.domain.AccountType;
import com.zen36.ledger.domain.Currency;
import com.zen36.ledger.domain.LedgerErrors;
import com.zen36.ledger.domain.Rules;
import com.zen36.ledger.domain.TaxCode;
import com.zen36.sharedkernel.Error;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.Collection;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.function.Function;
import java.util.function.IntFunction;
import org.springframework.stereotype.Component;

/** What receivables, payables and bank documents share: numbering, pricing with tax, base-currency totals, aging buckets. */
@Component
class DocumentSupport {

    /** baseNet: see Payables.Line. */
    record Input(String description, String accountCode, BigDecimal quantity, BigDecimal unitPrice, String taxCode, BigDecimal baseNet) {
        Input(String description, String accountCode, BigDecimal quantity, BigDecimal unitPrice, String taxCode) { this(description, accountCode, quantity, unitPrice, taxCode, null); }
    }

    record Priced(Input input, String taxCode, BigDecimal net, BigDecimal tax) { }

    record Aging(BigDecimal current, BigDecimal days1To30, BigDecimal days31To60, BigDecimal days61To90, BigDecimal over90, BigDecimal total) { }

    private final Store store;
    private final DocumentNumbers numbers;
    private final Live<LedgerOptions> options;

    DocumentSupport(Store store, DocumentNumbers numbers, Live<LedgerOptions> options) {
        this.store = store;
        this.numbers = numbers;
        this.options = options;
    }

    /** PREFIX-000123. Gap-free: the counter row stays locked until the transaction ends. */
    String nextNumber(String series, String prefix) {
        return numbers.next("ledger", series, prefix);
    }

    /** Net (rounded) and tax on top per line, in the document's currency; every account must exist. */
    List<Priced> price(List<Input> lines, Currency currency, IntFunction<Error> lineInvalid) { return price(lines, currency, lineInvalid, false); }

    /** For credit and debit notes: what is taken back may have a tax code that is no longer used for new documents. */
    List<Priced> priceTakenBack(List<Input> lines, Currency currency) { return price(lines, currency, LedgerErrors::noteLineInvalid, true); }

    private List<Priced> price(List<Input> lines, Currency currency, IntFunction<Error> lineInvalid, boolean inactiveTaxToo) {
        var priced = new java.util.ArrayList<Priced>();
        for (var i = 0; i < lines.size(); i++) {
            var l = lines.get(i);
            if (l.quantity().signum() <= 0 || l.unitPrice().signum() < 0 || Rules.blank(l.accountCode())) {
                throw lineInvalid.apply(i + 1).toException();
            }
            var net = currency.round(l.quantity().multiply(l.unitPrice()));
            var code = Rules.blank(l.taxCode()) ? null : Rules.code(l.taxCode());
            priced.add(new Priced(l, code, net, code == null ? BigDecimal.ZERO : taxOn(net, tax(code), currency.getDecimalPlaces(), inactiveTaxToo)));
        }
        for (var l : lines) {
            if (store.byCode(Account.class, l.accountCode().trim()) == null) {
                throw LedgerErrors.accountNotFound(l.accountCode().trim()).toException();
            }
        }
        return priced;
    }

    private static BigDecimal taxOn(BigDecimal net, TaxCode code, int decimals, boolean inactiveToo) {
        return (inactiveToo ? code.calculateEvenIfInactive(net, false, decimals) : code.calculate(net, false, decimals)).tax();
    }

    TaxCode tax(String code) {
        var tax = store.byCode(TaxCode.class, code);
        if (tax == null) {
            throw LedgerErrors.taxCodeNotFound(code).toException();
        }
        return tax;
    }

    /** Adds amount x rate, rounded to base currency, to the account's total. Each part is rounded on its own; the control side is their sum. */
    static void add(Map<String, BigDecimal> totals, String account, BigDecimal amount, BigDecimal rate, Currency base) {
        totals.merge(account, base.round(amount.multiply(rate)), BigDecimal::add);
    }

    /** A line that was booked at another rate before (baseNet) counts for exactly that; the difference is realised exchange gain or loss. */
    void add(Map<String, BigDecimal> totals, String account, BigDecimal net, BigDecimal baseNet, BigDecimal rate, Currency base) {
        var atRate = base.round(net.multiply(rate));
        var booked = baseNet == null ? atRate : baseNet;
        totals.merge(account, booked, BigDecimal::add);
        if (booked.compareTo(atRate) != 0) {
            totals.merge(realisedFxAccount(), atRate.subtract(booked), BigDecimal::add);
        }
    }

    static Map<String, BigDecimal> totals() { return new LinkedHashMap<>(); }

    /** The bank or cash GL account money goes through: must exist and be an Asset. */
    Account moneyAccount(String code) {
        var account = store.byCode(Account.class, code.trim());
        if (account == null) {
            throw LedgerErrors.accountNotFound(code).toException();
        }
        if (account.getType() != AccountType.Asset) {
            throw LedgerErrors.accountWrongType(account.getCode(), AccountType.Asset.name()).toException();
        }
        return account;
    }

    String realisedFxAccount() {
        if (Rules.blank(options.get().realizedFxAccountCode())) {
            throw LedgerErrors.FX_ACCOUNT_MISSING.toException();
        }
        return options.get().realizedFxAccountCode();
    }

    /** gain above 0 is credited to the realised FX account, a loss (below 0) debited. */
    PostingLine realisedFx(BigDecimal gain) {
        return gain.signum() > 0 ? new PostingLine(realisedFxAccount(), BigDecimal.ZERO, gain, "Realised FX gain")
            : new PostingLine(realisedFxAccount(), gain.negate(), BigDecimal.ZERO, "Realised FX loss");
    }

    static <T> Aging aging(Collection<T> open, LocalDate asOf, Function<T, LocalDate> due, Function<T, BigDecimal> outstanding) {
        var b = new BigDecimal[] {BigDecimal.ZERO, BigDecimal.ZERO, BigDecimal.ZERO, BigDecimal.ZERO, BigDecimal.ZERO};
        for (var d : open) {
            var late = asOf.toEpochDay() - due.apply(d).toEpochDay();
            var i = late <= 0 ? 0 : late <= 30 ? 1 : late <= 60 ? 2 : late <= 90 ? 3 : 4;
            b[i] = b[i].add(outstanding.apply(d));
        }
        return new Aging(b[0], b[1], b[2], b[3], b[4], Rules.sum(open, outstanding));
    }
}
