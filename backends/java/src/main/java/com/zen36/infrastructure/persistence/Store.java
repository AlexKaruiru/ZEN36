package com.zen36.infrastructure.persistence;

import com.zen36.sharedkernel.Error;
import jakarta.persistence.EntityManager;
import jakarta.persistence.LockModeType;
import java.sql.SQLException;
import java.util.ArrayList;
import java.util.Collection;
import java.util.Comparator;
import java.util.List;
import java.util.UUID;
import org.springframework.stereotype.Component;

/** The few entity operations every module repeats: query, find by code, lock rows, and turn a unique-key clash into an error. */
@Component
public class Store {

    /** At most this many rows in an unpaged list (same cap as .NET). */
    public static final int LIST_LIMIT = 1000;

    private final EntityManager em;

    public Store(EntityManager em) {
        this.em = em;
    }

    public void add(Object entity) { em.persist(entity); }

    public void remove(Object entity) { em.remove(entity); }

    /** Sends pending changes to the database now (e.g. removed child rows before new ones with the same key). */
    public void flush() { em.flush(); }

    /** Flush; a unique or overlap clash (someone else saved the same key first) becomes the given error. */
    public void flushOr(Error clash) {
        try {
            em.flush();
        } catch (RuntimeException e) {
            for (Throwable t = e; t != null; t = t.getCause()) {
                if (t instanceof SQLException sql && ("23505".equals(sql.getSQLState()) || "23P01".equals(sql.getSQLState()))) {
                    throw clash.toException();
                }
            }
            throw e;
        }
    }

    /** Null when missing. */
    public <T> T find(Class<T> type, UUID id) {
        return id == null ? null : em.find(type, id);
    }

    /** Null when missing. */
    public <T> T byCode(Class<T> type, String code) {
        return first(type, "select e from " + type.getSimpleName() + " e where e.code = ?1", code);
    }

    /** Positional parameters ?1, ?2, ... */
    public <T> List<T> list(Class<T> type, String jpql, Object... args) {
        return query(type, Integer.MAX_VALUE, jpql, args);
    }

    public <T> List<T> top(Class<T> type, int limit, String jpql, Object... args) {
        return query(type, limit, jpql, args);
    }

    /** Null when nothing matches. */
    public <T> T first(Class<T> type, String jpql, Object... args) {
        var found = query(type, 1, jpql, args);
        return found.isEmpty() ? null : found.getFirst();
    }

    /** The row locked until the transaction ends and read again, so its values are the committed ones; null when missing. */
    public <T> T lock(Class<T> type, UUID id) {
        var entity = em.find(type, id);
        if (entity != null) {
            em.refresh(entity, LockModeType.PESSIMISTIC_WRITE);
        }
        return entity;
    }

    /** The rows of a query locked until the transaction ends, in one go. Only for rows this transaction has not read yet: those keep their old values. */
    public <T> List<T> lockList(Class<T> type, String jpql, Object... args) {
        var query = em.createQuery(jpql, type).setLockMode(LockModeType.PESSIMISTIC_WRITE);
        for (var i = 0; i < args.length; i++) {
            query.setParameter(i + 1, args[i]);
        }
        return query.getResultList();
    }

    /** Locks in id order (PostgreSQL's uuid order), so two callers cannot block each other. Missing ids are left out. */
    public <T> List<T> lockAll(Class<T> type, Collection<UUID> ids) {
        var locked = new ArrayList<T>();
        ids.stream().distinct().sorted(Comparator.comparing(UUID::toString)).forEach(id -> {
            var entity = lock(type, id);
            if (entity != null) {
                locked.add(entity);
            }
        });
        return locked;
    }

    private <T> List<T> query(Class<T> type, int limit, String jpql, Object... args) {
        var query = em.createQuery(jpql, type).setMaxResults(limit);
        for (var i = 0; i < args.length; i++) {
            query.setParameter(i + 1, args[i]);
        }
        return query.getResultList();
    }
}
