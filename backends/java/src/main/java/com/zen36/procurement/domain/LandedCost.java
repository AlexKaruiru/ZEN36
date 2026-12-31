package com.zen36.procurement.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.fits;
import static com.zen36.sharedkernel.Checks.longer;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.PostableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.math.MathContext;
import java.math.RoundingMode;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.Comparator;
import java.util.HashMap;
import java.util.LinkedHashSet;
import java.util.List;
import java.util.Map;
import java.util.Optional;
import java.util.Set;
import java.util.TreeMap;
import java.util.UUID;
import java.util.function.Function;
import java.util.stream.IntStream;
import org.hibernate.annotations.SQLRestriction;

/**
 * Freight, duty, clearing and other costs of goods received earlier, shared over them (approval per policy "proc.landed_cost"). When approved,
 * Inventory makes the goods dearer: what is gone already is a cost at once. The bills of the carrier or agent are entered in payables against the
 * same account this credits.
 */
@Entity
@Table(name = "landed_costs", schema = "proc")
@SQLRestriction("is_deleted = false")
public class LandedCost extends PostableEntity {

    public static final String RECORD_TYPE = "proc.landed_cost";
    public static final int MAX_RECEIPTS = 20;
    public static final int MAX_COSTS = 50;
    private static final BigDecimal AMOUNT_LIMIT = new BigDecimal("1000000000000");

    /** amount: base currency, net of recoverable tax. itemCode: only for this item, such as its import duty; null: shared over all. */
    public record CostInput(String description, BigDecimal amount, CostBasis basis, String itemCode) { }

    /** One item of the receipts, less what went back. value: at the price of the supplier. unitWeight: in kg; null: not known. */
    public record LandedGoods(String itemCode, String description, BigDecimal quantity, BigDecimal value, BigDecimal unitWeight) { }

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    @Column(name = "date", nullable = false)
    private LocalDate date;

    /** Such as the bill of lading or customs entry. */
    @Column(name = "reference", length = 50)
    private String reference;

    @Column(name = "notes", length = 500)
    private String notes;

    @Column(name = "warehouse_code", nullable = false, length = 30)
    private String warehouseCode;

    @Column(name = "total", nullable = false, precision = 19, scale = 4)
    private BigDecimal total;

    /** What the stock became dearer by; the rest was for goods that are gone. Set when posted. */
    @Column(name = "in_stock", precision = 19, scale = 4)
    private BigDecimal inStock;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST)
    @OrderBy("receiptNumber")
    private Set<LandedCostReceipt> receipts = new LinkedHashSet<>();

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST)
    @OrderBy("lineNo")
    private Set<LandedCostLine> costs = new LinkedHashSet<>();

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST)
    private Set<LandedCostItem> items = new LinkedHashSet<>();

    protected LandedCost() { }

    /** goods: what {@link #goods} made of the receipts. */
    public static LandedCost create(String number, LocalDate date, String reference, String notes, List<GoodsReceipt> receipts, List<LandedGoods> goods, List<CostInput> costs,
                                    int decimals) {
        if (longer(clean(reference), 50) || longer(clean(notes), 500)) {
            throw ProcErrors.REFERENCE_TOO_LONG.toException();
        }
        if (receipts.stream().anyMatch(r -> r.getDate().isAfter(date))) {
            throw ProcErrors.LANDED_COST_TOO_EARLY.toException();
        }
        var shares = share(goods, costs, decimals);
        var landed = new LandedCost();
        landed.number = number;
        landed.date = date;
        landed.reference = clean(reference);
        landed.notes = clean(notes);
        landed.warehouseCode = receipts.getFirst().getWarehouseCode();
        landed.total = costs.stream().map(CostInput::amount).reduce(BigDecimal.ZERO, BigDecimal::add);
        receipts.stream().sorted(Comparator.comparing(GoodsReceipt::getNumber)).forEach(r -> landed.receipts.add(new LandedCostReceipt(landed, r)));
        for (var cost : costs) {
            landed.costs.add(new LandedCostLine(landed, landed.costs.size() + 1, cost));
        }
        for (var i = 0; i < goods.size(); i++) {
            landed.items.add(new LandedCostItem(landed, goods.get(i), shares.get(i)));
        }
        return landed;
    }

    private record ReceiptLine(UUID receiptId, int lineNo) { }

    /** The stock items of these receipts by code, less what went back. returns: posted ones, of these receipts and maybe others. weights: of one unit by item code, where known. */
    public static List<LandedGoods> goods(List<GoodsReceipt> receipts, List<PurchaseReturn> returns, Map<String, BigDecimal> weights, int decimals) {
        if (receipts.isEmpty() || receipts.size() > MAX_RECEIPTS || receipts.stream().map(GoodsReceipt::getId).distinct().count() != receipts.size()) {
            throw ProcErrors.LANDED_COST_RECEIPTS_INVALID.toException();
        }
        receipts.stream().filter(r -> !r.isPosted() || r.getLines().stream().noneMatch(l -> l.getItemCode() != null)).findFirst().ifPresent(r -> {
            throw ProcErrors.nothingInStockOf(r.getNumber()).toException();
        });
        if (receipts.stream().map(GoodsReceipt::getWarehouseCode).distinct().count() > 1) {
            throw ProcErrors.LANDED_COST_ONE_WAREHOUSE.toException();
        }
        if (receipts.stream().map(r -> Optional.ofNullable(r.getShipmentId())).distinct().count() > 1) { // the costs of one shipment stay on its own file
            throw ProcErrors.LANDED_COST_ONE_SHIPMENT.toException();
        }
        var goods = stockOf(receipts, returns, weights, decimals);
        if (goods.isEmpty()) {
            throw ProcErrors.nothingInStockOf(receipts.getFirst().getNumber()).toException();
        }
        return goods;
    }

    /** By item code, less what went back. */
    public static List<LandedGoods> stockOf(List<GoodsReceipt> receipts, List<PurchaseReturn> returns, Map<String, BigDecimal> weights, int decimals) {
        var back = new HashMap<ReceiptLine, BigDecimal>();
        returns.stream().filter(PurchaseReturn::isPosted)
            .forEach(r -> r.getLines().forEach(l -> back.merge(new ReceiptLine(r.getReceiptId(), l.getOrderLineNo()), l.getQuantity(), BigDecimal::add)));
        var goods = new TreeMap<String, LandedGoods>();
        for (var receipt : receipts) {
            for (var line : receipt.getLines()) {
                var quantity = line.getQuantity().subtract(back.getOrDefault(new ReceiptLine(receipt.getId(), line.getOrderLineNo()), BigDecimal.ZERO));
                if (line.getItemCode() != null && quantity.signum() > 0) {
                    goods.merge(line.getItemCode(),
                        new LandedGoods(line.getItemCode(), line.getDescription(), quantity, quantity.multiply(receipt.unitCost(line)), weights.get(line.getItemCode())),
                        (a, b) -> new LandedGoods(a.itemCode(), a.description(), a.quantity().add(b.quantity()), a.value().add(b.value()), a.unitWeight()));
                }
            }
        }
        return goods.values().stream().map(g -> new LandedGoods(g.itemCode(), g.description(), g.quantity(), round(g.value(), decimals), g.unitWeight())).toList();
    }

    /** What each of the goods bears of the costs, in the same order. Every cost is shared to the last cent. */
    public static List<BigDecimal> share(List<LandedGoods> goods, List<CostInput> costs, int decimals) {
        if (costs.isEmpty() || costs.size() > MAX_COSTS) {
            throw ProcErrors.COSTS_REQUIRED.toException();
        }
        var shares = new BigDecimal[goods.size()];
        Arrays.fill(shares, BigDecimal.ZERO);
        for (var c = 0; c < costs.size(); c++) {
            shareOne(goods, costs.get(c), c + 1, decimals, shares);
        }
        return List.of(shares);
    }

    private static void shareOne(List<LandedGoods> goods, CostInput cost, int lineNo, int decimals, BigDecimal[] shares) {
        if (!isCost(cost.description(), cost.amount(), cost.basis(), decimals)) {
            throw ProcErrors.costInvalid(lineNo).toException();
        }
        var only = clean(cost.itemCode()) == null ? null : code(cost.itemCode());
        var bearing = IntStream.range(0, goods.size()).filter(i -> only == null || goods.get(i).itemCode().equals(only)).toArray();
        if (bearing.length == 0) {
            throw ProcErrors.costItemNotReceived(lineNo, only).toException();
        }
        Function<LandedGoods, BigDecimal> measure = switch (cost.basis()) {
            case Value -> LandedGoods::value;
            case Quantity -> LandedGoods::quantity;
            case Weight -> g -> {
                if (g.unitWeight() == null) {
                    throw ProcErrors.weightMissing(g.itemCode()).toException();
                }
                return g.quantity().multiply(g.unitWeight());
            };
        };
        var all = Arrays.stream(bearing).mapToObj(i -> measure.apply(goods.get(i))).reduce(BigDecimal.ZERO, BigDecimal::add);
        if (all.signum() == 0) {
            throw ProcErrors.noValueToShareBy(lineNo).toException();
        }
        // Rounded on the running total, so the shares add up to the cost.
        var soFar = BigDecimal.ZERO;
        var given = BigDecimal.ZERO;
        for (var i : bearing) {
            soFar = soFar.add(measure.apply(goods.get(i)));
            var upTo = round(cost.amount().multiply(soFar).divide(all, MathContext.DECIMAL128), decimals);
            shares[i] = shares[i].add(upTo.subtract(given));
            given = upTo;
        }
    }

    static boolean isCost(String description, BigDecimal amount, CostBasis basis, int decimals) {
        return !unfit(description, 200) && basis != null && amount != null && amount.signum() > 0 && amount.compareTo(AMOUNT_LIMIT) <= 0 && fits(amount, decimals);
    }

    public void markPosted(String stockDocument, BigDecimal valueInStock) {
        inStock = valueInStock;
        markPosted(stockDocument);
    }

    private static BigDecimal round(BigDecimal amount, int decimals) { return amount.setScale(decimals, RoundingMode.HALF_UP); }

    public String sourceKey() { return sourceKey("proc:lc:"); }

    public List<LandedCostReceipt> getReceipts() { return new ArrayList<>(receipts); }

    public List<LandedCostLine> getCosts() { return new ArrayList<>(costs); }

    /** By item code. */
    public List<LandedCostItem> getItems() { return items.stream().sorted(Comparator.comparing(LandedCostItem::getItemCode)).toList(); }

    public String getNumber() { return number; }

    public LocalDate getDate() { return date; }

    public String getReference() { return reference; }

    public String getNotes() { return notes; }

    public String getWarehouseCode() { return warehouseCode; }

    public BigDecimal getTotal() { return total; }

    public BigDecimal getInStock() { return inStock; }
}
