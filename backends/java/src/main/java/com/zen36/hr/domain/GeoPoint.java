package com.zen36.hr.domain;

/** A place on the earth, in degrees. */
public record GeoPoint(double latitude, double longitude) {

    private static final double EARTH_RADIUS_METERS = 6_371_000;

    /** Null when one of them is missing. */
    public static GeoPoint of(Double latitude, Double longitude) { return latitude == null || longitude == null ? null : new GeoPoint(latitude, longitude); }

    public boolean isValid() { return latitude >= -90 && latitude <= 90 && longitude >= -180 && longitude <= 180; }

    public double metersTo(GeoPoint other) {
        var lat = Math.toRadians(other.latitude - latitude);
        var lon = Math.toRadians(other.longitude - longitude);
        var a = Math.pow(Math.sin(lat / 2), 2) + Math.cos(Math.toRadians(latitude)) * Math.cos(Math.toRadians(other.latitude)) * Math.pow(Math.sin(lon / 2), 2);
        return 2 * EARTH_RADIUS_METERS * Math.asin(Math.min(1, Math.sqrt(a)));
    }
}
