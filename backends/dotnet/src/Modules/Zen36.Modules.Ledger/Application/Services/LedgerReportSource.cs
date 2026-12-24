using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Reporting;

namespace Zen36.Modules.Ledger.Application.Services;

/// <summary>Financial statements for the rpt catalogue. Same numbers as the ledger report endpoints (one service).</summary>
internal sealed class LedgerReportSource(IFinancialReportService reports) : IReportSource
{
    public const string Permission = "fin.reports.view";

    private static readonly ReportColumn[] StatementColumns =
    [
        new("section", "Section"), new("accountCode", "Account"), new("accountName", "Name"), new("amount", "Amount", ReportColumnType.Money),
    ];

    public IReadOnlyList<ReportDefinition> Reports { get; } =
    [
        new("fin.trial_balance", "Trial balance", "fin", Permission, "Balances per account; movements only when From is given.",
            [new("from", "From", ReportParameterType.Date), new("to", "To", ReportParameterType.Date)],
            [new("accountCode", "Account"), new("accountName", "Name"), new("accountType", "Type"), new("debit", "Debit", ReportColumnType.Money), new("credit", "Credit", ReportColumnType.Money)]),
        new("fin.profit_and_loss", "Profit and loss", "fin", Permission, "Income and expenses for the period (year-end closing journals left out).",
            [new("from", "From", ReportParameterType.Date, Required: true), new("to", "To", ReportParameterType.Date, Required: true)], StatementColumns),
        new("fin.balance_sheet", "Balance sheet", "fin", Permission, "Assets, liabilities and equity; unclosed profit shown as current earnings.",
            [new("asOf", "As of", ReportParameterType.Date)], StatementColumns),
    ];

    public async Task<Result<ReportDataset>> RunAsync(string code, ReportArgs args, CancellationToken cancellationToken)
    {
        switch (code)
        {
            case "fin.trial_balance":
            {
                var tb = await reports.TrialBalanceAsync(args.Date("from"), args.Date("to"), cancellationToken);
                if (tb.IsFailure)
                {
                    return tb.Error;
                }

                var v = tb.Value;
                return new ReportDataset(
                    [.. v.Rows.Select(r => (IReadOnlyList<object?>)[r.AccountCode, r.AccountName, r.AccountType.ToString(), r.Debit, r.Credit])],
                    [null, "Total", null, v.TotalDebit, v.TotalCredit],
                    [$"To {v.To:yyyy-MM-dd}" + (v.From is { } f ? $", from {f:yyyy-MM-dd}" : string.Empty)]);
            }

            case "fin.profit_and_loss":
            {
                var pl = await reports.ProfitAndLossAsync(args.Date("from")!.Value, args.Date("to")!.Value, cancellationToken);
                if (pl.IsFailure)
                {
                    return pl.Error;
                }

                var v = pl.Value;
                return new ReportDataset(
                    [.. Section("Income", v.Income), .. Section("Expenses", v.Expenses)],
                    [null, null, "Net profit", v.NetProfit],
                    [FormattableString.Invariant($"Total income {v.TotalIncome:#,##0.00##}"), FormattableString.Invariant($"Total expenses {v.TotalExpenses:#,##0.00##}")]);
            }

            case "fin.balance_sheet":
            {
                var v = await reports.BalanceSheetAsync(args.Date("asOf"), cancellationToken);
                return new ReportDataset(
                    [.. Section("Assets", v.Assets), .. Section("Liabilities", v.Liabilities), .. Section("Equity", v.Equity), ["Equity", null, "Current earnings", v.CurrentEarnings]],
                    [null, null, "Assets - liabilities - equity", v.Difference],
                    [$"As of {v.AsOf:yyyy-MM-dd}", FormattableString.Invariant($"Total assets {v.TotalAssets:#,##0.00##}"), FormattableString.Invariant($"Total liabilities {v.TotalLiabilities:#,##0.00##}"), FormattableString.Invariant($"Total equity {v.TotalEquity:#,##0.00##}")]);
            }

            default:
                return Error.NotFound("rpt.report_not_found", $"Report '{code}' not found.");
        }
    }

    private static IEnumerable<IReadOnlyList<object?>> Section(string name, IReadOnlyList<StatementRowDto> rows) =>
        rows.Select(r => (IReadOnlyList<object?>)[name, r.AccountCode, r.AccountName, r.Amount]);
}
