package com.zen36.hr.application;

import com.zen36.infrastructure.persistence.FileFolder;
import com.zen36.infrastructure.settings.Live;
import org.springframework.stereotype.Component;

/** Contract templates and signed copies, under zen36.hr.storage-path. The same places as in .NET. */
@Component
class ContractFileStore extends FileFolder {

    ContractFileStore(Live<HrOptions> options) { super(() -> options.get().storagePath()); }
}
