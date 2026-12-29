package com.zen36.infrastructure.settings;

import java.util.List;

/** What a setting of a kind can be set to. The module that owns the records provides it; only those in use. */
public interface SettingChoices {

    /** type: account type; null for the others. */
    record Choice(String code, String name, String type) { }

    SettingKind kind();

    List<Choice> list();
}
