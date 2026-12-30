package com.zen36.identity.application;

import com.zen36.identity.domain.CompanyDetails;
import com.zen36.infrastructure.settings.Live;
import com.zen36.identity.application.IdentityDtos.BrandDto;
import com.zen36.identity.application.IdentityDtos.CompanyDto;
import com.zen36.identity.application.IdentityDtos.SetCompanyRequest;
import com.zen36.identity.application.IdentityDtos.CreateOrgUnitRequest;
import com.zen36.identity.application.IdentityDtos.OrgUnitDto;
import com.zen36.identity.application.IdentityDtos.UserScopeDto;
import com.zen36.identity.contracts.Organisation;
import com.zen36.identity.domain.AppUser;
import com.zen36.identity.domain.IdentityErrors;
import com.zen36.identity.domain.OrgUnit;
import com.zen36.identity.domain.SecurityEvent;
import com.zen36.identity.domain.UserOrgScope;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.ArrayDeque;
import java.util.HashSet;
import java.util.List;
import java.util.Set;
import java.util.UUID;
import java.util.function.BiConsumer;
import java.util.stream.Collectors;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Company, branches and departments, plus which of them each user may see. Same behaviour as OrganisationService in .NET. */
@Service
@Transactional
public class OrganisationService implements Organisation {

    private final Store store;
    private final Live<IamOptions> options;

    public OrganisationService(Store store, Live<IamOptions> options) {
        this.store = store;
        this.options = options;
    }

    public List<OrgUnitDto> list() {
        var units = units();
        return units.stream().map(u -> dto(u, units)).toList();
    }

    public OrgUnitDto create(CreateOrgUnitRequest request) {
        if (request.kind() == OrgUnit.Kind.Branch && !options.get().branches()) {
            throw IdentityErrors.BRANCHES_OFF.toException();
        }
        var units = units();
        if (request.kind() == OrgUnit.Kind.Company && units.stream().anyMatch(u -> u.getKind() == OrgUnit.Kind.Company)) {
            throw IdentityErrors.ONE_COMPANY.toException();
        }
        OrgUnit parent = null;
        if (request.parentCode() != null && !request.parentCode().isBlank()) {
            parent = byCode(units, request.parentCode());
            if (parent == null) {
                throw IdentityErrors.orgUnitNotFound(request.parentCode()).toException();
            }
        }
        var unit = OrgUnit.create(request.code(), request.name(), request.kind(), parent);
        if (byCode(units, unit.getCode()) != null) {
            throw IdentityErrors.orgUnitExists(unit.getCode()).toException();
        }
        store.add(unit);
        store.flushOr(IdentityErrors.orgUnitExists(unit.getCode()));
        return dto(unit, units);
    }

    public OrgUnitDto rename(UUID id, String name) {
        return withUnit(id, (unit, all) -> unit.rename(name));
    }

    public OrgUnitDto setActive(UUID id, boolean active) {
        return withUnit(id, (unit, all) -> {
            if (!active && all.stream().anyMatch(u -> unit.getId().equals(u.getParentId()) && u.isActive())) {
                throw IdentityErrors.ORG_UNIT_HAS_CHILDREN.toException();
            }
            if (active) {
                all.stream().filter(u -> u.getId().equals(unit.getParentId()) && !u.isActive()).findFirst().ifPresent(p -> {
                    throw IdentityErrors.orgUnitInvalid("Parent '" + p.getCode() + "' is switched off.").toException();
                });
            }
            unit.setActive(active);
        });
    }

    /** What papers print about the client; the name is that of the company, null when there is none yet. */
    public CompanyDto company() {
        var company = units().stream().filter(u -> u.getKind() == OrgUnit.Kind.Company).findFirst().orElse(null);
        return companyDto(company, company == null ? null : store.find(CompanyDetails.class, company.getId()));
    }

    public BrandDto brand() {
        var c = company();
        return new BrandDto(c.name(), c.logo(), c.colour());
    }

    public CompanyDto setCompany(SetCompanyRequest r) {
        var company = units().stream().filter(u -> u.getKind() == OrgUnit.Kind.Company).findFirst().orElseThrow(IdentityErrors.NO_COMPANY::toException);
        store.lock(OrgUnit.class, company.getId());
        var found = store.find(CompanyDetails.class, company.getId());
        var details = found == null ? new CompanyDetails(company.getId()) : found;
        details.change(r.address(), r.phone(), r.email(), r.website(), r.taxPin(), r.logo(), r.paymentDetails(), r.colour());
        if (found == null) {
            store.add(details);
        }
        store.flush();
        return companyDto(company, details);
    }

    private static CompanyDto companyDto(OrgUnit company, CompanyDetails d) {
        var name = company == null ? null : company.getName();
        return d == null ? new CompanyDto(name, null, null, null, null, null, null, null, null)
            : new CompanyDto(name, d.getAddress(), d.getPhone(), d.getEmail(), d.getWebsite(), d.getTaxPin(), d.getLogo(), d.getPaymentDetails(), d.getColour());
    }

    public UserScopeDto getUserScope(UUID userId) {
        var user = store.find(AppUser.class, userId);
        if (user == null) {
            throw IdentityErrors.userNotFound(userId).toException();
        }
        return scopeDto(user);
    }

    /** Replaces the user's units (empty = every unit). Never on yourself: widening a view is sensitive. */
    public UserScopeDto setUserScope(UUID userId, List<String> unitCodes) {
        if (!options.get().branches()) {
            throw IdentityErrors.BRANCHES_OFF.toException();
        }
        var user = store.lock(AppUser.class, userId);
        if (user == null) {
            throw IdentityErrors.userNotFound(userId).toException();
        }
        if (user.getUserName().equalsIgnoreCase(CurrentUser.userName())) {
            throw IdentityErrors.CANNOT_APPROVE_SELF.toException();
        }
        var wanted = (unitCodes == null ? List.<String>of() : unitCodes).stream().map(c -> c.trim().toUpperCase()).filter(c -> !c.isEmpty()).distinct().toList();
        var units = units();
        var unknown = wanted.stream().filter(c -> units.stream().noneMatch(u -> u.getCode().equals(c) && u.isActive())).toList();
        if (!unknown.isEmpty()) {
            throw IdentityErrors.orgUnitsUnknown(unknown).toException();
        }
        scopeRows(userId).forEach(store::remove);
        store.flush(); // old rows go first: a unit may be given again
        units.stream().filter(u -> wanted.contains(u.getCode())).forEach(u -> store.add(new UserOrgScope(userId, u.getId())));
        store.add(new SecurityEvent(SecurityEvent.Kind.ScopeChanged, user.getId(), user.getUserName(), CurrentUser.userName(), CurrentUser.ip(),
            wanted.isEmpty() ? "All units" : String.join(", ", wanted), OffsetDateTime.now(ZoneOffset.UTC)));
        store.flush();
        return scopeDto(user);
    }

    /** Codes the user may see, sub-units included; null = every unit. Goes into the access token. */
    public List<String> effectiveScope(UUID userId) {
        if (!options.get().branches()) {
            return null;
        }
        var assigned = assigned(userId);
        return assigned.isEmpty() ? null : expand(units(), assigned);
    }

    @Override
    public OrgUnitInfo findUnit(String code) {
        var units = units();
        var unit = byCode(units, code);
        return unit == null ? null : info(unit, units);
    }

    @Override
    public List<OrgUnitInfo> listUnits() {
        var units = units();
        return units.stream().map(u -> info(u, units)).toList();
    }

    @Override
    public List<String> withDescendants(String code) {
        var units = units();
        var unit = byCode(units, code);
        return unit == null ? List.of() : expand(units, Set.of(unit.getId()));
    }

    private static List<String> expand(List<OrgUnit> units, Set<UUID> roots) {
        var seen = new HashSet<>(roots);
        var queue = new ArrayDeque<>(roots);
        while (!queue.isEmpty()) {
            var id = queue.poll();
            units.stream().filter(u -> id.equals(u.getParentId()) && seen.add(u.getId())).forEach(u -> queue.add(u.getId()));
        }
        return units.stream().filter(u -> seen.contains(u.getId())).map(OrgUnit::getCode).sorted().toList();
    }

    private List<OrgUnit> units() { return store.list(OrgUnit.class, "select u from OrgUnit u order by u.code"); }

    private List<UserOrgScope> scopeRows(UUID userId) { return store.list(UserOrgScope.class, "select s from UserOrgScope s where s.userId = ?1", userId); }

    private Set<UUID> assigned(UUID userId) { return scopeRows(userId).stream().map(UserOrgScope::getOrgUnitId).collect(Collectors.toSet()); }

    private UserScopeDto scopeDto(AppUser user) {
        var assigned = assigned(user.getId());
        var units = units();
        return new UserScopeDto(user.getId(), user.getUserName(), units.stream().filter(u -> assigned.contains(u.getId())).map(OrgUnit::getCode).sorted().toList(),
            assigned.isEmpty() ? null : expand(units, assigned));
    }

    private OrgUnitDto withUnit(UUID id, BiConsumer<OrgUnit, List<OrgUnit>> action) {
        var unit = store.lock(OrgUnit.class, id);
        if (unit == null) {
            throw IdentityErrors.orgUnitNotFound(id.toString()).toException();
        }
        var units = units();
        action.accept(unit, units);
        store.flush();
        return dto(unit, units);
    }

    private static OrgUnit byCode(List<OrgUnit> units, String code) {
        return units.stream().filter(u -> u.getCode().equals(code.trim().toUpperCase())).findFirst().orElse(null);
    }

    private static String parentCode(OrgUnit unit, List<OrgUnit> units) {
        return units.stream().filter(u -> u.getId().equals(unit.getParentId())).map(OrgUnit::getCode).findFirst().orElse(null);
    }

    private static OrgUnitDto dto(OrgUnit u, List<OrgUnit> units) {
        return new OrgUnitDto(u.getId(), u.getCode(), u.getName(), u.getKind(), parentCode(u, units), u.isActive(), u.getCreatedBy(), u.getCreatedAt());
    }

    private static OrgUnitInfo info(OrgUnit u, List<OrgUnit> units) {
        return new OrgUnitInfo(u.getCode(), u.getName(), u.getKind().name(), parentCode(u, units), u.isActive());
    }
}
