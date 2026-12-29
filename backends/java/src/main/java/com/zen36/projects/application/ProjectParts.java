package com.zen36.projects.application;

import static com.zen36.sharedkernel.Checks.code;

import com.zen36.infrastructure.modularity.ModuleParts;
import com.zen36.infrastructure.settings.SettingDefinition;
import java.util.List;
import org.springframework.stereotype.Component;

/** Projects have no settings and no records with approval of their own. */
@Component
class ProjectParts implements ModuleParts {

    @Override
    public String code() { return "prj"; }

    @Override
    public List<SettingDefinition> settings() { return List.of(); }
}
