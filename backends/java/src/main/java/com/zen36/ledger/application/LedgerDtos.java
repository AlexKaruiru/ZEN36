package com.zen36.ledger.application;

import com.zen36.infrastructure.auditing.ApprovalStatus;
import com.zen36.ledger.domain.*;
import jakarta.validation.Valid;
import jakarta.validation.constraints.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.util.List;
import java.util.Map;
import java.util.TreeMap;
import java.util.UUID;

/** Request and response shapes, checks included, field for field the same as the .NET DTOs (camelCase JSON). */
public final class LedgerDtos {

    /** Blank, or something@something.something. */
    static final String EMAIL = "^\\s*$|^[^@\\s,;<>]+@[^@\\s,;<>]+\\.[^@\\s,;<>]+$";

    private LedgerDtos() { }

    public record AccountDto(UUID id, String code, String name, AccountType type, boolean isActive) {
        public static AccountDto of(Account a) { return new AccountDto(a.getId(), a.getCode(), a.getName(), a.getType(), a.isActive()); }
    }

    public record CreateAccountRequest(@NotBlank @Size(max = 20) String code, @NotBlank @Size(max = 200) String name, @NotNull AccountType type) { }

    public record FiscalPeriodDto(UUID id, String code, LocalDate startDate, LocalDate endDate, FiscalPeriod.Status status) {
        public static FiscalPeriodDto of(FiscalPeriod p) { return new FiscalPeriodDto(p.getId(), p.getCode(), p.getStartDate(), p.getEndDate(), p.getStatus()); }
    }

    public record CreateFiscalPeriodRequest(@NotBlank @Size(max = 20) String code, @NotNull LocalDate startDate, @NotNull LocalDate endDate) { }

    public record JournalLineRequest(@NotNull UUID accountId, @DecimalMin("0") BigDecimal debit, @DecimalMin("0") BigDecimal credit, @Size(max = 500) String memo) { }

    public record PostJournalRequest(@NotNull LocalDate entryDate, @Size(max = 50) String reference, @NotBlank @Size(max = 500) String description,
                                     @NotNull List<@Valid JournalLineRequest> lines) { }

    public record ReverseJournalRequest(@NotNull LocalDate entryDate, @Size(max = 500) String description) { }

    public record JournalLineDto(UUID accountId, String accountCode, BigDecimal debit, BigDecimal credit, String memo) { }

    public record JournalEntryDto(UUID id, long number, LocalDate entryDate, String reference, String description, JournalEntry.Status status,
                                  UUID reversesJournalId, BigDecimal totalDebit, BigDecimal totalCredit, List<JournalLineDto> lines,
                                  UUID reversedByJournalId, String sourceModule, String postedBy, OffsetDateTime postedAt) {
        public static JournalEntryDto of(JournalEntry j) {
            return new JournalEntryDto(j.getId(), j.getNumber(), j.getEntryDate(), j.getReference(), j.getDescription(), j.getStatus(), j.getReversesJournalId(),
                j.totalDebit(), j.totalCredit(),
                j.getLines().stream().map(l -> new JournalLineDto(l.getAccountId(), l.getAccountCode(), l.getDebit(), l.getCredit(), l.getMemo())).toList(),
                j.getReversedByJournalId(), j.getSourceModule(), j.getCreatedBy(), j.getCreatedAt());
        }
    }

    public record JournalSummaryDto(UUID id, long number, LocalDate entryDate, String reference, String description, JournalEntry.Status status, BigDecimal total,
                                    String sourceModule, String postedBy, OffsetDateTime postedAt) { }

    public record ApprovalDecisionRequest(String remarks, OffsetDateTime changedAt) {
        static String remarks(ApprovalDecisionRequest request) { return request == null ? null : request.remarks(); }
        /** The version the checker looked at, or null. */
        static OffsetDateTime seen(ApprovalDecisionRequest request) { return request == null ? null : request.changedAt(); }
    }

    // ---- Currencies and exchange rates

    public record CurrencyDto(UUID id, String code, String name, int decimalPlaces, boolean isBase, boolean isActive) {
        static CurrencyDto of(Currency c) { return new CurrencyDto(c.getId(), c.getCode(), c.getName(), c.getDecimalPlaces(), c.isBase(), c.isActive()); }
    }

    public record CreateCurrencyRequest(@NotBlank @Size(min = 3, max = 3) String code, @NotBlank @Size(max = 100) String name,
                                        @NotNull @Min(0) @Max(4) Integer decimalPlaces, Boolean isBase) { }

    public record ExchangeRateDto(UUID id, String currencyCode, LocalDate rateDate, BigDecimal rate, ApprovalStatus status, String verifiedBy,
                                  OffsetDateTime verifiedAt, String verifierRemarks, String changedBy) {
        static ExchangeRateDto of(ExchangeRate r) {
            return new ExchangeRateDto(r.getId(), r.getCurrencyCode(), r.getRateDate(), r.getRate(), r.getStatus(), r.getVerifiedBy(), r.getVerifiedAt(), r.getVerifierRemarks(),
                r.getMaker());
        }
    }

    public record CreateExchangeRateRequest(@NotBlank @Size(min = 3, max = 3) String currencyCode, @NotNull LocalDate rateDate, @NotNull @Positive BigDecimal rate) { }

    public record CorrectExchangeRateRequest(BigDecimal rate) { }

    public record ConvertRequest(@NotBlank String currencyCode, @NotNull BigDecimal amount, @NotNull LocalDate date) { }

    public record ConversionDto(String currencyCode, BigDecimal amount, String baseCurrencyCode, BigDecimal rate, LocalDate rateDate, BigDecimal baseAmount) { }

    // ---- Tax codes

    public record TaxCodeDto(UUID id, String code, String name, BigDecimal rate, String outputAccountCode, String inputAccountCode, boolean isActive,
                             ApprovalStatus status, String verifiedBy, OffsetDateTime verifiedAt, String verifierRemarks, String changedBy) {
        static TaxCodeDto of(TaxCode t) {
            return new TaxCodeDto(t.getId(), t.getCode(), t.getName(), t.getRate(), t.getOutputAccountCode(), t.getInputAccountCode(), t.isActive(), t.getStatus(),
                t.getVerifiedBy(), t.getVerifiedAt(), t.getVerifierRemarks(), t.getMaker());
        }
    }

    public record CreateTaxCodeRequest(@NotBlank @Size(max = 20) String code, @NotBlank @Size(max = 100) String name,
                                       @NotNull @DecimalMin("0") @DecimalMax("100") BigDecimal rate, @Size(max = 20) String outputAccountCode,
                                       @Size(max = 20) String inputAccountCode) { }

    public record UpdateTaxCodeRequest(@NotBlank @Size(max = 100) String name) { }

    public record CalculateTaxRequest(@NotNull BigDecimal amount, Boolean inclusive) { }

    public record TaxCalculationDto(String taxCode, BigDecimal rate, BigDecimal net, BigDecimal tax, BigDecimal gross) { }

    // ---- Posting rules

    public record PostingRuleLineRequest(@NotNull PostingRule.Side side, @NotBlank @Size(max = 20) String accountCode, @NotBlank @Size(max = 30) String amountKey,
                                         @Size(max = 200) String memo) {
        PostingRule.LineSpec toSpec() { return new PostingRule.LineSpec(side, accountCode, amountKey, memo); }
    }

    public record CreatePostingRuleRequest(@NotBlank @Size(max = 50) String code, @NotBlank @Size(max = 200) String description,
                                           @NotNull List<@NotNull @Valid PostingRuleLineRequest> lines) { }

    public record UpdatePostingRuleRequest(@NotBlank @Size(max = 200) String description, @NotNull List<@NotNull @Valid PostingRuleLineRequest> lines) { }

    public record PostingRuleLineDto(int lineNo, PostingRule.Side side, String accountCode, String amountKey, String memo) { }

    public record PostingRuleDto(UUID id, String code, String description, ApprovalStatus status, String verifiedBy, OffsetDateTime verifiedAt,
                                 String verifierRemarks, String changedBy, List<PostingRuleLineDto> lines) {
        static PostingRuleDto of(PostingRule r) {
            return new PostingRuleDto(r.getId(), r.getCode(), r.getDescription(), r.getStatus(), r.getVerifiedBy(), r.getVerifiedAt(), r.getVerifierRemarks(), r.getMaker(),
                r.getLines().stream().map(l -> new PostingRuleLineDto(l.getLineNo(), l.getSide(), l.getAccountCode(), l.getAmountKey(), l.getMemo())).toList());
        }
    }

    public record PostByRuleRequest(@NotBlank @Size(max = 50) String ruleCode, @NotNull LocalDate entryDate, @Size(max = 50) String reference,
                                    @NotBlank @Size(max = 500) String description, @NotNull Map<String, @NotNull BigDecimal> amounts) { }

    // ---- Cash and bank

    public record BankAccountDto(UUID id, String code, String name, String bankName, String accountNumberLast4, String currencyCode, String glAccountCode, boolean isActive) {
        static BankAccountDto of(BankAccount b) {
            return new BankAccountDto(b.getId(), b.getCode(), b.getName(), b.getBankName(), b.getAccountNumberLast4(), b.getCurrencyCode(), b.getGlAccountCode(), b.isActive());
        }
    }

    public record CreateBankAccountRequest(@NotBlank @Size(max = 20) String code, @NotBlank @Size(max = 100) String name, @Size(max = 100) String bankName,
                                           @Size(max = 4) String accountNumberLast4, @NotBlank @Size(max = 20) String glAccountCode) { }

    public record UpdateBankAccountRequest(@NotBlank @Size(max = 100) String name, @Size(max = 100) String bankName, @Size(max = 4) String accountNumberLast4) { }

    public record BankEntryDto(UUID id, String number, String bankAccountCode, BankEntry.Kind kind, LocalDate entryDate, BigDecimal amount, String counterAccountCode,
                               String toBankAccountCode, String description, String reference, UUID journalId, ApprovalStatus status, String verifiedBy,
                               OffsetDateTime verifiedAt, String verifierRemarks, String createdBy, OffsetDateTime createdAt, String changedBy,
                               OffsetDateTime changedAt) {
        static BankEntryDto of(BankEntry e) {
            return new BankEntryDto(e.getId(), e.getNumber(), e.getBankAccountCode(), e.getKind(), e.getEntryDate(), e.getAmount(), e.getCounterAccountCode(),
                e.getToBankAccountCode(), e.getDescription(), e.getReference(), e.getJournalId(), e.getStatus(), e.getVerifiedBy(), e.getVerifiedAt(), e.getVerifierRemarks(),
                e.getCreatedBy(), e.getCreatedAt(), e.getMaker(), e.changedAt());
        }
    }

    public record CreateBankEntryRequest(@NotBlank @Size(max = 20) String bankAccountCode, @NotNull BankEntry.Kind kind, @NotNull LocalDate entryDate,
                                         @NotNull @Positive BigDecimal amount, @Size(max = 20) String counterAccountCode, @Size(max = 20) String toBankAccountCode,
                                         @NotBlank @Size(max = 200) String description, @Size(max = 50) String reference) { }

    public record StatementLineRequest(@NotNull LocalDate lineDate, @NotBlank @Size(max = 200) String description, @Size(max = 50) String reference,
                                       @NotNull BigDecimal amount) { }

    public record ImportStatementRequest(@NotEmpty @Size(max = 5000, message = "At most 5000 lines per import.") List<@NotNull @Valid StatementLineRequest> lines) { }

    public record StatementLineDto(UUID id, LocalDate lineDate, String description, String reference, BigDecimal amount, UUID matchedJournalLineId) {
        static StatementLineDto of(BankStatementLine l) {
            return new StatementLineDto(l.getId(), l.getLineDate(), l.getDescription(), l.getReference(), l.getAmount(), l.getMatchedJournalLineId());
        }
    }

    public record MatchRequest(@NotNull UUID journalLineId) { }

    public record AutoMatchDto(int matched) { }

    /** Book balance = statement balance + book items not on the statement - statement items not in the books; difference is what is left unexplained. */
    public record ReconciliationDto(String bankAccountCode, LocalDate asOf, BigDecimal bookBalance, BigDecimal statementBalance, BigDecimal unmatchedBookTotal,
                                    BigDecimal unmatchedStatementTotal, BigDecimal difference, List<BankStatementLine.BookLine> unmatchedBookLines,
                                    List<StatementLineDto> unmatchedStatementLines) { }

    // ---- Budgets

    /** Either amounts (one per month) or total (spread evenly, the last month takes the rounding rest). */
    public record BudgetLineRequest(@NotBlank @Size(max = 20) String accountCode, List<@NotNull BigDecimal> amounts, @DecimalMin("0") BigDecimal total) { }

    public record CreateBudgetRequest(@NotBlank @Size(max = 20) String code, @NotBlank @Size(max = 200) String name, @NotNull LocalDate startMonth,
                                      @NotNull @Min(1) @Max(24) Integer months,
                                      @NotEmpty @Size(max = 2000, message = "At most 2000 account lines.") List<@NotNull @Valid BudgetLineRequest> lines) { }

    public record UpdateBudgetRequest(@NotBlank @Size(max = 200) String name,
                                      @NotEmpty @Size(max = 2000, message = "At most 2000 account lines.") List<@NotNull @Valid BudgetLineRequest> lines) { }

    public record BudgetLineDto(String accountCode, List<BigDecimal> amounts, BigDecimal total) { }

    public record BudgetDto(UUID id, String code, String name, LocalDate startMonth, int months, LocalDate endDate, BigDecimal total, ApprovalStatus status,
                            String verifiedBy, OffsetDateTime verifiedAt, String verifierRemarks, String changedBy, List<BudgetLineDto> lines) {
        static BudgetDto of(Budget b) {
            var byAccount = new TreeMap<String, List<BigDecimal>>();
            b.getLines().forEach(l -> byAccount.computeIfAbsent(l.getAccountCode(), a -> new java.util.ArrayList<>(java.util.Collections.nCopies(b.getMonths(), BigDecimal.ZERO)))
                .set(l.getMonthIndex(), l.getAmount()));
            var lines = byAccount.entrySet().stream().map(e -> new BudgetLineDto(e.getKey(), e.getValue(), Rules.sum(e.getValue(), a -> a))).toList();
            return new BudgetDto(b.getId(), b.getCode(), b.getName(), b.getStartMonth(), b.getMonths(), b.endDate(), Rules.sum(lines, BudgetLineDto::total), b.getStatus(),
                b.getVerifiedBy(), b.getVerifiedAt(), b.getVerifierRemarks(), b.getMaker(), lines);
        }
    }

    public record BudgetVsActualRowDto(String accountCode, String accountName, AccountType accountType, BigDecimal budget, BigDecimal actual, BigDecimal variance,
                                       BigDecimal usedPercent) { }

    public record BudgetVsActualDto(String budgetCode, ApprovalStatus status, LocalDate from, LocalDate to, List<BudgetVsActualRowDto> rows) { }

    // ---- Financial statements

    /** The balance is in the debit column when debit-heavy, else in the credit column. */
    public record TrialBalanceRowDto(String accountCode, String accountName, AccountType accountType, BigDecimal debit, BigDecimal credit) { }

    public record TrialBalanceDto(LocalDate from, LocalDate to, List<TrialBalanceRowDto> rows, BigDecimal totalDebit, BigDecimal totalCredit) { }

    public record StatementRowDto(String accountCode, String accountName, BigDecimal amount) { }

    public record ProfitAndLossDto(LocalDate from, LocalDate to, List<StatementRowDto> income, BigDecimal totalIncome, List<StatementRowDto> expenses,
                                   BigDecimal totalExpenses, BigDecimal netProfit) { }

    public record BalanceSheetDto(LocalDate asOf, List<StatementRowDto> assets, BigDecimal totalAssets, List<StatementRowDto> liabilities, BigDecimal totalLiabilities,
                                  List<StatementRowDto> equity, BigDecimal currentEarnings, BigDecimal totalEquity, BigDecimal difference) { }

    public record YearEndCloseRequest(@NotNull LocalDate yearEnd, @Size(max = 500) String description) { }

    /** journalId and journalNumber are null in a preview. */
    public record YearEndCloseDto(LocalDate yearEnd, String retainedEarningsAccountCode, BigDecimal netProfit, List<FinancialStatements.ClosingLine> lines,
                                  UUID journalId, Long journalNumber) { }
}
