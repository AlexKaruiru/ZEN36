package com.zen36.ledger.application;

import com.zen36.infrastructure.auditing.ApprovalPolicy;
import com.zen36.infrastructure.auditing.ApprovalStatus;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.ledger.application.LedgerDtos.*;
import com.zen36.ledger.contracts.ExchangeRates;
import com.zen36.ledger.contracts.TaxCalculator;
import com.zen36.ledger.domain.Account;
import com.zen36.ledger.domain.AccountType;
import com.zen36.ledger.domain.Currency;
import com.zen36.ledger.domain.ExchangeRate;
import com.zen36.ledger.domain.LedgerErrors;
import com.zen36.ledger.domain.PostingRule;
import com.zen36.ledger.domain.Rules;
import com.zen36.ledger.domain.TaxCode;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.List;
import java.util.UUID;
import java.util.function.Consumer;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Currencies, exchange rates, tax codes and posting rules: the ledger's setup, same behaviour as the .NET services. */
public final class SetupServices {

    private SetupServices() { }

    /** The active account with this code, or the matching error. */
    static Account activeAccount(Store store, String code) {
        var account = store.byCode(Account.class, code.trim());
        if (account == null) {
            throw LedgerErrors.accountNotFound(code.trim()).toException();
        }
        if (!account.isActive()) {
            throw LedgerErrors.accountInactive(account.getCode()).toException();
        }
        return account;
    }

    static Account activeAccount(Store store, String code, AccountType type) {
        var account = activeAccount(store, code);
        if (account.getType() != type) {
            throw LedgerErrors.accountWrongType(account.getCode(), type.name()).toException();
        }
        return account;
    }

    static Currency currency(Store store, String code) {
        var currency = store.byCode(Currency.class, code);
        if (currency == null) {
            throw LedgerErrors.currencyNotFound(code).toException();
        }
        return currency;
    }

    static Currency activeCurrency(Store store, String code) {
        var currency = currency(store, code);
        if (!currency.isActive()) {
            throw LedgerErrors.currencyInactive(code).toException();
        }
        return currency;
    }

    static Currency baseOrNull(Store store) { return store.first(Currency.class, "select c from Currency c where c.isBase = true"); }

    static Currency base(Store store) {
        var base = baseOrNull(store);
        if (base == null) {
            throw LedgerErrors.BASE_CURRENCY_MISSING.toException();
        }
        return base;
    }

    @Service
    @Transactional
    public static class Currencies {

        private final Store store;

        public Currencies(Store store) { this.store = store; }

        public List<CurrencyDto> list() {
            return store.list(Currency.class, "select c from Currency c order by c.isBase desc, c.code").stream().map(CurrencyDto::of).toList();
        }

        public CurrencyDto create(CreateCurrencyRequest request) {
            var currency = Currency.create(request.code(), request.name(), request.decimalPlaces(), Boolean.TRUE.equals(request.isBase()));
            if (store.byCode(Currency.class, currency.getCode()) != null) {
                throw LedgerErrors.currencyCodeTaken(currency.getCode()).toException();
            }
            if (currency.isBase() && baseOrNull(store) != null) {
                throw LedgerErrors.BASE_CURRENCY_EXISTS.toException();
            }
            store.add(currency);
            store.flushOr(currency.isBase() ? LedgerErrors.BASE_CURRENCY_EXISTS : LedgerErrors.currencyCodeTaken(currency.getCode()));
            return CurrencyDto.of(currency);
        }

        public CurrencyDto activate(String code) { return change(code, Currency::activate); }

        public CurrencyDto deactivate(String code) { return change(code, Currency::deactivate); }

        private CurrencyDto change(String code, Consumer<Currency> change) {
            var currency = currency(store, Rules.code(code));
            change.accept(currency);
            store.flush();
            return CurrencyDto.of(currency);
        }
    }

    @Service
    @Transactional
    public static class Rates implements ExchangeRates {

        private final Store store;
        private final ApprovalPolicy approvals;

        public Rates(Store store, ApprovalPolicy approvals) {
            this.store = store;
            this.approvals = approvals;
        }

        public List<ExchangeRateDto> list(String currencyCode, LocalDate from, LocalDate to) {
            return store.top(ExchangeRate.class, Store.LIST_LIMIT, "select r from ExchangeRate r where r.currencyCode like ?1 and r.rateDate between ?2 and ?3"
                    + " order by r.currencyCode, r.rateDate desc",
                currencyCode == null ? "%" : Rules.code(currencyCode), from == null ? LocalDate.of(1, 1, 1) : from, to == null ? LocalDate.of(9999, 12, 31) : to)
                .stream().map(ExchangeRateDto::of).toList();
        }

        @Override
        public String baseCurrency() {
            var currency = store.first(Currency.class, "select c from Currency c where c.isBase = true");
            return currency == null ? null : currency.getCode();
        }

        public ExchangeRateDto create(CreateExchangeRateRequest request) {
            var base = base(store);
            var currency = currency(store, Rules.code(request.currencyCode()));
            var rate = ExchangeRate.create(currency, base, request.rateDate(), request.rate());
            var exists = LedgerErrors.rateExists(currency.getCode(), request.rateDate());
            if (store.first(ExchangeRate.class, "select r from ExchangeRate r where r.currencyCode = ?1 and r.rateDate = ?2", currency.getCode(), request.rateDate()) != null) {
                throw exists.toException();
            }
            approvals.apply(rate, ExchangeRate.RECORD_TYPE);
            store.add(rate);
            store.flushOr(exists);
            return ExchangeRateDto.of(rate);
        }

        public ExchangeRateDto correct(UUID id, BigDecimal newRate) {
            return change(id, r -> {
                r.correct(newRate);
                approvals.apply(r, ExchangeRate.RECORD_TYPE);
            });
        }

        public ExchangeRateDto approve(UUID id, ApprovalDecisionRequest d) { return change(id, r -> r.approve(CurrentUser.userName(), ApprovalDecisionRequest.remarks(d), ApprovalDecisionRequest.seen(d))); }

        public ExchangeRateDto reject(UUID id, ApprovalDecisionRequest d) { return change(id, r -> r.reject(CurrentUser.userName(), ApprovalDecisionRequest.remarks(d), ApprovalDecisionRequest.seen(d))); }

        public ExchangeRateDto sendBack(UUID id, ApprovalDecisionRequest d) { return change(id, r -> r.sendBack(CurrentUser.userName(), ApprovalDecisionRequest.remarks(d))); }

        public ConversionDto convert(ConvertRequest request) {
            var c = toBase(request.currencyCode(), request.amount(), request.date());
            return new ConversionDto(c.currencyCode(), c.amount(), c.baseCurrencyCode(), c.rate(), c.rateDate(), c.baseAmount());
        }

        @Override
        public Conversion toBase(String currencyCode, BigDecimal amount, LocalDate date) {
            var base = base(store);
            var code = Rules.code(currencyCode);
            var currency = activeCurrency(store, code);
            if (amount.signum() < 0 || !Rules.fits(amount, currency.getDecimalPlaces())) {
                throw LedgerErrors.currencyAmountInvalid(code, currency.getDecimalPlaces()).toException();
            }
            if (currency.isBase()) {
                return new Conversion(code, amount, code, BigDecimal.ONE, null, amount);
            }
            var rate = store.first(ExchangeRate.class, "select r from ExchangeRate r where r.currencyCode = ?1 and r.rateDate <= ?2 and r.status = ?3 order by r.rateDate desc",
                code, date, ApprovalStatus.Approved);
            if (rate == null) {
                throw LedgerErrors.noRateOnOrBefore(code, date).toException();
            }
            return new Conversion(code, amount, base.getCode(), rate.getRate(), rate.getRateDate(), base.round(amount.multiply(rate.getRate())));
        }

        private ExchangeRateDto change(UUID id, Consumer<ExchangeRate> change) {
            var rate = store.lock(ExchangeRate.class, id);
            if (rate == null) {
                throw LedgerErrors.rateNotFound(id).toException();
            }
            change.accept(rate);
            store.flush();
            return ExchangeRateDto.of(rate);
        }
    }

    @Service
    @Transactional
    public static class TaxCodes implements TaxCalculator {

        private final Store store;
        private final ApprovalPolicy approvals;

        public TaxCodes(Store store, ApprovalPolicy approvals) {
            this.store = store;
            this.approvals = approvals;
        }

        public List<TaxCodeDto> list() { return store.list(TaxCode.class, "select t from TaxCode t order by t.code").stream().map(TaxCodeDto::of).toList(); }

        public TaxCodeDto get(String code) { return TaxCodeDto.of(find(code)); }

        public TaxCodeDto create(CreateTaxCodeRequest request) {
            var tax = TaxCode.create(request.code(), request.name(), request.rate(), request.outputAccountCode(), request.inputAccountCode());
            if (store.byCode(TaxCode.class, tax.getCode()) != null) {
                throw LedgerErrors.taxCodeTaken(tax.getCode()).toException();
            }
            // Output tax is owed (Liability); input tax is claimable (Asset, or a Liability netted off).
            if (tax.getOutputAccountCode() != null && activeAccount(store, tax.getOutputAccountCode()).getType() != AccountType.Liability) {
                throw LedgerErrors.taxAccountWrongType(tax.getOutputAccountCode(), "output").toException();
            }
            if (tax.getInputAccountCode() != null) {
                var type = activeAccount(store, tax.getInputAccountCode()).getType();
                if (type != AccountType.Asset && type != AccountType.Liability) {
                    throw LedgerErrors.taxAccountWrongType(tax.getInputAccountCode(), "input").toException();
                }
            }
            approvals.apply(tax, TaxCode.RECORD_TYPE);
            store.add(tax);
            store.flushOr(LedgerErrors.taxCodeTaken(tax.getCode()));
            return TaxCodeDto.of(tax);
        }

        public TaxCodeDto rename(String code, String name) {
            return change(code, t -> {
                t.rename(name);
                approvals.apply(t, TaxCode.RECORD_TYPE);
            });
        }

        public TaxCodeDto approve(String code, ApprovalDecisionRequest d) { return change(code, t -> t.approve(CurrentUser.userName(), ApprovalDecisionRequest.remarks(d), ApprovalDecisionRequest.seen(d))); }

        public TaxCodeDto reject(String code, ApprovalDecisionRequest d) { return change(code, t -> t.reject(CurrentUser.userName(), ApprovalDecisionRequest.remarks(d), ApprovalDecisionRequest.seen(d))); }

        public TaxCodeDto sendBack(String code, ApprovalDecisionRequest d) { return change(code, t -> t.sendBack(CurrentUser.userName(), ApprovalDecisionRequest.remarks(d))); }

        public TaxCodeDto activate(String code) { return change(code, TaxCode::activate); }

        public TaxCodeDto deactivate(String code) { return change(code, TaxCode::deactivate); }

        public TaxCalculationDto calculate(String code, CalculateTaxRequest request) {
            var r = calculate(code, request.amount(), Boolean.TRUE.equals(request.inclusive()));
            return new TaxCalculationDto(r.taxCode(), r.rate(), r.net(), r.tax(), r.gross());
        }

        @Override
        public TaxResult calculate(String taxCode, BigDecimal amount, boolean inclusive) {
            var tax = find(taxCode);
            var split = tax.calculate(amount, inclusive, 2);
            return new TaxResult(tax.getCode(), tax.getRate(), split.net(), split.tax(), split.gross(), tax.getOutputAccountCode(), tax.getInputAccountCode());
        }

        @Override
        public List<TaxCodeInfo> usable() {
            return store.list(TaxCode.class, "select t from TaxCode t order by t.code").stream().filter(t -> t.isActive() && t.isApproved())
                .map(t -> new TaxCodeInfo(t.getCode(), t.getName(), t.getRate(), t.getOutputAccountCode() != null, t.getInputAccountCode() != null)).toList();
        }

        private TaxCode find(String code) {
            var tax = store.byCode(TaxCode.class, Rules.code(code));
            if (tax == null) {
                throw LedgerErrors.taxCodeNotFound(code).toException();
            }
            return tax;
        }

        private TaxCodeDto change(String code, Consumer<TaxCode> change) {
            var tax = store.lock(TaxCode.class, find(code).getId());
            change.accept(tax);
            store.flush();
            return TaxCodeDto.of(tax);
        }
    }

    @Service
    @Transactional
    public static class PostingRules {

        private final Store store;
        private final ApprovalPolicy approvals;

        public PostingRules(Store store, ApprovalPolicy approvals) {
            this.store = store;
            this.approvals = approvals;
        }

        public List<PostingRuleDto> list() { return store.list(PostingRule.class, "select r from PostingRule r order by r.code").stream().map(PostingRuleDto::of).toList(); }

        public PostingRuleDto get(String code) { return PostingRuleDto.of(find(store, code)); }

        public PostingRuleDto create(CreatePostingRuleRequest request) {
            var specs = request.lines().stream().map(PostingRuleLineRequest::toSpec).toList();
            var rule = PostingRule.create(request.code(), request.description(), specs);
            if (store.byCode(PostingRule.class, rule.getCode()) != null) {
                throw LedgerErrors.ruleCodeTaken(rule.getCode()).toException();
            }
            specs.forEach(s -> activeAccount(store, s.accountCode()));
            approvals.apply(rule, PostingRule.RECORD_TYPE);
            store.add(rule);
            store.flushOr(LedgerErrors.ruleCodeTaken(rule.getCode()));
            return PostingRuleDto.of(rule);
        }

        public PostingRuleDto update(String code, UpdatePostingRuleRequest request) {
            var specs = request.lines().stream().map(PostingRuleLineRequest::toSpec).toList();
            return change(code, r -> {
                specs.forEach(s -> activeAccount(store, s.accountCode()));
                r.update(request.description(), specs, store::flush);
                approvals.apply(r, PostingRule.RECORD_TYPE);
            });
        }

        public PostingRuleDto approve(String code, ApprovalDecisionRequest d) { return change(code, r -> r.approve(CurrentUser.userName(), ApprovalDecisionRequest.remarks(d), ApprovalDecisionRequest.seen(d))); }

        public PostingRuleDto reject(String code, ApprovalDecisionRequest d) { return change(code, r -> r.reject(CurrentUser.userName(), ApprovalDecisionRequest.remarks(d), ApprovalDecisionRequest.seen(d))); }

        public PostingRuleDto sendBack(String code, ApprovalDecisionRequest d) { return change(code, r -> r.sendBack(CurrentUser.userName(), ApprovalDecisionRequest.remarks(d))); }

        static PostingRule find(Store store, String code) {
            var rule = store.byCode(PostingRule.class, code.trim().toLowerCase());
            if (rule == null) {
                throw LedgerErrors.ruleNotFound(code).toException();
            }
            return rule;
        }

        private PostingRuleDto change(String code, Consumer<PostingRule> change) {
            var rule = store.lock(PostingRule.class, find(store, code).getId());
            change.accept(rule);
            store.flush();
            return PostingRuleDto.of(rule);
        }
    }
}
