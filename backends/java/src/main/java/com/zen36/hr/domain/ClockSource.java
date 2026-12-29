package com.zen36.hr.domain;

import java.util.UUID;

/** Where a clocking was made from and with what; what is not known is null. */
public record ClockSource(ClockMethod method, UUID placeId, UUID deviceId, String externalId, GeoPoint point, Double accuracyMeters, Double distanceMeters, String note) {

    public static ClockSource at(ClockMethod method, UUID placeId) { return new ClockSource(method, placeId, null, null, null, null, null, null); }

    public static ClockSource device(ClockMethod method, ClockDevice device, String externalId) {
        return new ClockSource(method, device.getPlaceId(), device.getId(), externalId, null, null, null, null);
    }

    public ClockSource seen(GeoPoint point, Double accuracyMeters, Double distanceMeters) { return new ClockSource(method, placeId, deviceId, externalId, point, accuracyMeters, distanceMeters, note); }

    public ClockSource noted(String note) { return new ClockSource(method, placeId, deviceId, externalId, point, accuracyMeters, distanceMeters, note); }
}
