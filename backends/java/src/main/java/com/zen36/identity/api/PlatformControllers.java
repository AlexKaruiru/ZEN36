package com.zen36.identity.api;

import com.zen36.identity.application.IdentityDtos.ApprovalDecisionRequest;
import com.zen36.identity.application.IdentityDtos.BrandDto;
import com.zen36.identity.application.IdentityDtos.CompanyDto;
import com.zen36.identity.application.IdentityDtos.SetCompanyRequest;
import com.zen36.identity.application.MailService;
import com.zen36.identity.application.MailService.MailDto;
import com.zen36.identity.application.MailService.MailSetupDto;
import com.zen36.identity.application.NotificationService;
import com.zen36.identity.application.NotificationService.*;
import com.zen36.identity.application.OrganisationService;
import com.zen36.identity.application.SettingsService;
import com.zen36.identity.application.SettingsService.ChangeSettingsRequest;
import com.zen36.identity.application.SettingsService.SettingChangeDto;
import com.zen36.identity.application.SettingsService.SettingsDto;
import com.zen36.identity.domain.IdentityErrors;
import com.zen36.identity.domain.MailMessage;
import com.zen36.infrastructure.notifications.WaitingApprovals;
import com.zen36.infrastructure.notifications.WaitingApprovals.Waiting;
import com.zen36.infrastructure.security.AllowAnonymous;
import com.zen36.infrastructure.security.RequirePermission;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.util.List;
import java.util.UUID;
import org.springframework.http.ContentDisposition;
import org.springframework.http.HttpHeaders;
import org.springframework.http.HttpStatus;
import org.springframework.http.MediaType;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.PutMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.ResponseStatus;
import org.springframework.web.bind.annotation.RestController;
import org.springframework.web.multipart.MultipartFile;

/** What every module shares: company details, settings, mail, notifications and the waiting list; same routes and permissions as in .NET. */
public final class PlatformControllers {

    private PlatformControllers() { }

    /** Read by the web server for the sign-in page, the menu and the browser tab. */
    @RestController
    @RequestMapping("/api/v1/iam/brand")
    public static class Brand {
        private final OrganisationService organisation;

        public Brand(OrganisationService organisation) { this.organisation = organisation; }

        @AllowAnonymous
        @GetMapping
        public BrandDto get() { return organisation.brand(); }
    }

    /** Everyone who signs in may read it: they print papers. */
    @RestController
    @RequestMapping("/api/v1/iam/company")
    public static class Company {
        private final OrganisationService organisation;

        public Company(OrganisationService organisation) { this.organisation = organisation; }

        @GetMapping
        public CompanyDto get() { return organisation.company(); }

        @PutMapping
        @RequirePermission("core.org.manage")
        public CompanyDto set(@RequestBody SetCompanyRequest request) { return organisation.setCompany(request); }
    }

    /** Being signed in is enough: only what the user may decide on, or entered, is in it. */
    @RestController
    @RequestMapping("/api/v1/iam/approvals")
    public static class Approvals {
        private final WaitingApprovals approvals;

        public Approvals(WaitingApprovals approvals) { this.approvals = approvals; }

        @GetMapping
        public List<Waiting> list(@RequestParam(defaultValue = "false") boolean mine) { return approvals.list(mine); }
    }

    /** A change applies at once when approved, without a restart. */
    @RestController
    @RequestMapping("/api/v1/iam/settings")
    public static class Settings {
        private final SettingsService settings;

        public Settings(SettingsService settings) { this.settings = settings; }

        @GetMapping
        @RequirePermission({"core.settings.view", "core.settings.edit", "core.settings.approve"})
        public SettingsDto get() { return settings.get(); }

        @PutMapping
        @RequirePermission("core.settings.edit")
        public SettingsDto change(@RequestBody ChangeSettingsRequest request) { return settings.change(request); }

        @GetMapping("/changes")
        @RequirePermission({"core.settings.view", "core.settings.edit", "core.settings.approve"})
        public List<SettingChangeDto> changes(@RequestParam(required = false) String key) { return settings.history(key); }

        @PostMapping("/changes/{id}/approve")
        @RequirePermission("core.settings.approve")
        public SettingChangeDto approve(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest decision) { return settings.decide(id, true, decision); }

        @PostMapping("/changes/{id}/reject")
        @RequirePermission("core.settings.approve")
        public SettingChangeDto reject(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest decision) { return settings.decide(id, false, decision); }
    }

    /** The signed-in user's own; being signed in is enough. */
    @RestController
    @RequestMapping("/api/v1/iam/notifications")
    public static class Notifications {
        private final NotificationService notifications;

        public Notifications(NotificationService notifications) { this.notifications = notifications; }

        @GetMapping
        public List<NotificationDto> list(@RequestParam(defaultValue = "false") boolean unread, @RequestParam(required = false) Integer take) { return notifications.list(unread, take); }

        @GetMapping("/count")
        public NotificationCountDto count() { return notifications.count(); }

        @PostMapping("/read")
        public NotificationCountDto read(@RequestBody MarkReadRequest request) { return notifications.markRead(request.ids()); }

        @GetMapping("/preferences")
        public NotificationPreferencesDto preferences() { return notifications.preferences(); }

        @PutMapping("/preferences")
        public NotificationPreferencesDto setPreferences(@RequestBody NotificationPreferencesRequest request) { return notifications.setPreferences(request); }
    }

    /** Without core.mail.view a user sees only what they sent. */
    @RestController
    @RequestMapping("/api/v1/iam/mail")
    @RequirePermission({"core.mail.send", MailService.SEE_ALL})
    public static class Mail {
        private final MailService mail;

        public Mail(MailService mail) { this.mail = mail; }

        @GetMapping("/setup")
        public MailSetupDto setup() { return mail.setup(); }

        @GetMapping
        public List<MailDto> list(@RequestParam(required = false) String reference, @RequestParam(required = false) Integer take) { return mail.list(reference, take); }

        @PostMapping(consumes = MediaType.MULTIPART_FORM_DATA_VALUE)
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("core.mail.send")
        public MailDto send(@RequestParam(required = false) String to, @RequestParam(required = false) String subject, @RequestParam(required = false) String body,
                            @RequestParam(required = false) String reference, @RequestParam(required = false) MultipartFile file) throws IOException {
            var fits = file != null && file.getSize() <= MailMessage.MAX_FILE; // one that is too large is not read into memory, and refused like none
            return mail.send(to, subject, body, reference, file == null ? null : file.getOriginalFilename(), fits ? file.getBytes() : new byte[0]);
        }

        @GetMapping("/{id}/file")
        public ResponseEntity<byte[]> file(@PathVariable UUID id) {
            var message = mail.get(id);
            if (message.getFile() == null) {
                throw IdentityErrors.mailNotFound(id).toException(); // a notice has none
            }
            return ResponseEntity.ok().contentType(MediaType.APPLICATION_PDF).header(HttpHeaders.CONTENT_DISPOSITION,
                ContentDisposition.attachment().filename(message.getFileName(), StandardCharsets.UTF_8).build().toString()).body(message.getFile());
        }

        @PostMapping("/{id}/retry")
        @RequirePermission("core.mail.send")
        public MailDto retry(@PathVariable UUID id) { return mail.retry(id); }
    }
}
