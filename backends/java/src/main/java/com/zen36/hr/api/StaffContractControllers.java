package com.zen36.hr.api;

import com.zen36.hr.application.ContractFileService;
import com.zen36.hr.application.StaffContractDtos.*;
import com.zen36.hr.application.StaffContractService;
import com.zen36.hr.application.SuspensionService;
import com.zen36.hr.domain.HrErrors;
import com.zen36.infrastructure.api.FileAnswer;
import com.zen36.infrastructure.security.RequirePermission;
import jakarta.validation.Valid;
import java.io.IOException;
import java.io.InputStream;
import java.util.List;
import java.util.UUID;
import org.springframework.core.io.Resource;
import org.springframework.http.HttpStatus;
import org.springframework.http.MediaType;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.*;
import org.springframework.web.multipart.MultipartFile;

/** Contracts and suspensions of staff. */
public final class StaffContractControllers {

    private StaffContractControllers() { }

    @RestController
    @RequestMapping("/api/v1/hr/contracts")
    public static class StaffContracts {

        private final StaffContractService contracts;

        public StaffContracts(StaffContractService contracts) { this.contracts = contracts; }

        @GetMapping
        @RequirePermission("hr.employees.view")
        public StaffContractsDto list(@RequestParam(required = false) String employee) { return contracts.list(employee); }

        /** The first contract, or the next one: a renewal or new terms. */
        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("hr.employees.edit")
        public StaffContractDto add(@Valid @RequestBody AddStaffContractRequest request) { return contracts.add(request); }

        @PutMapping("/{id}")
        @RequirePermission("hr.employees.edit")
        public StaffContractDto change(@PathVariable UUID id, @Valid @RequestBody ChangeStaffContractRequest request) { return contracts.change(id, request); }

        /** The probation is passed. */
        @PostMapping("/{id}/confirm")
        @RequirePermission("hr.employees.edit")
        public StaffContractDto confirm(@PathVariable UUID id, @Valid @RequestBody ConfirmStaffContractRequest request) { return contracts.confirm(id, request); }

        /** Entered by mistake. */
        @PostMapping("/{id}/cancel")
        @RequirePermission("hr.employees.edit")
        public StaffContractDto cancel(@PathVariable UUID id, @Valid @RequestBody CancelRecordRequest request) { return contracts.cancel(id, request); }
    }

    /** Contract templates and signed copies. */
    @RestController
    @RequestMapping("/api/v1/hr")
    public static class ContractFiles {

        private final ContractFileService files;

        public ContractFiles(ContractFileService files) { this.files = files; }

        @GetMapping("/contract-templates")
        @RequirePermission("hr.employees.view")
        public List<ContractFileDto> templates() { return files.templates(); }

        @PostMapping(path = "/contract-templates", consumes = MediaType.MULTIPART_FORM_DATA_VALUE)
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("hr.employees.edit")
        public ContractFileDto addTemplate(@RequestParam(required = false) String name, @RequestParam(required = false) MultipartFile file) throws IOException {
            try (var content = given(file).getInputStream()) {
                return files.addTemplate(name, upload(file, content));
            }
        }

        @PostMapping(path = "/contracts/{id}/files", consumes = MediaType.MULTIPART_FORM_DATA_VALUE)
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("hr.employees.edit")
        public ContractFileDto addSignedCopy(@PathVariable UUID id, @RequestParam(required = false) MultipartFile file) throws IOException {
            try (var content = given(file).getInputStream()) {
                return files.addToContract(id, upload(file, content));
            }
        }

        /** Always as a download: nothing uploaded runs in the browser. */
        @GetMapping("/contract-files/{id}")
        @RequirePermission("hr.employees.view")
        public ResponseEntity<Resource> file(@PathVariable UUID id) {
            var found = files.open(id);
            return FileAnswer.of(found.content(), found.contentType(), found.fileName());
        }

        @DeleteMapping("/contract-files/{id}")
        @ResponseStatus(HttpStatus.NO_CONTENT)
        @RequirePermission("hr.employees.edit")
        public void remove(@PathVariable UUID id) { files.remove(id); }

        private static MultipartFile given(MultipartFile file) {
            if (file == null) {
                throw HrErrors.invalid("Choose a file.").toException();
            }
            return file;
        }

        private static ContractFileService.Upload upload(MultipartFile file, InputStream content) {
            return new ContractFileService.Upload(file.getOriginalFilename(), file.getContentType(), file.getSize(), content);
        }
    }

    @RestController
    @RequestMapping("/api/v1/hr/suspensions")
    public static class Suspensions {

        private final SuspensionService suspensions;

        public Suspensions(SuspensionService suspensions) { this.suspensions = suspensions; }

        @GetMapping
        @RequirePermission("hr.leaving.view")
        public List<SuspensionRowDto> list() { return suspensions.list(); }

        @GetMapping("/{id}")
        @RequirePermission("hr.leaving.view")
        public SuspensionDto get(@PathVariable UUID id) { return suspensions.get(id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("hr.leaving.manage")
        public SuspensionDto suspend(@Valid @RequestBody SuspendRequest request) { return suspensions.suspend(request); }

        @PutMapping("/{id}")
        @RequirePermission("hr.leaving.manage")
        public SuspensionDto change(@PathVariable UUID id, @Valid @RequestBody ChangeSuspensionRequest request) { return suspensions.change(id, request); }

        /** The last day of it, and what came out. */
        @PostMapping("/{id}/end")
        @RequirePermission("hr.leaving.manage")
        public SuspensionDto end(@PathVariable UUID id, @Valid @RequestBody EndSuspensionRequest request) { return suspensions.end(id, request); }

        /** Entered by mistake. */
        @PostMapping("/{id}/cancel")
        @RequirePermission("hr.leaving.manage")
        public SuspensionDto cancel(@PathVariable UUID id, @Valid @RequestBody CancelRecordRequest request) { return suspensions.cancel(id, request); }
    }
}
