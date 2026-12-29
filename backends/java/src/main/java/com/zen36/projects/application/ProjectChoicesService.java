package com.zen36.projects.application;

import com.zen36.identity.contracts.Organisation;
import com.zen36.identity.contracts.UserDirectory;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.ledger.contracts.ChartOfAccounts;
import com.zen36.ledger.contracts.Receivables;
import com.zen36.ledger.contracts.TaxCalculator;
import com.zen36.projects.application.ProjectDtos.*;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** What the project forms offer, for users who may see neither the ledger nor the user list. */
@Service
public class ProjectChoicesService {

    private final Receivables receivables;
    private final ChartOfAccounts accounts;
    private final TaxCalculator tax;
    private final UserDirectory users;
    private final Organisation organisation;

    ProjectChoicesService(Receivables receivables, ChartOfAccounts accounts, TaxCalculator tax, UserDirectory users, Organisation organisation) {
        this.receivables = receivables;
        this.accounts = accounts;
        this.tax = tax;
        this.users = users;
        this.organisation = organisation;
    }

    @Transactional(readOnly = true)
    public ProjectChoicesDto get() {
        var caller = CurrentUser.get();
        return new ProjectChoicesDto(receivables.customers().stream().filter(c -> c.isActive()).map(c -> new ProjectChoiceDto(c.code(), c.name())).toList(),
            accounts.activeAccounts().stream().filter(a -> a.type().equals("Income")).map(a -> new ProjectChoiceDto(a.code(), a.name())).toList(),
            tax.usable().stream().map(t -> new ProjectChoiceDto(t.code(), t.name())).toList(),
            users.activeUsers().stream().map(u -> new ProjectChoiceDto(u.userName(), u.displayName())).toList(),
            organisation.listUnits().stream().filter(u -> u.isActive() && u.kind().equals("Branch") && caller.seesUnit(u.code())).map(u -> new ProjectChoiceDto(u.code(), u.name())).toList());
    }
}
