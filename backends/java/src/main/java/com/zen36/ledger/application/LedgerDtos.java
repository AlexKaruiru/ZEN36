package com.zen36.ledger.application;

import com.zen36.ledger.domain.Account;
import com.zen36.ledger.domain.AccountType;
import com.zen36.ledger.domain.FiscalPeriod;
import com.zen36.ledger.domain.JournalEntry;
import jakarta.validation.Valid;
import jakarta.validation.constraints.DecimalMin;
import jakarta.validation.constraints.NotBlank;
import jakarta.validation.constraints.NotNull;
import jakarta.validation.constraints.Size;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.List;
import java.util.UUID;

/** Request and response shapes, field for field the same as the .NET DTOs (camelCase JSON). */
public final class LedgerDtos {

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
                                  UUID reversesJournalId, BigDecimal totalDebit, BigDecimal totalCredit, List<JournalLineDto> lines) {
        public static JournalEntryDto of(JournalEntry j) {
            return new JournalEntryDto(j.getId(), j.getNumber(), j.getEntryDate(), j.getReference(), j.getDescription(), j.getStatus(), j.getReversesJournalId(),
                j.totalDebit(), j.totalCredit(),
                j.getLines().stream().map(l -> new JournalLineDto(l.getAccountId(), l.getAccountCode(), l.getDebit(), l.getCredit(), l.getMemo())).toList());
        }
    }
}
