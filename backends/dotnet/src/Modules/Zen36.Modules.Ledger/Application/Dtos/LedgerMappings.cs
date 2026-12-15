using Zen36.Modules.Ledger.Domain;

namespace Zen36.Modules.Ledger.Application.Dtos;

/// <summary>Hand-written mapping (no AutoMapper). Entities never leave the module; DTOs do.</summary>
public static class LedgerMappings
{
    public static AccountDto ToDto(this Account a) => new(a.Id, a.Code, a.Name, a.Type, a.IsActive);

    public static JournalEntryDto ToDto(this JournalEntry e) => new(
        e.Id,
        e.Number,
        e.EntryDate,
        e.Reference,
        e.Description,
        e.Status,
        e.ReversesJournalId,
        e.TotalDebit,
        e.TotalCredit,
        e.Lines.OrderBy(l => l.LineNo).Select(l => new JournalLineDto(l.AccountId, l.AccountCode, l.Debit, l.Credit, l.Memo)).ToList());
}
