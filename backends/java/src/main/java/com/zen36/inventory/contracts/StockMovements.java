package com.zen36.inventory.contracts;


import com.zen36.sharedkernel.Error;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.List;
import java.util.UUID;

/**
 * How other modules move stock (IStockReceiving, IStockIssuing, IStockTakeBack, IStockSendBack and IStockCosting in .NET). The document was approved in the calling
 * module, so it is created approved and posts at once. Idempotent on the source key: calling again returns the same document and tries its posting
 * again if the ledger refused it before. A ledger refusal is in {@link Moved#postingError}; anything else, such as not enough stock, is thrown: call
 * it in its own transaction (OwnTransaction) when the caller's work must survive that.
 */
public interface StockMovements {

    /** Refuses lines that could not be received, before the calling module lets someone approve them: batches given where needed, dates that fit. */
    void checkReceive(LocalDate date, List<ReceiveLine> lines);

    /** Goods received: Dr item inventory account, Cr the contra account. */
    Moved receive(ReceiveStock command);

    /** Deliveries: of items kept in batches what expires first goes, never what has expired. At the item's cost, Dr the contra account (e.g. cost of sales), Cr item inventory account. */
    Moved issue(IssueStock command);

    /**
     * What was issued comes back, at the cost it left with, into the warehouse it came from (Dr item inventory account, Cr the contra account). The
     * caller sees to it that no more comes back than went out.
     */
    Moved takeBack(ReverseStock command);

    /**
     * What was received goes back to the supplier, out of the warehouse it went into. It leaves at today's average cost, but the contra account is
     * debited with what the receipt credited it with; the difference goes to the item's adjustment account. The caller sees to it that no more goes
     * back than came in.
     */
    Moved sendBack(ReverseStock command);

    /**
     * Makes goods in stock dearer (freight, duty and clearing of goods received earlier). No quantity moves. Of the costs of N units, what is still in
     * the warehouse takes its part (Dr item inventory account); the rest was for goods that are gone (Dr the sold account). Cr the contra account.
     * {@link Moved#value} is what the stock became dearer by.
     */
    Moved addCosts(AddStockCosts command);

    /** key: unique per source document, max 100, e.g. "proc:grn:&lt;id&gt;"; approvedBy: who approved it in the calling module. */
    record Source(String key, String module, String approvedBy, String reference) { }

    /** unitCost: base currency, net of recoverable tax. batches: for items kept in batches, together the quantity; null or empty for others. */
    record ReceiveLine(String itemCode, BigDecimal quantity, BigDecimal unitCost, List<ReceivedBatch> batches) { }

    /** expiryDate: last day it may be used or sold; null: it does not expire. */
    record ReceivedBatch(String code, LocalDate expiryDate, BigDecimal quantity) { }

    record IssueLine(String itemCode, BigDecimal quantity) { }

    /** party: name of the supplier, kept for recalls. */
    record ReceiveStock(Source source, LocalDate date, String warehouseCode, String contraAccountCode, List<ReceiveLine> lines, String party) { }

    /** party: name of the customer, kept for recalls; null when nobody in particular. */
    record IssueStock(Source source, LocalDate date, String warehouseCode, String contraAccountCode, List<IssueLine> lines, String party) { }

    /** quantity: units the costs were made for. amount: base currency, for all of them. */
    record CostLine(String itemCode, BigDecimal quantity, BigDecimal amount) { }

    /** soldAccountCode: for goods that are gone; null: each item's adjustment account. */
    record AddStockCosts(Source source, LocalDate date, String warehouseCode, String contraAccountCode, String soldAccountCode, List<CostLine> lines) { }

    /** earlierKey: the source key the stock was brought in or taken out with. */
    record ReverseStock(Source source, String earlierKey, LocalDate date, String contraAccountCode, List<IssueLine> lines) { }

    /** postingError: why the ledger refused it (stock did not move); null once posted. value: value moved; null until posted. */
    record Moved(UUID documentId, String number, boolean posted, String postingError, BigDecimal value) {

        /** The document's number; when the ledger refused it, that is thrown. */
        public String numberOrRefusal() {
            if (!posted) {
                throw Error.rule("inv.stock_refused", postingError == null ? "Not posted." : postingError).toException();
            }
            return number;
        }
    }
}
