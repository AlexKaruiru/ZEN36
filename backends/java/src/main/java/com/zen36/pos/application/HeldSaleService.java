package com.zen36.pos.application;

import static com.zen36.sharedkernel.Checks.clean;

import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.pos.application.PosDtos.*;
import com.zen36.pos.domain.*;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;
import java.util.function.BiConsumer;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Baskets set aside at the tills, see {@link HeldSale}. */
@Service
@Transactional
public class HeldSaleService {

    private final Store store;

    HeldSaleService(Store store) { this.store = store; }

    /** Still held at any till that sells from the same warehouse, oldest first. */
    @Transactional(readOnly = true)
    public List<HeldSaleDto> list(UUID shiftId) {
        var shift = ShiftService.usable(store.find(Shift.class, shiftId), shiftId);
        return store.list(HeldSale.class, "select h from HeldSale h where h.warehouseCode = ?1 and h.status = ?2 order by h.createdAt", warehouse(shift), HeldSaleStatus.Held)
            .stream().map(HeldSaleDto::of).toList();
    }

    public HeldSaleDto hold(UUID shiftId, HoldSaleRequest r) {
        var shift = ShiftService.usable(store.lock(Shift.class, shiftId), shiftId);
        var before = store.first(HeldSale.class, "select h from HeldSale h where h.clientReference = ?1", clean(r.clientReference()));
        if (before != null) {
            return HeldSaleDto.of(before);
        }
        var lines = new ArrayList<HeldSaleLine>();
        for (var l : r.lines() == null ? List.<HeldLine>of() : r.lines()) {
            lines.add(new HeldSaleLine(lines.size() + 1, l.itemCode(), l.pack(), l.quantity(), l.unitPrice(), l.taxCode(), l.priceChanged()));
        }
        var held = HeldSale.create(shift, warehouse(shift), r.clientReference(), r.note(), lines);
        store.add(held);
        store.flush();
        return HeldSaleDto.of(held);
    }

    public HeldSaleDto recall(UUID shiftId, UUID id) { return end(shiftId, id, (held, shift) -> held.recall(shift, CurrentUser.userName())); }

    public HeldSaleDto discard(UUID shiftId, UUID id) { return end(shiftId, id, (held, shift) -> held.discard(shift, CurrentUser.userName())); }

    private HeldSaleDto end(UUID shiftId, UUID id, BiConsumer<HeldSale, Shift> how) {
        var shift = ShiftService.usable(store.lock(Shift.class, shiftId), shiftId);
        var held = store.lock(HeldSale.class, id); // two tills at once: the second finds it gone
        if (held == null || !held.getWarehouseCode().equals(warehouse(shift))) {
            throw PosErrors.heldSaleNotFound(id).toException();
        }
        how.accept(held, shift);
        store.flush();
        return HeldSaleDto.of(held);
    }

    private String warehouse(Shift shift) { return store.find(Till.class, shift.getTillId()).getWarehouseCode(); }
}
