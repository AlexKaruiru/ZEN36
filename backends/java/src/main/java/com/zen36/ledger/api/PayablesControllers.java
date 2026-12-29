package com.zen36.ledger.api;

import org.springframework.web.bind.annotation.PutMapping;
import com.zen36.infrastructure.api.RowImport;
import com.zen36.infrastructure.security.RequirePermission;
import com.zen36.ledger.application.LedgerDtos.ApprovalDecisionRequest;
import com.zen36.ledger.application.PayablesDtos.*;
import com.zen36.ledger.application.PayablesService;
import jakarta.validation.Valid;
import java.time.LocalDate;
import java.util.List;
import java.util.UUID;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.*;

/** Suppliers, bills, payments and aged payables: same routes, status codes and permissions as in .NET. */
public final class PayablesControllers {

    private PayablesControllers() { }

    @RestController
    @RequestMapping("/api/v1/ledger/ap/suppliers")
    public static class Suppliers {

        private final PayablesService service;
        private final RowImport rowImport;

        public Suppliers(PayablesService service, RowImport rowImport) {
            this.service = service;
            this.rowImport = rowImport;
        }

        @GetMapping
        @RequirePermission("fin.ap.view")
        public List<SupplierDto> list() { return service.listSuppliers(); }

        @GetMapping("/{code}")
        @RequirePermission("fin.ap.view")
        public SupplierDto get(@PathVariable String code) { return service.getSupplier(code); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("fin.ap.edit")
        public SupplierDto create(@Valid @RequestBody CreateSupplierRequest request) { return service.createSupplier(request); }

        @PostMapping("/import")
        @RequirePermission("fin.ap.edit")
        public RowImport.Result importRows(@Valid @RequestBody RowImport.Request<CreateSupplierRequest> request) { return rowImport.run(request, service::createSupplier); }

        @PutMapping("/{code}")
        @RequirePermission("fin.ap.edit")
        public SupplierDto update(@PathVariable String code, @Valid @RequestBody UpdateSupplierRequest request) { return service.updateSupplier(code, request); }

        @PostMapping("/{code}/activate")
        @RequirePermission("fin.ap.edit")
        public SupplierDto activate(@PathVariable String code) { return service.activateSupplier(code); }

        @PostMapping("/{code}/deactivate")
        @RequirePermission("fin.ap.edit")
        public SupplierDto deactivate(@PathVariable String code) { return service.deactivateSupplier(code); }
    }

    @RestController
    @RequestMapping("/api/v1/ledger/ap/bills")
    public static class Bills {

        private final PayablesService service;

        public Bills(PayablesService service) { this.service = service; }

        @GetMapping
        @RequirePermission("fin.ap.view")
        public List<BillDto> list(@RequestParam(required = false) String supplier, @RequestParam(defaultValue = "false") boolean openOnly) { return service.listBills(supplier, openOnly); }

        @GetMapping("/{id}")
        @RequirePermission("fin.ap.view")
        public BillDto get(@PathVariable UUID id) { return service.getBill(id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("fin.ap.edit")
        public BillDto create(@Valid @RequestBody CreateBillRequest request) { return service.createBill(request); }

        @PutMapping("/{id}")
        @RequirePermission("fin.ap.edit")
        public BillDto correct(@PathVariable UUID id, @Valid @RequestBody CreateBillRequest request) { return service.correctBill(id, request); }

        @PostMapping("/{id}/approve")
        @RequirePermission("fin.ap.approve")
        public BillDto approve(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest decision) { return service.approveBill(id, decision); }

        @PostMapping("/{id}/reject")
        @RequirePermission("fin.ap.approve")
        public BillDto reject(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest decision) { return service.rejectBill(id, decision); }
    }

    @RestController
    @RequestMapping("/api/v1/ledger/ap/payments")
    public static class Payments {

        private final PayablesService service;

        public Payments(PayablesService service) { this.service = service; }

        @GetMapping
        @RequirePermission("fin.ap.view")
        public List<PaymentDto> list(@RequestParam(required = false) String supplier) { return service.listPayments(supplier); }

        @GetMapping("/{id}")
        @RequirePermission("fin.ap.view")
        public PaymentDto get(@PathVariable UUID id) { return service.getPayment(id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("fin.ap.edit")
        public PaymentDto create(@Valid @RequestBody CreatePaymentRequest request) { return service.createPayment(request); }

        @PutMapping("/{id}")
        @RequirePermission("fin.ap.edit")
        public PaymentDto correct(@PathVariable UUID id, @Valid @RequestBody CreatePaymentRequest request) { return service.correctPayment(id, request); }

        @PostMapping("/{id}/approve")
        @RequirePermission("fin.ap.approve")
        public PaymentDto approve(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest decision) { return service.approvePayment(id, decision); }

        @PostMapping("/{id}/reject")
        @RequirePermission("fin.ap.approve")
        public PaymentDto reject(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest decision) { return service.rejectPayment(id, decision); }
    }

    @RestController
    @RequestMapping("/api/v1/ledger/ap")
    public static class Aging {

        private final PayablesService service;

        public Aging(PayablesService service) { this.service = service; }

        @GetMapping("/aging")
        @RequirePermission("fin.ap.view")
        public List<ApAgingRowDto> aging(@RequestParam(required = false) LocalDate asOf) { return service.aging(asOf); }
    }
}
