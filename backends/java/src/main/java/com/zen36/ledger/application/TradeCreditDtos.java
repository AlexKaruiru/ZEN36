package com.zen36.ledger.application;

import com.zen36.infrastructure.auditing.ApprovalStatus;
import com.zen36.ledger.domain.CreditSource;
import com.zen36.ledger.domain.CreditUse;
import com.zen36.ledger.domain.TradeNote;
import com.zen36.ledger.domain.TradeRefund;
import jakarta.validation.Valid;
import jakarta.validation.constraints.NotBlank;
import jakarta.validation.constraints.NotEmpty;
import jakarta.validation.constraints.NotNull;
import jakarta.validation.constraints.Positive;
import jakarta.validation.constraints.PositiveOrZero;
import jakarta.validation.constraints.Size;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.util.List;
import java.util.UUID;

/** Notes, refunds and leftover credit, field for field the same as TradeCreditDtos in .NET. "party": customer or supplier, "document": invoice or bill. */
public final class TradeCreditDtos {

    private TradeCreditDtos() { }

    public record TradeNoteLineRequest(@NotBlank @Size(max = 200) String description, @NotBlank @Size(max = 20) String accountCode,
                                       @NotNull @Positive BigDecimal quantity, @NotNull @PositiveOrZero BigDecimal unitPrice, @Size(max = 20) String taxCode) { }

    public record SaveTradeNoteRequest(@NotBlank @Size(max = 20) String partyCode, @NotNull LocalDate date, UUID documentId, @Size(max = 50) String partyNumber,
                                       @NotBlank @Size(max = 200) String description, @NotEmpty List<@NotNull @Valid TradeNoteLineRequest> lines) { }

    public record TradeNoteLineDto(int lineNo, String description, String accountCode, BigDecimal quantity, BigDecimal unitPrice, String taxCode, BigDecimal net,
                                   BigDecimal tax) { }

    public record TradeNoteDto(UUID id, String number, String partyCode, LocalDate date, UUID documentId, String documentNumber, String partyNumber,
                               String sourceModule, String reference, String currencyCode, String description, BigDecimal netTotal, BigDecimal taxTotal,
                               BigDecimal grossTotal, BigDecimal available, BigDecimal exchangeRate, LocalDate rateDate, UUID journalId, ApprovalStatus status,
                               String verifiedBy, OffsetDateTime verifiedAt, String verifierRemarks, String createdBy, OffsetDateTime createdAt, String changedBy,
                               OffsetDateTime changedAt, List<TradeNoteLineDto> lines) {
        static TradeNoteDto of(TradeNote n) {
            return new TradeNoteDto(n.getId(), n.getNumber(), n.partyCode(), n.date(), n.documentId(), n.getDocumentNumber(), n.getPartyNumber(),
                n.getSourceModule(), n.getReference(), n.getCurrencyCode(), n.getDescription(), n.getNetTotal(), n.getTaxTotal(), n.getGrossTotal(), n.available(),
                n.getExchangeRate(), n.getRateDate(), n.getJournalId(), n.getStatus(), n.getVerifiedBy(), n.getVerifiedAt(), n.getVerifierRemarks(),
                n.getCreatedBy(), n.getCreatedAt(), n.getMaker(), n.changedAt(),
                n.getLines().stream().map(l -> new TradeNoteLineDto(l.getLineNo(), l.getDescription(), l.getAccountCode(), l.getQuantity(), l.getUnitPrice(),
                    l.getTaxCode(), l.getNet(), l.getTax())).toList());
        }
    }

    public record OpenCreditDto(CreditSource.Kind kind, UUID id, String number, String partyCode, LocalDate date, String currencyCode, BigDecimal amount,
                                BigDecimal available) {
        static OpenCreditDto of(CreditSource s) {
            return new OpenCreditDto(s.kind(), s.getId(), s.getNumber(), s.partyCode(), s.date(), s.getCurrencyCode(), s.getAmount(), s.available());
        }
    }

    public record CreditAllocationRequest(@NotNull UUID documentId, @NotNull @Positive BigDecimal amount) { }

    public record UseCreditRequest(@NotNull CreditSource.Kind kind, @NotNull UUID sourceId, @NotNull LocalDate date,
                                   @NotEmpty List<@NotNull @Valid CreditAllocationRequest> allocations) { }

    public record CreditUseDto(UUID id, String partyCode, LocalDate date, CreditSource.Kind sourceKind, UUID sourceId, String sourceNumber, UUID documentId,
                               UUID refundId, String targetNumber, String currencyCode, BigDecimal amount, UUID journalId, String createdBy,
                               OffsetDateTime createdAt) {
        static CreditUseDto of(CreditUse u) {
            return new CreditUseDto(u.getId(), u.getPartyCode(), u.getDate(), u.sourceKind(), u.sourceId(), u.getSourceNumber(), u.documentId(),
                u.getTradeRefundId(), u.getTargetNumber(), u.getCurrencyCode(), u.getAmount(), u.getJournalId(), u.getCreatedBy(), u.getCreatedAt());
        }
    }

    public record SaveRefundRequest(@NotNull CreditSource.Kind kind, @NotNull UUID sourceId, @NotNull LocalDate date, @NotNull @Positive BigDecimal amount,
                                    @NotBlank @Size(max = 20) String bankAccountCode, @Size(max = 50) String reference) { }

    public record RefundDto(UUID id, String number, String partyCode, LocalDate date, CreditSource.Kind sourceKind, UUID sourceId, String sourceNumber,
                            String currencyCode, BigDecimal amount, String bankAccountCode, String reference, BigDecimal exchangeRate, LocalDate rateDate,
                            UUID journalId, ApprovalStatus status, String verifiedBy, OffsetDateTime verifiedAt, String verifierRemarks, String createdBy,
                            OffsetDateTime createdAt, String changedBy, OffsetDateTime changedAt) {
        static RefundDto of(TradeRefund r) {
            return new RefundDto(r.getId(), r.getNumber(), r.getPartyCode(), r.getDate(), r.sourceKind(), r.sourceId(), r.getSourceNumber(), r.getCurrencyCode(),
                r.getAmount(), r.getBankAccountCode(), r.getReference(), r.getExchangeRate(), r.getRateDate(), r.getJournalId(), r.getStatus(), r.getVerifiedBy(),
                r.getVerifiedAt(), r.getVerifierRemarks(), r.getCreatedBy(), r.getCreatedAt(), r.getMaker(), r.changedAt());
        }
    }
}
