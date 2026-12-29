package com.zen36.banking.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** The totals of one core account. */
@Entity
@Table(name = "gl_lines", schema = "bnk")
public class CoreGlLine {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "batch_id", nullable = false)
    private CoreGlBatch parent;

    @Column(name = "core_account", nullable = false, length = 40)
    private String coreAccount;

    @Column(name = "name", length = 200)
    private String name;

    @Column(name = "debit", nullable = false, precision = 19, scale = 2)
    private BigDecimal debit = BigDecimal.ZERO;

    @Column(name = "credit", nullable = false, precision = 19, scale = 2)
    private BigDecimal credit = BigDecimal.ZERO;

    protected CoreGlLine() { }

    CoreGlLine(CoreGlBatch parent, String account, String name, BigDecimal debit, BigDecimal credit) {
        this.parent = parent;
        coreAccount = account;
        this.name = name;
        this.debit = debit;
        this.credit = credit;
    }

    public UUID getId() { return id; }

    public String getCoreAccount() { return coreAccount; }

    public String getName() { return name; }

    public BigDecimal getDebit() { return debit; }

    public BigDecimal getCredit() { return credit; }
}
