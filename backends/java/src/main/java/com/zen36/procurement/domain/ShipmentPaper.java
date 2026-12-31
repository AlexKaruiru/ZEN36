package com.zen36.procurement.domain;

import static com.zen36.sharedkernel.Checks.clean;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.time.LocalDate;
import java.util.UUID;

/** A paper the goods need, such as the bill of lading. receivedOn null: still to come. */
@Entity
@Table(name = "shipment_papers", schema = "proc")
public class ShipmentPaper {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "shipment_id", nullable = false)
    private Shipment parent;

    @Column(name = "line_no", nullable = false)
    private int lineNo;

    @Column(name = "kind", nullable = false, length = 100)
    private String kind;

    @Column(name = "number", length = 50)
    private String number;

    @Column(name = "received_on")
    private LocalDate receivedOn;

    protected ShipmentPaper() { }

    ShipmentPaper(Shipment parent, int lineNo) {
        this.parent = parent;
        this.lineNo = lineNo;
    }

    void set(Shipment.PaperInput p) {
        kind = p.kind().trim();
        number = clean(p.number());
        receivedOn = p.receivedOn();
    }

    public UUID getId() { return id; }

    public int getLineNo() { return lineNo; }

    public String getKind() { return kind; }

    public String getNumber() { return number; }

    public LocalDate getReceivedOn() { return receivedOn; }
}
