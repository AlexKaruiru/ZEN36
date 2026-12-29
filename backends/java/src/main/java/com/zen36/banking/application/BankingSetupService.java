package com.zen36.banking.application;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;

import com.zen36.banking.application.BankingDtos.*;
import com.zen36.banking.domain.*;
import com.zen36.hr.contracts.StaffDirectory.StaffInfo;
import com.zen36.hr.contracts.StaffDirectory;
import com.zen36.identity.contracts.Organisation.OrgUnitInfo;
import com.zen36.identity.contracts.Organisation;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.infrastructure.settings.Live;
import com.zen36.ledger.contracts.ChartOfAccounts;
import java.time.LocalDate;
import java.time.ZoneOffset;
import java.util.Comparator;
import java.util.List;
import java.util.UUID;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Branch, role and GL account maps, and the names the banking forms offer. */
@Service
@Transactional
public class BankingSetupService {

    private static final List<String> SEES_STAFF = List.of("bnk.access.view", "bnk.access.request", "bnk.setup.manage");

    private final Store store;
    private final Organisation organisation;
    private final ChartOfAccounts accounts;
    private final StaffDirectory staff;
    private final CoreBankingGateway gateway;
    private final Live<BankingOptions> options;

    BankingSetupService(Store store, Organisation organisation, ChartOfAccounts accounts, StaffDirectory staff, CoreBankingGateway gateway, Live<BankingOptions> options) {
        this.store = store;
        this.organisation = organisation;
        this.accounts = accounts;
        this.staff = staff;
        this.gateway = gateway;
        this.options = options;
    }

    private static boolean isBranch(OrgUnitInfo unit) { return unit.kind().equals("Branch") || unit.kind().equals("Company"); }

    @Transactional(readOnly = true)
    public List<BranchMapDto> branchMaps() { return store.list(BranchMap.class, "select m from BranchMap m order by m.orgUnitCode").stream().map(BranchMapDto::of).toList(); }

    public BranchMapDto setBranchMap(BranchMapRequest r) {
        var unit = organisation.findUnit(code(r.orgUnitCode()));
        if (unit == null || !isBranch(unit)) {
            throw BnkErrors.notFound("Branch", code(r.orgUnitCode())).toException();
        }
        var map = store.first(BranchMap.class, "select m from BranchMap m where m.orgUnitCode = ?1", code(r.orgUnitCode()));
        if (map == null) {
            map = new BranchMap(r.orgUnitCode(), r.coreBranchCode());
            store.add(map);
        } else {
            map.change(r.coreBranchCode());
        }
        store.flush();
        return BranchMapDto.of(map);
    }

    @Transactional(readOnly = true)
    public List<RoleMapDto> roleMaps() {
        return store.list(RoleMap.class, "select m from RoleMap m order by m.jobTitle, m.department nulls first").stream().map(RoleMapDto::of).toList();
    }

    /** Sets the roles of a job (in a department, or anywhere when no department is given). */
    public RoleMapDto setRoleMap(RoleMapRequest r) {
        var map = store.first(RoleMap.class, "select m from RoleMap m where m.jobTitle = ?1 and coalesce(m.department, '') = ?2", code(r.jobTitle()), code(r.department()));
        if (map == null) {
            map = new RoleMap(r.jobTitle(), r.department(), r.roles());
            store.add(map);
        } else {
            map.change(r.roles());
        }
        store.flush();
        return RoleMapDto.of(map);
    }

    @Transactional(readOnly = true)
    public List<GlMapDto> glMaps() { return store.list(GlMap.class, "select m from GlMap m order by m.coreAccount").stream().map(GlMapDto::of).toList(); }

    public GlMapDto setGlMap(GlMapRequest r) {
        var account = clean(r.accountCode());
        if (account != null && accounts.activeAccounts().stream().noneMatch(a -> a.code().equals(account))) {
            throw BnkErrors.notFound("Ledger account", account).toException();
        }
        var map = store.first(GlMap.class, "select m from GlMap m where m.coreAccount = ?1", code(r.coreAccount()));
        if (map == null) {
            map = new GlMap(r.coreAccount(), account);
            store.add(map);
        } else {
            map.change(account);
        }
        store.flush();
        return GlMapDto.of(map);
    }

    public void removeBranchMap(UUID id) { remove(BranchMap.class, id); }

    public void removeRoleMap(UUID id) { remove(RoleMap.class, id); }

    public void removeGlMap(UUID id) { remove(GlMap.class, id); }

    /** What was already sent or posted through it stays. */
    private void remove(Class<?> kind, UUID id) {
        var map = store.find(kind, id);
        if (map == null) {
            throw BnkErrors.notFound("Map", id.toString()).toException();
        }
        store.remove(map);
        store.flush();
    }

    /** Names only. Staff: empty for users who only handle GL totals. */
    @Transactional(readOnly = true)
    public BankingChoicesDto choices() {
        var today = LocalDate.now(ZoneOffset.UTC);
        var people = SEES_STAFF.stream().anyMatch(CurrentUser.get()::has) ? staff.staff() : List.<StaffInfo>of();
        return new BankingChoicesDto(options.get().systemName(), gateway.isOn(), options.get().defaultCoreBranch(),
            people.stream().sorted(Comparator.comparing(StaffInfo::name)).map(p -> new StaffChoiceDto(p.code(), p.name(), p.department(), p.jobTitle(), p.isActiveOn(today))).toList(),
            organisation.listUnits().stream().filter(u -> u.isActive() && isBranch(u)).sorted(Comparator.comparing(OrgUnitInfo::name)).map(u -> new BankingChoiceDto(u.code(), u.name())).toList(),
            accounts.activeAccounts().stream().map(a -> new BankingAccountDto(a.code(), a.name(), a.type())).toList());
    }
}
