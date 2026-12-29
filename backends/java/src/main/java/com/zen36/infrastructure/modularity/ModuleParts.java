package com.zen36.infrastructure.modularity;

import com.zen36.infrastructure.notifications.ApprovalNotice;
import com.zen36.infrastructure.settings.SettingDefinition;
import java.util.List;

/** What a module adds to the shared parts (IModule in .NET); one bean per module. Name and permissions come from modules/*.json. */
public interface ModuleParts {

    /** Licence code. */
    String code();

    /** What this module lets a client change on the settings screen. */
    List<SettingDefinition> settings();

    /** This module's records with approval, so that people hear when one waits for them or is decided. */
    default List<ApprovalNotice<?>> approvalNotices() { return List.of(); }
}
