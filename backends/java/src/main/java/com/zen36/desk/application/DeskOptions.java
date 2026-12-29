package com.zen36.desk.application;

import static com.zen36.sharedkernel.Checks.clean;

import com.zen36.sharedkernel.BusinessTime;
import java.time.Duration;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.List;

/**
 * zen36.desk.*, the same as "Desk" in .NET.
 *
 * @param utcOffset settings file only: how far the clock of the working hours is ahead of UTC; not set: that of the company's time zone
 * @param storagePath settings file only: folder for the files on tickets (outside the web root; back it up with the database). Uploads are refused while empty
 * @param maxFileMegabytes the largest file (50)
 * @param autoCloseDays a solved ticket nobody reopened closes by itself after so many days; 0 = never (7)
 * @param blockedExtensions settings file only: never accepted (executables and scripts)
 */
public record DeskOptions(Duration utcOffset, String storagePath, Integer maxFileMegabytes, Integer autoCloseDays, List<String> blockedExtensions) {

    static final int USUAL_MEGABYTES = 50;
    static final int USUAL_DAYS = 7;

    public DeskOptions {
        utcOffset = utcOffset == null ? Duration.ofSeconds(BusinessTime.local(OffsetDateTime.now()).getOffset().getTotalSeconds()) : utcOffset;
        storagePath = clean(storagePath);
        maxFileMegabytes = maxFileMegabytes == null ? USUAL_MEGABYTES : maxFileMegabytes;
        autoCloseDays = autoCloseDays == null ? USUAL_DAYS : autoCloseDays;
        blockedExtensions = blockedExtensions == null ? List.of(".exe", ".dll", ".bat", ".cmd", ".com", ".msi", ".ps1", ".sh", ".js", ".vbs", ".scr", ".jar") : blockedExtensions;
    }

    ZoneOffset clock() { return ZoneOffset.ofTotalSeconds((int) utcOffset.toSeconds()); }
}
