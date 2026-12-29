package com.zen36.infrastructure.notifications;

import com.zen36.infrastructure.auditing.ApprovableEntity;
import com.zen36.infrastructure.auditing.ApprovalStatus;
import java.math.BigDecimal;
import java.net.URLEncoder;
import java.nio.charset.StandardCharsets;
import java.util.function.Function;

/**
 * How one kind of record with approval is told about: who may decide on it, what to call it and where its screen is, ApprovalNotice in .NET.
 * The services do nothing for it.
 *
 * @param auditName  the record's name in the audit log
 * @param condition  JPQL on "e" when the entity holds several kinds; null = all of them
 * @param permission of whoever may approve it
 * @param path       its screen as in the frontend's list of screens; the last ":part" is replaced by the key
 * @param party      when about gives a customer's or supplier's code: which of the two ({@link PartyNames})
 */
public record ApprovalNotice<T extends ApprovableEntity>(Class<T> entity, String auditName, String condition, String permission, String path, Function<T, String> recordType,
                                                         Function<T, String> number, Function<T, String> key, Function<T, String> about, String party,
                                                         Function<T, Amount> amount) {

    /** Without a currency it is in the base currency. */
    public record Amount(BigDecimal value, String currencyCode) { }

    public static <T extends ApprovableEntity> ApprovalNotice<T> of(Class<T> entity, String permission, String path, String recordType, Function<T, String> number) {
        return new ApprovalNotice<>(entity, entity.getSimpleName(), null, permission, path, r -> recordType, number, r -> r.getId().toString(), r -> null, null, r -> new Amount(null, null));
    }

    /** One of several kinds in the same entity. */
    public ApprovalNotice<T> only(String name, String jpql) { return new ApprovalNotice<>(entity, name, jpql, permission, path, recordType, number, key, about, party, amount); }

    /** Several kinds in the same entity with one permission and screen. */
    public ApprovalNotice<T> typed(Function<T, String> of) { return new ApprovalNotice<>(entity, auditName, condition, permission, path, of, number, key, about, party, amount); }

    /** What the address has, when that is not the id. */
    public ApprovalNotice<T> at(Function<T, String> of) { return new ApprovalNotice<>(entity, auditName, condition, permission, path, recordType, number, of, about, party, amount); }

    public ApprovalNotice<T> about(Function<T, String> of) { return new ApprovalNotice<>(entity, auditName, condition, permission, path, recordType, number, key, of, party, amount); }

    public ApprovalNotice<T> about(String kind, Function<T, String> of) { return new ApprovalNotice<>(entity, auditName, condition, permission, path, recordType, number, key, of, kind, amount); }

    public ApprovalNotice<T> amount(Function<T, BigDecimal> value, Function<T, String> currency) {
        return new ApprovalNotice<>(entity, auditName, condition, permission, path, recordType, number, key, about, party, r -> new Amount(value.apply(r), currency.apply(r)));
    }

    public String pathOf(T record) {
        var at = path.indexOf("/:");
        return at < 0 ? path : path.substring(0, at) + "/" + URLEncoder.encode(key.apply(record), StandardCharsets.UTF_8).replace("+", "%20");
    }

    /** Someone still has to decide on it. */
    public boolean isWaiting(T record) { return record.getStatus() == ApprovalStatus.Pending; }
}
