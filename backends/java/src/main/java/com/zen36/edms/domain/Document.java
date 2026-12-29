package com.zen36.edms.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.longer;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.util.ArrayList;
import java.util.Collections;
import java.util.List;
import java.util.Locale;
import java.util.UUID;
import java.util.regex.Pattern;
import org.hibernate.annotations.JdbcTypeCode;
import org.hibernate.type.SqlTypes;

/** A document: metadata plus versions (each version is an immutable file, stored by its SHA-256). Nothing is ever deleted:
 * archiving hides a document, and is refused while it is under legal hold or inside its retention period. */
@Entity
@Table(name = "documents", schema = "edms")
public class Document extends AuditableEntity {

    private static final int MAX_TAGS = 20;
    private static final Pattern MODULE = Pattern.compile("[a-z0-9.]{1,20}");

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    @Column(name = "title", nullable = false, length = 200)
    private String title;

    @Column(name = "folder_id")
    private UUID folderId;

    @Column(name = "category", length = 50)
    private String category;

    @Column(name = "retain_until")
    private LocalDate retainUntil;

    @Column(name = "legal_hold", nullable = false)
    private boolean legalHold;

    @Column(name = "archived_at")
    private OffsetDateTime archivedAt;

    @Column(name = "current_version", nullable = false)
    private int currentVersion;

    @JdbcTypeCode(SqlTypes.ARRAY)
    @Column(name = "tags", nullable = false, columnDefinition = "text[]")
    private List<String> tags = new ArrayList<>();

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST)
    private final List<DocumentVersion> versions = new ArrayList<>();

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST, orphanRemoval = true)
    @OrderBy("createdAt, id")
    private final List<DocumentLink> links = new ArrayList<>();

    protected Document() { }

    public Document(String number, String title, Folder folder, String category, List<String> tags, LocalDate retainUntil, StoredFile file, String comment) {
        this.number = number;
        this.retainUntil = retainUntil;
        moveTo(folder);
        setMetadata(title, category, tags);
        addVersion(file, comment);
    }

    public DocumentVersion version(int versionNo) { return versions.stream().filter(v -> v.getVersionNo() == versionNo).findFirst().orElse(null); }

    public final void setMetadata(String newTitle, String newCategory, List<String> newTags) {
        if (clean(newTitle) == null || longer(newTitle, 200)) {
            throw EdmsErrors.NAME_INVALID.toException();
        }
        var cleanTags = newTags == null ? List.<String>of() : newTags.stream().map(t -> t == null ? "" : t.strip().toLowerCase(Locale.ROOT)).distinct().toList();
        if (longer(newCategory, 50) || cleanTags.size() > MAX_TAGS || cleanTags.stream().anyMatch(t -> t.isEmpty() || t.length() > 50)) {
            throw EdmsErrors.METADATA_INVALID.toException();
        }
        title = newTitle.strip();
        category = clean(newCategory);
        tags = new ArrayList<>(cleanTags);
    }

    /** Null: out of every folder. */
    public final void moveTo(Folder folder) { folderId = folder == null ? null : folder.getId(); }

    public final void addVersion(StoredFile file, String comment) {
        checkNotArchived();
        if (longer(comment, 500)) {
            throw EdmsErrors.METADATA_INVALID.toException();
        }
        currentVersion++;
        versions.add(new DocumentVersion(this, currentVersion, file.fileName(), file, clean(comment)));
    }

    /** To the same record twice: nothing happens. */
    public void link(String module, String recordType, String recordId) {
        var m = module == null ? "" : module.strip().toLowerCase(Locale.ROOT);
        if (!MODULE.matcher(m).matches() || clean(recordType) == null || longer(recordType, 50) || clean(recordId) == null || longer(recordId, 100)) {
            throw EdmsErrors.LINK_INVALID.toException();
        }
        if (links.stream().noneMatch(l -> l.isFor(m, recordType.strip(), recordId.strip()))) {
            links.add(new DocumentLink(this, m, recordType.strip(), recordId.strip()));
        }
    }

    public void unlink(UUID linkId) {
        if (!links.removeIf(l -> l.getId().equals(linkId))) {
            throw EdmsErrors.linkNotFound(linkId).toException();
        }
    }

    /** Retention can be set or extended, never shortened or removed. */
    public void retain(LocalDate until) {
        if (retainUntil != null && until.isBefore(retainUntil)) {
            throw EdmsErrors.retentionShortened(number, retainUntil).toException();
        }
        retainUntil = until;
    }

    public void setLegalHold(boolean hold) { legalHold = hold; }

    public void archive(OffsetDateTime now) {
        checkNotArchived();
        if (legalHold) {
            throw EdmsErrors.underLegalHold(number).toException();
        }
        if (retainUntil != null && !retainUntil.isBefore(now.toLocalDate())) {
            throw EdmsErrors.retained(number, retainUntil).toException();
        }
        archivedAt = now;
    }

    public final void checkNotArchived() {
        if (archivedAt != null) {
            throw EdmsErrors.archived(number).toException();
        }
    }

    public List<String> getTags() { return Collections.unmodifiableList(tags); }

    public List<DocumentVersion> getVersions() { return Collections.unmodifiableList(versions); }

    public List<DocumentLink> getLinks() { return Collections.unmodifiableList(links); }

    public String getNumber() { return number; }

    public String getTitle() { return title; }

    public UUID getFolderId() { return folderId; }

    public String getCategory() { return category; }

    public LocalDate getRetainUntil() { return retainUntil; }

    public boolean isLegalHold() { return legalHold; }

    public OffsetDateTime getArchivedAt() { return archivedAt; }

    public int getCurrentVersion() { return currentVersion; }
}
