package com.zen36.healthcare.application;

import static com.zen36.healthcare.application.HospitalRecords.found;
import static com.zen36.healthcare.application.HospitalRecords.now;
import static com.zen36.healthcare.application.HospitalRecords.today;

import com.zen36.healthcare.application.HospitalDtos.*;
import com.zen36.healthcare.domain.*;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.infrastructure.settings.Live;
import com.zen36.inventory.contracts.StockMovements;
import java.math.BigDecimal;
import java.util.List;
import java.util.Map;
import java.util.UUID;
import java.util.function.BiConsumer;
import java.util.stream.Collectors;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Orders for the laboratory, imaging, the pharmacy and the rest, and the work on them. */
@Service
@Transactional
public class OrderService {

    private final Store store;
    private final HospitalRecords records;
    private final StockMovements stock;
    private final Live<HealthcareOptions> options;

    OrderService(Store store, HospitalRecords records, StockMovements stock, Live<HealthcareOptions> options) {
        this.store = store;
        this.records = records;
        this.stock = stock;
        this.options = options;
    }

    /** Charged at once at the payer's terms (pharmacy when dispensed). The visit moves to the laboratory, imaging or the pharmacy for those orders. */
    public OrderDto order(String visitNo, OrderRequest r) {
        var visit = records.lockedOpenVisit(visitNo);
        var service = records.service(r.serviceCode());
        found(service != null && service.isActive() ? service : null, "Active service", r.serviceCode());
        var order = new ClinicalOrder(visit.getId(), service, r.quantity() == null ? BigDecimal.ONE : r.quantity(), r.instructions(), CurrentUser.userName(), now());
        store.add(order);
        store.flush();
        if (service.getDepartment() != Department.Pharmacy) {
            records.charge(visit, service, order.getId(), order.getQuantity());
        }
        var stage = switch (service.getDepartment()) {
            case Laboratory -> VisitStage.Laboratory;
            case Imaging -> VisitStage.Imaging;
            case Pharmacy -> VisitStage.Pharmacy;
            default -> null;
        };
        if (stage != null && !visit.inBed()) {
            visit.moveTo(stage);
        }
        store.flush();
        return dto(order, service);
    }

    /** Open orders of a department waiting to be worked on, oldest first. */
    @Transactional(readOnly = true)
    public List<WorklistEntryDto> worklist(Department department) {
        var orders = store.list(ClinicalOrder.class, "select o from ClinicalOrder o where o.department = ?1 and o.status in ?2 order by o.orderedAt", department,
            List.of(OrderStatus.Ordered, OrderStatus.Resulted));
        var visits = records.visible(store.list(Visit.class, "select v from Visit v where v.id in ?1 and v.closedAt is null", orders.stream().map(ClinicalOrder::getVisitId).distinct().toList()))
            .stream().collect(Collectors.toMap(Visit::getId, v -> v));
        var patients = records.patientsOf(visits.values());
        var services = servicesOf(store, orders);
        return orders.stream().filter(o -> visits.containsKey(o.getVisitId())).map(o -> {
            var visit = visits.get(o.getVisitId());
            var patient = patients.get(visit.getPatientId());
            var service = services.get(o.getServiceId());
            return new WorklistEntryDto(o.getId(), visit.getVisitNo(), patient.getPatientNo(), patient.fullName(), service.getCode(), service.getName(), o.getQuantity(), o.getInstructions(),
                o.getStatus(), o.getOrderedAt(), o.getResult(), o.getAbnormal(), o.getResultBy());
        }).toList();
    }

    static Map<UUID, MedicalService> servicesOf(Store store, List<ClinicalOrder> orders) {
        return store.list(MedicalService.class, "select s from MedicalService s where s.id in ?1", orders.stream().map(ClinicalOrder::getServiceId).distinct().toList()).stream()
            .collect(Collectors.toMap(MedicalService::getId, s -> s));
    }

    private OrderDto change(UUID orderId, BiConsumer<Visit, ClinicalOrder> change) {
        var visit = records.lockedVisitOf(orderId);
        var order = store.lock(ClinicalOrder.class, orderId);
        change.accept(visit, order);
        store.flush();
        return dto(order, store.find(MedicalService.class, order.getServiceId()));
    }

    public OrderDto recordResult(UUID orderId, ResultRequest r) { return change(orderId, (v, o) -> o.record(r.result(), r.abnormal(), CurrentUser.userName(), now())); }

    public OrderDto verify(UUID orderId) { return change(orderId, (v, o) -> o.verify(CurrentUser.userName(), now())); }

    public OrderDto done(UUID orderId) { return change(orderId, (v, o) -> o.done(CurrentUser.userName(), now())); }

    /** Only one not yet worked on; its charge goes with it. */
    public OrderDto cancel(UUID orderId) {
        return change(orderId, (v, o) -> {
            o.cancel();
            store.list(Charge.class, "select c from Charge c where c.orderId = ?1", orderId).forEach(store::remove);
        });
    }

    /** Issues the drug from the pharmacy store (at cost) and charges it. Not enough stock: refused, nothing changes. */
    public OrderDto dispense(UUID orderId) {
        return change(orderId, (v, o) -> {
            var set = options.get();
            if (!set.pharmacyReady()) {
                throw HmsErrors.rule("pharmacy_not_configured", "Set Healthcare:PharmacyWarehouseCode and Healthcare:DrugCostAccountCode before dispensing.").toException();
            }
            o.checkDispensable();
            var service = store.find(MedicalService.class, o.getServiceId());
            var issued = stock.issue(new StockMovements.IssueStock(new StockMovements.Source("hms:disp:" + orderId, "hms", CurrentUser.userName(), v.getVisitNo()), today(),
                set.pharmacyWarehouseCode(), set.drugCostAccountCode(), List.of(new StockMovements.IssueLine(service.getItemCode(), o.getQuantity())), null));
            if (!issued.posted()) {
                throw HmsErrors.rule("not_dispensed", "Stock did not move: " + issued.postingError()).toException();
            }
            records.charge(v, service, orderId, o.getQuantity());
            o.dispensed(issued.number(), CurrentUser.userName(), now());
        });
    }

    static OrderDto dto(ClinicalOrder o, MedicalService s) {
        return new OrderDto(o.getId(), s.getCode(), s.getName(), o.getDepartment(), o.getQuantity(), o.getInstructions(), o.getStatus(), o.getOrderedBy(), o.getOrderedAt(), o.getResult(),
            o.getAbnormal(), o.getResultBy(), o.getVerifiedBy());
    }
}
