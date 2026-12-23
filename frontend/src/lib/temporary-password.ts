const upper = "ABCDEFGHJKLMNPQRSTUVWXYZ"; // no letters and digits that look alike: it is read out or copied from paper
const lower = "abcdefghijkmnpqrstuvwxyz";
const digits = "23456789";

/** Something like "Kf7m-Qx3p-Tn8w": fits every password rule a client can switch on. */
export function makePassword(): string {
  const random = crypto.getRandomValues(new Uint32Array(12));
  const sets = [upper, lower, digits, lower];
  const letters = Array.from(random, (n, i) => {
    const set = sets[i % 4] ?? lower;
    return set[n % set.length];
  }).join("");
  return `${letters.slice(0, 4)}-${letters.slice(4, 8)}-${letters.slice(8)}`;
}
