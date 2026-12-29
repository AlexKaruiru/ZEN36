package com.zen36.desk.api;

import com.zen36.desk.application.*;
import com.zen36.desk.application.DeskDtos.*;
import com.zen36.desk.domain.DeskErrors;
import com.zen36.desk.domain.Severity;
import com.zen36.infrastructure.security.RequirePermission;
import jakarta.validation.Valid;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.time.LocalDate;
import java.util.List;
import java.util.UUID;
import org.springframework.core.io.FileSystemResource;
import org.springframework.core.io.Resource;
import org.springframework.http.ContentDisposition;
import org.springframework.http.HttpHeaders;
import org.springframework.http.HttpStatus;
import org.springframework.http.InvalidMediaTypeException;
import org.springframework.http.MediaType;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.*;
import org.springframework.web.multipart.MultipartFile;

/** The staff ticket routes of the contract. */
public final class DeskControllers {

    private static final String MANAGE = "desk.setup.manage";

    private DeskControllers() { }

    /** Tickets between staff. Each user sees those they are part of; all with desk.tickets.manage_all. */
    @RestController
    @RequestMapping("/api/v1/desk/tickets")
    @RequirePermission({TicketService.USE, TicketService.MANAGE_ALL})
    public static class StaffTickets {

        private final TicketService tickets;

        public StaffTickets(TicketService tickets) { this.tickets = tickets; }

        @GetMapping
        public List<StaffTicketSummaryDto> list(@RequestParam(defaultValue = "false") boolean withClosed) { return tickets.list(withClosed); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        public StaffTicketDto create(@Valid @RequestBody StaffTicketRequest request) { return tickets.create(request); }

        @GetMapping("/{id}")
        public StaffTicketDto get(@PathVariable UUID id) { return tickets.get(id); }

        /** By whoever made it. Another severity gives new deadlines, counted from the start. */
        @PutMapping("/{id}")
        public StaffTicketDto edit(@PathVariable UUID id, @Valid @RequestBody StaffTicketRequest request) { return tickets.edit(id, request); }

        @DeleteMapping("/{id}")
        @ResponseStatus(HttpStatus.NO_CONTENT)
        public void delete(@PathVariable UUID id) { tickets.delete(id); }

        @PostMapping("/{id}/assign")
        public StaffTicketDto assign(@PathVariable UUID id, @Valid @RequestBody AssignStaffTicketRequest request) { return tickets.assign(id, request); }

        /** To one of the stages in its moves: starts, solves, opens again or closes it, by what the stage means. */
        @PostMapping("/{id}/move")
        public StaffTicketDto move(@PathVariable UUID id, @Valid @RequestBody MoveStaffTicketRequest request) { return tickets.move(id, request); }

        @PostMapping("/{id}/comments")
        @ResponseStatus(HttpStatus.CREATED)
        public StaffTicketCommentDto comment(@PathVariable UUID id, @Valid @RequestBody StaffTicketTextRequest request) { return tickets.comment(id, request.text()); }

        @PostMapping(path = "/{id}/files", consumes = MediaType.MULTIPART_FORM_DATA_VALUE)
        @ResponseStatus(HttpStatus.CREATED)
        public StaffTicketFileDto addFile(@PathVariable UUID id, @RequestParam(required = false) MultipartFile file, @RequestParam(required = false) UUID commentId) throws IOException {
            if (file == null) {
                throw DeskErrors.invalid("Choose a file.").toException();
            }
            try (var content = file.getInputStream()) {
                return tickets.addFile(id, commentId, new TicketService.Upload(file.getOriginalFilename(), file.getContentType(), file.getSize(), content));
            }
        }

        @GetMapping("/{id}/files/{fileId}")
        public ResponseEntity<Resource> file(@PathVariable UUID id, @PathVariable UUID fileId) {
            var found = tickets.file(id, fileId);
            return ResponseEntity.ok().contentType(type(found.contentType()))
                .header(HttpHeaders.CONTENT_DISPOSITION, ContentDisposition.attachment().filename(found.fileName(), StandardCharsets.UTF_8).build().toString()).body(new FileSystemResource(found.content()));
        }

        /** As the browser of the sender said it, when it says anything. */
        private static MediaType type(String said) {
            try {
                return MediaType.parseMediaType(said);
            } catch (InvalidMediaTypeException e) {
                return MediaType.APPLICATION_OCTET_STREAM;
            }
        }

        @DeleteMapping("/{id}/files/{fileId}")
        @ResponseStatus(HttpStatus.NO_CONTENT)
        public void removeFile(@PathVariable UUID id, @PathVariable UUID fileId) { tickets.removeFile(id, fileId); }
    }

    /** What tickets are about, how severe they can be, and when people work. */
    @RestController
    @RequestMapping("/api/v1/desk")
    public static class DeskSetup {

        private final DeskSetupService setup;

        public DeskSetup(DeskSetupService setup) { this.setup = setup; }

        @GetMapping("/choices")
        @RequirePermission({TicketService.USE, TicketService.MANAGE_ALL, MANAGE})
        public DeskChoicesDto choices() { return setup.choices(); }

        @GetMapping("/categories")
        @RequirePermission(MANAGE)
        public List<DeskCategoryDto> categories() { return setup.categories(); }

        @PostMapping("/categories")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission(MANAGE)
        public DeskCategoryDto addCategory(@Valid @RequestBody DeskCategoryRequest request) { return setup.saveCategory(null, request); }

        @PutMapping("/categories/{id}")
        @RequirePermission(MANAGE)
        public DeskCategoryDto changeCategory(@PathVariable UUID id, @Valid @RequestBody DeskCategoryRequest request) { return setup.saveCategory(id, request); }

        @GetMapping("/stages")
        @RequirePermission(MANAGE)
        public List<TicketStageDto> stages() { return setup.stages(); }

        @PutMapping("/stages")
        @RequirePermission(MANAGE)
        public List<TicketStageDto> setStages(@RequestBody List<TicketStageRequest> request) { return setup.setStages(request); }

        @PutMapping("/severities/{severity}")
        @RequirePermission(MANAGE)
        public SeverityLevelDto changeSeverity(@PathVariable Severity severity, @Valid @RequestBody SeverityLevelRequest request) { return setup.setSeverity(severity, request); }

        @GetMapping("/working-hours")
        @RequirePermission(MANAGE)
        public WorkingHoursDto workingHours() { return setup.workingHours(); }

        @PutMapping("/working-hours")
        @RequirePermission(MANAGE)
        public WorkingHoursDto setWorkingHours(@RequestBody WorkingHoursRequest request) { return setup.setWorkingHours(request); }
    }

    @RestController
    @RequestMapping("/api/v1/desk/performance")
    public static class DeskPerformance {

        private final DeskPerformanceService performance;

        public DeskPerformance(DeskPerformanceService performance) { this.performance = performance; }

        /** Tickets solved between two days, per person, best first. */
        @GetMapping
        @RequirePermission(DeskPerformanceService.PERMISSION)
        public List<StaffPerformanceDto> rank(@RequestParam LocalDate from, @RequestParam LocalDate to) { return performance.rank(from, to); }
    }
}
