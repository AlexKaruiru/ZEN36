package com.zen36.ledger.contracts;

import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.List;
import java.util.UUID;

/** Same as IPostingService in .NET: the only way other modules post money. Not implemented yet. */
public interface PostingService {

    PostedJournal post(PostJournalCommand command);

    record PostJournalCommand(LocalDate entryDate, String reference, String description, List<PostingLine> lines, String sourceModule) { }

    record PostingLine(String accountCode, BigDecimal debit, BigDecimal credit, String memo) { }

    record PostedJournal(UUID journalId, long number) { }
}
