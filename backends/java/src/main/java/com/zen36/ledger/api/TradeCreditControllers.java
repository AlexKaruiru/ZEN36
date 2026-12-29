package com.zen36.ledger.api;

import com.zen36.infrastructure.security.RequirePermission;
import com.zen36.ledger.application.LedgerDtos.ApprovalDecisionRequest;
import com.zen36.ledger.application.TradeCreditDtos.*;
import com.zen36.ledger.application.TradeCreditService;
import com.zen36.ledger.domain.TradeSide;
import jakarta.validation.Valid;
import java.util.List;
import java.util.UUID;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.PutMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.ResponseStatus;
import org.springframework.web.bind.annotation.RestController;

/** Credit and debit notes, refunds and leftover credit: same routes, status codes and permissions as ArCreditControllers and ApCreditControllers in .NET. */
public final class TradeCreditControllers {

    private TradeCreditControllers() { }

    @RestController
    @RequestMapping("/api/v1/ledger/ar/credit-notes")
    public static class ArCreditNotes {

        private final TradeCreditService service;

        public ArCreditNotes(TradeCreditService service) { this.service = service; }

        @GetMapping
        @RequirePermission("fin.ar.view")
        public List<TradeNoteDto> list(@RequestParam(required = false) String customer, @RequestParam(required = false) UUID documentId) { return service.listNotes(TradeSide.Receivable, customer, documentId); }

        @GetMapping("/{id}")
        @RequirePermission("fin.ar.view")
        public TradeNoteDto get(@PathVariable UUID id) { return service.getNote(TradeSide.Receivable, id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("fin.ar.edit")
        public TradeNoteDto create(@Valid @RequestBody SaveTradeNoteRequest request) { return service.createNote(TradeSide.Receivable, request); }

        @PutMapping("/{id}")
        @RequirePermission("fin.ar.edit")
        public TradeNoteDto correct(@PathVariable UUID id, @Valid @RequestBody SaveTradeNoteRequest request) { return service.correctNote(TradeSide.Receivable, id, request); }

        @PostMapping("/{id}/approve")
        @RequirePermission("fin.ar.approve")
        public TradeNoteDto approve(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest decision) { return service.approveNote(TradeSide.Receivable, id, decision); }

        @PostMapping("/{id}/reject")
        @RequirePermission("fin.ar.approve")
        public TradeNoteDto reject(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest decision) { return service.rejectNote(TradeSide.Receivable, id, decision); }
    }

    @RestController
    @RequestMapping("/api/v1/ledger/ar/refunds")
    public static class ArRefunds {

        private final TradeCreditService service;

        public ArRefunds(TradeCreditService service) { this.service = service; }

        @GetMapping
        @RequirePermission("fin.ar.view")
        public List<RefundDto> list(@RequestParam(required = false) String customer) { return service.listRefunds(TradeSide.Receivable, customer); }

        @GetMapping("/{id}")
        @RequirePermission("fin.ar.view")
        public RefundDto get(@PathVariable UUID id) { return service.getRefund(TradeSide.Receivable, id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("fin.ar.edit")
        public RefundDto create(@Valid @RequestBody SaveRefundRequest request) { return service.createRefund(TradeSide.Receivable, request); }

        @PutMapping("/{id}")
        @RequirePermission("fin.ar.edit")
        public RefundDto correct(@PathVariable UUID id, @Valid @RequestBody SaveRefundRequest request) { return service.correctRefund(TradeSide.Receivable, id, request); }

        @PostMapping("/{id}/approve")
        @RequirePermission("fin.ar.approve")
        public RefundDto approve(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest decision) { return service.approveRefund(TradeSide.Receivable, id, decision); }

        @PostMapping("/{id}/reject")
        @RequirePermission("fin.ar.approve")
        public RefundDto reject(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest decision) { return service.rejectRefund(TradeSide.Receivable, id, decision); }
    }

    @RestController
    @RequestMapping("/api/v1/ledger/ar/credits")
    public static class ArCredits {

        private final TradeCreditService service;

        public ArCredits(TradeCreditService service) { this.service = service; }

        @GetMapping
        @RequirePermission("fin.ar.view")
        public List<OpenCreditDto> list(@RequestParam(required = false) String customer) { return service.listOpen(TradeSide.Receivable, customer); }

        @GetMapping("/uses")
        @RequirePermission("fin.ar.view")
        public List<CreditUseDto> uses(@RequestParam(required = false) String customer, @RequestParam(required = false) UUID recordId) { return service.listUses(TradeSide.Receivable, customer, recordId); }

        @PostMapping("/use")
        @RequirePermission("fin.ar.edit")
        public OpenCreditDto use(@Valid @RequestBody UseCreditRequest request) { return service.use(TradeSide.Receivable, request); }
    }

    @RestController
    @RequestMapping("/api/v1/ledger/ap/debit-notes")
    public static class ApDebitNotes {

        private final TradeCreditService service;

        public ApDebitNotes(TradeCreditService service) { this.service = service; }

        @GetMapping
        @RequirePermission("fin.ap.view")
        public List<TradeNoteDto> list(@RequestParam(required = false) String supplier, @RequestParam(required = false) UUID documentId) { return service.listNotes(TradeSide.Payable, supplier, documentId); }

        @GetMapping("/{id}")
        @RequirePermission("fin.ap.view")
        public TradeNoteDto get(@PathVariable UUID id) { return service.getNote(TradeSide.Payable, id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("fin.ap.edit")
        public TradeNoteDto create(@Valid @RequestBody SaveTradeNoteRequest request) { return service.createNote(TradeSide.Payable, request); }

        @PutMapping("/{id}")
        @RequirePermission("fin.ap.edit")
        public TradeNoteDto correct(@PathVariable UUID id, @Valid @RequestBody SaveTradeNoteRequest request) { return service.correctNote(TradeSide.Payable, id, request); }

        @PostMapping("/{id}/approve")
        @RequirePermission("fin.ap.approve")
        public TradeNoteDto approve(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest decision) { return service.approveNote(TradeSide.Payable, id, decision); }

        @PostMapping("/{id}/reject")
        @RequirePermission("fin.ap.approve")
        public TradeNoteDto reject(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest decision) { return service.rejectNote(TradeSide.Payable, id, decision); }
    }

    @RestController
    @RequestMapping("/api/v1/ledger/ap/refunds")
    public static class ApRefunds {

        private final TradeCreditService service;

        public ApRefunds(TradeCreditService service) { this.service = service; }

        @GetMapping
        @RequirePermission("fin.ap.view")
        public List<RefundDto> list(@RequestParam(required = false) String supplier) { return service.listRefunds(TradeSide.Payable, supplier); }

        @GetMapping("/{id}")
        @RequirePermission("fin.ap.view")
        public RefundDto get(@PathVariable UUID id) { return service.getRefund(TradeSide.Payable, id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("fin.ap.edit")
        public RefundDto create(@Valid @RequestBody SaveRefundRequest request) { return service.createRefund(TradeSide.Payable, request); }

        @PutMapping("/{id}")
        @RequirePermission("fin.ap.edit")
        public RefundDto correct(@PathVariable UUID id, @Valid @RequestBody SaveRefundRequest request) { return service.correctRefund(TradeSide.Payable, id, request); }

        @PostMapping("/{id}/approve")
        @RequirePermission("fin.ap.approve")
        public RefundDto approve(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest decision) { return service.approveRefund(TradeSide.Payable, id, decision); }

        @PostMapping("/{id}/reject")
        @RequirePermission("fin.ap.approve")
        public RefundDto reject(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest decision) { return service.rejectRefund(TradeSide.Payable, id, decision); }
    }

    @RestController
    @RequestMapping("/api/v1/ledger/ap/credits")
    public static class ApCredits {

        private final TradeCreditService service;

        public ApCredits(TradeCreditService service) { this.service = service; }

        @GetMapping
        @RequirePermission("fin.ap.view")
        public List<OpenCreditDto> list(@RequestParam(required = false) String supplier) { return service.listOpen(TradeSide.Payable, supplier); }

        @GetMapping("/uses")
        @RequirePermission("fin.ap.view")
        public List<CreditUseDto> uses(@RequestParam(required = false) String supplier, @RequestParam(required = false) UUID recordId) { return service.listUses(TradeSide.Payable, supplier, recordId); }

        @PostMapping("/use")
        @RequirePermission("fin.ap.edit")
        public OpenCreditDto use(@Valid @RequestBody UseCreditRequest request) { return service.use(TradeSide.Payable, request); }
    }
}
