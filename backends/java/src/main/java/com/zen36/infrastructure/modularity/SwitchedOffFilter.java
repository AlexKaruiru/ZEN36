package com.zen36.infrastructure.modularity;

import org.springframework.context.EnvironmentAware;
import org.springframework.core.env.Environment;
import org.springframework.core.type.classreading.MetadataReader;
import org.springframework.core.type.classreading.MetadataReaderFactory;
import org.springframework.core.type.filter.TypeFilter;

/** Leaves the classes of switched-off modules out of the component scan. */
public class SwitchedOffFilter implements TypeFilter, EnvironmentAware {

    private SwitchedOn switchedOn;

    @Override
    public void setEnvironment(Environment environment) { switchedOn = new SwitchedOn(environment); }

    @Override
    public boolean match(MetadataReader reader, MetadataReaderFactory factory) { return !switchedOn.includes(reader.getClassMetadata().getClassName()); }
}
