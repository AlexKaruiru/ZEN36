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

/** Payables shapes, field for field the same as PayablesDtos in .NET. */
public final class PayablesDtos {

    private PayablesDtos() { }

    public record SupplierDto(UUID id, String code, String name, String currencyCode, String payableAccountCode, int paymentTermsDays, String taxNumber, String email,
                              boolean isActive) {
        static SupplierDto of(Supplier c) {
            return new SupplierDto(c.getId(), c.getCode(), c.getName(), c.getCurrencyCode(), c.getPayableAccountCode(), c.getPaymentTermsDays(),
                c.getTaxNumber(), c.getEmail(), c.isActive());
        }
    }

    public record CreateSupplierRequest(@NotBlank @Size(max = 20) String code, @NotBlank @Size(max = 200) String name,
                                        @NotBlank @Size(min = 3, max = 3) String currencyCode, @NotBlank @Size(max = 20) String payableAccountCode,
                                        @Min(0) @Max(365) Integer paymentTermsDays, @Size(max = 30) String taxNumber, @Pattern(regexp = LedgerDtos.EMAIL, message = "The e-mail address is not complete.") @Size(max = 200) String email) { }

    public record UpdateSupplierRequest(@NotBlank @Size(max = 200) String name, @Min(0) @Max(365) Integer paymentTermsDays,
                                        @Size(max = 30) String taxNumber, @Pattern(regexp = LedgerDtos.EMAIL, message = "The e-mail address is not complete.") @Size(max = 200) String email) { }

    public record BillLineRequest(@NotBlank @Size(max = 200) String description, @NotBlank @Size(max = 20) String expenseAccountCode,
                                     @NotNull @Positive BigDecimal quantity, @NotNull @PositiveOrZero BigDecimal unitPrice, @Size(max = 20) String taxCode) { }

    public record CreateBillRequest(@NotBlank @Size(max = 20) String supplierCode, @NotBlank @Size(max = 50) String supplierInvoiceNumber, @NotNull LocalDate billDate,
                                       @Size(max = 50) String reference, @NotBlank @Size(max = 200) String description,
                                       @NotEmpty List<@NotNull @Valid BillLineRequest> lines) { }

    public record BillLineDto(int lineNo, String description, String expenseAccountCode, BigDecimal quantity, BigDecimal unitPrice, String taxCode, BigDecimal net,
                                 BigDecimal tax) { }

    public record BillDto(UUID id, String number, String supplierInvoiceNumber, String supplierCode, LocalDate billDate, LocalDate dueDate, String currencyCode, String reference,
                             String description, BigDecimal netTotal, BigDecimal taxTotal, BigDecimal grossTotal, BigDecimal amountPaid, BigDecimal amountCredited, BigDecimal outstanding,
                             BigDecimal exchangeRate, LocalDate rateDate, UUID journalId, ApprovalStatus status, String verifiedBy, OffsetDateTime verifiedAt,
                             String verifierRemarks, String createdBy, OffsetDateTime createdAt, String changedBy, OffsetDateTime changedAt, String sourceModule, 
                             List<BillLineDto> lines) {
        static BillDto of(ApBill i) {
            return new BillDto(i.getId(), i.getNumber(), i.getSupplierInvoiceNumber(), i.getSupplierCode(), i.getBillDate(), i.getDueDate(), i.getCurrencyCode(), i.getReference(),
                i.getDescription(), i.getNetTotal(), i.getTaxTotal(), i.getGrossTotal(), i.getAmountPaid(), i.getAmountCredited(), i.outstanding(), i.getExchangeRate(), i.getRateDate(),
                i.getJournalId(), i.getStatus(), i.getVerifiedBy(), i.getVerifiedAt(), i.getVerifierRemarks(), i.getCreatedBy(), i.getCreatedAt(), i.getMaker(), i.changedAt(), i.getSourceModule(),
                i.getLines().stream().map(l -> new BillLineDto(l.getLineNo(), l.getDescription(), l.getExpenseAccountCode(), l.getQuantity(), l.getUnitPrice(),
                    l.getTaxCode(), l.getNet(), l.getTax())).toList());
        }
    }

    public record PaymentAllocationRequest(@NotNull UUID billId, @NotNull BigDecimal amount) { }

    public record CreatePaymentRequest(@NotBlank @Size(max = 20) String supplierCode, @NotNull LocalDate paymentDate, @NotNull @Positive BigDecimal amount,
                                       @NotBlank @Size(max = 20) String bankAccountCode, @Size(max = 50) String reference,
                                       List<@NotNull @Valid PaymentAllocationRequest> allocations) { }

    public record PaymentAllocationDto(UUID billId, BigDecimal amount) { }

    public record PaymentDto(UUID id, String number, String supplierCode, LocalDate paymentDate, String currencyCode, BigDecimal amount, BigDecimal unallocated,
                             String bankAccountCode, String reference, BigDecimal exchangeRate, LocalDate rateDate, UUID journalId, ApprovalStatus status,
                             String verifiedBy, OffsetDateTime verifiedAt, String verifierRemarks, String createdBy, OffsetDateTime createdAt, String changedBy, OffsetDateTime changedAt, 
                             List<PaymentAllocationDto> allocations) {
        static PaymentDto of(ApPayment r) {
            return new PaymentDto(r.getId(), r.getNumber(), r.getSupplierCode(), r.getPaymentDate(), r.getCurrencyCode(), r.getAmount(), r.unallocated(),
                r.getBankAccountCode(), r.getReference(), r.getExchangeRate(), r.getRateDate(), r.getJournalId(), r.getStatus(), r.getVerifiedBy(), r.getVerifiedAt(),
                r.getVerifierRemarks(), r.getCreatedBy(), r.getCreatedAt(), r.getMaker(), r.changedAt(), r.getAllocations().stream().map(a -> new PaymentAllocationDto(a.getApBillId(), a.getAmount())).toList());
        }
    }

    /** What we owe by days past due. */
    public record ApAgingRowDto(String supplierCode, String supplierName, String currencyCode, BigDecimal current, BigDecimal days1To30, BigDecimal days31To60,
                              BigDecimal days61To90, BigDecimal over90, BigDecimal total) { }
}
