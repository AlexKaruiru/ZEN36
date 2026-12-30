package com.zen36;

import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.infrastructure.security.AllowAnonymous;
import com.zen36.infrastructure.security.RequirePermission;
import java.util.ArrayList;
import java.util.Set;
import java.util.TreeSet;
import org.junit.jupiter.api.Test;
import org.springframework.context.annotation.ClassPathScanningCandidateComponentProvider;
import org.springframework.core.annotation.AnnotatedElementUtils;
import org.springframework.core.io.support.PathMatchingResourcePatternResolver;
import org.springframework.core.type.filter.AnnotationTypeFilter;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;
import tools.jackson.databind.json.JsonMapper;

/** Same rule as Every_endpoint_needs_a_permission in Zen36.ArchitectureTests. */
class ArchitectureTests {

    /**
     * Signed in is enough: the user's own session, password and notifications, what they may decide on, the letterhead of papers they print, and
     * the client's modules for the menu.
     */
    private static final Set<String> SIGN_IN_ONLY = Set.of("AuthControllers.me", "AuthControllers.changePassword", "SystemController.modules", "Company.get", "Approvals.list",
        "Notifications.list", "Notifications.count", "Notifications.read", "Notifications.preferences", "Notifications.setPreferences",
        // Reporting checks each report's own permission, and lists only the user's own runs and schedules without rpt.runs.view_all.
        "ReportList.list", "ReportList.get", "ReportList.run", "ReportList.export", "ReportRuns.list", "ReportRuns.get", "ReportRuns.file", "ReportSchedules.list",
        // Only the app the webhook belongs to, and the permission of its list.
        "Hooks.receive",
        // A teacher sees only their own week.
        "Timetables.mine");

    @Test
    void every_endpoint_needs_a_known_permission() throws Exception {
        var known = new TreeSet<String>();
        for (var file : new PathMatchingResourcePatternResolver().getResources("classpath*:modules/*.json")) {
            try (var in = file.getInputStream()) {
                JsonMapper.shared().readTree(in).path("permissions").forEach(p -> known.add(p.asString()));
            }
        }
        var scanner = new ClassPathScanningCandidateComponentProvider(false);
        scanner.addIncludeFilter(new AnnotationTypeFilter(RestController.class));
        var problems = new ArrayList<String>();
        var endpoints = 0;
        for (var candidate : scanner.findCandidateComponents("com.zen36")) {
            var type = Class.forName(candidate.getBeanClassName());
            for (var method : type.getDeclaredMethods()) {
                if (!AnnotatedElementUtils.hasAnnotation(method, RequestMapping.class)) {
                    continue;
                }
                endpoints++;
                var name = type.getSimpleName() + "." + method.getName();
                var needed = method.getAnnotation(RequirePermission.class) != null ? method.getAnnotation(RequirePermission.class) : type.getAnnotation(RequirePermission.class);
                var open = method.isAnnotationPresent(AllowAnonymous.class) || type.isAnnotationPresent(AllowAnonymous.class) || SIGN_IN_ONLY.contains(name);
                if (needed == null && !open) {
                    problems.add(name + " has no @RequirePermission");
                } else if (needed != null && !known.containsAll(Set.of(needed.value()))) {
                    problems.add(name + " needs " + String.join(" or ", needed.value()) + ", which no modules/*.json declares");
                }
            }
        }
        assertTrue(endpoints > 100, "only " + endpoints + " endpoints found: is the scan broken?");
        assertTrue(problems.isEmpty(), String.join("; ", problems));
    }
}
