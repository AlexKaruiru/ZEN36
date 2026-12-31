package com.zen36.pos.api;

import com.zen36.infrastructure.security.RequirePermission;
import com.zen36.pos.application.CashMovementService;
import com.zen36.pos.application.HeldSaleService;
import com.zen36.pos.application.PosDtos.*;
import com.zen36.pos.application.ShiftService;
import com.zen36.pos.application.TillSetupService;
import jakarta.validation.Valid;
import java.util.List;
import java.util.UUID;
import org.springframework.http.HttpStatus;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.*;

/** The 27 point-of-sale routes of the contract, the same as the controllers of Zen36.Modules.Pos. */
public final class PosControllers {

    private PosControllers() { }

    @RestController
    @RequestMapping("/api/v1/pos/payment-methods")
    public static class PaymentMethods {

        private final TillSetupService setup;

        public PaymentMethods(TillSetupService setup) { this.setup = setup; }

        @GetMapping
        @RequirePermission("pos.view")
        public List<PaymentMethodDto> list() { return setup.methods(); }

        @PostMapping
        @RequirePermission("pos.setup.manage")
        @ResponseStatus(HttpStatus.CREATED)
        public PaymentMethodDto create(@Valid @RequestBody CreatePaymentMethodRequest request) { return setup.createMethod(request); }

        @PostMapping("/{code}/active")
        @RequirePermission("pos.setup.manage")
        public PaymentMethodDto setActive(@PathVariable String code, @Valid @RequestBody SetActiveRequest request) { return setup.setMethodActive(code, request); }
    }

    /** Why cash goes into or out of a drawer other than by selling. */
    @RestController
    @RequestMapping("/api/v1/pos/cash-reasons")
    public static class CashReasons {

        private final CashMovementService cash;

        public CashReasons(CashMovementService cash) { this.cash = cash; }

        @GetMapping
        @RequirePermission("pos.view")
        public List<CashReasonDto> list() { return cash.reasons(); }

        @PostMapping
        @RequirePermission("pos.setup.manage")
        @ResponseStatus(HttpStatus.CREATED)
        public CashReasonDto create(@Valid @RequestBody CreateCashReasonRequest request) { return cash.createReason(request); }

        @PostMapping("/{code}/active")
        @RequirePermission("pos.setup.manage")
        public CashReasonDto setActive(@PathVariable String code, @Valid @RequestBody SetActiveRequest request) { return cash.setReasonActive(code, request); }
    }

    @RestController
    @RequestMapping("/api/v1/pos/shifts/{shiftId}/cash-movements")
    public static class CashMovements {

        private final CashMovementService cash;

        public CashMovements(CashMovementService cash) { this.cash = cash; }

        @GetMapping
        @RequirePermission("pos.view")
        public List<CashMovementDto> list(@PathVariable UUID shiftId) { return cash.list(shiftId); }

        @PostMapping
        @RequirePermission("pos.shifts.close")
        public CashMovementDto record(@PathVariable UUID shiftId, @Valid @RequestBody RecordCashRequest request) { return cash.record(shiftId, request); }

        @PostMapping("/{id}/void")
        @RequirePermission("pos.sales.void")
        public CashMovementDto undo(@PathVariable UUID shiftId, @PathVariable UUID id, @Valid @RequestBody VoidSaleRequest request) { return cash.undo(shiftId, id, request); }
    }

    @RestController
    @RequestMapping("/api/v1/pos/tills")
    public static class Tills {

        private final TillSetupService setup;

        public Tills(TillSetupService setup) { this.setup = setup; }

        /** What the till can sell: items with stock and last price, and tax codes. */
        @GetMapping("/{code}/catalog")
        @RequirePermission("pos.sales.create")
        public TillCatalogDto catalog(@PathVariable String code) { return setup.catalog(code); }

        @GetMapping
        @RequirePermission("pos.view")
        public List<TillDto> list() { return setup.tills(); }

        @PostMapping
        @RequirePermission("pos.setup.manage")
        @ResponseStatus(HttpStatus.CREATED)
        public TillDto create(@Valid @RequestBody CreateTillRequest request) { return setup.createTill(request); }

        @PostMapping("/{code}/active")
        @RequirePermission("pos.setup.manage")
        public TillDto setActive(@PathVariable String code, @Valid @RequestBody SetActiveRequest request) { return setup.setTillActive(code, request); }
    }

    @RestController
    @RequestMapping("/api/v1/pos/shifts")
    public static class Shifts {

        private final ShiftService shifts;

        public Shifts(ShiftService shifts) { this.shifts = shifts; }

        @GetMapping
        @RequirePermission("pos.view")
        public List<ShiftDto> list(@RequestParam(required = false) String tillCode, @RequestParam(defaultValue = "false") boolean openOnly) { return shifts.list(tillCode, openOnly); }

        /** Running (X) totals while open, final (Z) figures once closed. */
        @GetMapping("/{id}")
        @RequirePermission("pos.view")
        public ShiftDto get(@PathVariable UUID id) { return shifts.get(id); }

        @PostMapping
        @RequirePermission("pos.shifts.open")
        @ResponseStatus(HttpStatus.CREATED)
        public ShiftDto open(@Valid @RequestBody OpenShiftRequest request) { return shifts.open(request); }

        /** No more sales; the till is free for the next shift and the drawer is counted later. */
        @PostMapping("/{id}/end-selling")
        @RequirePermission("pos.shifts.close")
        public ShiftDto endSelling(@PathVariable UUID id) { return shifts.endSelling(id); }

        /** Cash-up: counted cash against expected, then one journal and one stock issue for the shift. */
        @PostMapping("/{id}/close")
        @RequirePermission("pos.shifts.close")
        public ShiftDto close(@PathVariable UUID id, @Valid @RequestBody CloseShiftRequest request) {
            shifts.close(id, request);
            return shifts.post(id); // the count is saved by now, whatever the ledger says
        }

        /** A closed shift again, after the ledger or stock refused it (never posts twice). */
        @PostMapping("/{id}/post")
        @RequirePermission("pos.posting.retry")
        public ShiftDto post(@PathVariable UUID id) { return shifts.post(id); }

        @GetMapping("/{id}/sales")
        @RequirePermission("pos.view")
        public List<SaleDto> sales(@PathVariable UUID id) { return shifts.sales(id); }
    }

    /** Baskets set aside at a till; the shift is the one that asks. */
    @RestController
    @RequestMapping("/api/v1/pos/shifts/{shiftId}/held")
    public static class HeldSales {

        private final HeldSaleService held;

        public HeldSales(HeldSaleService held) { this.held = held; }

        @GetMapping
        @RequirePermission("pos.sales.create")
        public List<HeldSaleDto> list(@PathVariable UUID shiftId) { return held.list(shiftId); }

        @PostMapping
        @RequirePermission("pos.sales.create")
        public HeldSaleDto hold(@PathVariable UUID shiftId, @Valid @RequestBody HoldSaleRequest request) { return held.hold(shiftId, request); }

        @PostMapping("/{id}/recall")
        @RequirePermission("pos.sales.create")
        public HeldSaleDto recall(@PathVariable UUID shiftId, @PathVariable UUID id) { return held.recall(shiftId, id); }

        @PostMapping("/{id}/discard")
        @RequirePermission("pos.sales.create")
        public HeldSaleDto discard(@PathVariable UUID shiftId, @PathVariable UUID id) { return held.discard(shiftId, id); }
    }

    @RestController
    @RequestMapping("/api/v1/pos/sales")
    public static class PosSales {

        private final ShiftService shifts;

        public PosSales(ShiftService shifts) { this.shifts = shifts; }

        @GetMapping("/{id}")
        @RequirePermission("pos.view")
        public SaleDto get(@PathVariable UUID id) { return shifts.sale(id); }

        /** 201 for a new sale; 200 with the first one when its clientReference was synced before (a till that was offline tries again). */
        @PostMapping
        @RequirePermission("pos.sales.create")
        public ResponseEntity<SaleDto> create(@Valid @RequestBody CreateSaleRequest request) {
            var sold = shifts.sell(request);
            return ResponseEntity.status(sold.isNew() ? HttpStatus.CREATED : HttpStatus.OK).body(sold.sale());
        }

        @PostMapping("/{id}/void")
        @RequirePermission("pos.sales.void")
        public SaleDto cancel(@PathVariable UUID id, @Valid @RequestBody VoidSaleRequest request) { return shifts.cancelSale(id, request); }
    }
}
