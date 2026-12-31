package com.zen36.procurement.domain;

/** How far the goods are, by the dates that were filled in. Arrived: at the port, airport or border, not cleared yet. Cleared: released by customs. */
public enum ShipmentState { Preparing, OnTheWay, Arrived, Cleared, Closed }
