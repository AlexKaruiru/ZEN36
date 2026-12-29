package com.zen36.edms.domain;

import com.zen36.sharedkernel.Error;
import java.time.LocalDate;
import java.util.UUID;

/** Same codes and messages as EdmsErrors in .NET. */
public final class EdmsErrors {

    private static final long MEGABYTE = 1024L * 1024L;

    private EdmsErrors() { }

    public static final Error NAME_INVALID = Error.validation("edms.name_invalid", "Names and titles are 1 to 200 characters, with no / or \\ in folder names.");

    public static final Error METADATA_INVALID = Error.validation("edms.metadata_invalid",
        "Category max 50; up to 20 tags of 1 to 50 characters; file name 1 to 255 characters; comment max 500.");

    public static final Error FILE_EMPTY = Error.validation("edms.file_empty", "The file is empty.");

    static final Error LINK_INVALID = Error.validation("edms.link_invalid",
        "Module is a licence code (1 to 20 lower-case letters, digits or '.'), record type max 50, record id 1 to 100 characters.");

    public static final Error STORAGE_NOT_SET = Error.rule("edms.storage_not_set", "Set Edms:StoragePath (a folder outside the web root) before uploading.");

    public static Error fileTooLarge(long max) { return Error.validation("edms.file_too_large", "The file is larger than the " + max / MEGABYTE + " MB limit."); }

    public static Error fileTypeNotAllowed(String extension) { return Error.validation("edms.file_type_not_allowed", "Files of type '" + extension + "' are not allowed."); }

    public static Error folderNotFound(UUID id) { return Error.notFound("edms.folder_not_found", "Folder " + id + " was not found."); }

    public static Error folderExists(String name) { return Error.conflict("edms.folder_exists", "A folder named '" + name + "' already exists here."); }

    public static Error documentNotFound(UUID id) { return Error.notFound("edms.document_not_found", "Document " + id + " was not found."); }

    public static Error versionNotFound(String number, int version) { return Error.notFound("edms.version_not_found", number + " has no version " + version + "."); }

    public static Error contentMissing(String number, int version) { return Error.rule("edms.content_missing", "The stored file for " + number + " version " + version + " is missing."); }

    public static Error archived(String number) { return Error.rule("edms.archived", number + " is archived."); }

    static Error underLegalHold(String number) { return Error.rule("edms.legal_hold", number + " is under legal hold."); }

    static Error retained(String number, LocalDate until) { return Error.rule("edms.retained", number + " must be kept until " + until + "."); }

    static Error retentionShortened(String number, LocalDate until) {
        return Error.rule("edms.retention_shortened", number + " is already kept until " + until + "; retention can only be extended.");
    }

    static Error linkNotFound(UUID id) { return Error.notFound("edms.link_not_found", "Link " + id + " was not found."); }
}
