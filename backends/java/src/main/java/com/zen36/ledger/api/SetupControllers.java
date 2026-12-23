package com.zen36.ledger.api;

import com.zen36.infrastructure.security.RequirePermission;
import com.zen36.ledger.application.LedgerDtos.*;
import com.zen36.ledger.application.SetupServices;
import jakarta.validation.Valid;
import java.time.LocalDate;
import java.util.List;
import java.util.UUID;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.*;

/** Currencies, exchange rates, tax codes and posting rules: same routes, status codes and permissions as in .NET. */
public final class SetupControllers {

    private SetupControllers() { }

    @RestController
    @RequestMapping("/api/v1/ledger/currencies")
    public static class Currencies {

        private final SetupServices.Currencies currencies;

        public Currencies(SetupServices.Currencies currencies) { this.currencies = currencies; }

        @GetMapping
        @RequirePermission("fin.accounts.view")
        public List<CurrencyDto> list() { return currencies.list(); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("fin.setup.edit")
        public CurrencyDto create(@Valid @RequestBody CreateCurrencyRequest request) { return currencies.create(request); }

        @PostMapping("/{code}/activate")
        @RequirePermission("fin.setup.edit")
        public CurrencyDto activate(@PathVariable String code) { return currencies.activate(code); }

        @PostMapping("/{code}/deactivate")
        @RequirePermission("fin.setup.edit")
        public CurrencyDto deactivate(@PathVariable String code) { return currencies.deactivate(code); }
    }

    @RestController
    @RequestMapping("/api/v1/ledger/exchange-rates")
    public static class Rates {

        private final SetupServices.Rates rates;

        public Rates(SetupServices.Rates rates) { this.rates = rates; }

        @GetMapping
        @RequirePermission("fin.accounts.view")
        public List<ExchangeRateDto> list(@RequestParam(required = false) String currency, @RequestParam(required = false) LocalDate from, @RequestParam(required = false) LocalDate to) { return rates.list(currency, from, to); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("fin.setup.edit")
        public ExchangeRateDto create(@Valid @RequestBody CreateExchangeRateRequest request) { return rates.create(request); }

        @PutMapping("/{id}")
        @RequirePermission("fin.setup.edit")
        public ExchangeRateDto correct(@PathVariable UUID id, @Valid @RequestBody CorrectExchangeRateRequest request) { return rates.correct(id, request.rate()); }

        @PostMapping("/{id}/approve")
        @RequirePermission("fin.setup.approve")
        public ExchangeRateDto approve(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest decision) { return rates.approve(id, decision); }

        @PostMapping("/{id}/reject")
        @RequirePermission("fin.setup.approve")
        public ExchangeRateDto reject(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest decision) { return rates.reject(id, decision); }

        @PostMapping("/{id}/return")
        @RequirePermission("fin.setup.approve")
        public ExchangeRateDto sendBack(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest decision) { return rates.sendBack(id, decision); }

        @PostMapping("/convert")
        @RequirePermission("fin.accounts.view")
        public ConversionDto convert(@Valid @RequestBody ConvertRequest request) { return rates.convert(request); }
    }

    @RestController
    @RequestMapping("/api/v1/ledger/tax-codes")
    public static class TaxCodes {

        private final SetupServices.TaxCodes taxCodes;

        public TaxCodes(SetupServices.TaxCodes taxCodes) { this.taxCodes = taxCodes; }

        @GetMapping
        @RequirePermission("fin.accounts.view")
        public List<TaxCodeDto> list() { return taxCodes.list(); }

        @GetMapping("/{code}")
        @RequirePermission("fin.accounts.view")
        public TaxCodeDto get(@PathVariable String code) { return taxCodes.get(code); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("fin.setup.edit")
        public TaxCodeDto create(@Valid @RequestBody CreateTaxCodeRequest request) { return taxCodes.create(request); }

        @PutMapping("/{code}")
        @RequirePermission("fin.setup.edit")
        public TaxCodeDto update(@PathVariable String code, @Valid @RequestBody UpdateTaxCodeRequest request) { return taxCodes.rename(code, request.name()); }

        @PostMapping("/{code}/approve")
        @RequirePermission("fin.setup.approve")
        public TaxCodeDto approve(@PathVariable String code, @RequestBody(required = false) ApprovalDecisionRequest decision) { return taxCodes.approve(code, decision); }

        @PostMapping("/{code}/reject")
        @RequirePermission("fin.setup.approve")
        public TaxCodeDto reject(@PathVariable String code, @RequestBody(required = false) ApprovalDecisionRequest decision) { return taxCodes.reject(code, decision); }

        @PostMapping("/{code}/return")
        @RequirePermission("fin.setup.approve")
        public TaxCodeDto sendBack(@PathVariable String code, @RequestBody(required = false) ApprovalDecisionRequest decision) { return taxCodes.sendBack(code, decision); }

        @PostMapping("/{code}/activate")
        @RequirePermission("fin.setup.edit")
        public TaxCodeDto activate(@PathVariable String code) { return taxCodes.activate(code); }

        @PostMapping("/{code}/deactivate")
        @RequirePermission("fin.setup.edit")
        public TaxCodeDto deactivate(@PathVariable String code) { return taxCodes.deactivate(code); }

        @PostMapping("/{code}/calculate")
        @RequirePermission("fin.accounts.view")
        public TaxCalculationDto calculate(@PathVariable String code, @Valid @RequestBody CalculateTaxRequest request) { return taxCodes.calculate(code, request); }
    }

    @RestController
    @RequestMapping("/api/v1/ledger/posting-rules")
    public static class PostingRules {

        private final SetupServices.PostingRules rules;

        public PostingRules(SetupServices.PostingRules rules) { this.rules = rules; }

        @GetMapping
        @RequirePermission("fin.accounts.view")
        public List<PostingRuleDto> list() { return rules.list(); }

        @GetMapping("/{code}")
        @RequirePermission("fin.accounts.view")
        public PostingRuleDto get(@PathVariable String code) { return rules.get(code); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("fin.setup.edit")
        public PostingRuleDto create(@Valid @RequestBody CreatePostingRuleRequest request) { return rules.create(request); }

        @PutMapping("/{code}")
        @RequirePermission("fin.setup.edit")
        public PostingRuleDto update(@PathVariable String code, @Valid @RequestBody UpdatePostingRuleRequest request) { return rules.update(code, request); }

        @PostMapping("/{code}/approve")
        @RequirePermission("fin.setup.approve")
        public PostingRuleDto approve(@PathVariable String code, @RequestBody(required = false) ApprovalDecisionRequest decision) { return rules.approve(code, decision); }

        @PostMapping("/{code}/reject")
        @RequirePermission("fin.setup.approve")
        public PostingRuleDto reject(@PathVariable String code, @RequestBody(required = false) ApprovalDecisionRequest decision) { return rules.reject(code, decision); }

        @PostMapping("/{code}/return")
        @RequirePermission("fin.setup.approve")
        public PostingRuleDto sendBack(@PathVariable String code, @RequestBody(required = false) ApprovalDecisionRequest decision) { return rules.sendBack(code, decision); }
    }
}
