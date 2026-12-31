package com.zen36.procurement.application;

import com.zen36.infrastructure.auditing.ApprovalStatus;
import com.zen36.infrastructure.notifications.Reminders;
import com.zen36.infrastructure.persistence.DocumentNumbers;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.settings.Live;
import com.zen36.procurement.application.ProcurementDtos.*;
import com.zen36.procurement.domain.*;
import com.zen36.sharedkernel.BusinessTime;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.format.DateTimeFormatter;
import java.util.HashMap;
import java.util.List;
import java.util.UUID;
import java.util.function.Consumer;
import java.util.stream.Collectors;
import java.util.stream.Stream;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** The files of goods from abroad. */
// Not yet: scans of the papers on the file, duty worked out from the tariff code, containers with their own dates, tracking from the carrier.
@Service
@Transactional
public class ShipmentService implements Reminders {

    private static final int DAYS_BEFORE = 3;

    private final Store store;
    private final DocumentNumbers numbers;
    private final Live<ProcurementOptions> options;

    ShipmentService(Store store, DocumentNumbers numbers, Live<ProcurementOptions> options) {
        this.store = store;
        this.numbers = numbers;
        this.options = options;
    }

    @Transactional(readOnly = true)
    public List<ShipmentSummaryDto> list() {
        var today = BusinessTime.today();
        return store.top(Shipment.class, PurchasingService.LIST_LIMIT, "select s from Shipment s order by s.number desc").stream().map(s -> ShipmentSummaryDto.of(s, today)).toList();
    }

    @Transactional(readOnly = true)
    public ShipmentDto get(UUID id) { return dto(found(store.find(Shipment.class, id), id)); }

    public ShipmentDto create(SaveShipmentRequest r) {
        var shipment = Shipment.create(numbers.next("proc", "SHP", "SHP"), input(r), orders(r), options.get().amountDecimals());
        store.add(shipment);
        store.flush();
        return dto(shipment);
    }

    public ShipmentDto change(UUID id, SaveShipmentRequest r) {
        return with(id, shipment -> {
            if (r.revision() != null && r.revision() != shipment.getRevision()) { // several people keep one file: nobody undoes what another has just filled in
                throw ProcErrors.shipmentChanged(shipment.getNumber(), shipment.lastChangedBy()).toException();
            }
            shipment.change(input(r), orders(r), receipts(id).stream().map(GoodsReceipt::getOrderId).collect(Collectors.toSet()), options.get().amountDecimals());
        });
    }

    /** Nothing more is received from it, and nothing changes. */
    public ShipmentDto close(UUID id) {
        return with(id, shipment -> {
            Stream.concat(receipts(id).stream().filter(r -> !r.isPosted()).map(GoodsReceipt::getNumber), landed(id).stream().filter(c -> !c.isPosted()).map(LandedCost::getNumber))
                .findFirst().ifPresent(waiting -> {
                    throw ProcErrors.shipmentUnfinished(shipment.getNumber(), waiting).toException();
                });
            shipment.close();
        });
    }

    public ShipmentDto reopen(UUID id) { return with(id, Shipment::reopen); }

    private ShipmentDto with(UUID id, Consumer<Shipment> work) {
        var shipment = found(store.lock(Shipment.class, id), id);
        work.accept(shipment);
        store.flush();
        return dto(shipment);
    }

    static Shipment found(Shipment shipment, UUID id) {
        if (shipment == null) {
            throw ProcErrors.shipmentNotFound(id).toException();
        }
        return shipment;
    }

    /** Goods received from it, not the rejected ones. */
    private List<GoodsReceipt> receipts(UUID id) {
        return store.list(GoodsReceipt.class, "select r from GoodsReceipt r where r.shipmentId = ?1 and r.status <> ?2 order by r.number", id, ApprovalStatus.Rejected);
    }

    /** Costs added to those receipts, not the rejected ones. */
    private List<LandedCost> landed(UUID id) {
        return store.list(LandedCost.class, "select c from LandedCost c where c.status <> ?2 and exists (select 1 from LandedCostReceipt x, GoodsReceipt r "
            + "where x.parent = c and r.id = x.receiptId and r.shipmentId = ?1) order by c.number", id, ApprovalStatus.Rejected);
    }

    private ShipmentDto dto(Shipment s) {
        var receipts = receipts(s.getId());
        var landed = landed(s.getId());
        var weights = new HashMap<String, BigDecimal>();
        var shares = new HashMap<String, BigDecimal>();
        landed.forEach(c -> c.getItems().forEach(i -> {
            weights.put(i.getItemCode(), i.getUnitWeight());
            if (c.isPosted()) {
                shares.merge(i.getItemCode(), i.getShare(), BigDecimal::add);
            }
        }));
        var back = receipts.isEmpty() ? List.<PurchaseReturn>of()
            : store.list(PurchaseReturn.class, "select p from PurchaseReturn p where p.receiptId in ?1", receipts.stream().map(GoodsReceipt::getId).toList());
        var goods = LandedCost.stockOf(receipts.stream().filter(GoodsReceipt::isPosted).toList(), back, weights, options.get().amountDecimals());
        return ShipmentDto.of(s, receipts, landed, goods.stream().map(g -> LandedCostItemDto.of(g, shares.getOrDefault(g.itemCode(), BigDecimal.ZERO))).toList(), BusinessTime.today());
    }

    private List<PurchaseOrder> orders(SaveShipmentRequest r) {
        return (r.orderIds() == null ? List.<UUID>of() : r.orderIds()).stream().limit(Shipment.MAX_ORDERS + 1L).map(id -> {
            var order = store.find(PurchaseOrder.class, id);
            if (order == null) {
                throw ProcErrors.orderNotFound(id).toException();
            }
            return order;
        }).toList();
    }

    private static Shipment.Input input(SaveShipmentRequest r) {
        return new Shipment.Input(r.mode(), r.carrier(), r.transportNumber(), r.containers(), r.port(), r.agent(), r.declarationNumber(), r.entryNumber(), r.notes(),
            r.departedOn(), r.expectedOn(), r.arrivedOn(), r.freeUntil(), r.clearedOn(),
            r.papers() == null ? List.of() : r.papers().stream().map(p -> new Shipment.PaperInput(p.kind(), p.number(), p.receivedOn())).toList(),
            r.costs() == null ? List.of() : r.costs().stream().map(c -> new Shipment.CostInput(c.description(), c.amount(), c.basis())).toList());
    }

    /** Shipments whose free days at the port end soon or have ended, for whoever keeps the file: storage costs money every day. */
    @Override
    @Transactional(readOnly = true)
    public List<Reminder> due(LocalDate today) {
        return store.list(Shipment.class, "select s from Shipment s where s.closedAt is null and s.clearedOn is null and s.freeUntil <= ?1 order by s.freeUntil", today.plusDays(DAYS_BEFORE)).stream()
            .map(s -> new Reminder("proc.shipment", s.getId() + " " + s.getFreeUntil().format(DateTimeFormatter.BASIC_ISO_DATE), s.getNumber(),
                Stream.of(s.getTransportNumber(), s.getCarrier()).filter(t -> t != null).findFirst().orElse(s.getNumber()), s.getFreeUntil(), "/proc/shipments/" + s.getId(), "proc.orders.edit",
                s.getCreatedBy())).toList();
    }
}
