package com.zen36.healthcare.application;

import static com.zen36.healthcare.application.HospitalRecords.found;
import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.orZero;

import com.zen36.healthcare.application.HospitalDtos.*;
import com.zen36.healthcare.domain.*;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.infrastructure.settings.Live;
import java.util.Comparator;
import java.util.List;
import java.util.stream.Collectors;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Payers, the price list and wards. */
@Service
@Transactional
public class HospitalSetupService {

    private static final String BED_SERVICE = "Ward (bed charge) service";

    private final Store store;
    private final HospitalRecords records;
    private final Live<HealthcareOptions> options;

    HospitalSetupService(Store store, HospitalRecords records, Live<HealthcareOptions> options) {
        this.store = store;
        this.records = records;
        this.options = options;
    }

    public PayerDto createPayer(CreatePayerRequest r) {
        var payer = new Payer(r.code(), r.name(), r.kind(), orZero(r.coPayPercent()), r.requiresPreAuth());
        store.add(payer);
        store.flushOr(HmsErrors.exists("Payer", payer.getCode()));
        return dto(payer);
    }

    public PayerDto updatePayer(String code, UpdatePayerRequest r) {
        var payer = found(records.payer(code), "Payer", code);
        payer.change(r.name(), orZero(r.coPayPercent()), r.requiresPreAuth(), r.isActive());
        store.flush();
        return dto(payer);
    }

    @Transactional(readOnly = true)
    public List<PayerDto> listPayers() { return store.list(Payer.class, "select p from Payer p order by p.code").stream().map(this::dto).toList(); }

    private PayerDto dto(Payer p) {
        return new PayerDto(p.getCode(), p.getName(), p.getKind(), p.getCoPayPercent(), p.isRequiresPreAuth(), p.isActive(), p.isCash() ? null : options.get().payerPrefix() + p.getCode());
    }

    public ServiceDto createService(CreateServiceRequest r) {
        var service = new MedicalService(r.code(), r.name(), r.department(), r.incomeAccountCode(), orZero(r.price()), r.itemCode());
        store.add(service);
        store.flushOr(HmsErrors.exists("Service", service.getCode()));
        return dto(service);
    }

    public ServiceDto updateService(String code, UpdateServiceRequest r) {
        var service = found(records.service(code), "Service", code);
        service.change(r.name(), orZero(r.price()), r.isActive(), r.incomeAccountCode());
        store.flush();
        return dto(service);
    }

    /** A payer's own rate, or that it does not cover the service; a null price and not excluded removes the payer's rate. */
    public ServiceDto setPayerPrice(String code, SetPayerPriceRequest r) {
        var service = found(records.service(code), "Service", code);
        var payer = records.payer(r.payerCode());
        found(payer == null || payer.isCash() ? null : payer, "Payer (insurer, scheme or corporate)", r.payerCode());
        service.setPayerPrice(payer.getCode(), r.price(), r.excluded());
        store.flush();
        return dto(service);
    }

    /** department null: all. */
    @Transactional(readOnly = true)
    public List<ServiceDto> listServices(Department department) {
        return store.list(MedicalService.class, "select s from MedicalService s order by s.code").stream().filter(s -> department == null || s.getDepartment() == department)
            .map(HospitalSetupService::dto).toList();
    }

    private static ServiceDto dto(MedicalService s) {
        return new ServiceDto(s.getCode(), s.getName(), s.getDepartment(), s.getIncomeAccountCode(), s.getPrice(), s.getItemCode(), s.isActive(),
            s.getPrices().stream().sorted(Comparator.comparing(PayerPrice::getPayerCode)).map(p -> new PayerPriceDto(p.getPayerCode(), p.getPrice(), p.isExcluded())).toList());
    }

    private MedicalService bedService(String code) {
        var service = records.service(code);
        return found(service != null && service.getDepartment() == Department.Ward ? service : null, BED_SERVICE, code);
    }

    public WardDto createWard(CreateWardRequest r) {
        var ward = new Ward(r.code(), r.name(), r.gender(), r.bedCount(), bedService(r.bedServiceCode()).getCode(), r.branch());
        store.add(ward);
        store.flushOr(HmsErrors.exists("Ward", ward.getCode()));
        return dto(ward, 0);
    }

    public WardDto updateWard(String code, UpdateWardRequest r) {
        var ward = store.byCode(Ward.class, code(code));
        found(ward != null && CurrentUser.get().seesUnit(ward.getBranch()) ? ward : null, "Ward", code);
        var service = bedService(r.bedServiceCode());
        store.lock(Ward.class, ward.getId());
        var taken = records.inBeds().stream().filter(v -> ward.getId().equals(v.getWardId())).toList();
        ward.change(r.name(), r.bedCount(), service.getCode(), taken.stream().mapToInt(v -> Ward.numberOf(v.getBedNo())).max().orElse(0));
        store.flush();
        return dto(ward, taken.size());
    }

    @Transactional(readOnly = true)
    public List<WardDto> listWards() {
        var caller = CurrentUser.get();
        var occupied = records.inBeds().stream().collect(Collectors.groupingBy(Visit::getWardId, Collectors.summingInt(v -> 1)));
        return store.list(Ward.class, "select w from Ward w order by w.code").stream().filter(w -> caller.seesUnit(w.getBranch())).map(w -> dto(w, occupied.getOrDefault(w.getId(), 0))).toList();
    }

    private static WardDto dto(Ward w, int occupied) {
        return new WardDto(w.getCode(), w.getName(), w.getGender(), w.getBedCount(), occupied, w.getBedCount() - occupied, w.getBedServiceCode(), w.getBranch());
    }
}
