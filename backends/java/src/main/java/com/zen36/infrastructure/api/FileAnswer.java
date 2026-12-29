package com.zen36.infrastructure.api;

import java.nio.charset.StandardCharsets;
import java.nio.file.Path;
import org.springframework.core.io.FileSystemResource;
import org.springframework.core.io.Resource;
import org.springframework.http.ContentDisposition;
import org.springframework.http.HttpHeaders;
import org.springframework.http.InvalidMediaTypeException;
import org.springframework.http.MediaType;
import org.springframework.http.ResponseEntity;

/** A kept file as an answer: always an attachment, so a browser saves it and does not run it. */
public final class FileAnswer {

    private FileAnswer() { }

    public static ResponseEntity<Resource> of(Path content, String contentType, String fileName) { return of(new FileSystemResource(content), contentType, fileName); }

    public static ResponseEntity<Resource> of(Resource content, String contentType, String fileName) {
        return ResponseEntity.ok().contentType(type(contentType)).header(HttpHeaders.CONTENT_DISPOSITION, ContentDisposition.attachment().filename(fileName, StandardCharsets.UTF_8).build().toString())
            .body(content);
    }

    /** As the browser of the sender said it, when that makes sense. */
    private static MediaType type(String said) {
        try {
            return MediaType.parseMediaType(said);
        } catch (InvalidMediaTypeException e) {
            return MediaType.APPLICATION_OCTET_STREAM;
        }
    }
}
