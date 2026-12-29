package com.zen36.infrastructure.notifications;

import java.util.Map;

/** The names of customers and suppliers by their code. */
public interface PartyNames {

    String CUSTOMER = "customer";
    String SUPPLIER = "supplier";

    Map<String, String> of(String kind);
}
