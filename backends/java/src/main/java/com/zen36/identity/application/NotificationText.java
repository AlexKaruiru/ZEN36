package com.zen36.identity.application;

import com.zen36.identity.domain.Notification;
import java.time.format.DateTimeFormatter;
import java.util.Locale;
import java.util.Map;
import java.util.stream.Collectors;
import java.util.stream.Stream;

/** The English of the e-mails; on the screen the frontend has its own words for the same. */
final class NotificationText {

    private static final Map<String, String> RECORDS = Map.ofEntries(
        Map.entry("core.user", "User"), Map.entry("core.role", "Role"), Map.entry("core.setting", "Setting"), Map.entry("core.app", "Connected app"),
        Map.entry("fin.ar_invoice", "Invoice"), Map.entry("fin.ar_receipt", "Receipt"), Map.entry("fin.ap_bill", "Supplier bill"),
        Map.entry("fin.ap_payment", "Payment"), Map.entry("fin.bank_entry", "Bank entry"), Map.entry("fin.ar_credit_note", "Credit note"),
        Map.entry("fin.ap_debit_note", "Debit note"), Map.entry("fin.ar_refund", "Refund to customer"), Map.entry("fin.ap_refund", "Refund from supplier"),
        Map.entry("fin.budget", "Budget"), Map.entry("fin.exchange_rate", "Exchange rate"), Map.entry("fin.tax_code", "Tax code"),
        Map.entry("fin.posting_rule", "Posting rule"), Map.entry("fa.asset", "Asset"), Map.entry("fa.depreciation_run", "Depreciation run"),
        Map.entry("fa.adjustment", "Asset change"), Map.entry("fa.disposal", "Asset disposal"), Map.entry("inv.receipt", "Stock receipt"),
        Map.entry("inv.issue", "Stock issue"), Map.entry("inv.transfer", "Stock transfer"), Map.entry("inv.arrival", "Arrival"), Map.entry("inv.count", "Stock count"),
        Map.entry("inv.offer", "Offer"),
        Map.entry("proc.purchase_order", "Purchase order"), Map.entry("proc.goods_receipt", "Goods receipt"), Map.entry("proc.return", "Return to supplier"),
        Map.entry("proc.landed_cost", "Landed cost"),
        Map.entry("hr.leave_request", "Leave"), Map.entry("sales.quote", "Quote"), Map.entry("sales.sales_order", "Sales order"),
        Map.entry("sales.delivery", "Delivery"), Map.entry("sales.return", "Return from customer"), Map.entry("hr.payroll_run", "Payroll run"),
        Map.entry("legal.contract", "Contract"));

    private static final Map<String, String> REMINDERS = Map.ofEntries(
        Map.entry("legal.contract", "Contract notice"), Map.entry("legal.obligation", "Obligation"), Map.entry("legal.case", "Next step of case"),
        Map.entry("tax.return", "Tax return"), Map.entry("crm.activity", "Activity"), Map.entry("crm.ticket", "Customer ticket"),
        Map.entry("sales.quote", "Quote ends"), Map.entry("proc.shipment", "Free days end for shipment"), Map.entry("prj.milestone", "Milestone of"));

    private NotificationText() { }

    static String of(Notification n) {
        var record = RECORDS.getOrDefault(n.getRecordType() == null ? "" : n.getRecordType(), "Record") + " " + n.getNumber();
        var why = n.getRemarks() == null || n.getRemarks().isBlank() ? "" : ": " + n.getRemarks();
        return switch (n.getKind()) {
            case Notification.WAITING -> record + " from " + n.getActor() + " waits for your approval";
            case "approved" -> record + " is approved by " + n.getActor() + why;
            case "rejected" -> record + " is rejected by " + n.getActor() + why;
            case "returned" -> record + " is sent back by " + n.getActor() + why;
            default -> Stream.of(REMINDERS.getOrDefault(n.getKind(), "Reminder"), n.getNumber(), n.getName()).filter(t -> t != null && !t.isEmpty()).collect(Collectors.joining(" "))
                + ", due " + (n.getDue() == null ? "" : DateTimeFormatter.ofPattern("dd MMM yyyy", Locale.ENGLISH).format(n.getDue()));
        };
    }
}
