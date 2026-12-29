package com.zen36.banking.api;

import com.zen36.banking.application.*;
import com.zen36.banking.application.BankingDtos.*;
import com.zen36.banking.domain.*;
import com.zen36.infrastructure.security.RequirePermission;
import jakarta.validation.Valid;
import java.time.LocalDate;
import java.util.List;
import java.util.UUID;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.*;

/** The banking routes of the contract. */
public final class BankingControllers {

    private BankingControllers() { }

    @RestController
    @RequestMapping("/api/v1/bnk/choices")
    public static class BankingChoices {

        private final BankingSetupService setup;

        public BankingChoices(BankingSetupService setup) { this.setup = setup; }

        @GetMapping
        @RequirePermission({"bnk.setup.manage", "bnk.access.view", "bnk.access.request", "bnk.access.approve", "bnk.gl.import", "bnk.gl.post"})
        public BankingChoicesDto get() { return setup.choices(); }
    }

    @RestController
    @RequestMapping("/api/v1/bnk/maps")
    public static class BankingMaps {

        private final BankingSetupService setup;

        public BankingMaps(BankingSetupService setup) { this.setup = setup; }

        @GetMapping("/branches")
        @RequirePermission({"bnk.access.view", "bnk.setup.manage"})
        public List<BranchMapDto> branches() { return setup.branchMaps(); }

        @PutMapping("/branches")
        @RequirePermission("bnk.setup.manage")
        public BranchMapDto setBranch(@Valid @RequestBody BranchMapRequest request) { return setup.setBranchMap(request); }

        @DeleteMapping("/branches/{id}")
        @ResponseStatus(HttpStatus.NO_CONTENT)
        @RequirePermission("bnk.setup.manage")
        public void removeBranch(@PathVariable UUID id) { setup.removeBranchMap(id); }

        @GetMapping("/roles")
        @RequirePermission({"bnk.access.view", "bnk.setup.manage"})
        public List<RoleMapDto> roles() { return setup.roleMaps(); }

        /** The core banking roles of a job title (in a department, or anywhere). */
        @PutMapping("/roles")
        @RequirePermission("bnk.setup.manage")
        public RoleMapDto setRoles(@Valid @RequestBody RoleMapRequest request) { return setup.setRoleMap(request); }

        @DeleteMapping("/roles/{id}")
        @ResponseStatus(HttpStatus.NO_CONTENT)
        @RequirePermission("bnk.setup.manage")
        public void removeRoles(@PathVariable UUID id) { setup.removeRoleMap(id); }

        @GetMapping("/gl")
        @RequirePermission({"bnk.gl.import", "bnk.gl.post", "bnk.setup.manage"})
        public List<GlMapDto> gl() { return setup.glMaps(); }

        @PutMapping("/gl")
        @RequirePermission("bnk.setup.manage")
        public GlMapDto setGl(@Valid @RequestBody GlMapRequest request) { return setup.setGlMap(request); }

        @DeleteMapping("/gl/{id}")
        @ResponseStatus(HttpStatus.NO_CONTENT)
        @RequirePermission("bnk.setup.manage")
        public void removeGl(@PathVariable UUID id) { setup.removeGlMap(id); }
    }

    @RestController
    @RequestMapping("/api/v1/bnk/access")
    public static class Access {

        private final AccessService access;
        private final AccessSender sender;

        public Access(AccessService access, AccessSender sender) {
            this.access = access;
            this.sender = sender;
        }

        @GetMapping("/users")
        @RequirePermission({"bnk.access.view", "bnk.access.approve"})
        public List<CoreUserDto> users(@RequestParam(required = false) CoreUserStatus status) { return access.coreUsers(status); }

        /** First load of a user that already exists in core banking. */
        @PostMapping("/users")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("bnk.setup.manage")
        public CoreUserDto register(@Valid @RequestBody RegisterCoreUserRequest request) { return access.register(request); }

        /** Raises create, enable, change and disable requests from HR joiners, movers and leavers. */
        @PostMapping("/sync")
        @RequirePermission("bnk.access.request")
        public AccessSyncDto sync(@RequestParam(required = false) LocalDate asOf) { return access.sync(asOf); }

        @GetMapping("/requests")
        @RequirePermission({"bnk.access.view", "bnk.access.approve"})
        public List<AccessRequestDto> requests(@RequestParam(required = false) AccessStatus status, @RequestParam(required = false) String staff) {
            return access.requests(status, staff);
        }

        @PostMapping("/requests")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("bnk.access.request")
        public AccessRequestDto raise(@Valid @RequestBody RaiseAccessRequest request) { return access.raise(request); }

        @PostMapping("/requests/{number}/approve")
        @RequirePermission("bnk.access.approve")
        public AccessRequestDto approve(@PathVariable String number) { return access.approve(number); }

        @PostMapping("/requests/{number}/reject")
        @RequirePermission("bnk.access.approve")
        public AccessRequestDto reject(@PathVariable String number, @Valid @RequestBody RejectAccessRequest request) { return access.reject(number, request); }

        /** Lets the next "process" send a failed request again, also when it has used all its attempts. */
        @PostMapping("/requests/{number}/retry")
        @RequirePermission("bnk.access.approve")
        public AccessRequestDto retry(@PathVariable String number) { return access.retry(number); }

        /** Sends approved (and retryable failed) requests to core banking; disables first. */
        @PostMapping("/process")
        @RequirePermission("bnk.access.approve")
        public AccessProcessDto process() { return sender.process(); }
    }

    @RestController
    @RequestMapping("/api/v1/bnk/gl")
    public static class CoreGl {

        private final CoreGlService gl;

        public CoreGl(CoreGlService gl) { this.gl = gl; }

        @GetMapping
        @RequirePermission({"bnk.gl.import", "bnk.gl.post"})
        public List<GlDayDto> list(@RequestParam LocalDate from, @RequestParam LocalDate to) { return gl.list(from, to); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("bnk.gl.import")
        public GlBatchDto importOne(@Valid @RequestBody ImportGlRequest request) { return gl.importDay(request); }

        @GetMapping("/{date}")
        @RequirePermission({"bnk.gl.import", "bnk.gl.post"})
        public GlBatchDto get(@PathVariable LocalDate date) { return gl.get(date); }

        /** Takes away a day that is not posted yet (wrong file or date), to import it again. */
        @DeleteMapping("/{date}")
        @ResponseStatus(HttpStatus.NO_CONTENT)
        @RequirePermission("bnk.gl.import")
        public void remove(@PathVariable LocalDate date) { gl.remove(date); }

        @PostMapping("/{date}/post")
        @RequirePermission("bnk.gl.post")
        public GlBatchDto post(@PathVariable LocalDate date) { return gl.post(date); }
    }
}
