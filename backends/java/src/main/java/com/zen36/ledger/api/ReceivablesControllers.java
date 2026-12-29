package com.zen36.ledger.api;

import org.springframework.web.bind.annotation.PutMapping;
import com.zen36.infrastructure.api.RowImport;
import com.zen36.infrastructure.security.RequirePermission;
import com.zen36.ledger.application.LedgerDtos.ApprovalDecisionRequest;
import com.zen36.ledger.application.ReceivablesDtos.*;
import com.zen36.ledger.application.ReceivablesService;
import jakarta.validation.Valid;
import java.time.LocalDate;
import java.util.List;
import java.util.UUID;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.*;

/** Customers, invoices, receipts and aged receivables: same routes, status codes and permissions as in .NET. */
public final class ReceivablesControllers {

    private ReceivablesControllers() { }

    @RestController
    @RequestMapping("/api/v1/ledger/ar/customers")
    public static class Customers {

        private final ReceivablesService service;
        private final RowImport rowImport;

        public Customers(ReceivablesService service, RowImport rowImport) {
            this.service = service;
            this.rowImport = rowImport;
        }

        @GetMapping
        @RequirePermission("fin.ar.view")
        public List<CustomerDto> list() { return service.listCustomers(); }

        @GetMapping("/{code}")
        @RequirePermission("fin.ar.view")
        public CustomerDto get(@PathVariable String code) { return service.getCustomer(code); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("fin.ar.edit")
        public CustomerDto create(@Valid @RequestBody CreateCustomerRequest request) { return service.createCustomer(request); }

        @PostMapping("/import")
        @RequirePermission("fin.ar.edit")
        public RowImport.Result importRows(@Valid @RequestBody RowImport.Request<CreateCustomerRequest> request) { return rowImport.run(request, service::createCustomer); }

        @PutMapping("/{code}")
        @RequirePermission("fin.ar.edit")
        public CustomerDto update(@PathVariable String code, @Valid @RequestBody UpdateCustomerRequest request) { return service.updateCustomer(code, request); }

        @PostMapping("/{code}/activate")
        @RequirePermission("fin.ar.edit")
        public CustomerDto activate(@PathVariable String code) { return service.activateCustomer(code); }

        @PostMapping("/{code}/deactivate")
        @RequirePermission("fin.ar.edit")
        public CustomerDto deactivate(@PathVariable String code) { return service.deactivateCustomer(code); }
    }

    @RestController
    @RequestMapping("/api/v1/ledger/ar/invoices")
    public static class Invoices {

        private final ReceivablesService service;

        public Invoices(ReceivablesService service) { this.service = service; }

        @GetMapping
        @RequirePermission("fin.ar.view")
        public List<InvoiceDto> list(@RequestParam(required = false) String customer, @RequestParam(defaultValue = "false") boolean openOnly) { return service.listInvoices(customer, openOnly); }

        @GetMapping("/{id}")
        @RequirePermission("fin.ar.view")
        public InvoiceDto get(@PathVariable UUID id) { return service.getInvoice(id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("fin.ar.edit")
        public InvoiceDto create(@Valid @RequestBody CreateInvoiceRequest request) { return service.createInvoice(request); }

        @PutMapping("/{id}")
        @RequirePermission("fin.ar.edit")
        public InvoiceDto correct(@PathVariable UUID id, @Valid @RequestBody CreateInvoiceRequest request) { return service.correctInvoice(id, request); }

        @PostMapping("/{id}/approve")
        @RequirePermission("fin.ar.approve")
        public InvoiceDto approve(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest decision) { return service.approveInvoice(id, decision); }

        @PostMapping("/{id}/reject")
        @RequirePermission("fin.ar.approve")
        public InvoiceDto reject(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest decision) { return service.rejectInvoice(id, decision); }
    }

    @RestController
    @RequestMapping("/api/v1/ledger/ar/receipts")
    public static class Receipts {

        private final ReceivablesService service;

        public Receipts(ReceivablesService service) { this.service = service; }

        @GetMapping
        @RequirePermission("fin.ar.view")
        public List<ReceiptDto> list(@RequestParam(required = false) String customer) { return service.listReceipts(customer); }

        @GetMapping("/{id}")
        @RequirePermission("fin.ar.view")
        public ReceiptDto get(@PathVariable UUID id) { return service.getReceipt(id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("fin.ar.edit")
        public ReceiptDto create(@Valid @RequestBody CreateReceiptRequest request) { return service.createReceipt(request); }

        @PutMapping("/{id}")
        @RequirePermission("fin.ar.edit")
        public ReceiptDto correct(@PathVariable UUID id, @Valid @RequestBody CreateReceiptRequest request) { return service.correctReceipt(id, request); }

        @PostMapping("/{id}/approve")
        @RequirePermission("fin.ar.approve")
        public ReceiptDto approve(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest decision) { return service.approveReceipt(id, decision); }

        @PostMapping("/{id}/reject")
        @RequirePermission("fin.ar.approve")
        public ReceiptDto reject(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest decision) { return service.rejectReceipt(id, decision); }
    }

    @RestController
    @RequestMapping("/api/v1/ledger/ar")
    public static class Aging {

        private final ReceivablesService service;

        public Aging(ReceivablesService service) { this.service = service; }

        @GetMapping("/aging")
        @RequirePermission("fin.ar.view")
        public List<AgingRowDto> aging(@RequestParam(required = false) LocalDate asOf) { return service.aging(asOf); }
    }
}
