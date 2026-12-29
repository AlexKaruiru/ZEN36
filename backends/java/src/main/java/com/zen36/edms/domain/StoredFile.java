package com.zen36.edms.domain;

/** What the content store returns after saving a file. */
public record StoredFile(String fileName, String contentType, long sizeBytes, String sha256) { }
