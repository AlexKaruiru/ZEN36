package com.zen36.pos.application;

import com.zen36.inventory.contracts.Offers.OfferKind;
import com.zen36.pos.domain.*;
import jakarta.validation.Valid;
import jakarta.validation.constraints.*;
import java.math.BigDecimal;
import java.time.LocalTime;
import java.time.OffsetDateTime;
import java.util.List;
import java.util.TreeMap;
import java.util.UUID;
import java.util.stream.Stream;

/** Request and response shapes, field for field the same as the .NET DTOs (camelCase JSON). */
public final class PosDtos {

    private PosDtos() { }

    public record CreatePaymentMethodRequest(String code, String name, @NotNull PaymentKind kind, String accountCode) { }

    public record PaymentMethodDto(String code, String name, PaymentKind kind, String accountCode, boolean isActive) {
        static PaymentMethodDto of(PaymentMethod m) {
            return new PaymentMethodDto(m.getCode(), m.getName(), m.getKind(), m.getAccountCode(), m.isActive());
        }
    }

    public record CreateTillRequest(String code, String name, String warehouseCode, String cashAccountCode) { }

    /** openShiftId: null when nobody has it open. */
    public record TillDto(UUID id, String code, String name, String warehouseCode, String cashAccountCode, boolean isActive, UUID openShiftId) {
        static TillDto of(Till t, UUID openShiftId) { return new TillDto(t.getId(), t.getCode(), t.getName(), t.getWarehouseCode(), t.getCashAccountCode(), t.isActive(), openShiftId); }
    }

    public record SetActiveRequest(boolean isActive) { }

    public record OpenShiftRequest(String tillCode, String cashier, @NotNull BigDecimal openingFloat) { }

    public record CloseShiftRequest(@NotNull BigDecimal countedCash, String note) { }

    public record PaymentTotalDto(String methodCode, PaymentKind kind, BigDecimal amount) { }

    /**
     * Running (X) totals while open; the final (Z) figures once closed. Voided sales are counted apart. grossSales, taxTotal and cashTaken are null, and
     * payments empty, while the shift is open for a caller who may not see every shift: the drawer is counted blind.
     */
    public record ShiftDto(UUID id, String number, String tillCode, String cashier, ShiftStatus status, OffsetDateTime openedAt, OffsetDateTime endedAt, OffsetDateTime closedAt, BigDecimal openingFloat, BigDecimal cashIn, BigDecimal cashOut, int salesCount, int voidedCount,
                           BigDecimal grossSales, BigDecimal taxTotal, BigDecimal cashTaken, List<PaymentTotalDto> payments, BigDecimal expectedCash, BigDecimal countedCash, BigDecimal variance,
                           String closeNote, boolean posted, Long journalNumber, String stockIssueNumber, String postingError) {
        static ShiftDto of(Shift s, List<PosSale> sales) { return of(s, sales, false); }

        /** blind: the caller has yet to count the drawer and is not told what should be in it. */
        static ShiftDto of(Shift s, List<PosSale> sales, boolean blind) {
            var done = sales.stream().filter(PosSale::isCompleted).toList();
            var payments = new TreeMap<String, PaymentTotalDto>();
            done.stream().flatMap(d -> d.getPayments().stream()).forEach(p -> payments.merge(p.getMethodCode(), new PaymentTotalDto(p.getMethodCode(), p.getKind(), p.getAmount()),
                (a, b) -> new PaymentTotalDto(a.methodCode(), a.kind(), a.amount().add(b.amount()))));
            return new ShiftDto(s.getId(), s.getNumber(), s.getTillCode(), s.getCashier(), s.getStatus(), s.getOpenedAt(), s.getEndedAt(), s.getClosedAt(), s.getOpeningFloat(), s.getCashIn(), s.getCashOut(), done.size(),
                sales.size() - done.size(), blind ? null : sum(done.stream().map(PosSale::getTotal)),
                blind ? null : sum(done.stream().flatMap(d -> d.getLines().stream()).map(PosSaleLine::getTax)), blind ? null : sum(done.stream().map(PosSale::cashTaken)),
                blind ? List.of() : List.copyOf(payments.values()), s.getExpectedCash(), s.getCountedCash(), s.getVariance(), s.getCloseNote(), s.isPosted(),
                s.getJournalNumber(), s.getStockIssueNumber(), s.getPostingError());
        }
    }

    static BigDecimal sum(Stream<BigDecimal> amounts) { return amounts.reduce(BigDecimal.ZERO, BigDecimal::add); }

    public record SaleLineRequest(String itemCode, String description, @NotNull BigDecimal quantity, @NotNull BigDecimal unitPrice, String taxCode, String pack) { }

    public record SalePaymentRequest(String methodCode, @NotNull BigDecimal amount, String reference) { }

    /** clientReference: The till's own unique id for this sale; sending it again returns the first sale (offline sync); soldAt: When the till sold it (offline); default now. */
    public record CreateSaleRequest(@NotNull UUID shiftId, String clientReference, OffsetDateTime soldAt, String customerName, List<@NotNull @Valid SaleLineRequest> lines,
                           List<@NotNull @Valid SalePaymentRequest> payments) { }

    public record VoidSaleRequest(String reason) { }

    /** limit: the most at one time; null: any amount. */
    public record CreateCashReasonRequest(String code, String name, @NotNull CashDirection direction, String accountCode, BigDecimal limit) { }

    public record CashReasonDto(String code, String name, CashDirection direction, String accountCode, BigDecimal limit, boolean isActive) {
        static CashReasonDto of(CashReason r) { return new CashReasonDto(r.getCode(), r.getName(), r.getDirection(), r.getAccountCode(), r.getLimit(), r.isActive()); }
    }

    /** clientReference: the till's own id; sending it again records nothing twice. */
    public record RecordCashRequest(String clientReference, String reasonCode, @NotNull BigDecimal amount, String note) { }

    public record CashMovementDto(UUID id, String reasonCode, String reason, CashDirection direction, BigDecimal amount, String note, String voidReason, OffsetDateTime at, String by) {
        static CashMovementDto of(CashMovement m) {
            return new CashMovementDto(m.getId(), m.getReasonCode(), m.getReasonName(), m.getDirection(), m.getAmount(), m.getNote(), m.getVoidReason(), m.getCreatedAt(), m.getCreatedBy());
        }
    }

    /** priceChanged: the cashier chose this price or tax over the item's fixed one. */
    public record HeldLine(String itemCode, String pack, @NotNull BigDecimal quantity, @NotNull BigDecimal unitPrice, String taxCode, boolean priceChanged) {
        static HeldLine of(HeldSaleLine l) { return new HeldLine(l.getItemCode(), l.getPack(), l.getQuantity(), l.getUnitPrice(), l.getTaxCode(), l.isPriceChanged()); }
    }

    /** clientReference: the till's own id of the basket; sending it again holds nothing twice. */
    public record HoldSaleRequest(String clientReference, String note, List<@NotNull @Valid HeldLine> lines) { }

    public record HeldSaleDto(UUID id, String tillCode, String note, HeldSaleStatus status, OffsetDateTime heldAt, String heldBy, List<HeldLine> lines) {
        static HeldSaleDto of(HeldSale h) {
            return new HeldSaleDto(h.getId(), h.getTillCode(), h.getNote(), h.getStatus(), h.getCreatedAt(), h.getCreatedBy(), h.getLines().stream().map(HeldLine::of).toList());
        }
    }

    public record SaleLineDto(int lineNo, String itemCode, String description, BigDecimal quantity, BigDecimal unitPrice, BigDecimal gross, BigDecimal net, BigDecimal tax,
                           String taxCode, String pack, BigDecimal packSize, BigDecimal listPrice, BigDecimal discount, String offerCode, String offerName) {
        static SaleLineDto of(PosSaleLine l) {
            return new SaleLineDto(l.getLineNo(), l.getItemCode(), l.getDescription(), l.getQuantity(), l.getUnitPrice(), l.getGross(), l.getNet(), l.getTax(), l.getTaxCode(),
                l.getPack(), l.getPackSize(), l.getListPrice(), l.getDiscount(), l.getOfferCode(), l.getOfferName());
        }
    }

    public record SalePaymentDto(String methodCode, PaymentKind kind, BigDecimal amount, String reference) {
        static SalePaymentDto of(PosPayment p) {
            return new SalePaymentDto(p.getMethodCode(), p.getKind(), p.getAmount(), p.getReference());
        }
    }

    public record SaleDto(UUID id, String number, UUID shiftId, String clientReference, OffsetDateTime soldAt, String customerName, BigDecimal total, BigDecimal change,
                           SaleStatus status, String voidReason, String createdBy, List<SaleLineDto> lines, List<SalePaymentDto> payments) {
        static SaleDto of(PosSale s) {
            return new SaleDto(s.getId(), s.getNumber(), s.getShiftId(), s.getClientReference(), s.getSoldAt(), s.getCustomerName(), s.getTotal(), s.getChange(),
                s.getStatus(), s.getVoidReason(), s.getCreatedBy(), s.getLines().stream().map(SaleLineDto::of).toList(),
                s.getPayments().stream().map(SalePaymentDto::of).toList());
        }
    }

    /** price: fixed price of one unit, tax included; taxCode goes with it. quantity: On hand in the till's warehouse, less what tills sold and have not issued yet; lastPrice: Tax-inclusive price of the latest sale; null when not sold recently. */
    public record TillItemDto(String code, String name, String unit, BigDecimal quantity, BigDecimal lastPrice, String lastTaxCode, String groupCode, String group, BigDecimal price,
                              String taxCode, List<String> barcodes, List<TillPackDto> packs) { }

    /** quantity: units in one pack; price: of the whole pack, tax included. */
    public record TillPackDto(String name, BigDecimal quantity, BigDecimal price, List<String> barcodes) { }

    public record TillTaxCodeDto(String code, String name, BigDecimal rate) { }

    /** An offer of today, as Inventory keeps it: the till works out the basket itself, and the server again when it is sold. */
    public record TillOfferDto(String code, String name, OfferKind kind, BigDecimal value, Integer quantity, Integer freeQuantity, List<String> items, List<String> groups, LocalTime from,
                               LocalTime to) { }

    /** utcOffset: minutes the shop's clock is ahead of UTC: the hours of an offer are the shop's. */
    public record TillCatalogDto(List<TillItemDto> items, List<TillTaxCodeDto> taxCodes, List<TillOfferDto> offers, int utcOffset) { }
}
