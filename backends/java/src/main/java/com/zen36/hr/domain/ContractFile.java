package com.zen36.hr.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.util.List;
import java.util.UUID;

/**
 * A paper: the company's contract form with its letterhead, stamp or watermark (a template), or the signed copy of one contract. The bytes lie in the store
 * under its id. It is added or removed, never changed.
 */
@Entity
@Table(name = "contract_files", schema = "hr")
public class ContractFile extends AuditableEntity {

    private static final int MAX_NAME = 200;
    private static final int MAX_TYPE = 100;
    private static final int MOST_MEGABYTES = 25;
    private static final long MEGABYTE = 1024L * 1024;
    private static final List<String> KINDS = List.of(".pdf", ".png", ".jpg", ".jpeg", ".doc", ".docx", ".odt");

    /** Null: a template. */
    @Column(name = "contract_id")
    private UUID contractId;

    /** What a template is called. */
    @Column(name = "name", length = 200)
    private String name;

    @Column(name = "file_name", nullable = false, length = 200)
    private String fileName;

    @Column(name = "content_type", nullable = false, length = 100)
    private String contentType;

    @Column(name = "size_bytes", nullable = false)
    private long sizeBytes;

    protected ContractFile() { }

    public static ContractFile template(String name, String fileName, String contentType, long sizeBytes) {
        var title = HrErrors.text(name, MAX_NAME, HrErrors.invalid("A template needs a name of up to " + MAX_NAME + " characters."));
        return create(null, title, fileName, contentType, sizeBytes);
    }

    public static ContractFile signedCopy(StaffContract contract, String fileName, String contentType, long sizeBytes) {
        return create(contract.getId(), null, fileName, contentType, sizeBytes);
    }

    private static ContractFile create(UUID contractId, String name, String said, String contentType, long sizeBytes) {
        var file = said == null ? "" : said.substring(Math.max(said.lastIndexOf('/'), said.lastIndexOf('\\')) + 1).strip();
        if (file.length() > MAX_NAME || file.chars().anyMatch(Character::isISOControl) || KINDS.stream().noneMatch(file.toLowerCase()::endsWith)) {
            throw HrErrors.invalid("Choose a PDF, a picture (PNG, JPG) or a Word document, with a file name of up to " + MAX_NAME + " characters.").toException();
        }
        if (sizeBytes > MOST_MEGABYTES * MEGABYTE) {
            throw HrErrors.invalid("The file is larger than " + MOST_MEGABYTES + " MB.").toException();
        }
        if (sizeBytes == 0) {
            throw HrErrors.invalid("The file is empty.").toException();
        }
        var made = new ContractFile();
        made.contractId = contractId;
        made.name = name;
        made.fileName = file;
        made.contentType = contentType == null || contentType.isEmpty() || contentType.length() > MAX_TYPE ? "application/octet-stream" : contentType;
        made.sizeBytes = sizeBytes;
        return made;
    }

    public UUID getContractId() { return contractId; }

    public String getName() { return name; }

    public String getFileName() { return fileName; }

    public String getContentType() { return contentType; }

    public long getSizeBytes() { return sizeBytes; }
}
