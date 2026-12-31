"use client";

import { useQuery } from "@tanstack/react-query";
import { AccountCodeSelect } from "@/components/ledger/account-select";
import { Combobox } from "@/components/ui";
import { type BalanceFilter, type BatchFilter, stockApi, type Warehouse } from "@/lib/api/inventory/stock";
import type { AccountType } from "@/lib/api/types";
import { msg } from "@/lib/i18n/msg";

/** Lists the whole app shares: loaded once, reloaded when a screen changes them. Items: also those no longer in use. */
export const useItems = () => useQuery({ queryKey: ["inv", "items"], queryFn: stockApi.items });
export const useWarehouses = () =>
  useQuery({ queryKey: ["inv", "warehouses"], queryFn: stockApi.warehouses });
const own = (all: Warehouse[]) => all.filter((w) => !w.isTransit);
/** Without the one that holds goods on the way: that one is the system's. */
export const useOwnWarehouses = () =>
  useQuery({ queryKey: ["inv", "warehouses"], queryFn: stockApi.warehouses, select: own });
export const useItemGroups = () => useQuery({ queryKey: ["inv", "groups"], queryFn: stockApi.groups });
/** Names of accounts, for people who may not see the ledger (a storekeeper). */
export const useStockAccounts = () => useQuery({ queryKey: ["inv", "accounts"], queryFn: stockApi.accounts });
export const useBalances = (filter: BalanceFilter = {}, enabled = true) =>
  useQuery({ queryKey: ["inv", "balances", filter], queryFn: () => stockApi.balances(filter), enabled });

export const useBatches = (filter: BatchFilter = {}, enabled = true) =>
  useQuery({ queryKey: ["inv", "batches", filter], queryFn: () => stockApi.batches(filter), enabled });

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
  const { data = [], isLoading } = useOwnWarehouses();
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
export function StockAccountSelect(props: Omit<Parameters<typeof AccountCodeSelect>[0], "accounts">) {
  return <AccountCodeSelect accounts={useStockAccounts().data} {...props} />;
}

/** What a line is for: "item:PAPER" from stock, or "account:6100" for anything else. */
export const splitTarget = (value: string) => ({
  itemCode: value.startsWith("item:") ? value.slice(5) : null,
  accountCode: value.startsWith("account:") ? value.slice(8) : null,
});

/** The other way round, from a saved line. */
export const targetOf = (itemCode: string | null, accountCode: string | null) =>
  itemCode ? `item:${itemCode}` : `account:${accountCode ?? ""}`;

interface ItemOrAccountProps {
  value: string;
  onChange: (value: string) => void;
}

/** One list with the stock items first, then the accounts for what is not kept in stock. */
export function ItemOrAccountSelect({
  accountType,
  ...props
}: ItemOrAccountProps & { accountType: AccountType[] }) {
  const { data: items } = useItems();
  const { data: accounts = [] } = useStockAccounts();
  return (
    <ItemOrAccountPicker
      items={items}
      accounts={accounts.filter((a) => accountType.includes(a.type))}
      {...props}
    />
  );
}

/** The same from a module's own lists: its users may see neither the inventory nor the ledger. */
export function ItemOrAccountPicker({
  items,
  accounts,
  value,
  onChange,
}: ItemOrAccountProps & {
  /** Undefined while loading. */
  items: { code: string; name: string; isActive: boolean }[] | undefined;
  accounts: { code: string; name: string }[];
}) {
  return (
    <Combobox
      options={[
        ...(items ?? [])
          .filter((i) => i.isActive)
          .map((i) => ({ value: `item:${i.code}`, label: i.name, hint: i.code })),
        ...accounts.map((a) => ({
          value: `account:${a.code}`,
          label: `${a.code} ${a.name}`,
          hint: msg("stock.account"),
        })),
      ]}
      placeholder={msg(items ? "stock.pickItemOrAccount" : "common.loading")}
      value={value}
      onChange={onChange}
    />
  );
}
