/** Money is calculated by the backend; the browser only formats it. */
const money = new Intl.NumberFormat("en-KE", { minimumFractionDigits: 2, maximumFractionDigits: 4 });

export const formatMoney = (value: number) => money.format(value);
