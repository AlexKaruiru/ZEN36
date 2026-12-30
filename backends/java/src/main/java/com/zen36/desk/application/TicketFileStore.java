package com.zen36.desk.application;

import com.zen36.infrastructure.persistence.FileFolder;
import com.zen36.infrastructure.settings.Live;
import org.springframework.stereotype.Component;

/** Files on tickets, under zen36.desk.storage-path. The same places as in .NET. */
@Component
class TicketFileStore extends FileFolder {

    TicketFileStore(Live<DeskOptions> options) { super(() -> options.get().storagePath()); }
}
