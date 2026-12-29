package com.zen36.ledger.application;

import jakarta.validation.constraints.Pattern;
import com.zen36.infrastructure.auditing.ApprovalStatus;
import com.zen36.ledger.domain.*;
import jakarta.validation.Valid;
import jakarta.validation.constraints.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.util.List;
import java.util.UUID;

/** Receivables shapes, field for field the same as ReceivablesDtos in .NET. */
public final class ReceivablesDtos {

    private ReceivablesDtos() { }

    public record CustomerDto(UUID id, String code, String name, String currencyCode, String receivableAccountCode, int paymentTermsDays, BigDecimal creditLimit,
                              String taxNumber, String email, boolean isActive) {
        static CustomerDto of(Customer c) {
            return new CustomerDto(c.getId(), c.getCode(), c.getName(), c.getCurrencyCode(), c.getReceivableAccountCode(), c.getPaymentTermsDays(), c.getCreditLimit(),
                c.getTaxNumber(), c.getEmail(), c.isActive());
        }
    }

    public record CreateCustomerRequest(@NotBlank @Size(max = 20) String code, @NotBlank @Size(max = 200) String name,
                                        @NotBlank @Size(min = 3, max = 3) String currencyCode, @NotBlank @Size(max = 20) String receivableAccountCode,
                                        @Min(0) @Max(365) Integer paymentTermsDays, @DecimalMin("0") BigDecimal creditLimit, @Size(max = 30) String taxNumber, @Pattern(regexp = LedgerDtos.EMAIL, message = "The e-mail address is not complete.") @Size(max = 200) String email) { }

    public record UpdateCustomerRequest(@NotBlank @Size(max = 200) String name, @Min(0) @Max(365) Integer paymentTermsDays, @DecimalMin("0") BigDecimal creditLimit,
                                        @Size(max = 30) String taxNumber, @Pattern(regexp = LedgerDtos.EMAIL, message = "The e-mail address is not complete.") @Size(max = 200) String email) { }

    public record InvoiceLineRequest(@NotBlank @Size(max = 200) String description, @NotBlank @Size(max = 20) String incomeAccountCode,
                                     @NotNull @Positive BigDecimal quantity, @NotNull @PositiveOrZero BigDecimal unitPrice, @Size(max = 20) String taxCode) { }

    public record CreateInvoiceRequest(@NotBlank @Size(max = 20) String customerCode, @NotNull LocalDate invoiceDate,
                                       @Size(max = 50) String reference, @NotBlank @Size(max = 200) String description,
                                       @NotEmpty List<@NotNull @Valid InvoiceLineRequest> lines) { }

    public record InvoiceLineDto(int lineNo, String description, String incomeAccountCode, BigDecimal quantity, BigDecimal unitPrice, String taxCode, BigDecimal net,
                                 BigDecimal tax) { }

    public record InvoiceDto(UUID id, String number, String customerCode, LocalDate invoiceDate, LocalDate dueDate, String currencyCode, String reference,
                             String description, BigDecimal netTotal, BigDecimal taxTotal, BigDecimal grossTotal, BigDecimal amountPaid, BigDecimal amountCredited, BigDecimal outstanding,
                             BigDecimal exchangeRate, LocalDate rateDate, UUID journalId, ApprovalStatus status, String verifiedBy, OffsetDateTime verifiedAt,
                             String verifierRemarks, String createdBy, OffsetDateTime createdAt, String changedBy, OffsetDateTime changedAt, String sourceModule, 
                             List<InvoiceLineDto> lines) {
        static InvoiceDto of(ArInvoice i) {
            return new InvoiceDto(i.getId(), i.getNumber(), i.getCustomerCode(), i.getInvoiceDate(), i.getDueDate(), i.getCurrencyCode(), i.getReference(),
                i.getDescription(), i.getNetTotal(), i.getTaxTotal(), i.getGrossTotal(), i.getAmountPaid(), i.getAmountCredited(), i.outstanding(), i.getExchangeRate(), i.getRateDate(),
                i.getJournalId(), i.getStatus(), i.getVerifiedBy(), i.getVerifiedAt(), i.getVerifierRemarks(), i.getCreatedBy(), i.getCreatedAt(), i.getMaker(), i.changedAt(), i.getSourceModule(),
                i.getLines().stream().map(l -> new InvoiceLineDto(l.getLineNo(), l.getDescription(), l.getIncomeAccountCode(), l.getQuantity(), l.getUnitPrice(),
                    l.getTaxCode(), l.getNet(), l.getTax())).toList());
        }
    }

    public record AllocationRequest(@NotNull UUID invoiceId, @NotNull BigDecimal amount) { }

    public record CreateReceiptRequest(@NotBlank @Size(max = 20) String customerCode, @NotNull LocalDate receiptDate, @NotNull @Positive BigDecimal amount,
                                       @NotBlank @Size(max = 20) String bankAccountCode, @Size(max = 50) String reference,
                                       List<@NotNull @Valid AllocationRequest> allocations) { }

    public record AllocationDto(UUID invoiceId, BigDecimal amount) { }

    public record ReceiptDto(UUID id, String number, String customerCode, LocalDate receiptDate, String currencyCode, BigDecimal amount, BigDecimal unallocated,
                             String bankAccountCode, String reference, BigDecimal exchangeRate, LocalDate rateDate, UUID journalId, ApprovalStatus status,
                             String verifiedBy, OffsetDateTime verifiedAt, String verifierRemarks, String createdBy, OffsetDateTime createdAt, String changedBy, OffsetDateTime changedAt, 
                             List<AllocationDto> allocations) {
        static ReceiptDto of(ArReceipt r) {
            return new ReceiptDto(r.getId(), r.getNumber(), r.getCustomerCode(), r.getReceiptDate(), r.getCurrencyCode(), r.getAmount(), r.unallocated(),
                r.getBankAccountCode(), r.getReference(), r.getExchangeRate(), r.getRateDate(), r.getJournalId(), r.getStatus(), r.getVerifiedBy(), r.getVerifiedAt(),
                r.getVerifierRemarks(), r.getCreatedBy(), r.getCreatedAt(), r.getMaker(), r.changedAt(), r.getAllocations().stream().map(a -> new AllocationDto(a.getArInvoiceId(), a.getAmount())).toList());
        }
    }

    /** Outstanding by days past due. */
    public record AgingRowDto(String customerCode, String customerName, String currencyCode, BigDecimal current, BigDecimal days1To30, BigDecimal days31To60,
                              BigDecimal days61To90, BigDecimal over90, BigDecimal total) { }
}
