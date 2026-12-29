package com.zen36.hr.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;

/** A version of a pay item's rate, from a date on. */
@Entity
@Table(name = "pay_item_rates", schema = "hr")
public class PayItemRate {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "pay_item_id", nullable = false)
    private PayItem parent;

    @Column(name = "effective_from", nullable = false)
    private LocalDate effectiveFrom;

    @Column(name = "rate", precision = 9, scale = 4)
    private BigDecimal rate;

    /** Most the item can be in one period. */
    @Column(name = "cap", precision = 19, scale = 4)
    private BigDecimal cap;

    /** Bands only: subtracted from the banded amount (e.g. personal relief). */
    @Column(name = "relief", precision = 19, scale = 4)
    private BigDecimal relief;

    /** Percent only: the least it is for whoever is paid anything. */
    @Column(name = "minimum", precision = 19, scale = 4)
    private BigDecimal minimum;

    /** Flat only. */
    @Column(name = "amount", precision = 19, scale = 4)
    private BigDecimal amount;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST, orphanRemoval = true)
    @OrderBy("lineNo")
    private List<PayItemBand> bands = new ArrayList<>();

    protected PayItemRate() { }

    /** Band: the rate on the part of the basis from an amount up to the next band's start. */
    public record Band(BigDecimal from, BigDecimal rate) { }

    /** What a version says. Percent items: a rate; band items: bands and a relief; flat items: an amount. */
    public record Terms(BigDecimal rate, BigDecimal cap, BigDecimal relief, List<Band> bands, BigDecimal minimum, BigDecimal amount) {

        boolean fit(PayMethod method) {
            var ok = switch (method) {
                case Percent -> isRate(rate) && bands.isEmpty();
                case Bands -> rate == null && bandsRise();
                case Flat -> amount != null && amount.signum() > 0 && rate == null && cap == null && bands.isEmpty();
                case Fixed -> false;
            };
            return ok && (amount == null || method == PayMethod.Flat) && (minimum == null || method == PayMethod.Percent) && (relief == null || method == PayMethod.Bands)
                && !isBelowZero(minimum) && !isBelowZero(cap) && !isBelowZero(relief) && (minimum == null || cap == null || minimum.compareTo(cap) <= 0);
        }

        private boolean bandsRise() {
            if (bands.isEmpty() || bands.getFirst().from().signum() != 0) {
                return false;
            }
            for (var i = 1; i < bands.size(); i++) {
                if (bands.get(i).from().compareTo(bands.get(i - 1).from()) <= 0) {
                    return false;
                }
            }
            return bands.stream().allMatch(b -> isRate(b.rate()));
        }

        private static boolean isRate(BigDecimal rate) { return rate != null && rate.signum() >= 0 && rate.compareTo(HUNDRED) <= 0; }

        private static boolean isBelowZero(BigDecimal value) { return value != null && value.signum() < 0; }
    }

    private static final BigDecimal HUNDRED = BigDecimal.valueOf(100);

    PayItemRate(PayItem item, LocalDate effectiveFrom, Terms terms) {
        parent = item;
        this.effectiveFrom = effectiveFrom;
        rate = terms.rate();
        cap = terms.cap();
        relief = terms.relief();
        minimum = terms.minimum();
        amount = terms.amount();
        for (var b : terms.bands()) {
            bands.add(new PayItemBand(this, bands.size() + 1, b));
        }
    }

    /** What the bands come to on a basis, before the relief. */
    public BigDecimal onBands(BigDecimal basis) {
        var total = BigDecimal.ZERO;
        for (var i = 0; i < bands.size() && basis.compareTo(bands.get(i).getFromAmount()) > 0; i++) {
            var top = i + 1 < bands.size() ? basis.min(bands.get(i + 1).getFromAmount()) : basis;
            total = total.add(top.subtract(bands.get(i).getFromAmount()).multiply(bands.get(i).getRate()).movePointLeft(2));
        }
        return total;
    }

    public UUID getId() { return id; }

    public List<PayItemBand> getBands() { return bands; }

    public LocalDate getEffectiveFrom() { return effectiveFrom; }

    public BigDecimal getRate() { return rate; }

    public BigDecimal getCap() { return cap; }

    public BigDecimal getRelief() { return relief; }

    public BigDecimal getMinimum() { return minimum; }

    public BigDecimal getAmount() { return amount; }
}
