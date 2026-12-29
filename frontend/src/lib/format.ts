/** Money is calculated by the backend; the browser only formats it. */
const money = new Intl.NumberFormat("en-KE", { minimumFractionDigits: 2, maximumFractionDigits: 4 });

/** "1,250.50" as typed -> 1250.5; NaN when it is not an amount, "" included. */
export const parseAmount = (text: string): number => {
  const plain = text.replace(/[,\s]/g, "");
  return /^\d*\.?\d*$/.test(plain) && /\d/.test(plain) ? Number(plain) : Number.NaN;
};

export const formatMoney = (value: number) => money.format(value);

/**
 * A day without a time travels as "2026-12-23". It is never turned into a moment in the user's time zone, where it could
 * become the day before.
 */
const day = new Intl.DateTimeFormat("en-KE", {
  day: "2-digit",
  month: "short",
  year: "numeric",
  timeZone: "UTC",
});
const moment = new Intl.DateTimeFormat("en-KE", { dateStyle: "medium", timeStyle: "short" });
const asDate = (value: string) => new Date(`${value}T00:00:00Z`);
const asDay = (value: Date) => value.toISOString().slice(0, 10);

export const formatDate = (value: string) => day.format(asDate(value));
/** "2026-12-01" -> "Dec 2026" */
const month = new Intl.DateTimeFormat("en-KE", { month: "short", year: "numeric", timeZone: "UTC" });
export const formatMonth = (value: string) => month.format(asDate(value));

/** Exchange rates and percentages: as many decimals as they have. */
const plain = new Intl.NumberFormat("en-KE", { maximumFractionDigits: 8 });
export const formatNumber = (value: number) => plain.format(value);
/** 1536 -> "1.5 KB" */
export function formatSize(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  const inKb = bytes / 1024;
  return inKb < 1024
    ? `${formatNumber(Math.round(inKb * 10) / 10)} KB`
    : `${formatNumber(Math.round(inKb / 102.4) / 10)} MB`;
}
const clock = new Intl.DateTimeFormat("en-KE", { hour: "2-digit", minute: "2-digit", hourCycle: "h23" });
export const formatTime = (value: string) => clock.format(new Date(value));
export const formatDateTime = (value: string) => moment.format(new Date(value));

/** Today where the user is ("2026-12-23"); toISOString alone would still say yesterday in the early morning. */
export function today(now = new Date()): string {
  return asDay(new Date(now.getTime() - now.getTimezoneOffset() * 60_000));
}

/** The moment a day starts where the user is, for questions about times: "2026-12-23" -> "2026-12-22T21:00:00.000Z". */
export const startOfDay = (value: string) => new Date(`${value}T00:00`).toISOString();

export function addDays(value: string, days: number): string {
  const date = asDate(value);
  date.setUTCDate(date.getUTCDate() + days);
  return asDay(date);
}

export function endOfMonth(value: string): string {
  const date = asDate(value);
  return asDay(new Date(Date.UTC(date.getUTCFullYear(), date.getUTCMonth() + 1, 0)));
}
