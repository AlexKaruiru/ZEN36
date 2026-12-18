using Zen36.Modules.Ledger.Domain;

namespace Zen36.Modules.Ledger.Application.Dtos;

// Shapes match contracts/openapi.yaml exactly. Change the contract first.

/// <summary>Balance shown in the Debit column when debit-heavy, else in the Credit column.</summary>
public sealed record TrialBalanceRowDto(string AccountCode, string AccountName, AccountType AccountType, decimal Debit, decimal Credit);

public sealed record TrialBalanceDto(DateOnly? From, DateOnly To, IReadOnlyList<TrialBalanceRowDto> Rows, decimal TotalDebit, decimal TotalCredit);

public sealed record StatementRowDto(string AccountCode, string AccountName, decimal Amount);

public sealed record ProfitAndLossDto(
    DateOnly From,
    DateOnly To,
    IReadOnlyList<StatementRowDto> Income,
    decimal TotalIncome,
    IReadOnlyList<StatementRowDto> Expenses,
    decimal TotalExpenses,
    decimal NetProfit);

public sealed record BalanceSheetDto(
    DateOnly AsOf,
    IReadOnlyList<StatementRowDto> Assets,
    decimal TotalAssets,
    IReadOnlyList<StatementRowDto> Liabilities,
    decimal TotalLiabilities,
    IReadOnlyList<StatementRowDto> Equity,
    decimal CurrentEarnings,
    decimal TotalEquity,
    decimal Difference);

public sealed record YearEndCloseRequest(DateOnly YearEnd, string? Description);

public sealed record ClosingLineDto(string AccountCode, decimal Debit, decimal Credit);

/// <summary>JournalId and JournalNumber are null in a preview.</summary>
public sealed record YearEndCloseDto(DateOnly YearEnd, string RetainedEarningsAccountCode, decimal NetProfit, IReadOnlyList<ClosingLineDto> Lines, Guid? JournalId, long? JournalNumber);
