package com.zen36.pos;

import static org.junit.jupiter.api.Assertions.assertEquals;

import com.zen36.ApiTest;
import java.util.List;
import org.junit.jupiter.api.Test;
import org.springframework.test.context.TestPropertySource;

/** The .NET story of cash to the safe, change from it and milk for the tea. */
@TestPropertySource(properties = "zen36.licensing.enabled-modules=fin,inv,pos")
class CashMovementApiTests extends ApiTest {

    private static String reason(String code, String direction, String account, String limit) {
        return "{'code':'%s','name':'Reason %s','direction':'%s','accountCode':'%s','limit':%s}".formatted(code, code, direction, account, limit);
    }

    private static String cash(String reference, String reason, String amount) {
        return "{'clientReference':'%s','reasonCode':'%s','amount':%s,'note':'Slip 7'}".formatted(reference, reason, amount);
    }

    @Test
    void cashMovedChangesWhatTheDrawerShouldHoldAndIsBookedWithTheShift() throws Exception {
        for (var a : List.of("1010 Asset", "1015 Asset", "5300 Expense")) {
            var p = a.split(" ");
            created("ledger/accounts", "{'code':'%s','name':'Account %s','type':'%s'}".formatted(p[0], p[0], p[1]));
        }
        created("ledger/currencies", "{'code':'KES','name':'Kenya shilling','decimalPlaces':2,'isBase':true}");
        created("inv/warehouses", "{'code':'SHOP','name':'Shop'}");
        created("pos/tills", "{'code':'T1','name':'Front','warehouseCode':'SHOP','cashAccountCode':'1010'}");

        refused(422, "pos.cash_reason_account_invalid", "maker", "POST", "pos/cash-reasons", reason("X", "Out", "1010", "null")); // the drawer itself
        refused(422, "pos.cash_reason_account_invalid", "maker", "POST", "pos/cash-reasons", reason("X", "Out", "9999", "null"));
        refused(400, "pos.amount_invalid", "maker", "POST", "pos/cash-reasons", reason("X", "Out", "1015", "0"));
        created("pos/cash-reasons", reason("safe", "Out", "1015", "null"));
        created("pos/cash-reasons", reason("CHANGE", "In", "1015", "null"));
        created("pos/cash-reasons", reason("TEA", "Out", "5300", "500"));
        refused(409, "pos.cash_reason_exists", "maker", "POST", "pos/cash-reasons", reason("SAFE", "Out", "1015", "null"));

        var shift = "pos/shifts/" + created("pos/shifts", "{'tillCode':'T1','cashier':'maker','openingFloat':1000}").text("id");
        var moves = shift + "/cash-movements";
        refused(422, "pos.cash_over_limit", "maker", "POST", moves, cash("a", "TEA", "500.01"));
        refused(400, "pos.amount_invalid", "maker", "POST", moves, cash("a", "TEA", "0"));
        refused(404, "pos.cash_reason_not_found", "maker", "POST", moves, cash("a", "GHOST", "5"));
        var tea = expect(200, "maker", "POST", moves, cash("a", "tea", "120"));
        assertEquals("Reason TEA Out Slip 7 maker", String.join(" ", tea.text("reason"), tea.text("direction"), tea.text("note"), tea.text("by")));
        expect(200, "maker", "POST", moves, cash("a", "TEA", "120")); // the answer got lost: not taken out twice
        expect(200, "maker", "POST", moves, cash("b", "SAFE", "700"));
        expect(200, "maker", "POST", moves, cash("c", "CHANGE", "300"));
        var wrong = moves + "/" + expect(200, "maker", "POST", moves, cash("d", "SAFE", "900")).text("id") + "/void";
        refused(400, "pos.text_invalid", "maker", "POST", wrong, "{'reason':' '}");
        assertEquals("Typed wrong", expect(200, "maker", "POST", wrong, "{'reason':'Typed wrong'}").text("voidReason"));
        refused(422, "pos.cash_movement_voided", "maker", "POST", wrong, "{'reason':'Again'}");
        expect(200, "maker", "POST", "pos/cash-reasons/SAFE/active", "{'isActive':false}");
        refused(404, "pos.cash_reason_not_found", "maker", "POST", moves, cash("e", "SAFE", "5"));
        assertEquals(4, get(moves).body().size());

        // 1000 + 300 - 820 = 480; counted 480, so nothing is over or short.
        expect(200, "maker", "POST", shift + "/close", "{'countedCash':480}");
        assertEquals("300 820 480 0 true", scalar("SELECT concat_ws(' ', trim_scale(cash_in), trim_scale(cash_out), trim_scale(expected_cash), trim_scale(variance), posted::text) FROM pos.shifts"));
        refused(422, "pos.shift_closed", "maker", "POST", moves, cash("f", "TEA", "5"));
        refused(422, "pos.shift_closed", "maker", "POST", moves + "/" + tea.text("id") + "/void", "{'reason':'Late'}");
        assertEquals("1010 -520, 1015 400, 5300 120", scalar(
            "SELECT string_agg(a.code || ' ' || trim_scale(l.debit - l.credit), ', ' ORDER BY a.code) FROM ledger.journal_lines l JOIN ledger.accounts a ON a.id = l.account_id"));
    }
}
