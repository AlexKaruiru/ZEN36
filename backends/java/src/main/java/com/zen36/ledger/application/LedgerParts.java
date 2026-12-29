package com.zen36.ledger.application;

import com.zen36.infrastructure.modularity.ModuleParts;
import com.zen36.infrastructure.notifications.ApprovalNotice;
import com.zen36.infrastructure.notifications.PartyNames;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.settings.SettingChoices;
import com.zen36.infrastructure.settings.SettingDefinition;
import com.zen36.infrastructure.settings.SettingKind;
import com.zen36.ledger.domain.*;
import java.util.List;
import java.util.Map;
import java.util.stream.Collectors;
import java.util.stream.Stream;
import org.springframework.stereotype.Component;

/** What the ledger adds to settings, notifications and the waiting list; the same as LedgerModule in .NET. */
@Component
class LedgerParts implements ModuleParts, PartyNames {

    private static final String CREDIT_NOTE = TradeNote.recordType(TradeSide.Receivable);
    private static final String DEBIT_NOTE = TradeNote.recordType(TradeSide.Payable);
    private static final String CUSTOMER_REFUND = TradeRefund.recordType(TradeSide.Receivable);
    private static final String SUPPLIER_REFUND = TradeRefund.recordType(TradeSide.Payable);

    private final Store store;

    LedgerParts(Store store) { this.store = store; }

    @Override
    public String code() { return "fin"; }

    @Override
    public List<SettingDefinition> settings() {
        var approvals = Stream.of(Budget.RECORD_TYPE, BankEntry.RECORD_TYPE, ExchangeRate.RECORD_TYPE, TaxCode.RECORD_TYPE, PostingRule.RECORD_TYPE, ArInvoice.RECORD_TYPE,
            ArReceipt.RECORD_TYPE, ApBill.RECORD_TYPE, ApPayment.RECORD_TYPE, CREDIT_NOTE, DEBIT_NOTE, CUSTOMER_REFUND, SUPPLIER_REFUND).map(SettingDefinition::approval);
        return Stream.concat(approvals, Stream.of(SettingDefinition.account("Ledger:RealizedFxAccountCode", "Income", "Expense"),
            SettingDefinition.account("Ledger:RetainedEarningsAccountCode", "Equity"))).toList();
    }

    @Override
    public List<ApprovalNotice<?>> approvalNotices() {
        return List.of(
            ApprovalNotice.of(ArInvoice.class, "fin.ar.approve", "/ledger/receivables/invoices/:id", ArInvoice.RECORD_TYPE, ArInvoice::getNumber)
                .about(CUSTOMER, ArInvoice::getCustomerCode).amount(ArInvoice::getGrossTotal, ArInvoice::getCurrencyCode),
            ApprovalNotice.of(ArReceipt.class, "fin.ar.approve", "/ledger/receivables/receipts/:id", ArReceipt.RECORD_TYPE, ArReceipt::getNumber)
                .about(CUSTOMER, ArReceipt::getCustomerCode).amount(ArReceipt::getAmount, ArReceipt::getCurrencyCode),
            ApprovalNotice.of(ApBill.class, "fin.ap.approve", "/ledger/payables/bills/:id", ApBill.RECORD_TYPE, ApBill::getNumber)
                .about(SUPPLIER, ApBill::getSupplierCode).amount(ApBill::getGrossTotal, ApBill::getCurrencyCode),
            ApprovalNotice.of(ApPayment.class, "fin.ap.approve", "/ledger/payables/payments/:id", ApPayment.RECORD_TYPE, ApPayment::getNumber)
                .about(SUPPLIER, ApPayment::getSupplierCode).amount(ApPayment::getAmount, ApPayment::getCurrencyCode),
            note(TradeSide.Receivable, "fin.ar.approve", "/ledger/receivables/credit-notes/:id", CREDIT_NOTE, CUSTOMER),
            refund(TradeSide.Receivable, "fin.ar.approve", "/ledger/receivables/refunds/:id", CUSTOMER_REFUND, CUSTOMER),
            note(TradeSide.Payable, "fin.ap.approve", "/ledger/payables/debit-notes/:id", DEBIT_NOTE, SUPPLIER),
            refund(TradeSide.Payable, "fin.ap.approve", "/ledger/payables/refunds/:id", SUPPLIER_REFUND, SUPPLIER),
            ApprovalNotice.of(BankEntry.class, "fin.bank.approve", "/ledger/bank/entries/:id", BankEntry.RECORD_TYPE, BankEntry::getNumber)
                .about(BankEntry::getDescription).amount(BankEntry::getAmount, e -> null),
            ApprovalNotice.of(Budget.class, "fin.budgets.approve", "/ledger/budgets/:code", Budget.RECORD_TYPE, Budget::getCode).at(Budget::getCode).about(Budget::getName),
            ApprovalNotice.of(ExchangeRate.class, "fin.setup.approve", "/ledger/setup/currencies", ExchangeRate.RECORD_TYPE, r -> r.getCurrencyCode() + " " + r.getRateDate()),
            ApprovalNotice.of(TaxCode.class, "fin.setup.approve", "/ledger/setup/tax-codes/:code", TaxCode.RECORD_TYPE, TaxCode::getCode).at(TaxCode::getCode).about(TaxCode::getName),
            ApprovalNotice.of(PostingRule.class, "fin.setup.approve", "/ledger/setup/posting-rules/:code", PostingRule.RECORD_TYPE, PostingRule::getCode).at(PostingRule::getCode)
                .about(PostingRule::getDescription));
    }

    private static ApprovalNotice<TradeNote> note(TradeSide side, String permission, String path, String recordType, String party) {
        return ApprovalNotice.of(TradeNote.class, permission, path, recordType, TradeNote::getNumber).only(TradeNote.auditName(side), "e.side = " + side.name())
            .about(party, TradeNote::partyCode).amount(TradeNote::getGrossTotal, TradeNote::getCurrencyCode);
    }

    private static ApprovalNotice<TradeRefund> refund(TradeSide side, String permission, String path, String recordType, String party) {
        return ApprovalNotice.of(TradeRefund.class, permission, path, recordType, TradeRefund::getNumber).only(TradeRefund.auditName(side), "e.side = " + side.name())
            .about(party, TradeRefund::getPartyCode).amount(TradeRefund::getAmount, TradeRefund::getCurrencyCode);
    }

    @Override
    public Map<String, String> of(String kind) {
        return kind.equals(CUSTOMER) ? store.list(Customer.class, "select c from Customer c").stream().collect(Collectors.toMap(Customer::getCode, Customer::getName))
            : store.list(Supplier.class, "select s from Supplier s").stream().collect(Collectors.toMap(Supplier::getCode, Supplier::getName));
    }

    @Component
    static class Accounts implements SettingChoices {
        private final Store store;

        Accounts(Store store) { this.store = store; }

        @Override
        public SettingKind kind() { return SettingKind.Account; }

        @Override
        public List<Choice> list() {
            return store.list(Account.class, "select a from Account a where a.isActive = true order by a.code").stream().map(a -> new Choice(a.getCode(), a.getName(), a.getType().name())).toList();
        }
    }

    @Component
    static class Currencies implements SettingChoices {
        private final Store store;

        Currencies(Store store) { this.store = store; }

        @Override
        public SettingKind kind() { return SettingKind.Currency; }

        @Override
        public List<Choice> list() {
            return store.list(Currency.class, "select c from Currency c where c.isActive = true order by c.code").stream().map(c -> new Choice(c.getCode(), c.getName(), null)).toList();
        }
    }
}
