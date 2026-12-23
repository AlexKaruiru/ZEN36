package com.zen36.ledger.contracts;

import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.List;
import java.util.Map;
import java.util.UUID;

/** Same as IPostingService in .NET: the only way other modules put money into the books. */
public interface PostingService {

    PostedJournal post(PostJournalCommand command);

    /** Preferred: post a business event through an approved posting rule; the module never picks accounts. */
    PostedJournal postByRule(PostByRuleCommand command);

    /** idempotencyKey (max 100, may be null): posting again with the same key returns the first journal. */
    record PostJournalCommand(LocalDate entryDate, String reference, String description, List<PostingLine> lines, String sourceModule, String idempotencyKey) { }

    /** amounts: one per key the rule uses, e.g. net, tax, gross; zero skips that line. */
    record PostByRuleCommand(String ruleCode, LocalDate entryDate, String reference, String description, Map<String, BigDecimal> amounts, String sourceModule) { }

    record PostingLine(String accountCode, BigDecimal debit, BigDecimal credit, String memo) { }

    record PostedJournal(UUID journalId, long number) { }
}
