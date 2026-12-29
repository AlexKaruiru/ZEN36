package com.zen36.crm.domain;

public enum OpportunityStage {
    Prospecting(10), Qualification(25), Proposal(50), Negotiation(75), Won(100), Lost(0);

    private final int usualProbability;

    OpportunityStage(int usualProbability) { this.usualProbability = usualProbability; }

    public int usualProbability() { return usualProbability; }

    public boolean isClosed() { return this == Won || this == Lost; }
}
