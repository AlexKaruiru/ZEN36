package com.zen36.banking.application;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;

import com.zen36.banking.application.BankingDtos.*;
import com.zen36.banking.domain.*;
import com.zen36.hr.contracts.StaffDirectory.StaffInfo;
import com.zen36.hr.contracts.StaffDirectory;
import com.zen36.identity.contracts.Organisation.OrgUnitInfo;
import com.zen36.identity.contracts.Organisation;
import com.zen36.infrastructure.persistence.DocumentNumbers;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.infrastructure.settings.Live;
import com.zen36.sharedkernel.BusinessTime;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.time.format.DateTimeFormatter;
import java.util.ArrayList;
import java.util.List;
import java.util.Map;
import java.util.function.Consumer;
import java.util.stream.Collectors;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Staff access to core banking: syncs with HR (joiners, movers, leavers), manual requests, approval by a second person, and the register of core users. */
@Service
@Transactional
public class AccessService {

    private static final List<AccessStatus> OPEN = List.of(AccessStatus.PendingApproval, AccessStatus.Approved, AccessStatus.Failed);
    private static final int MOST_REQUESTS = 500;
    /** How far up the organisation a branch is looked for. */
    private static final int LEVELS = 10;

    private final Store store;
    private final DocumentNumbers numbers;
    private final StaffDirectory staff;
    private final Organisation organisation;
    private final Live<BankingOptions> options;

    AccessService(Store store, DocumentNumbers numbers, StaffDirectory staff, Organisation organisation, Live<BankingOptions> options) {
        this.store = store;
        this.numbers = numbers;
        this.staff = staff;
        this.organisation = organisation;
        this.options = options;
    }

    private static LocalDate today() { return BusinessTime.today(); }

    @Transactional(readOnly = true)
    public List<CoreUserDto> coreUsers(CoreUserStatus status) {
        return store.list(CoreUser.class, "select u from CoreUser u where u.status in ?1 order by u.staffCode", status == null ? List.of(CoreUserStatus.values()) : List.of(status)).stream()
            .map(CoreUserDto::of).toList();
    }

    CoreUser coreUser(String staffCode) { return store.first(CoreUser.class, "select u from CoreUser u where u.staffCode = ?1", staffCode); }

    /** First load: a user that already exists in core banking (recorded as a done request, so the access history starts here). */
    public CoreUserDto register(RegisterCoreUserRequest r) {
        var user = new CoreUser(r.staffCode(), r.name(), r.coreUserId(), r.coreBranchCode(), r.roles());
        var request = raise(AccessKind.Create, AccessReason.Manual, new AccessRequest.Target(user.getStaffCode(), user.getName(), user.getCoreBranchCode(), user.getRoles()),
            "Existing user loaded from core banking");
        request.succeeded(user.getCoreUserId(), OffsetDateTime.now(ZoneOffset.UTC));
        store.add(user);
        store.flushOr(BnkErrors.exists("Core user for staff", user.getStaffCode()));
        return CoreUserDto.of(user);
    }

    /** With the next number of the day. */
    private AccessRequest raise(AccessKind kind, AccessReason reason, AccessRequest.Target target, String note) {
        numbers.lock("bnk.access_requests");
        var prefix = "AR-" + today().format(DateTimeFormatter.ofPattern("yyMMdd")) + "-";
        var today = store.list(Long.class, "select count(r) from AccessRequest r where r.number like ?1", prefix + "%").getFirst();
        var request = new AccessRequest(prefix + "%04d".formatted(today + 1), kind, reason, target, note, CurrentUser.userName());
        store.add(request);
        return request;
    }

    /**
     * Compares HR with the core user register on a date: active staff without a user get a create (or an enable if disabled), staff whose mapped roles or branch
     * changed get a change, leavers with an active user get a disable (approved at once; pending requests for them are dropped). Staff with an open request are left
     * alone.
     */
    public AccessSyncDto sync(LocalDate asOf) {
        numbers.lock("bnk.access_requests"); // two at once would raise everything twice
        var date = asOf == null ? today() : asOf;
        var people = staff.staff();
        var users = store.list(CoreUser.class, "select u from CoreUser u").stream().collect(Collectors.toMap(CoreUser::getStaffCode, u -> u));
        var open = store.list(AccessRequest.class, "select r from AccessRequest r where r.status in ?1", OPEN).stream().collect(Collectors.groupingBy(AccessRequest::getStaffCode));
        var maps = maps();
        var raised = new ArrayList<AccessRequest>();
        var skipped = new ArrayList<SkippedStaffDto>();
        for (var person : people) {
            var code = code(person.code());
            var user = users.get(code);
            var pending = open.getOrDefault(code, List.of());
            if (person.hireDate().isAfter(date)) {
                continue;
            }
            if (!person.isActiveOn(date)) {
                if (user != null && user.getStatus() == CoreUserStatus.Active && pending.stream().noneMatch(r -> r.getKind() == AccessKind.Disable)) {
                    pending.forEach(AccessRequest::superseded);
                    store.flush(); // the dropped requests close before their disable: one open request per member of staff
                    raised.add(raise(AccessKind.Disable, AccessReason.Leaver, new AccessRequest.Target(code, person.name(), user.getCoreBranchCode(), user.getRoles()), "Left on " + person.exitDate()));
                }
            } else if (pending.isEmpty()) {
                var place = maps.place(person);
                if (place.missing() != null) {
                    skipped.add(new SkippedStaffDto(code, person.name(), place.missing()));
                    continue;
                }
                var kind = changeOf(user, place);
                if (kind != null) {
                    raised.add(raise(kind, kind == AccessKind.Change ? AccessReason.Mover : AccessReason.Joiner, new AccessRequest.Target(code, person.name(), place.branch(), place.roles()), null));
                }
            }
        }
        store.flush();
        var known = people.stream().map(p -> code(p.code())).collect(Collectors.toSet());
        return new AccessSyncDto(date, raised.stream().map(AccessRequestDto::of).toList(), skipped, users.keySet().stream().filter(k -> !known.contains(k)).sorted().toList());
    }

    /** Null when the user is as it should be. */
    private static AccessKind changeOf(CoreUser user, Place place) {
        if (user == null) {
            return AccessKind.Create;
        }
        if (user.getStatus() == CoreUserStatus.Disabled) {
            return AccessKind.Enable;
        }
        return user.getRoles().equals(place.roles()) && user.getCoreBranchCode().equals(place.branch()) ? null : AccessKind.Change;
    }

    public AccessRequestDto raise(RaiseAccessRequest r) {
        var code = code(r.staffCode());
        var person = staff.staff().stream().filter(p -> code(p.code()).equals(code)).findFirst().orElseThrow(() -> BnkErrors.notFound("Staff", code).toException());
        if (store.first(AccessRequest.class, "select r from AccessRequest r where r.staffCode = ?1 and r.status in ?2", code, OPEN) != null) {
            throw BnkErrors.rule("open_request", "Staff " + code + " already has an open request.").toException();
        }
        var user = coreUser(code);
        var needed = switch (r.kind()) {
            case Create -> null;
            case Change, Disable -> CoreUserStatus.Active;
            case Enable -> CoreUserStatus.Disabled;
        };
        if (needed != (user == null ? null : user.getStatus())) {
            throw BnkErrors.rule("kind", "A " + r.kind() + " does not fit staff " + code + " (core user " + (user == null ? "none" : user.getStatus()) + ").").toException();
        }
        if (r.kind() != AccessKind.Disable && !person.isActiveOn(today())) {
            throw BnkErrors.rule("not_active", "Staff " + code + " is not active in HR.").toException();
        }
        var target = r.kind() == AccessKind.Disable ? new AccessRequest.Target(code, person.name(), user.getCoreBranchCode(), user.getRoles()) : targetOf(r, code, person);
        var request = raise(r.kind(), AccessReason.Manual, target, r.note());
        store.flushOr(BnkErrors.BUSY);
        return AccessRequestDto.of(request);
    }

    /** What is asked for; branch and roles left out are the mapped ones. */
    private AccessRequest.Target targetOf(RaiseAccessRequest r, String code, StaffInfo person) {
        var place = maps().place(person);
        var branch = clean(r.coreBranchCode()) == null ? place.branch() : code(r.coreBranchCode());
        var roles = r.roles() == null || r.roles().isEmpty() ? place.roles() : BnkErrors.roles(r.roles());
        if (branch == null || roles == null) {
            throw BnkErrors.rule("unmapped", "Give the branch and roles for " + code + ": " + place.missing()).toException();
        }
        return new AccessRequest.Target(code, person.name(), branch, roles);
    }

    @Transactional(readOnly = true)
    public List<AccessRequestDto> requests(AccessStatus status, String staffCode) {
        return store.top(AccessRequest.class, MOST_REQUESTS, "select r from AccessRequest r where r.status in ?1 and (?2 is null or r.staffCode = ?2) order by r.createdAt desc, r.number desc",
            status == null ? List.of(AccessStatus.values()) : List.of(status), staffCode == null ? null : code(staffCode)).stream().map(AccessRequestDto::of).toList();
    }

    public AccessRequestDto approve(String number) { return withRequest(number, r -> r.approve(CurrentUser.userName())); }

    public AccessRequestDto reject(String number, RejectAccessRequest body) { return withRequest(number, r -> r.reject(CurrentUser.userName(), body.reason())); }

    public AccessRequestDto retry(String number) { return withRequest(number, AccessRequest::retry); }

    private AccessRequestDto withRequest(String number, Consumer<AccessRequest> work) {
        var found = store.lockList(AccessRequest.class, "select r from AccessRequest r where r.number = ?1", code(number));
        if (found.isEmpty()) {
            throw BnkErrors.notFound("Access request", code(number)).toException();
        }
        work.accept(found.getFirst());
        store.flush();
        return AccessRequestDto.of(found.getFirst());
    }

    // ---- Where someone belongs in core banking

    /** missing: why there is no branch or no roles; both are then null. */
    private record Place(String branch, String roles, String missing) { }

    private record Maps(List<RoleMap> roles, Map<String, String> branches, Map<String, OrgUnitInfo> units, String defaultBranch) {

        /** The core branch (from the department's branch in the organisation, else the default) and the mapped roles. */
        Place place(StaffInfo person) {
            var map = RoleMap.of(roles, person.jobTitle(), person.department());
            if (map == null) {
                return new Place(null, null, "No core banking roles for job '" + text(person.jobTitle()) + "'.");
            }
            var unit = units.get(code(person.department()));
            for (var level = 0; unit != null && level < LEVELS; level++) {
                if (branches.containsKey(unit.code())) {
                    return new Place(branches.get(unit.code()), map.getRoles(), null);
                }
                unit = unit.parentCode() == null ? null : units.get(unit.parentCode());
            }
            return defaultBranch == null ? new Place(null, null, "No core branch for department '" + text(person.department()) + "' and no default branch.")
                : new Place(defaultBranch, map.getRoles(), null);
        }

        private static String text(String value) { return value == null ? "" : value; }
    }

    private Maps maps() {
        return new Maps(store.list(RoleMap.class, "select m from RoleMap m"), store.list(BranchMap.class, "select m from BranchMap m").stream()
            .collect(Collectors.toMap(BranchMap::getOrgUnitCode, BranchMap::getCoreBranchCode)), organisation.listUnits().stream().collect(Collectors.toMap(OrgUnitInfo::code, u -> u)),
            options.get().defaultCoreBranch());
    }
}
