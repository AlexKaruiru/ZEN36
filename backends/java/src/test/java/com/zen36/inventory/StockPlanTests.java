package com.zen36.inventory;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertThrows;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.inventory.domain.*;
import com.zen36.inventory.domain.StockDocument.LineSpec;
import com.zen36.inventory.domain.StockPlan.ItemAccounts;
import com.zen36.inventory.domain.StockPlan.Place;
import com.zen36.sharedkernel.Error.DomainException;
import com.zen36.sharedkernel.Ids;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.List;
import java.util.Map;
import java.util.UUID;
import java.util.stream.IntStream;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.function.Executable;

/** Average costing without a database, the cases of InventoryTests in .NET with the same amounts. */
class StockPlanTests {

    private static final LocalDate DAY = LocalDate.of(2027, 3, 1);

    private final Warehouse main = Warehouse.create("main", "Main store");
    private final Warehouse shop = Warehouse.create("shop", "Shop");
    private final Item paper = Item.create("paper", "Paper", "ream", "1400", "5900", null);
    private final Map<Place, StockBalance> balances = new HashMap<>();
    private final List<StockMove> moves = new ArrayList<>();
    private List<String> journal;

    private static BigDecimal n(String value) { return value == null ? null : new BigDecimal(value); }

    private static String plain(BigDecimal value) { return value.stripTrailingZeros().toPlainString(); }

    private static void refused(String code, Executable work) { assertEquals(code, assertThrows(DomainException.class, work).error().code()); }

    private StockDocument document(StockDocumentKind kind, String quantity, String cost, String contra, int day, boolean sendsBack) {
        return StockDocument.create("N-1", kind, DAY.plusDays(day), main, kind == StockDocumentKind.Transfer ? shop : null, contra, null, null,
            List.of(new LineSpec(paper, n(quantity), n(cost), null)), sendsBack);
    }

    private StockDocument post(StockDocument document) {
        document.autoApprove("checker", "test");
        var plan = new StockPlan(document, Map.of(paper.getId(), new ItemAccounts(paper.getId(), "PAPER", "1400", "5900", false)), balances, 2, List.of());
        journal = plan.journalLines().stream().map(l -> l.account() + " " + plain(l.debit()) + " " + plain(l.credit())).toList();
        assertEquals(0, plan.journalLines().stream().map(l -> l.debit().subtract(l.credit())).reduce(BigDecimal.ZERO, BigDecimal::add).signum());
        plan.apply(journal.isEmpty() ? null : UUID.randomUUID(), saved -> {
            if (saved instanceof StockMove move) {
                moves.add(move);
            }
        });
        return document;
    }

    private StockDocument post(StockDocumentKind kind, String quantity, String cost, String contra, int day) { return post(document(kind, quantity, cost, contra, day, false)); }

    private String held(Warehouse warehouse) {
        var balance = balances.get(new Place(paper.getId(), warehouse.getId()));
        return balance == null ? "nothing" : plain(balance.getQuantity()) + " worth " + plain(balance.getValue());
    }

    @Test
    void receipts_average_the_cost_and_issues_take_it() {
        post(StockDocumentKind.Receipt, "10", "3", "2100", 0);
        post(StockDocumentKind.Receipt, "20", "4.5", "2100", 1);
        assertEquals("30 worth 120", held(main)); // average 4
        var issue = post(StockDocumentKind.Issue, "7", null, "6100", 2);
        assertEquals("28", plain(issue.getTotalValue()));
        assertEquals(List.of("6100 28 0", "1400 0 28"), journal);
        assertEquals("23 worth 92", held(main));
        assertEquals(3, moves.size());
        assertEquals("-7 -28 23 92", String.join(" ", plain(moves.getLast().getQuantity()), plain(moves.getLast().getValue()), plain(moves.getLast().getQuantityAfter()), plain(moves.getLast().getValueAfter())));
    }

    @Test
    void issuing_everything_takes_all_the_value() {
        post(StockDocumentKind.Receipt, "3", "3.3333", "2100", 0); // worth 10.00
        assertEquals("3.33", plain(post(StockDocumentKind.Issue, "1", null, "6100", 0).getTotalValue()));
        assertEquals("6.67", plain(post(StockDocumentKind.Issue, "2.0000", null, "6100", 0).getTotalValue()));
        assertEquals("0 worth 0", held(main));
    }

    @Test
    void short_stock_and_back_dating_are_refused_and_nothing_moves() {
        post(StockDocumentKind.Receipt, "5", "2", "2100", 5);
        refused("inv.insufficient_stock", () -> post(StockDocumentKind.Issue, "6", null, "6100", 5));
        refused("inv.back_dated", () -> post(StockDocumentKind.Issue, "1", null, "6100", 4));
        assertEquals("5 worth 10", held(main));
        assertEquals(1, moves.size());
    }

    @Test
    void a_transfer_moves_value_without_a_journal() {
        post(StockDocumentKind.Receipt, "10", "2.5", "2100", 0);
        var transfer = post(StockDocumentKind.Transfer, "4", null, null, 0);
        assertEquals(List.of(), journal);
        assertEquals("10", plain(transfer.getTotalValue()));
        assertEquals(List.of("6 worth 15", "4 worth 10"), List.of(held(main), held(shop)));
        // Out first, then in: the ids sort that way too.
        assertEquals(List.of("-4", "4"), moves.stream().skip(1).map(m -> plain(m.getQuantity())).toList());
    }

    @Test
    void counts_book_the_difference_to_the_adjustment_account() {
        post(StockDocumentKind.Receipt, "10", "2", "2100", 0);
        assertEquals("-2", plain(post(StockDocumentKind.Count, "8", null, null, 0).getLines().getFirst().getQuantityChange()));
        assertEquals(List.of("5900 4 0", "1400 0 4"), journal);
        post(StockDocumentKind.Count, "11", null, null, 0);
        assertEquals(List.of("1400 6 0", "5900 0 6"), journal);
        assertTrue(post(StockDocumentKind.Count, "11", null, null, 0).isPosted());
        assertEquals(List.of(), journal);
        assertEquals("11 worth 22", held(main));
        post(StockDocumentKind.Count, "0", null, null, 0);
        assertEquals("0 worth 0", held(main));
        refused("inv.count_cost_unknown", () -> post(StockDocumentKind.Count, "2", null, null, 0));
        assertEquals("10", plain(post(StockDocumentKind.Count, "2", "5", null, 0).getTotalValue()));
    }

    @Test
    void goods_sent_back_leave_at_average_cost_and_the_supplier_owes_what_they_charged() {
        post(StockDocumentKind.Receipt, "10", "2", "2100", 0);
        post(StockDocumentKind.Receipt, "10", "4", "2100", 0); // average 3
        post(document(StockDocumentKind.Issue, "5", "4", "2100", 0, true));
        assertEquals(List.of("2100 20 0", "1400 0 15", "5900 0 5"), journal);
    }

    @Test
    void what_a_document_needs() {
        refused("inv.unit_cost_required", () -> document(StockDocumentKind.Receipt, "1", null, "2100", 0, false));
        refused("inv.unit_cost_invalid", () -> document(StockDocumentKind.Receipt, "1", "0.0000001", "2100", 0, false));
        refused("inv.contra_account_required", () -> document(StockDocumentKind.Issue, "1", null, null, 0, false));
        refused("inv.contra_account_required", () -> document(StockDocumentKind.Count, "1", null, "6100", 0, false));
        refused("inv.quantity_invalid", () -> document(StockDocumentKind.Issue, "0", null, "6100", 0, false));
        refused("inv.quantity_invalid", () -> document(StockDocumentKind.Issue, "0.00001", null, "6100", 0, false));
        refused("inv.unit_cost_not_allowed", () -> document(StockDocumentKind.Issue, "1", "2", "6100", 0, false));
        refused("inv.transfer_warehouses_invalid", () -> StockDocument.create("N", StockDocumentKind.Transfer, DAY, main, main, null, null, null, List.of(new LineSpec(paper, n("1"), null, null)), false));
        refused("inv.to_warehouse_not_allowed", () -> StockDocument.create("N", StockDocumentKind.Count, DAY, main, shop, null, null, null, List.of(new LineSpec(paper, n("1"), null, null)), false));
        var line = new LineSpec(paper, n("1"), null, null);
        refused("inv.lines_required", () -> StockDocument.create("N", StockDocumentKind.Count, DAY, main, null, null, null, null, List.of(line, line), false));
        refused("inv.code_invalid", () -> Item.create("bad code", "X", "pcs", "1400", "5900", null));
        refused("inv.reorder_level_invalid", () -> Item.create("x", "X", "pcs", "1400", "5900", n("-1")));
    }

    @Test
    void ids_made_one_after_the_other_sort_that_way() {
        var ids = IntStream.range(0, 20_000).mapToObj(i -> Ids.newId().toString()).toList();
        assertEquals(ids.stream().sorted().distinct().toList(), ids);
        assertEquals(7, UUID.fromString(ids.getFirst()).version());
        assertEquals(2, UUID.fromString(ids.getFirst()).variant());
    }
}
