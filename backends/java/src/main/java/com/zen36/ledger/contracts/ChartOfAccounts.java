package com.zen36.ledger.contracts;

import java.util.Collection;
import java.util.List;

/** Read-only chart of accounts, so other modules can check account codes in their setup (IChartOfAccounts in .NET). */
public interface ChartOfAccounts {

    /** The accounts found; missing codes are simply absent. */
    List<AccountInfo> accounts(Collection<String> codes);

    /** Active ones by code, for the lists in other modules' forms (IAccountList in .NET). */
    List<AccountInfo> activeAccounts();

    /** type: Asset, Liability, Equity, Income or Expense. */
    record AccountInfo(String code, String name, String type, boolean isActive) { }
}
