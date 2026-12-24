"use client";

import { useQuery } from "@tanstack/react-query";
import { Combobox } from "@/components/ui";
import { type BalanceFilter, stockApi } from "@/lib/api/inventory/stock";
import type { AccountType } from "@/lib/api/types";
import { msg } from "@/lib/i18n/msg";

/** Lists the whole app shares: loaded once, reloaded when a screen changes them. Items: also those no longer in use. */
export const useItems = () => useQuery({ queryKey: ["inv", "items"], queryFn: stockApi.items });
export const useWarehouses = () =>
  useQuery({ queryKey: ["inv", "warehouses"], queryFn: stockApi.warehouses });
/** Names of accounts, for people who may not see the ledger (a storekeeper). */
export const useStockAccounts = () => useQuery({ queryKey: ["inv", "accounts"], queryFn: stockApi.accounts });
export const useBalances = (filter: BalanceFilter = {}, enabled = true) =>
  useQuery({ queryKey: ["inv", "balances", filter], queryFn: () => stockApi.balances(filter), enabled });

/** code -> name, of all warehouses. */
export function useWarehouseNames(): ReadonlyMap<string, string> {
  const { data = [] } = useWarehouses();
  return new Map(data.map((w) => [w.code, w.name]));
}

interface PickerProps {
  value: string;
  onChange: (code: string) => void;
  /** Codes that cannot be chosen: already on another line, or the warehouse it comes from. */
  except?: string[];
}

/** `value` is the warehouse's code. */
export function WarehouseSelect({ except = [], ...props }: PickerProps) {
  const { data = [], isLoading } = useWarehouses();
  return (
    <Combobox
      options={data
        .filter((w) => w.isActive && !except.includes(w.code))
        .map((w) => ({ value: w.code, label: w.name, hint: w.code }))}
      placeholder={msg(isLoading ? "common.loading" : "stock.pickWarehouse")}
      {...props}
    />
  );
}

/** `value` is the item's code. */
export function ItemSelect({ except = [], ...props }: PickerProps) {
  const { data = [], isLoading } = useItems();
  return (
    <Combobox
      options={data
        .filter((i) => i.isActive && !except.includes(i.code))
        .map((i) => ({ value: i.code, label: i.name, hint: i.code }))}
      placeholder={msg(isLoading ? "common.loading" : "stock.pickItem")}
      {...props}
    />
  );
}

/** `value` is the account's code. */
export function StockAccountSelect({
  type,
  value,
  onChange,
}: {
  type: AccountType[];
  value: string;
  onChange: (code: string) => void;
}) {
  const { data = [], isLoading } = useStockAccounts();
  return (
    <Combobox
      options={data
        .filter((a) => type.includes(a.type))
        .map((a) => ({ value: a.code, label: `${a.code} ${a.name}` }))}
      placeholder={msg(isLoading ? "common.loading" : "ledger.journal.pickAccount")}
      value={value}
      onChange={onChange}
    />
  );
}

/** What a line is for: "item:PAPER" from stock, or "account:6100" for anything else. */
export const splitTarget = (value: string) => ({
  itemCode: value.startsWith("item:") ? value.slice(5) : null,
  accountCode: value.startsWith("account:") ? value.slice(8) : null,
});

/** One list with the stock items first, then the accounts for what is not kept in stock. */
export function ItemOrAccountSelect({
  accountType,
  value,
  onChange,
}: {
  accountType: AccountType[];
  value: string;
  onChange: (value: string) => void;
}) {
  const { data: items = [], isLoading } = useItems();
  const { data: accounts = [] } = useStockAccounts();
  return (
    <Combobox
      options={[
        ...items
          .filter((i) => i.isActive)
          .map((i) => ({ value: `item:${i.code}`, label: i.name, hint: i.code })),
        ...accounts
          .filter((a) => accountType.includes(a.type))
          .map((a) => ({
            value: `account:${a.code}`,
            label: `${a.code} ${a.name}`,
            hint: msg("stock.account"),
          })),
      ]}
      placeholder={msg(isLoading ? "common.loading" : "stock.pickItemOrAccount")}
      value={value}
      onChange={onChange}
    />
  );
}
