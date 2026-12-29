package com.zen36.edms.api;

import com.zen36.edms.application.EdmsDtos.*;
import com.zen36.edms.application.EdmsService;
import com.zen36.edms.domain.EdmsErrors;
import com.zen36.infrastructure.api.FileAnswer;
import com.zen36.infrastructure.security.RequirePermission;
import jakarta.validation.Valid;
import java.io.IOException;
import java.time.LocalDate;
import java.util.List;
import java.util.UUID;
import org.springframework.core.io.Resource;
import org.springframework.http.HttpStatus;
import org.springframework.http.ResponseEntity;
import org.springframework.util.MultiValueMap;
import org.springframework.web.bind.annotation.*;
import org.springframework.web.multipart.MultipartFile;

/** The document routes of the contract. */
public final class EdmsControllers {

    private EdmsControllers() { }

    @RestController
    @RequestMapping("/api/v1/edms/folders")
    public static class Folders {

        private final EdmsService edms;

        public Folders(EdmsService edms) { this.edms = edms; }

        @GetMapping
        @RequirePermission("edms.documents.view")
        public List<FolderDto> list() { return edms.folders(); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("edms.documents.manage")
        public FolderDto create(@Valid @RequestBody CreateFolderRequest request) { return edms.createFolder(request); }
    }

    @RestController
    @RequestMapping("/api/v1/edms/documents")
    public static class Documents {

        private final EdmsService edms;

        public Documents(EdmsService edms) { this.edms = edms; }

        @GetMapping
        @RequirePermission("edms.documents.view")
        public List<DocumentDto> search(@RequestParam(required = false) UUID folderId, @RequestParam(required = false) String module,
            @RequestParam(required = false) String recordType, @RequestParam(required = false) String recordId, @RequestParam(required = false) String text,
            @RequestParam(required = false) String tag, @RequestParam(defaultValue = "false") boolean includeArchived) {
            return edms.search(new DocumentSearch(folderId, module, recordType, recordId, text, tag, includeArchived));
        }

        @GetMapping("/{id}")
        @RequirePermission("edms.documents.view")
        public DocumentDto get(@PathVariable UUID id) { return edms.get(id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("edms.documents.upload")
        public DocumentDto upload(@RequestParam(required = false) MultipartFile file, @RequestParam(required = false) String title, @RequestParam(required = false) UUID folderId,
                                  @RequestParam(required = false) String category, @RequestParam MultiValueMap<String, String> form, @RequestParam(required = false) LocalDate retainUntil,
                                  @RequestParam(required = false) String comment, @RequestParam(required = false) String module, @RequestParam(required = false) String recordType,
                                  @RequestParam(required = false) String recordId) throws IOException {
            checkGiven(file);
            // Tags from the raw form: Spring would split one that has a comma in it.
            var request = new UploadDocumentRequest(title, folderId, category, form.get("tags"), retainUntil, comment, module == null || module.isBlank() ? null : new LinkRequest(module, recordType, recordId));
            try (var content = file.getInputStream()) {
                return edms.upload(request, new FileUpload(content, file.getOriginalFilename(), file.getContentType(), file.getSize()));
            }
        }

        private static void checkGiven(MultipartFile file) {
            if (file == null) {
                throw EdmsErrors.FILE_EMPTY.toException();
            }
        }

        @PostMapping("/{id}/versions")
        @RequirePermission("edms.documents.upload")
        public DocumentDto addVersion(@PathVariable UUID id, @RequestParam(required = false) MultipartFile file, @RequestParam(required = false) String comment) throws IOException {
            checkGiven(file);
            try (var content = file.getInputStream()) {
                return edms.addVersion(id, comment, new FileUpload(content, file.getOriginalFilename(), file.getContentType(), file.getSize()));
            }
        }

        /** The file of a version (latest when version is not given), as an attachment. */
        @GetMapping("/{id}/content")
        @RequirePermission("edms.documents.view")
        public ResponseEntity<Resource> download(@PathVariable UUID id, @RequestParam(required = false) Integer version) {
            var found = edms.download(id, version);
            return FileAnswer.of(found.content(), found.contentType(), found.fileName());
        }

        @PutMapping("/{id}")
        @RequirePermission("edms.documents.manage")
        public DocumentDto update(@PathVariable UUID id, @Valid @RequestBody UpdateDocumentRequest request) { return edms.update(id, request); }

        /** Attach the document to a record in any module. */
        @PostMapping("/{id}/links")
        @RequirePermission("edms.documents.manage")
        public DocumentDto link(@PathVariable UUID id, @Valid @RequestBody LinkRequest request) { return edms.link(id, request); }

        @DeleteMapping("/{id}/links/{linkId}")
        @RequirePermission("edms.documents.manage")
        public DocumentDto unlink(@PathVariable UUID id, @PathVariable UUID linkId) { return edms.unlink(id, linkId); }

        @PostMapping("/{id}/legal-hold")
        @RequirePermission("edms.legal_hold")
        public DocumentDto legalHold(@PathVariable UUID id, @Valid @RequestBody LegalHoldRequest request) { return edms.setLegalHold(id, request); }

        /** Set or extend (never shorten) how long the document must be kept. */
        @PostMapping("/{id}/retention")
        @RequirePermission("edms.documents.manage")
        public DocumentDto retain(@PathVariable UUID id, @Valid @RequestBody RetentionRequest request) { return edms.retain(id, request); }

        /** Hide the document (files are kept). Refused under legal hold or inside the retention period. */
        @PostMapping("/{id}/archive")
        @RequirePermission("edms.documents.manage")
        public DocumentDto archive(@PathVariable UUID id) { return edms.archive(id); }
    }
}
