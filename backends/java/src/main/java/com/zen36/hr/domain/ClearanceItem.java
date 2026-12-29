package com.zen36.hr.domain;

import static com.zen36.sharedkernel.Checks.fits;
import static com.zen36.sharedkernel.Checks.orZero;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.UUID;

/** One thing somebody who leaves has to give back or settle. */
@Entity
@Table(name = "clearance_items", schema = "hr")
public class ClearanceItem {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "departure_id", nullable = false)
    private Departure parent;

    @Column(name = "line_no", nullable = false)
    private int lineNo;

    /** Who has to say so: "ICT", "Stores", "Finance". */
    @Column(name = "area", nullable = false, length = 50)
    private String area;

    /** "Laptop Dell 5400, serial 8XK2". */
    @Column(name = "name", nullable = false, length = 150)
    private String name;

    @Enumerated(EnumType.STRING)
    @Column(name = "state", nullable = false, length = 20)
    private ClearanceState state = ClearanceState.Open;

    @Column(name = "amount", nullable = false, precision = 19, scale = 4)
    private BigDecimal amount = BigDecimal.ZERO;

    @Column(name = "note", length = 500)
    private String note;

    @Column(name = "decided_by", length = 100)
    private String decidedBy;

    @Column(name = "decided_at")
    private OffsetDateTime decidedAt;

    protected ClearanceItem() { }

    private static final BigDecimal MOST = BigDecimal.valueOf(1_000_000_000);

    ClearanceItem(Departure departure, int lineNo, String area, String name) {
        parent = departure;
        this.lineNo = lineNo;
        this.area = area;
        this.name = name;
    }

    void decide(ClearanceState state, BigDecimal amount, String note, String by) {
        var given = orZero(amount);
        var charge = state == ClearanceState.Charged;
        if (charge ? given.signum() <= 0 || given.compareTo(MOST) > 0 || !fits(given, 2) : given.signum() != 0) {
            throw HrErrors.invalid("What was not given back has an amount above 0, with at most two decimals; the rest has none.").toException();
        }
        this.note = HrErrors.optional(note, Departure.MAX_TEXT, Departure.NOTE_TOO_LONG);
        this.state = state;
        this.amount = given;
        decidedBy = state == ClearanceState.Open ? null : by;
        decidedAt = state == ClearanceState.Open ? null : OffsetDateTime.now(ZoneOffset.UTC);
    }

    public UUID getId() { return id; }

    public int getLineNo() { return lineNo; }

    public String getArea() { return area; }

    public String getName() { return name; }

    public ClearanceState getState() { return state; }

    public BigDecimal getAmount() { return amount; }

    public String getNote() { return note; }

    public String getDecidedBy() { return decidedBy; }

    public OffsetDateTime getDecidedAt() { return decidedAt; }
}
