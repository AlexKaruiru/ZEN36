package com.zen36.edms.application;

import static com.zen36.sharedkernel.Checks.clean;

import com.zen36.edms.application.EdmsDtos.*;
import com.zen36.edms.domain.*;
import com.zen36.infrastructure.persistence.DocumentNumbers;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.settings.Live;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.List;
import java.util.Locale;
import java.util.UUID;
import java.util.function.Consumer;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/**
 * Documents and their files. The file goes into the content store first; if the database save then fails, the stored file is simply unreferenced
 * (it is kept by its content, so a retry uses it again).
 */
// Not yet: document permissions (per folder / per linked record); downloads are not logged.
@Service
@Transactional
public class EdmsService {

    private static final int MAX_FOUND = 200;
    private static final long MEGABYTE = 1024L * 1024L;

    private final Store store;
    private final DocumentNumbers numbers;
    private final ContentStore content;
    private final Live<EdmsOptions> options;

    EdmsService(Store store, DocumentNumbers numbers, ContentStore content, Live<EdmsOptions> options) {
        this.store = store;
        this.numbers = numbers;
        this.content = content;
        this.options = options;
    }

    @Transactional(readOnly = true)
    public List<FolderDto> folders() {
        return store.list(Folder.class, "select f from Folder f").stream().sorted(Comparator.comparing(Folder::getPath, String.CASE_INSENSITIVE_ORDER)).map(FolderDto::of).toList();
    }

    public FolderDto createFolder(CreateFolderRequest r) {
        var folder = new Folder(r.name(), folder(r.parentId()));
        var exists = EdmsErrors.folderExists(folder.getName());
        if (store.first(Folder.class, "select f from Folder f where lower(f.path) = lower(?1)", folder.getPath()) != null) {
            throw exists.toException();
        }
        store.add(folder);
        store.flushOr(exists);
        return FolderDto.of(folder);
    }

    /** Null for none. */
    private Folder folder(UUID id) {
        var folder = store.find(Folder.class, id);
        if (id != null && folder == null) {
            throw EdmsErrors.folderNotFound(id).toException();
        }
        return folder;
    }

    /** Newest first. */
    @Transactional(readOnly = true)
    public List<DocumentDto> search(DocumentSearch s) {
        var where = new ArrayList<String>();
        var values = new ArrayList<>();
        if (!s.includeArchived()) {
            where.add("d.archivedAt is null");
        }
        if (s.folderId() != null) {
            where.add("d.folderId = " + next(values, s.folderId()));
        }
        if (clean(s.module()) != null) {
            where.add("exists (select 1 from DocumentLink l where l.parent = d and l.module = " + next(values, s.module().strip().toLowerCase(Locale.ROOT))
                + (s.recordType() == null ? "" : " and l.recordType = " + next(values, s.recordType().strip())) + (s.recordId() == null ? "" : " and l.recordId = " + next(values, s.recordId().strip())) + ")");
        }
        if (clean(s.tag()) != null) {
            where.add("cast(sql('? @> array[cast(? as text)]', d.tags, " + next(values, s.tag().strip().toLowerCase(Locale.ROOT)) + ") as Boolean) = true");
        }
        if (clean(s.text()) != null) {
            var like = next(values, "%" + s.text().strip().replace("!", "!!").replace("%", "!%").replace("_", "!_") + "%");
            where.add("(d.title ilike " + like + " escape '!' or d.number ilike " + like + " escape '!')");
        }
        return store.top(Document.class, MAX_FOUND, "select d from Document d" + (where.isEmpty() ? "" : " where " + String.join(" and ", where)) + " order by d.number desc", values.toArray())
            .stream().map(DocumentDto::of).toList();
    }

    private static String next(List<Object> values, Object value) {
        values.add(value);
        return "?" + values.size();
    }

    @Transactional(readOnly = true)
    public DocumentDto get(UUID id) { return DocumentDto.of(find(id)); }

    private Document find(UUID id) { return found(id, store.find(Document.class, id)); }

    private static Document found(UUID id, Document document) {
        if (document == null) {
            throw EdmsErrors.documentNotFound(id).toException();
        }
        return document;
    }

    public DocumentDto upload(UploadDocumentRequest r, FileUpload file) {
        var folder = folder(r.folderId());
        var stored = keep(file);
        var document = new Document(numbers.next("edms", "DOC", "DOC"), r.title(), folder, r.category(), r.tags(), r.retainUntil(), stored, r.comment());
        if (r.link() != null) {
            document.link(r.link().module(), r.link().recordType(), r.link().recordId());
        }
        store.add(document);
        store.flush();
        return DocumentDto.of(document);
    }

    public DocumentDto addVersion(UUID id, String comment, FileUpload file) {
        find(id);
        var stored = keep(file); // before the document is locked: it can take a while
        return change(id, d -> d.addVersion(stored, comment));
    }

    public DocumentDto update(UUID id, UpdateDocumentRequest r) {
        var folder = folder(r.folderId());
        return change(id, d -> {
            d.checkNotArchived();
            d.moveTo(folder);
            d.setMetadata(r.title(), r.category(), r.tags());
        });
    }

    public DocumentDto link(UUID id, LinkRequest r) { return change(id, d -> d.link(r.module(), r.recordType(), r.recordId())); }

    public DocumentDto unlink(UUID id, UUID linkId) { return change(id, d -> d.unlink(linkId)); }

    public DocumentDto setLegalHold(UUID id, LegalHoldRequest r) { return change(id, d -> d.setLegalHold(r.hold())); }

    public DocumentDto retain(UUID id, RetentionRequest r) { return change(id, d -> d.retain(r.retainUntil())); }

    public DocumentDto archive(UUID id) { return change(id, d -> d.archive(OffsetDateTime.now(ZoneOffset.UTC))); }

    private DocumentDto change(UUID id, Consumer<Document> step) {
        var document = found(id, store.lock(Document.class, id));
        step.accept(document);
        store.flush();
        return DocumentDto.of(document);
    }

    /** version null: the latest. */
    @Transactional(readOnly = true)
    public Download download(UUID id, Integer version) {
        var document = find(id);
        var wanted = version == null ? document.getCurrentVersion() : version;
        var found = document.version(wanted);
        if (found == null) {
            throw EdmsErrors.versionNotFound(document.getNumber(), wanted).toException();
        }
        var file = content.open(found.getSha256());
        if (file == null) {
            throw EdmsErrors.contentMissing(document.getNumber(), wanted).toException();
        }
        return new Download(file, found.getFileName(), found.getContentType());
    }

    private StoredFile keep(FileUpload file) {
        var o = options.get();
        if (o.storagePath() == null) {
            throw EdmsErrors.STORAGE_NOT_SET.toException();
        }
        var path = file.fileName() == null ? "" : file.fileName().replace('\\', '/');
        var name = path.substring(path.lastIndexOf('/') + 1).strip();
        if (name.isEmpty() || name.length() > 255) {
            throw EdmsErrors.METADATA_INVALID.toException();
        }
        var extension = name.lastIndexOf('.') < 0 ? "" : name.substring(name.lastIndexOf('.')).toLowerCase(Locale.ROOT);
        if (!o.accepts(extension)) {
            throw EdmsErrors.fileTypeNotAllowed(extension.isEmpty() ? "(none)" : extension).toException();
        }
        if (file.size() > o.maxFileMegabytes() * MEGABYTE) {
            throw EdmsErrors.fileTooLarge(o.maxFileMegabytes() * MEGABYTE).toException();
        }
        if (file.size() == 0) {
            throw EdmsErrors.FILE_EMPTY.toException();
        }
        var type = clean(file.contentType()) == null || file.contentType().length() > 100 ? "application/octet-stream" : file.contentType().strip();
        return new StoredFile(name, type, file.size(), content.save(file.content()));
    }
}
