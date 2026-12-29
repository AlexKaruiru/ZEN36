package com.zen36.infrastructure.persistence;

import com.zen36.sharedkernel.Numbered;
import jakarta.persistence.AttributeConverter;

/** Keeps an enum as its own number (see Numbered). One small subclass per enum, named in @Convert. */
public abstract class NumberedConverter<E extends Enum<E> & Numbered> implements AttributeConverter<E, Integer> {

    private final E[] values;

    protected NumberedConverter(E[] values) { this.values = values; }

    @Override
    public Integer convertToDatabaseColumn(E value) { return value == null ? null : value.number(); }

    @Override
    public E convertToEntityAttribute(Integer number) {
        for (var value : values) {
            if (number != null && value.number() == number) {
                return value;
            }
        }
        if (number != null) {
            throw new IllegalStateException("Unknown number " + number + " for " + values[0].getDeclaringClass().getSimpleName());
        }
        return null;
    }
}
