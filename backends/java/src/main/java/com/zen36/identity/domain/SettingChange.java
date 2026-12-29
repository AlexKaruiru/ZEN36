package com.zen36.identity.domain;

import com.zen36.infrastructure.auditing.ApprovableEntity;
import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.Table;
import org.hibernate.annotations.SQLRestriction;

/** One change of one setting, maker-checker. The last approved change of a key is what applies, so the rows are the history as well. */
@Entity
@Table(name = "setting_changes", schema = "iam")
@SQLRestriction("is_deleted = false")
public class SettingChange extends ApprovableEntity {

    public static final String RECORD_TYPE = "core.setting";

    @Column(name = "key", nullable = false, length = 150)
    private String key;

    /** What applied when the change was entered. */
    @Column(name = "old_value", length = 200)
    private String oldValue;

    /** Null: back to what the settings file says. */
    @Column(name = "new_value", length = 200)
    private String newValue;

    protected SettingChange() { }

    public SettingChange(String key, String oldValue, String newValue) {
        this.key = key;
        this.oldValue = oldValue;
        this.newValue = newValue;
    }

    /** Another value while it waits; whoever enters it becomes the maker. */
    public void revise(String old, String wanted) {
        oldValue = old;
        newValue = wanted;
        markEdited();
    }

    public String getKey() { return key; }
    public String getOldValue() { return oldValue; }
    public String getNewValue() { return newValue; }
}
