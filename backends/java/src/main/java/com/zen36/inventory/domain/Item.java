package com.zen36.inventory.domain;


import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.fits;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.ArrayList;
import java.util.Collections;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Objects;
import java.util.TreeSet;
import org.hibernate.annotations.BatchSize;

/**
 * A stocked item, valued at weighted average cost per warehouse. The inventory account (Asset) carries its value; count differences go to the
 * adjustment account (Expense or Income). Accounts can change only while it has no stock.
 */
@Entity
@Table(name = "items", schema = "inv")
public class Item extends AuditableEntity {

    @Column(name = "code", nullable = false, length = 30)
    private String code;

    @Column(name = "name", nullable = false, length = 200)
    private String name;

    @Column(name = "unit", nullable = false, length = 20)
    private String unit;

    @Column(name = "inventory_account_code", nullable = false, length = 20)
    private String inventoryAccountCode;

    @Column(name = "adjustment_account_code", nullable = false, length = 20)
    private String adjustmentAccountCode;

    /** When what all warehouses hold falls to this or below, the item is on the reorder list. */
    @Column(name = "reorder_level", precision = 19, scale = 4)
    private BigDecimal reorderLevel;

    @Column(name = "is_active", nullable = false)
    private boolean isActive = true;

    /** Kept in batches with an expiry date. The service changes it only while there is no stock. */
    @Column(name = "tracks_batches", nullable = false)
    private boolean tracksBatches;

    /** Of one unit, in kg; null: not known. Freight can be shared by it. */
    @Column(name = "weight", precision = 19, scale = 6)
    private BigDecimal weight;

    private static final BigDecimal WEIGHT_LIMIT = new BigDecimal("1000000");
    private static final int MAX_BARCODES = 20;
    private static final int MAX_PACKS = 10;
    private static final BigDecimal PRICE_LIMIT = new BigDecimal("1000000000");
    private static final BigDecimal PACK_LIMIT = new BigDecimal("1000000");

    @Column(name = "group_code", length = 30)
    private String groupCode;

    /** Selling price of one unit, tax included, in the base currency; null: no fixed price. */
    @Column(name = "price", precision = 19, scale = 4)
    private BigDecimal price;

    /** Tax on sales; null: none. */
    @Column(name = "tax_code", length = 20)
    private String taxCode;

    @BatchSize(size = 500)
    @OneToMany(mappedBy = "item", cascade = CascadeType.PERSIST, orphanRemoval = true)
    @OrderBy("quantity")
    private List<ItemPack> packs = new ArrayList<>();

    /** Of the unit and of the packs. */
    @BatchSize(size = 500)
    @OneToMany(mappedBy = "item", cascade = CascadeType.PERSIST, orphanRemoval = true)
    @OrderBy("code")
    private List<ItemBarcode> barcodes = new ArrayList<>();

    protected Item() { }

    /** Replaces group, price, tax, barcodes and packs. The service checks that group and tax code exist and that no other item has a barcode. */
    public void setSelling(String groupCode, BigDecimal price, String taxCode, List<String> unitBarcodes, List<ItemPack.Spec> specs) {
        if (!priceFits(price) || specs.stream().anyMatch(s -> !priceFits(s.price()))) {
            throw InvErrors.PRICE_INVALID.toException();
        }
        var names = new TreeSet<>(String.CASE_INSENSITIVE_ORDER);
        names.add(unit);
        if (specs.size() > MAX_PACKS || specs.stream().anyMatch(s -> unfit(s.name(), 20) || !names.add(s.name().trim()) || s.quantity() == null
            || s.quantity().signum() <= 0 || s.quantity().compareTo(PACK_LIMIT) > 0 || !fits(s.quantity(), 3))) {
            throw InvErrors.PACK_INVALID.toException();
        }
        var codes = new LinkedHashMap<String, String>();
        unitBarcodes.forEach(b -> addBarcode(codes, b, null));
        specs.forEach(s -> s.barcodes().forEach(b -> addBarcode(codes, b, s.name().trim())));
        if (codes.size() > MAX_BARCODES) {
            throw InvErrors.BARCODE_INVALID.toException();
        }

        this.groupCode = clean(groupCode) == null ? null : code(groupCode);
        this.price = price;
        this.taxCode = clean(taxCode) == null ? null : code(taxCode);
        packs.removeIf(p -> specs.stream().noneMatch(s -> s.name().trim().equals(p.getName())));
        for (var spec : specs) {
            var pack = packs.stream().filter(p -> p.getName().equals(spec.name().trim())).findFirst().orElseGet(() -> {
                packs.add(new ItemPack(this, spec.name().trim()));
                return packs.getLast();
            });
            pack.set(spec.quantity(), spec.price());
        }
        barcodes.removeIf(b -> !codes.containsKey(b.getCode()));
        codes.forEach((barcode, pack) -> barcodes.stream().filter(b -> b.getCode().equals(barcode)).findFirst().orElseGet(() -> {
            barcodes.add(new ItemBarcode(this, barcode));
            return barcodes.getLast();
        }).setPack(pack));
    }

    private static boolean priceFits(BigDecimal price) { return price == null || price.signum() > 0 && price.compareTo(PRICE_LIMIT) < 0 && fits(price, 2); }

    private static void addBarcode(LinkedHashMap<String, String> codes, String typed, String pack) {
        var barcode = code(typed);
        if (barcode.isEmpty() || barcode.length() > 50 || !barcode.chars().allMatch(c -> c > ' ' && c <= '~') || codes.containsKey(barcode)) {
            throw InvErrors.BARCODE_INVALID.toException();
        }
        codes.put(barcode, pack);
    }

    /** pack: null for those of one unit. */
    public List<String> barcodesOf(String pack) { return barcodes.stream().filter(b -> Objects.equals(b.getPack(), pack)).map(ItemBarcode::getCode).sorted().toList(); }

    public List<String> allBarcodes() { return barcodes.stream().map(ItemBarcode::getCode).toList(); }

    public List<ItemPack> getPacks() { return Collections.unmodifiableList(packs); }

    public String getGroupCode() { return groupCode; }

    public BigDecimal getPrice() { return price; }

    public String getTaxCode() { return taxCode; }

    public static Item create(String code, String name, String unit, String inventoryAccount, String adjustmentAccount, BigDecimal reorderLevel) {
        var item = new Item();
        item.code = Codes.checked(code);
        item.updateDetails(name, unit, reorderLevel, true);
        item.setAccounts(inventoryAccount, adjustmentAccount);
        return item;
    }

    public void updateDetails(String name, String unit, BigDecimal reorderLevel, boolean active) {
        if (unfit(name, 200)) {
            throw InvErrors.NAME_REQUIRED.toException();
        }
        if (unfit(unit, 20)) {
            throw InvErrors.UNIT_REQUIRED.toException();
        }
        if (reorderLevel != null && reorderLevel.signum() < 0) {
            throw InvErrors.REORDER_LEVEL_INVALID.toException();
        }
        this.name = name.trim();
        this.unit = unit.trim();
        this.reorderLevel = reorderLevel;
        isActive = active;
    }

    /** The service refuses this while the item has stock (its value sits in the old account). */
    public void setAccounts(String inventoryAccount, String adjustmentAccount) {
        if (unfit(inventoryAccount, 20) || unfit(adjustmentAccount, 20)) {
            throw InvErrors.ACCOUNTS_REQUIRED.toException();
        }
        inventoryAccountCode = inventoryAccount.trim();
        adjustmentAccountCode = adjustmentAccount.trim();
    }

    public BigDecimal getWeight() { return weight; }

    public void setWeight(BigDecimal kilograms) {
        if (kilograms != null && (kilograms.signum() <= 0 || kilograms.compareTo(WEIGHT_LIMIT) > 0 || !fits(kilograms, 6))) {
            throw InvErrors.WEIGHT_INVALID.toException();
        }
        weight = kilograms;
    }

    public String getCode() { return code; }

    public String getName() { return name; }

    public String getUnit() { return unit; }

    public String getInventoryAccountCode() { return inventoryAccountCode; }

    public String getAdjustmentAccountCode() { return adjustmentAccountCode; }

    public BigDecimal getReorderLevel() { return reorderLevel; }

    public boolean isActive() { return isActive; }

    public boolean isTracksBatches() { return tracksBatches; }

    public void setTracksBatches(boolean tracks) { tracksBatches = tracks; }
}
