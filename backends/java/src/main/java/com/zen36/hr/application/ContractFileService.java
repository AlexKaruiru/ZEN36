package com.zen36.hr.application;

import com.zen36.hr.application.StaffContractDtos.ContractFileDto;
import com.zen36.hr.domain.ContractFile;
import com.zen36.hr.domain.HrErrors;
import com.zen36.hr.domain.StaffContract;
import com.zen36.infrastructure.persistence.Store;
import java.io.InputStream;
import java.nio.file.Path;
import java.util.List;
import java.util.UUID;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Contract templates and signed copies. Kept here and not in Documents: only who may see staff records may see them. */
// Not yet: filling a template in with the person's details (HR-62), a virus scan.
@Service
@Transactional
public class ContractFileService {

    /** A file as it comes in. */
    public record Upload(String fileName, String contentType, long size, InputStream content) { }

    /** A file as it goes out. */
    public record Download(Path content, String contentType, String fileName) { }

    private final Store store;
    private final ContractFileStore files;
    private final LeaveService leave;

    ContractFileService(Store store, ContractFileStore files, LeaveService leave) {
        this.store = store;
        this.files = files;
        this.leave = leave;
    }

    @Transactional(readOnly = true)
    public List<ContractFileDto> templates() {
        return store.list(ContractFile.class, "select f from ContractFile f where f.contractId is null order by lower(f.name), f.createdAt").stream().map(ContractFileService::dto).toList();
    }

    public ContractFileDto addTemplate(String name, Upload u) { return keep(ContractFile.template(name, u.fileName(), u.contentType(), u.size()), u); }

    /** Also for contracts that are history: papers are often scanned later. */
    public ContractFileDto addToContract(UUID contractId, Upload u) {
        var contract = store.find(StaffContract.class, contractId);
        if (contract == null) {
            throw HrErrors.notFound("The contract").toException();
        }
        checkNotOwn(contract);
        return keep(ContractFile.signedCopy(contract, u.fileName(), u.contentType(), u.size()), u);
    }

    @Transactional(readOnly = true)
    public Download open(UUID id) {
        var file = find(id);
        var content = files.open(id);
        if (content == null) {
            throw HrErrors.notFound("The file").toException();
        }
        return new Download(content, file.getContentType(), file.getFileName());
    }

    public void remove(UUID id) {
        var file = find(id);
        if (file.getContractId() != null) {
            checkNotOwn(store.find(StaffContract.class, file.getContractId()));
        }
        store.remove(file);
        store.flush();
        files.deleteWithTransaction(id);
    }

    static ContractFileDto dto(ContractFile f) { return new ContractFileDto(f.getId(), f.getName(), f.getFileName(), f.getSizeBytes(), f.getCreatedBy(), f.getCreatedAt()); }

    private ContractFile find(UUID id) {
        var file = store.find(ContractFile.class, id);
        if (file == null) {
            throw HrErrors.notFound("The file").toException();
        }
        return file;
    }

    private void checkNotOwn(StaffContract contract) {
        if (leave.isMe(contract.getEmployeeId())) {
            throw HrErrors.OWN_RECORD.toException();
        }
    }

    private ContractFileDto keep(ContractFile file, Upload upload) {
        if (!files.isReady()) {
            throw HrErrors.invalid("Files cannot be kept yet: no folder is set (Hr:StoragePath).").toException();
        }
        files.saveWithTransaction(file.getId(), upload.content());
        store.add(file);
        store.flush();
        return dto(file);
    }
}
