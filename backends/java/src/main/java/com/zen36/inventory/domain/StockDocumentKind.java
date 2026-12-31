package com.zen36.inventory.domain;


import java.util.Locale;

public enum StockDocumentKind {

    /** Stock in at a unit cost. Dr inventory, Cr the contra account (payables clearing, bank, opening balances). */
    Receipt("SR"),

    /** Stock out at average cost. Dr the contra account (expense, WIP), Cr inventory. */
    Issue("SI"),

    /** Stock moves between warehouses at average cost. No journal: the value stays in the item's account. */
    Transfer("ST"),

    /** Physical count: each line is the counted quantity; the difference goes to the item's adjustment account. */
    Count("SC"),

    /** Costs added to goods received earlier (landed cost); no quantity moves. Made only by another module. */
    CostChange("SV"),

    /** Goods of a transfer that travels come in; what is missing is written off to the item's adjustment account. */
    Arrival("SA");

    private final String prefix;

    StockDocumentKind(String prefix) { this.prefix = prefix; }

    /** Of its numbers, e.g. SR-000001; also the name of the number series. */
    public String prefix() { return prefix; }

    /** For approval settings: inv.receipt, inv.issue, inv.transfer, inv.count. */
    public String recordType() { return "inv." + name().toLowerCase(Locale.ROOT); }
}
