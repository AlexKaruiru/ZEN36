package com.zen36.tax.application;


import com.zen36.ledger.contracts.TaxRegister;
import com.zen36.tax.domain.*;
import jakarta.validation.constraints.NotNull;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.util.List;
import java.util.UUID;

/** Request and response shapes, field for field the same as the .NET records (camelCase JSON). */
public final class TaxDtos {

    private TaxDtos() { }

    public record CreateObligationRequest(String code, String name, ObligationKind kind, int dueDay, LocalDate startsOn) { }

    public record UpdateObligationRequest(String name, int dueDay, boolean isActive, LocalDate startsOn) { }

    public record ObligationDto(String code, String name, ObligationKind kind, int dueDay, boolean isActive, LocalDate startsOn) {
        static ObligationDto of(TaxObligation o) { return new ObligationDto(o.getCode(), o.getName(), o.getKind(), o.getDueDay(), o.isActive(), o.getStartsOn()); }
    }

    /** status: Filed, Paid, Overdue, Due or Upcoming. */
    public record CalendarEntryDto(String obligationCode, String name, String period, LocalDate dueDate, String status, BigDecimal payable, String acknowledgementNo) { }

    /** Null: payroll has nothing for that tax and month. */
    public record PayrollAmountDto(BigDecimal amount) { }

    /** amount: manual obligations only; left out, it is what payroll owes for that tax (PAYE, NSSF, SHIF, housing levy, NITA). */
    public record PrepareReturnRequest(String obligationCode, int year, int month, BigDecimal amount) { }

    public record FileReturnRequest(String acknowledgementNo) { }

    public record PayReturnRequest(String paymentReference, @NotNull LocalDate paidOn) { }

    /** changed: the ledger or certificates now give other figures than this return has. */
    public record TaxReturnDto(String obligationCode, String name, ObligationKind kind, LocalDate dueDate, boolean changed, String period, ReturnStatus status, BigDecimal taxableSales,
                               BigDecimal zeroRatedSales, BigDecimal exemptSales, BigDecimal outputTax, BigDecimal taxablePurchases, BigDecimal inputTax, BigDecimal withholdingCredits,
                               BigDecimal creditBroughtForward, BigDecimal payable, BigDecimal creditCarriedForward, String acknowledgementNo, OffsetDateTime filedAt, String filedBy,
                               String paymentReference, LocalDate paidOn, List<String> warnings) {
        static TaxReturnDto of(TaxReturn r, TaxObligation o, List<String> warnings, boolean changed) {
            return new TaxReturnDto(r.getObligationCode(), o.getName(), o.getKind(), o.dueDate(r.getYear(), r.getMonth()), changed, r.period(), r.getStatus(), r.getTaxableSales(),
                r.getZeroRatedSales(), r.getExemptSales(), r.getOutputTax(), r.getTaxablePurchases(), r.getInputTax(), r.getWithholdingCredits(), r.getCreditBroughtForward(), r.getPayable(),
                r.getCreditCarriedForward(), r.getAcknowledgementNo(), r.getFiledAt(), r.getFiledBy(), r.getPaymentReference(), r.getPaidOn(), warnings);
        }
    }

    /** One invoice or bill of a VAT return, by tax code. */
    public record ReturnDocumentDto(TaxRegister.Kind kind, String number, String partyInvoiceNumber, LocalDate date, String partyName, String partyPin, String taxCode, BigDecimal taxRate,
                                    BigDecimal net, BigDecimal tax) { }

    public record CreateCertificateRequest(CertificateDirection direction, WithholdingKind kind, String certificateNo, @NotNull LocalDate date, String partyPin, String partyName,
                                           String invoiceNumber, BigDecimal grossAmount, BigDecimal taxWithheld) { }

    public record VoidCertificateRequest(String reason) { }

    public record CertificateDto(UUID id, CertificateDirection direction, WithholdingKind kind, String certificateNo, LocalDate date, String partyPin, String partyName, String invoiceNumber,
                                 BigDecimal grossAmount, BigDecimal taxWithheld, String voidedBy, OffsetDateTime voidedAt, String voidReason) {
        static CertificateDto of(WithholdingCertificate c) {
            return new CertificateDto(c.getId(), c.getDirection(), c.getKind(), c.getCertificateNo(), c.getDate(), c.getPartyPin(), c.getPartyName(), c.getInvoiceNumber(), c.getGrossAmount(),
                c.getTaxWithheld(), c.getVoidedBy(), c.getVoidedAt(), c.getVoidReason());
        }
    }

    /** How eTIMS sending is set up (zen36.tax in the settings file). */
    public record EtimsSetupDto(boolean enabled, boolean simulated, String pin, int maxAttempts) { }

    public record EtimsRetryResultDto(int retried) { }

    public record QueueEtimsRequest(@NotNull LocalDate from, @NotNull LocalDate to) { }

    public record EtimsQueueResultDto(int queued, int alreadyQueued) { }

    public record EtimsSendResultDto(int sent, int failed, List<String> errors) { }

    public record EtimsDocumentDto(String documentNumber, LocalDate date, String customerName, String customerPin, BigDecimal net, BigDecimal tax, EtimsStatus status, int attempts,
                                   String lastError, String controlNumber, OffsetDateTime sentAt) {
        static EtimsDocumentDto of(EtimsDocument e) {
            return new EtimsDocumentDto(e.getDocumentNumber(), e.getDate(), e.getCustomerName(), e.getCustomerPin(), e.getNet(), e.getTax(), e.getStatus(), e.getAttempts(), e.getLastError(),
                e.getControlNumber(), e.getSentAt());
        }
    }
}
