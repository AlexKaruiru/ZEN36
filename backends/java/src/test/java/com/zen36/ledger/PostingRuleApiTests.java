package com.zen36.ledger;

import static org.junit.jupiter.api.Assertions.assertEquals;

import com.zen36.ApiTest;
import com.zen36.ledger.contracts.PostingService;
import com.zen36.ledger.contracts.PostingService.PostJournalCommand;
import com.zen36.ledger.contracts.PostingService.PostingLine;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.List;
import org.junit.jupiter.api.Test;

/** Posting rules, tax codes, currencies and rates: the .NET PostingRuleApiTests plus maker-checker details and idempotent posting. */
class PostingRuleApiTests extends ApiTest {

    private static final String RULES = "ledger/posting-rules";

    private static String rule(String code) {
        return "{'code':'" + code + "','description':'Sales invoice','lines':[{'side':'Debit','accountCode':'1910','amountKey':'gross'},"
            + "{'side':'Credit','accountCode':'4910','amountKey':'net'},{'side':'Credit','accountCode':'2910','amountKey':'tax'}]}";
    }

    private Reply postByRule(String amounts) throws Exception {
        return send("maker", "POST", "ledger/journals/by-rule",
            "{'ruleCode':'it.sales.invoice','entryDate':'2031-03-10','reference':'INV-1','description':'Invoice INV-1','amounts':" + amounts + "}");
    }

    @Test
    void rules_post_only_when_approved_and_edits_need_approval_again() throws Exception {
        accounts("1910 Asset", "4910 Income", "2910 Liability");
        assertEquals("Pending", expect(201, "maker", "POST", RULES, rule("it.sales.invoice")).text("status"));
        var good = "{'gross':116,'net':100,'tax':16}";
        assertEquals("ledger.rule_not_approved", postByRule(good).code());
        refused(422, "audit.maker_cannot_check", "MAKER", "POST", RULES + "/it.sales.invoice/approve", null);
        assertEquals("Approved", expect(200, "checker", "POST", RULES + "/it.sales.invoice/approve", "{'remarks':'ok'}").text("status"));
        refused(409, "audit.wrong_status", "checker", "POST", RULES + "/it.sales.invoice/approve", null);

        var posted = postByRule(good);
        assertEquals(201, posted.status(), String.valueOf(posted.body()));
        assertEquals(List.of("1910 116 0", "2910 0 16", "4910 0 100"), journalLines(posted.text("id")));
        assertEquals("ledger.rule_amount_missing", postByRule("{'gross':116,'net':100}").code());
        assertEquals("ledger.rule_amount_unknown", postByRule("{'gross':116,'net':100,'tax':16,'tip':1}").code());
        assertEquals("ledger.journal_unbalanced", postByRule("{'gross':116,'net':100,'tax':15}").code());

        // Fewer lines than before, line 1 changed: old rows must go before the new ones (unique rule + line number).
        var edited = expect(200, "maker", "PUT", RULES + "/it.sales.invoice", "{'description':'Cash sale','lines':[{'side':'Debit','accountCode':'2910','amountKey':'amount'},"
            + "{'side':'Credit','accountCode':'4910','amountKey':'amount'}]}");
        assertEquals("Pending", edited.text("status"));
        assertEquals(2, expect(200, "maker", "GET", RULES + "/it.sales.invoice", null).body().get("lines").size());

        // Someone else edits the pending rule's lines only: that person is now the maker and cannot approve.
        expect(200, "checker", "PUT", RULES + "/it.sales.invoice", "{'description':'Cash sale','lines':[{'side':'Debit','accountCode':'1910','amountKey':'amount'},"
            + "{'side':'Credit','accountCode':'4910','amountKey':'amount'}]}");
        refused(422, "audit.maker_cannot_check", "checker", "POST", RULES + "/it.sales.invoice/approve", null);
        assertEquals("Returned", expect(200, "maker", "POST", RULES + "/it.sales.invoice/return", "{'remarks':'why?'}").text("status"));

        refused(422, "ledger.account_not_found", "maker", "POST", RULES, rule("it.bad").replace("1910", "NOPE"));
        refused(409, "ledger.rule_code_taken", "maker", "POST", RULES, rule("IT.SALES.INVOICE"));
        refused(400, "ledger.rule_needs_both_sides", "maker", "POST", RULES, rule("it.one").replace("Credit", "Debit"));
        refused(400, "request.invalid", "maker", "POST", RULES, rule("it.x").replace("'gross'", "''"));
    }

    @Test
    void currencies_rates_tax_codes_and_repeat_posts() throws Exception {
        accounts("1100 Asset", "2200 Liability", "1300 Asset");
        refused(422, "ledger.base_currency_missing", "maker", "POST", "ledger/exchange-rates", "{'currencyCode':'USD','rateDate':'2026-12-01','rate':129.5}");
        expect(201, "maker", "POST", "ledger/currencies", "{'code':'kes','name':'Kenya shilling','decimalPlaces':2,'isBase':true}");
        refused(409, "ledger.base_currency_exists", "maker", "POST", "ledger/currencies", "{'code':'UGX','name':'Uganda shilling','decimalPlaces':0,'isBase':true}");
        expect(201, "maker", "POST", "ledger/currencies", "{'code':'USD','name':'US dollar','decimalPlaces':2}");
        refused(422, "ledger.base_currency_locked", "maker", "POST", "ledger/currencies/KES/deactivate", null);
        refused(422, "ledger.rate_for_base", "maker", "POST", "ledger/exchange-rates", "{'currencyCode':'KES','rateDate':'2026-12-01','rate':1}");

        var rate = expect(201, "maker", "POST", "ledger/exchange-rates", "{'currencyCode':'usd','rateDate':'2026-12-01','rate':129.5}").text("id");
        refused(409, "ledger.rate_exists", "maker", "POST", "ledger/exchange-rates", "{'currencyCode':'USD','rateDate':'2026-12-01','rate':130}");
        var convert = "{'currencyCode':'USD','amount':10.01,'date':'2026-12-15'}";
        refused(422, "ledger.rate_missing", "maker", "POST", "ledger/exchange-rates/convert", convert);
        expect(200, "checker", "POST", "ledger/exchange-rates/" + rate + "/approve", null);
        var converted = expect(200, "maker", "POST", "ledger/exchange-rates/convert", convert);
        assertEquals(d("1296.30"), converted.number("baseAmount")); // 1296.295 rounds half up
        assertEquals("2026-12-01", converted.text("rateDate"));
        assertEquals("Pending", expect(200, "maker", "PUT", "ledger/exchange-rates/" + rate, "{'rate':130}").text("status"));
        assertEquals(1, expect(200, "maker", "GET", "ledger/exchange-rates?currency=usd&from=2026-12-01&to=2026-12-31", null).body().size());

        expect(201, "maker", "POST", "ledger/tax-codes", "{'code':'V16','name':'VAT','rate':16,'outputAccountCode':'2200','inputAccountCode':'1300'}");
        refused(422, "ledger.tax_account_wrong_type", "maker", "POST", "ledger/tax-codes", "{'code':'BAD','name':'VAT','rate':16,'outputAccountCode':'1100','inputAccountCode':'1300'}");
        refused(422, "ledger.tax_code_not_approved", "maker", "POST", "ledger/tax-codes/V16/calculate", "{'amount':116,'inclusive':true}");
        expect(200, "checker", "POST", "ledger/tax-codes/v16/approve", null);
        var tax = expect(200, "maker", "POST", "ledger/tax-codes/V16/calculate", "{'amount':116,'inclusive':true}");
        assertEquals(List.of(d("100"), d("16")), List.of(tax.number("net"), tax.number("tax")));
        assertEquals("Pending", expect(200, "maker", "PUT", "ledger/tax-codes/V16", "{'name':'VAT 16%'}").text("status"));
        expect(200, "maker", "POST", "ledger/tax-codes/V16/deactivate", null);

        // The contract other modules use: the same key posts once.
        var posting = context.getBean(PostingService.class);
        var command = new PostJournalCommand(LocalDate.of(2026, 12, 1), "R", "Repeat", List.of(new PostingLine("1100", BigDecimal.TEN, BigDecimal.ZERO, null),
            new PostingLine("2200", BigDecimal.ZERO, BigDecimal.TEN, null)), "hr", "hr:run:1");
        com.zen36.infrastructure.security.CurrentUser.runAs("system:test", () -> {
            assertEquals(posting.post(command), posting.post(command));
            return null;
        });
        assertEquals("1", scalar("SELECT count(*) FROM ledger.journal_entries WHERE idempotency_key = 'hr:run:1'"));
    }
}
