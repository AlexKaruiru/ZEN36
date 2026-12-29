package com.zen36.edms.application;

import com.zen36.edms.domain.*;
import jakarta.validation.constraints.*;
import java.io.InputStream;
import java.nio.file.Path;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.util.Comparator;
import java.util.List;
import java.util.UUID;

/** Bodies and answers of the document routes, as in the contract. */
public final class EdmsDtos {

    private EdmsDtos() { }

    public record CreateFolderRequest(@NotNull String name, UUID parentId) { }

    public record FolderDto(UUID id, UUID parentId, String name, String path) {
        static FolderDto of(Folder f) {
            return new FolderDto(f.getId(), f.getParentId(), f.getName(), f.getPath());
        }
    }

    /** Metadata sent with the file (multipart form fields). Link: the record it is attached to at once. */
    public record UploadDocumentRequest(String title, UUID folderId, String category, List<String> tags, LocalDate retainUntil, String comment, LinkRequest link) { }

    /** FolderId null: in no folder. */
    public record UpdateDocumentRequest(@NotNull String title, String category, List<String> tags, UUID folderId) { }

    public record LinkRequest(@NotNull String module, @NotNull String recordType, @NotNull String recordId) { }

    public record LegalHoldRequest(boolean hold) { }

    public record RetentionRequest(@NotNull LocalDate retainUntil) { }

    public record DocumentSearch(UUID folderId, String module, String recordType, String recordId, String text, String tag, boolean includeArchived) { }

    public record DocumentVersionDto(int versionNo, String fileName, String contentType, long sizeBytes, String sha256, String comment, String createdBy,
                           OffsetDateTime createdAt) {
        static DocumentVersionDto of(DocumentVersion v) {
            return new DocumentVersionDto(v.getVersionNo(), v.getFileName(), v.getContentType(), v.getSizeBytes(), v.getSha256(), v.getComment(), v.getCreatedBy(), v.getCreatedAt());
        }
    }

    public record DocumentLinkDto(UUID id, String module, String recordType, String recordId) {
        static DocumentLinkDto of(DocumentLink l) {
            return new DocumentLinkDto(l.getId(), l.getModule(), l.getRecordType(), l.getRecordId());
        }
    }

    public record DocumentDto(UUID id, String number, String title, UUID folderId, String category, List<String> tags, LocalDate retainUntil, boolean legalHold,
                           OffsetDateTime archivedAt, int currentVersion, String createdBy, OffsetDateTime createdAt, List<DocumentVersionDto> versions,
                           List<DocumentLinkDto> links) {
        static DocumentDto of(Document d) {
            return new DocumentDto(d.getId(), d.getNumber(), d.getTitle(), d.getFolderId(), d.getCategory(), d.getTags(), d.getRetainUntil(), d.isLegalHold(),
                d.getArchivedAt(), d.getCurrentVersion(), d.getCreatedBy(), d.getCreatedAt(),
                d.getVersions().stream().sorted(Comparator.comparing(DocumentVersion::getVersionNo).reversed()).map(DocumentVersionDto::of).toList(),
                d.getLinks().stream().map(DocumentLinkDto::of).toList());
        }
    }

    /** An upload as the API received it. */
    public record FileUpload(InputStream content, String fileName, String contentType, long size) { }

    public record Download(Path content, String fileName, String contentType) { }
}
