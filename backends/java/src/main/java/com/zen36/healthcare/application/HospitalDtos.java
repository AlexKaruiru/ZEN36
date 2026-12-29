package com.zen36.healthcare.application;

import com.zen36.healthcare.domain.*;
import jakarta.validation.constraints.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.util.List;
import java.util.UUID;

/** Bodies and answers of the hospital routes, as in the contract. */
public final class HospitalDtos {

    private HospitalDtos() { }

    public record CreatePayerRequest(@NotNull String code, @NotNull String name, PayerKind kind, BigDecimal coPayPercent, boolean requiresPreAuth) { }

    public record PayerDto(String code, String name, PayerKind kind, BigDecimal coPayPercent, boolean requiresPreAuth, boolean isActive, String customerCode) { }

    public record CreateServiceRequest(@NotNull String code, @NotNull String name, Department department, @NotNull String incomeAccountCode, BigDecimal price, String itemCode) { }

    public record UpdateServiceRequest(@NotNull String name, BigDecimal price, boolean isActive, String incomeAccountCode) { }

    public record SetPayerPriceRequest(@NotNull String payerCode, BigDecimal price, boolean excluded) { }

    public record PayerPriceDto(String payerCode, BigDecimal price, boolean excluded) { }

    public record ServiceDto(String code, String name, Department department, String incomeAccountCode, BigDecimal price, String itemCode, boolean isActive,
                           List<PayerPriceDto> payerPrices) { }

    public record CreateWardRequest(@NotNull String code, @NotNull String name, String gender, int bedCount, @NotNull String bedServiceCode, String branch) { }

    public record WardDto(String code, String name, String gender, int bedCount, int occupied, int free, String bedServiceCode, String branch) { }

    public record RegisterPatientRequest(String patientNo, @NotNull String firstName, @NotNull String lastName, @NotNull String gender, LocalDate dateOfBirth,
                           String nationalId, String phone, String nextOfKinName, String nextOfKinPhone) { }

    public record SetCoverRequest(@NotNull String payerCode, @NotNull String memberNo, LocalDate validTo) { }

    public record CoverDto(String payerCode, String memberNo, LocalDate validTo) { }

    public record PatientDto(String patientNo, String firstName, String lastName, String name, String gender, LocalDate dateOfBirth, String nationalId, String phone,
                           String nextOfKinName, String nextOfKinPhone, String customerCode, PatientStatus status, LocalDate diedOn, List<CoverDto> covers, String openVisitNo) { }

    public record BookAppointmentRequest(@NotNull String patientNo, @NotNull String clinician, OffsetDateTime startsAt, int minutes, String reason, String branch) { }

    public record AppointmentDto(UUID id, String patientNo, String patientName, String clinician, OffsetDateTime startsAt, int minutes, String reason, String branch,
                           AppointmentStatus status, String visitNo) { }

    public record OpenVisitRequest(@NotNull String patientNo, String payerCode, String branch, String preAuthNo) { }

    public record VitalsRequest(BigDecimal temperatureC, Integer pulse, Integer systolic, Integer diastolic, Integer respiratoryRate, Integer spO2, BigDecimal weightKg,
                           BigDecimal heightCm) { }

    public record VitalsDto(OffsetDateTime takenAt, String takenBy, BigDecimal temperatureC, Integer pulse, Integer systolic, Integer diastolic, Integer respiratoryRate,
                           Integer spO2, BigDecimal weightKg, BigDecimal heightCm, BigDecimal bmi) { }

    public record NoteRequest(NoteKind kind, @NotNull String text) { }

    public record NoteDto(NoteKind kind, String text, String writtenBy, OffsetDateTime writtenAt) { }

    public record DiagnosisRequest(@NotNull String icd10Code, @NotNull String description, boolean primary) { }

    public record DiagnosisDto(String icd10Code, String description, boolean primary, String diagnosedBy) { }

    public record OrderRequest(@NotNull String serviceCode, BigDecimal quantity, String instructions) { }

    public record ResultRequest(@NotNull String result, boolean abnormal) { }

    public record OrderDto(UUID id, String serviceCode, String serviceName, Department department, BigDecimal quantity, String instructions, OrderStatus status,
                           String orderedBy, OffsetDateTime orderedAt, String result, Boolean abnormal, String resultBy, String verifiedBy) { }

    public record ChargeDto(String description, Department department, BigDecimal quantity, BigDecimal unitPrice, BigDecimal amount, BigDecimal payerShare,
                           BigDecimal patientShare, LocalDate chargedOn) { }

    public record AdmitRequest(@NotNull String wardCode, String bedNo) { }

    public record VisitDto(String visitNo, String patientNo, String patientName, VisitType type, VisitStage stage, String payerCode, String memberNo, String preAuthNo,
                           String branch, OffsetDateTime startedAt, String wardCode, String bedNo, OffsetDateTime admittedAt, OffsetDateTime dischargedAt,
                           OffsetDateTime closedAt, List<VitalsDto> vitals, List<NoteDto> notes, List<DiagnosisDto> diagnoses, List<OrderDto> orders, List<ChargeDto> charges,
                           BigDecimal total, BigDecimal payerTotal, BigDecimal patientTotal, int pendingOrders) { }

    public record QueueEntryDto(String visitNo, String patientNo, String patientName, String gender, VisitStage stage, String payerCode, OffsetDateTime startedAt,
                           int pendingOrders, boolean inBed) { }

    public record WorklistEntryDto(UUID orderId, String visitNo, String patientNo, String patientName, String serviceCode, String serviceName, BigDecimal quantity,
                           String instructions, OrderStatus status, OffsetDateTime orderedAt, String result, Boolean abnormal, String resultBy) { }

    public record VisitInvoiceDto(BillParty party, String payerCode, String invoiceNumber, BigDecimal amount, LocalDate billedOn, ClaimStatus claimStatus, String claimBatch, InvoiceState state) { }

    /** What finance decided about an invoice. */
    public enum InvoiceState { Waiting, Approved, Rejected }

    public record BillDto(String visitNo, BigDecimal total, BigDecimal payerTotal, BigDecimal patientTotal, List<VisitInvoiceDto> invoices) { }

    public record SubmitClaimsRequest(@NotNull String payerCode, int year, int month, @NotNull String batch) { }

    public record ClaimDto(String payerCode, String visitNo, String patientNo, String patientName, String memberNo, String preAuthNo, String invoiceNumber, BigDecimal amount,
                           LocalDate billedOn, ClaimStatus status, String batch, LocalDate submittedOn) { }

    public record ClaimSubmissionDto(String batch, int claims, BigDecimal amount) { }

    public record HospitalChoiceDto(String code, String name) { }

    public record HospitalAccountDto(String code, String name, String type) { }

    /** An item the pharmacy store can hold, and how much of it is there. */
    public record HospitalItemDto(String code, String name, String unit, BigDecimal quantity) { }

    public record HospitalChoicesDto(boolean billingReady, boolean pharmacyReady, String currencyCode, List<HospitalChoiceDto> users, List<HospitalChoiceDto> branches,
                           List<HospitalAccountDto> incomeAccounts, List<HospitalItemDto> items) { }

    public record UpdatePayerRequest(@NotNull String name, BigDecimal coPayPercent, boolean requiresPreAuth, boolean isActive) { }

    public record UpdateWardRequest(@NotNull String name, int bedCount, @NotNull String bedServiceCode) { }

    public record UpdatePatientRequest(@NotNull String firstName, @NotNull String lastName, @NotNull String gender, LocalDate dateOfBirth, String nationalId, String phone,
                           String nextOfKinName, String nextOfKinPhone) { }

    /** diagnosis: The primary one; null for users without clinical access. */
    public record PatientVisitDto(String visitNo, VisitType type, VisitStage stage, String payerCode, OffsetDateTime startedAt, OffsetDateTime closedAt, String diagnosis) { }

    public record InpatientDto(String visitNo, String patientNo, String patientName, String gender, String wardCode, String wardName, String bedNo, OffsetDateTime admittedAt,
                           int nights, int pendingOrders) { }

    public record BilledVisitDto(String visitNo, String patientNo, String patientName, String payerCode, OffsetDateTime closedAt, BigDecimal total, BigDecimal patientAmount,
                           BigDecimal payerAmount) { }
}
