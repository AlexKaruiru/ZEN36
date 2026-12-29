package com.zen36.banking.application;

import com.zen36.banking.application.BankingDtos.*;
import com.zen36.banking.domain.*;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.ledger.contracts.PostingService;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.format.DateTimeFormatter;
import java.util.Comparator;
import java.util.List;
import java.util.Map;
import java.util.Set;
import java.util.TreeMap;
import java.util.stream.Collectors;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Daily GL totals from core banking: import, check the account map, post one balanced journal per business day. */
@Service
@Transactional
public class CoreGlService {

    private static final int MOST_NAMED = 20;

    private final Store store;
    private final PostingService posting;

    CoreGlService(Store store, PostingService posting) {
        this.store = store;
        this.posting = posting;
    }

    public GlBatchDto importDay(ImportGlRequest r) {
        var batch = new CoreGlBatch(r.businessDate(), r.lines() == null ? List.of() : r.lines().stream().map(l -> new CoreGlBatch.Total(l.coreAccount(), l.name(), l.debit(), l.credit())).toList());
        store.add(batch);
        store.flushOr(BnkErrors.exists("GL batch for", r.businessDate().toString()));
        return dto(batch);
    }

    @Transactional(readOnly = true)
    public List<GlDayDto> list(LocalDate from, LocalDate to) {
        var mapped = maps().keySet();
        return store.list(CoreGlBatch.class, "select b from CoreGlBatch b where b.businessDate between ?1 and ?2 order by b.businessDate desc", from, to).stream()
            .map(b -> new GlDayDto(b.getBusinessDate(), b.getStatus(), b.debit(), b.credit(), b.getLines().size(), b.getStatus() == GlBatchStatus.Posted ? 0 : unmapped(b, mapped).size(),
                b.getJournalNumber())).toList();
    }

    private static List<String> unmapped(CoreGlBatch batch, Set<String> mapped) {
        return batch.getLines().stream().map(CoreGlLine::getCoreAccount).filter(a -> !mapped.contains(a)).distinct().sorted().toList();
    }

    private Map<String, String> maps() { return store.list(GlMap.class, "select m from GlMap m").stream().collect(Collectors.toMap(GlMap::getCoreAccount, GlMap::getAccountCode)); }

    /** Takes away a day that is not posted, so that the right totals can be imported in its place. */
    public void remove(LocalDate date) {
        store.remove(notPosted(date));
        store.flush();
    }

    private CoreGlBatch notPosted(LocalDate date) {
        var batch = found(store.lockList(CoreGlBatch.class, "select b from CoreGlBatch b where b.businessDate = ?1", date), date);
        if (batch.getStatus() == GlBatchStatus.Posted) {
            throw BnkErrors.rule("posted", "The GL batch for " + date + " is already posted (journal " + batch.getJournalNumber() + ").").toException();
        }
        return batch;
    }

    private static CoreGlBatch found(List<CoreGlBatch> found, LocalDate date) {
        if (found.isEmpty()) {
            throw BnkErrors.notFound("GL batch for", date.toString()).toException();
        }
        return found.getFirst();
    }

    @Transactional(readOnly = true)
    public GlBatchDto get(LocalDate date) { return dto(found(store.list(CoreGlBatch.class, "select b from CoreGlBatch b where b.businessDate = ?1", date), date)); }

    /** One journal, lines summed per ledger account; refused while a core account has no map. The journal and the day are saved together. */
    public GlBatchDto post(LocalDate date) {
        var batch = notPosted(date);
        var maps = maps();
        var missing = unmapped(batch, maps.keySet());
        if (!missing.isEmpty()) {
            throw BnkErrors.rule("unmapped", "Map these core accounts first: " + String.join(", ", missing.subList(0, Math.min(missing.size(), MOST_NAMED))) + (missing.size() > MOST_NAMED ? "..." : "") + ".")
                .toException();
        }
        var net = new TreeMap<String, BigDecimal>();
        batch.getLines().forEach(l -> net.merge(maps.get(l.getCoreAccount()), l.getDebit().subtract(l.getCredit()), BigDecimal::add));
        var lines = net.entrySet().stream().filter(n -> n.getValue().signum() != 0)
            .map(n -> new PostingService.PostingLine(n.getKey(), n.getValue().max(BigDecimal.ZERO), n.getValue().negate().max(BigDecimal.ZERO), "Core banking " + date)).toList();
        if (lines.isEmpty()) {
            throw BnkErrors.rule("nothing_to_post", "The mapped totals net to zero on every ledger account.").toException();
        }
        var day = date.format(DateTimeFormatter.BASIC_ISO_DATE);
        var journal = posting.post(new PostingService.PostJournalCommand(date, "CBS-" + day, "Core banking GL totals " + date, lines, "bnk", "bnk:gl:" + day));
        batch.posted(journal.journalId(), journal.number(), CurrentUser.userName());
        store.flush();
        return dto(batch);
    }

    private GlBatchDto dto(CoreGlBatch b) {
        var maps = maps();
        return new GlBatchDto(b.getBusinessDate(), b.getStatus(), b.debit(), b.credit(), b.getJournalNumber(), b.getJournalId(), b.getPostedBy(), b.getLines().stream()
            .sorted(Comparator.comparing(CoreGlLine::getCoreAccount)).map(l -> new GlLineDto(l.getCoreAccount(), l.getName(), l.getDebit(), l.getCredit(), maps.get(l.getCoreAccount()))).toList());
    }
}
