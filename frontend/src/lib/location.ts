import { msg } from "./i18n/msg";

export interface Place {
  latitude: number;
  longitude: number;
  accuracyMeters: number;
}

/** Where the device is now, asked once; it is not followed. Rejects with words for the user when they or the device refuse. */
export function whereAmI(): Promise<Place> {
  return new Promise((resolve, reject) => {
    // Browsers have it only on https and on this computer itself.
    if (!navigator.geolocation) return reject(new Error(msg("location.missing")));
    navigator.geolocation.getCurrentPosition(
      ({ coords }) =>
        resolve({
          latitude: coords.latitude,
          longitude: coords.longitude,
          accuracyMeters: Math.round(coords.accuracy),
        }),
      (error) => reject(new Error(msg(error.code === 1 ? "location.refused" : "location.failed"))),
      { enableHighAccuracy: true, timeout: 20_000, maximumAge: 0 },
    );
  });
}
