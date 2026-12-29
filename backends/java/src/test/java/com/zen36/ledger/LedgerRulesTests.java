package com.zen36.ledger;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertThrows;

import com.zen36.ledger.domain.*;
import com.zen36.ledger.domain.BankStatementLine.BookLine;
import com.zen36.sharedkernel.Error;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.List;
import java.util.UUID;
import org.junit.jupiter.api.Test;

/** Money rules without a database: rounding and matching cases from the .NET unit tests. */
class LedgerRulesTests {

    private static final LocalDate DAY = LocalDate.of(2026, 12, 10);

    private static BigDecimal n(String v) { return new BigDecimal(v); }

    @Test
    void budget_spread_gives_the_rest_to_the_last_month() {
        assertEquals(List.of(n("33.33"), n("33.33"), n("33.34")), Budget.spread(n("100"), 3, 2));
        assertEquals(List.of(n("3"), n("3"), n("4")), Budget.spread(n("10"), 3, 0));
    }

    @Test
    void tax_always_adds_up_to_gross() {
        var tax = TaxCode.create("V16", "VAT", n("16"), "2200", "1300");
        assertEquals("ledger.tax_code_not_approved", assertThrows(Error.DomainException.class, () -> tax.calculate(n("1"), false, 2)).error().code());
        tax.autoApprove("t", "t");
        var inclusive = tax.calculate(n("99.99"), true, 2);
        assertEquals(List.of(n("86.20"), n("13.79"), n("99.99")), List.of(inclusive.net(), inclusive.tax(), inclusive.gross()));
        assertEquals(n("0.01"), tax.calculate(n("0.04"), false, 2).tax()); // 0.0064
        assertEquals(0, tax.calculate(n("3"), false, 0).tax().signum()); // 0.48 rounds to 0 in a currency without cents
        assertThrows(Error.DomainException.class, () -> tax.calculate(n("1.001"), false, 2));
    }

    @Test
    void auto_match_never_guesses_between_two() {
        var bank = BankAccount.create("B", "Bank", null, null, "KES", "1010");
        var one = BankStatementLine.create(bank, DAY, "one", null, n("100"), 2);
        var twinA = BankStatementLine.create(bank, DAY, "twin", null, n("50"), 2);
        var twinB = BankStatementLine.create(bank, DAY, "twin", null, n("50"), 2);
        var late = BankStatementLine.create(bank, DAY.plusDays(4), "late", null, n("70"), 2);
        var books = List.of(book("100.0000", DAY.minusDays(3)), book("50", DAY), book("70", DAY));
        assertEquals(1, BankStatementLine.autoMatch(List.of(one, twinA, twinB, late), books));
        assertEquals(books.getFirst().journalLineId(), one.getMatchedJournalLineId());
    }

    private static BookLine book(String amount, LocalDate date) { return new BookLine(UUID.randomUUID(), 1, date, "x", n(amount), false); }
}
