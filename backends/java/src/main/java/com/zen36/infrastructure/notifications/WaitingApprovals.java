package com.zen36.infrastructure.notifications;

import com.zen36.infrastructure.auditing.ApprovableEntity;
import com.zen36.infrastructure.auditing.ApprovalStatus;
import com.zen36.infrastructure.modularity.ModuleParts;
import com.zen36.infrastructure.modularity.ModuleRegistry;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import java.math.BigDecimal;
import java.time.OffsetDateTime;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.HashMap;
import java.util.List;
import java.util.Map;
import org.springframework.beans.factory.ObjectProvider;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** What waits for a decision in every module. Reads the records themselves, so it is right at once. */
@Service
@Transactional(readOnly = true)
public class WaitingApprovals {

    /** Per kind of record; whoever has more than this works through the oldest first. */
    private static final int MAX_PER_KIND = 200;

    /** currencyCode null: the base currency. since: when it was entered or last corrected. */
    public record Waiting(String recordType, String number, String about, BigDecimal amount, String currencyCode, String path, String maker, OffsetDateTime since) { }

    private final Store store;
    private final List<ModuleParts> modules;
    private final ObjectProvider<PartyNames> partyNames;
    private final List<WaitingSource> others;

    WaitingApprovals(Store store, List<ModuleParts> modules, ModuleRegistry registry, ObjectProvider<PartyNames> partyNames, List<WaitingSource> others) {
        this.store = store;
        this.modules = modules.stream().filter(m -> registry.isEnabled(m.code())).toList();
        this.partyNames = partyNames;
        this.others = others;
    }

    /** The longest waiting first. mine: what the caller entered and others decide on; else what the caller may decide on now. */
    public List<Waiting> list(boolean mine) {
        var caller = CurrentUser.get();
        var names = new HashMap<String, Map<String, String>>();
        var waiting = new ArrayList<Waiting>();
        for (var module : modules) {
            for (var notice : module.approvalNotices()) {
                if (mine || caller.has(notice.permission())) {
                    add(notice, caller.userName().toLowerCase(), mine, names, waiting);
                }
            }
        }
        others.forEach(o -> waiting.addAll(o.waiting(mine)));
        waiting.sort(Comparator.comparing(Waiting::since).thenComparing(Waiting::number));
        return waiting;
    }

    /** The same rule as ApprovableEntity.approve: neither who entered it nor who changed it last decides. */
    private <T extends ApprovableEntity> void add(ApprovalNotice<T> notice, String me, boolean mine, Map<String, Map<String, String>> names, List<Waiting> waiting) {
        var jpql = "select e from " + notice.entity().getSimpleName() + " e where e.status = ?1" + (notice.condition() == null ? "" : " and " + notice.condition())
            + (mine ? " and lower(coalesce(e.maker, e.createdBy)) = ?2" : " and (e.maker is null or lower(e.maker) <> ?2) and lower(coalesce(e.modifiedBy, e.createdBy)) <> ?2")
            + " order by coalesce(e.modifiedAt, e.createdAt)";
        for (var record : store.top(notice.entity(), MAX_PER_KIND, jpql, ApprovalStatus.Pending, me)) {
            if (!notice.isWaiting(record)) {
                continue;
            }
            var about = notice.about().apply(record);
            if (about != null && notice.party() != null) {
                about = names.computeIfAbsent(notice.party(), kind -> {
                    var source = partyNames.getIfAvailable();
                    return source == null ? Map.of() : source.of(kind);
                }).getOrDefault(about, about);
            }
            var amount = notice.amount().apply(record);
            waiting.add(new Waiting(notice.recordType().apply(record), notice.number().apply(record), about, amount.value(), amount.currencyCode(), notice.pathOf(record),
                record.getMaker() != null ? record.getMaker() : record.getCreatedBy(), record.changedAt()));
        }
    }
}
