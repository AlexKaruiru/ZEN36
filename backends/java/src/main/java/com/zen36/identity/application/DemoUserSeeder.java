package com.zen36.identity.application;

import com.zen36.identity.domain.AppUser;
import com.zen36.identity.domain.IdentityErrors;
import com.zen36.identity.domain.Role;
import com.zen36.identity.domain.UserCredential;
import com.zen36.infrastructure.modularity.ModuleRegistry;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.ArrayList;
import java.util.Collection;
import java.util.List;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/**
 * The same demo roles and users as DemoUserSeeder in .NET, one per user level, sharing one password with no forced change.
 * It skips the password rules, so it refuses to run unless zen36.auth.dev-mode is on. Existing ones are left alone.
 */
@Service
public class DemoUserSeeder {

    private static final String ACTOR = "system:demo-seed";

    /** Grants: "*" = all, "x." = every permission starting so, ".view" = every one ending so, "-" in front takes away. */
    public record Level(String role, String name, String user, List<String> grants) { }

    public static final List<Level> LEVELS = List.of(
        new Level("ADMIN", "Administrator", "admin", List.of("*")),
        new Level("ACCOUNTANT", "Accountant", "accountant", List.of("fin.", "tax.view", "tax.returns.prepare", "prj.billing", "-fin.periods.close", "-.approve")),
        new Level("APPROVER", "Approver (checker)", "approver", List.of(".approve", ".view", "fin.periods.close", "fin.journals.reverse", "tax.returns.file", "prj.time.approve", "hms.lab.verify")),
        new Level("HR_OFFICER", "HR officer", "hrofficer", List.of("hr.", "-hr.payroll.approve")),
        new Level("STOREKEEPER", "Storekeeper", "store", List.of("inv.", "proc.receipts.edit", "proc.orders.view", "sales.deliveries.edit", "sales.orders.view", "-.approve")),
        new Level("CASHIER", "Cashier", "cashier", List.of("pos.view", "pos.shifts.open", "pos.shifts.close", "pos.sales.create")),
        new Level("TEACHER", "Teacher", "teacher", List.of("edu.students.view", "edu.marks.enter", "edu.attendance.take", "edu.results.view")),
        new Level("DOCTOR", "Doctor", "doctor", List.of("hms.patients.view", "hms.appointments", "hms.triage", "hms.clinical")),
        new Level("VIEWER", "Read only", "viewer", List.of(".view", "-core.")));

    private final Store store;
    private final ModuleRegistry registry;
    private final PasswordHasher hasher;
    private final boolean devMode;

    public DemoUserSeeder(Store store, ModuleRegistry registry, IamOptions options, @Value("${zen36.auth.dev-mode:false}") boolean devMode) {
        this.store = store;
        this.registry = registry;
        this.hasher = new PasswordHasher(options.passwordHashIterations());
        this.devMode = devMode;
    }

    public static List<String> expand(List<String> grants, Collection<String> available) {
        if (grants.contains(Role.ALL_PERMISSIONS)) {
            return List.of(Role.ALL_PERMISSIONS);
        }
        var add = grants.stream().filter(g -> !g.startsWith("-")).toList();
        var remove = grants.stream().filter(g -> g.startsWith("-")).map(g -> g.substring(1)).toList();
        return available.stream().filter(p -> add.stream().anyMatch(g -> matches(p, g)) && remove.stream().noneMatch(g -> matches(p, g))).sorted().toList();
    }

    private static boolean matches(String permission, String grant) {
        return grant.startsWith(".") ? permission.endsWith(grant) : grant.endsWith(".") ? permission.startsWith(grant) : permission.equals(grant);
    }

    /** Creates what is missing; returns the user names created. */
    @Transactional
    public List<String> seed(String password) {
        if (!devMode) {
            throw new IllegalStateException("seed-demo runs only in development (zen36.auth.dev-mode=true): demo users skip the password rules.");
        }
        return CurrentUser.runAs(ACTOR, () -> {
            var created = new ArrayList<String>();
            var hash = hasher.hash(password);
            for (var level : LEVELS) {
                var role = store.byCode(Role.class, level.role());
                if (role == null) {
                    role = Role.create(level.role(), level.name() + " (demo)", expand(level.grants(), registry.permissions()));
                    role.autoApprove(ACTOR, "Demo role (Development only)");
                    role.applyIfApproved(store::flush);
                    store.add(role);
                }
                if (store.first(AppUser.class, "select u from AppUser u where u.userName = ?1 or u.email = ?1", level.user()) != null) {
                    continue;
                }
                var user = AppUser.create(level.user(), level.user() + "@demo.zen36.test", level.name() + " (demo)", List.of(role.getId()));
                user.autoApprove(ACTOR, "Demo user (Development only)");
                user.applyIfApproved(store::flush);
                store.add(user);
                var credential = new UserCredential(user.getId(), hash, false, OffsetDateTime.now(ZoneOffset.UTC));
                credential.setPasswordNeverExpires(true);
                store.add(credential);
                created.add(level.user());
            }
            store.flushOr(IdentityErrors.userExists("(demo)"));
            return created;
        });
    }
}
