package com.zen36.reporting.application;

/**
 * zen36.reporting.*, the same as "Reporting" in .NET.
 *
 * @param maxRows a report with more rows is refused (50,000)
 * @param previewRows rows on the screen; a file has them all (500)
 * @param maxFileBytes the largest kept file (20 MB)
 */
public record ReportingOptions(Integer maxRows, Integer previewRows, Integer maxFileBytes) {

    public ReportingOptions {
        maxRows = maxRows == null ? 50_000 : maxRows;
        previewRows = previewRows == null ? 500 : previewRows;
        maxFileBytes = maxFileBytes == null ? 20 * 1024 * 1024 : maxFileBytes;
    }
}
