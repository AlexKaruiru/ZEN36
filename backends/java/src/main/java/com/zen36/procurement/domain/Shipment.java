package com.zen36.procurement.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.longer;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import com.zen36.infrastructure.security.CurrentUser;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.Collection;
import java.util.Comparator;
import java.util.LinkedHashSet;
import java.util.List;
import java.util.Set;
import java.util.UUID;
import java.util.function.IntFunction;
import java.util.function.ToIntFunction;
import java.util.stream.Stream;

/**
 * The file of goods that come from abroad: which orders, where they are, which papers are in, and what freight, duty and clearing should cost. It books
 * nothing: goods are received ({@link GoodsReceipt#getShipmentId}) and their costs added ({@link LandedCost}) as always.
 */
@Entity
@Table(name = "shipments", schema = "proc")
public class Shipment extends AuditableEntity {

    public static final int MAX_ORDERS = 20;
    public static final int MAX_PAPERS = 50;

    public record PaperInput(String kind, String number, LocalDate receivedOn) { }

    /** What is expected before the bills are in: base currency, net of recoverable tax. */
    public record CostInput(String description, BigDecimal amount, CostBasis basis) { }

    /** What is known of a shipment; all of it can be filled in later. */
    public record Input(TransportMode mode, String carrier, String transportNumber, String containers, String port, String agent, String declarationNumber, String entryNumber, String notes,
                        LocalDate departedOn, LocalDate expectedOn, LocalDate arrivedOn, LocalDate freeUntil, LocalDate clearedOn, List<PaperInput> papers, List<CostInput> costs) { }

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    @Enumerated(EnumType.STRING)
    @Column(name = "mode", nullable = false, length = 20)
    private TransportMode mode;

    /** Shipping line, airline or haulier, with the vessel or flight. */
    @Column(name = "carrier", length = 100)
    private String carrier;

    /** Bill of lading, air waybill or consignment note. */
    @Column(name = "transport_number", length = 50)
    private String transportNumber;

    @Column(name = "containers", length = 200)
    private String containers;

    /** Where it arrives. */
    @Column(name = "port", length = 100)
    private String port;

    /** The clearing agent. */
    @Column(name = "agent", length = 100)
    private String agent;

    /** Import declaration (IDF). */
    @Column(name = "declaration_number", length = 50)
    private String declarationNumber;

    @Column(name = "entry_number", length = 50)
    private String entryNumber;

    @Column(name = "notes", length = 500)
    private String notes;

    @Column(name = "departed_on")
    private LocalDate departedOn;

    @Column(name = "expected_on")
    private LocalDate expectedOn;

    @Column(name = "arrived_on")
    private LocalDate arrivedOn;

    /** The last day without a charge for storage or the container. */
    @Column(name = "free_until")
    private LocalDate freeUntil;

    @Column(name = "cleared_on")
    private LocalDate clearedOn;

    @Column(name = "closed_at")
    private OffsetDateTime closedAt;

    @Column(name = "closed_by", length = 100)
    private String closedBy;

    /** Goes up with every change, so that two people on one file do not undo each other. */
    @Column(name = "revision", nullable = false)
    private int revision;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST, orphanRemoval = true)
    private Set<ShipmentOrder> orders = new LinkedHashSet<>();

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST, orphanRemoval = true)
    private Set<ShipmentPaper> papers = new LinkedHashSet<>();

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST, orphanRemoval = true)
    private Set<ShipmentCost> costs = new LinkedHashSet<>();

    protected Shipment() { }

    public static Shipment create(String number, Input input, List<PurchaseOrder> orders, int decimals) {
        var shipment = new Shipment();
        shipment.number = number;
        shipment.change(input, orders, Set.of(), decimals);
        return shipment;
    }

    /** received: orders of which goods were received from this shipment: they stay. */
    public void change(Input input, List<PurchaseOrder> its, Collection<UUID> received, int decimals) {
        checkOpen();
        check(input, decimals);
        if (its.isEmpty() || its.size() > MAX_ORDERS || its.stream().map(PurchaseOrder::getId).distinct().count() != its.size()) {
            throw ProcErrors.SHIPMENT_ORDERS_INVALID.toException();
        }
        // An order that was closed since stays on the file it was on.
        its.stream().filter(o -> !o.isOpen() && !brings(o.getId())).findFirst().ifPresent(o -> {
            throw ProcErrors.orderNotOpen(o.getNumber()).toException();
        });
        orders.stream().filter(o -> received.contains(o.getOrderId()) && its.stream().noneMatch(x -> x.getId().equals(o.getOrderId()))).findFirst().ifPresent(o -> {
            throw ProcErrors.shipmentOrderReceived(o.getOrderNumber()).toException();
        });
        mode = input.mode();
        carrier = clean(input.carrier());
        transportNumber = clean(input.transportNumber());
        containers = clean(input.containers());
        port = clean(input.port());
        agent = clean(input.agent());
        declarationNumber = clean(input.declarationNumber());
        entryNumber = clean(input.entryNumber());
        notes = clean(input.notes());
        departedOn = input.departedOn();
        expectedOn = input.expectedOn();
        arrivedOn = input.arrivedOn();
        freeUntil = input.freeUntil();
        clearedOn = input.clearedOn();
        orders.removeIf(o -> its.stream().noneMatch(x -> x.getId().equals(o.getOrderId())));
        its.stream().filter(o -> !brings(o.getId())).toList().forEach(o -> orders.add(new ShipmentOrder(this, o)));
        fit(papers, input.papers().size(), ShipmentPaper::getLineNo, i -> new ShipmentPaper(this, i));
        fit(costs, input.costs().size(), ShipmentCost::getLineNo, i -> new ShipmentCost(this, i));
        papers.forEach(p -> p.set(input.papers().get(p.getLineNo() - 1)));
        costs.forEach(c -> c.set(input.costs().get(c.getLineNo() - 1)));
        revision++;
    }

    private static void check(Input i, int decimals) {
        if (i.mode() == null || tooLong(100, i.carrier(), i.port(), i.agent()) || tooLong(50, i.transportNumber(), i.declarationNumber(), i.entryNumber())
            || tooLong(200, i.containers()) || tooLong(500, i.notes())) {
            throw ProcErrors.SHIPMENT_TEXT_TOO_LONG.toException();
        }
        if (before(i.expectedOn(), i.departedOn()) || before(i.arrivedOn(), i.departedOn()) || before(i.clearedOn(), i.departedOn()) || before(i.freeUntil(), i.arrivedOn())) {
            throw ProcErrors.SHIPMENT_DATES_INVALID.toException();
        }
        if (i.papers().size() > MAX_PAPERS || i.papers().stream().anyMatch(p -> unfit(p.kind(), 100) || longer(clean(p.number()), 50))) {
            throw ProcErrors.SHIPMENT_PAPERS_INVALID.toException();
        }
        if (i.costs().size() > LandedCost.MAX_COSTS) {
            throw ProcErrors.COSTS_REQUIRED.toException();
        }
        for (var c = 0; c < i.costs().size(); c++) {
            var cost = i.costs().get(c);
            if (!LandedCost.isCost(cost.description(), cost.amount(), cost.basis(), decimals)) {
                throw ProcErrors.costInvalid(c + 1).toException();
            }
        }
    }

    private static boolean tooLong(int max, String... values) { return Stream.of(values).anyMatch(v -> longer(clean(v), max)); }

    private static boolean before(LocalDate day, LocalDate other) { return day != null && other != null && day.isBefore(other); }

    /** The rows that stay are changed, not made again. */
    private static <T> void fit(Set<T> rows, int count, ToIntFunction<T> lineNo, IntFunction<T> make) {
        rows.removeIf(r -> lineNo.applyAsInt(r) > count);
        for (var i = rows.size() + 1; i <= count; i++) {
            rows.add(make.apply(i));
        }
    }

    public void close() {
        checkOpen();
        closedAt = OffsetDateTime.now(ZoneOffset.UTC);
        closedBy = CurrentUser.userName();
        revision++;
    }

    /** A late bill, or closed by mistake. */
    public void reopen() {
        if (!isClosed()) {
            throw ProcErrors.shipmentNotClosed(number).toException();
        }
        closedAt = null;
        closedBy = null;
        revision++;
    }

    public void checkOpen() {
        if (isClosed()) {
            throw ProcErrors.shipmentClosed(number).toException();
        }
    }

    /** Whether goods of this order can be received from it. */
    public void checkReceive(PurchaseOrder order) {
        checkOpen();
        if (!brings(order.getId())) {
            throw ProcErrors.orderNotOnShipment(order.getNumber(), number).toException();
        }
    }

    private boolean brings(UUID orderId) { return orders.stream().anyMatch(o -> o.getOrderId().equals(orderId)); }

    public boolean isClosed() { return closedAt != null; }

    public ShipmentState state() {
        return isClosed() ? ShipmentState.Closed
            : clearedOn != null ? ShipmentState.Cleared
            : arrivedOn != null ? ShipmentState.Arrived
            : departedOn != null ? ShipmentState.OnTheWay
            : ShipmentState.Preparing;
    }

    /** Should have arrived by now, or storage is being charged. */
    public boolean isLate(LocalDate today) { return !isClosed() && clearedOn == null && before(arrivedOn == null ? expectedOn : freeUntil, today); }

    public List<ShipmentOrder> getOrders() { return orders.stream().sorted(Comparator.comparing(ShipmentOrder::getOrderNumber)).toList(); }

    public List<ShipmentPaper> getPapers() { return papers.stream().sorted(Comparator.comparing(ShipmentPaper::getLineNo)).toList(); }

    public List<ShipmentCost> getCosts() { return costs.stream().sorted(Comparator.comparing(ShipmentCost::getLineNo)).toList(); }

    public String getNumber() { return number; }

    public TransportMode getMode() { return mode; }

    public String getCarrier() { return carrier; }

    public String getTransportNumber() { return transportNumber; }

    public String getContainers() { return containers; }

    public String getPort() { return port; }

    public String getAgent() { return agent; }

    public String getDeclarationNumber() { return declarationNumber; }

    public String getEntryNumber() { return entryNumber; }

    public String getNotes() { return notes; }

    public LocalDate getDepartedOn() { return departedOn; }

    public LocalDate getExpectedOn() { return expectedOn; }

    public LocalDate getArrivedOn() { return arrivedOn; }

    public LocalDate getFreeUntil() { return freeUntil; }

    public LocalDate getClearedOn() { return clearedOn; }

    public OffsetDateTime getClosedAt() { return closedAt; }

    public String getClosedBy() { return closedBy; }

    public int getRevision() { return revision; }
}
