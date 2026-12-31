package com.zen36.pos.application;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;

import com.zen36.infrastructure.persistence.Store;
import com.zen36.ledger.contracts.ChartOfAccounts;
import com.zen36.pos.application.PosDtos.*;
import com.zen36.pos.domain.*;
import java.util.List;
import java.util.UUID;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Cash into and out of the drawer other than by selling, see {@link CashMovement}. The shift books it when it closes. */
@Service
@Transactional
public class CashMovementService {

    private final Store store;
    private final ChartOfAccounts chart;

    CashMovementService(Store store, ChartOfAccounts chart) {
        this.store = store;
        this.chart = chart;
    }

    @Transactional(readOnly = true)
    public List<CashReasonDto> reasons() { return store.list(CashReason.class, "select r from CashReason r order by r.code").stream().map(CashReasonDto::of).toList(); }

    public CashReasonDto createReason(CreateCashReasonRequest r) {
        var reason = CashReason.create(r.code(), r.name(), r.direction(), r.accountCode(), r.limit());
        var account = chart.accounts(List.of(reason.getAccountCode()));
        if (account.isEmpty() || !account.getFirst().isActive() || store.first(Till.class, "select t from Till t where t.cashAccountCode = ?1", reason.getAccountCode()) != null) {
            throw PosErrors.cashReasonAccountInvalid(reason.getAccountCode()).toException();
        }
        store.add(reason);
        store.flushOr(PosErrors.cashReasonExists(reason.getCode()));
        return CashReasonDto.of(reason);
    }

    public CashReasonDto setReasonActive(String code, SetActiveRequest r) {
        var reason = store.byCode(CashReason.class, code(code));
        if (reason == null) {
            throw PosErrors.cashReasonNotFound(code).toException();
        }
        reason.setActive(r.isActive());
        store.flush();
        return CashReasonDto.of(reason);
    }

    @Transactional(readOnly = true)
    public List<CashMovementDto> list(UUID shiftId) {
        ShiftService.usable(store.find(Shift.class, shiftId), shiftId);
        return of(store, shiftId).stream().map(CashMovementDto::of).toList();
    }

    /** Of one shift, oldest first, the voided ones included. */
    static List<CashMovement> of(Store store, UUID shiftId) { return store.list(CashMovement.class, "select m from CashMovement m where m.shiftId = ?1 order by m.createdAt", shiftId); }

    public CashMovementDto record(UUID shiftId, RecordCashRequest r) {
        var shift = ShiftService.usable(store.lock(Shift.class, shiftId), shiftId);
        var before = store.first(CashMovement.class, "select m from CashMovement m where m.shiftId = ?1 and m.clientReference = ?2", shiftId, clean(r.clientReference()));
        if (before != null) {
            return CashMovementDto.of(before);
        }
        var code = r.reasonCode() == null ? "" : code(r.reasonCode());
        var reason = store.byCode(CashReason.class, code);
        if (reason == null || !reason.isActive()) {
            throw PosErrors.cashReasonNotFound(code).toException();
        }
        var movement = CashMovement.record(shift, reason, r.clientReference(), r.amount(), r.note());
        store.add(movement);
        store.flush();
        return CashMovementDto.of(movement);
    }

    public CashMovementDto undo(UUID shiftId, UUID id, VoidSaleRequest r) {
        var shift = ShiftService.usable(store.lock(Shift.class, shiftId), shiftId);
        var movement = store.find(CashMovement.class, id);
        if (movement == null || !movement.getShiftId().equals(shiftId)) {
            throw PosErrors.cashMovementNotFound(id).toException();
        }
        movement.undo(shift, r.reason());
        store.flush();
        return CashMovementDto.of(movement);
    }
}
