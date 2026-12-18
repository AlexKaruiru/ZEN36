using Microsoft.Extensions.Options;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Ledger.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Ledger.Application.Services;

// TODO(auth): year-end close should need a finance-admin permission once roles exist.
// Not yet: comparative columns (last year / budget), account groups and subtotals (needs an account hierarchy),
// cash-flow statement, PDF/Excel export (rpt module). See STATE.md.
public sealed class FinancialReportService(
    IAccountBalanceQuery balances,
    IAccountRepository accounts,
    IFiscalPeriodRepository periods,
    IPostingService posting,
    ILedgerUnitOfWork unitOfWork,
    IClock clock,
    IOptionsMonitor<LedgerOptions> options) : IFinancialReportService
{
    public async Task<Result<TrialBalanceDto>> TrialBalanceAsync(DateOnly? from, DateOnly? to, CancellationToken cancellationToken)
    {
        var end = to ?? Today;
        if (from > end)
        {
            return LedgerErrors.ReportRangeInvalid;
        }

        var rows = (await balances.BalancesAsync(from, end, cancellationToken))
            .Where(b => b.Net != 0)
            .OrderBy(b => b.Code, StringComparer.Ordinal)
            .Select(b => new TrialBalanceRowDto(b.Code, b.Name, b.Type, b.Net > 0 ? b.Net : 0, b.Net < 0 ? -b.Net : 0))
            .ToList();
        return new TrialBalanceDto(from, end, rows, rows.Sum(r => r.Debit), rows.Sum(r => r.Credit));
    }

    public async Task<Result<ProfitAndLossDto>> ProfitAndLossAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        if (from > to)
        {
            return LedgerErrors.ReportRangeInvalid;
        }

        // Year-end closing journals would zero the year out; leave them out of the P&L.
        var pl = FinancialStatements.ProfitAndLoss(await balances.BalancesAsync(from, to, cancellationToken, excludeYearEnd: true));
        return new ProfitAndLossDto(from, to, Rows(pl.Income), pl.Income.Total, Rows(pl.Expenses), pl.Expenses.Total, pl.NetProfit);
    }

    public async Task<BalanceSheetDto> BalanceSheetAsync(DateOnly? asOf, CancellationToken cancellationToken)
    {
        var day = asOf ?? Today;
        var bs = FinancialStatements.BalanceSheet(await balances.BalancesAsync(null, day, cancellationToken));
        return new BalanceSheetDto(
            day, Rows(bs.Assets), bs.Assets.Total, Rows(bs.Liabilities), bs.Liabilities.Total, Rows(bs.Equity),
            bs.CurrentEarnings, bs.Equity.Total + bs.CurrentEarnings, bs.Difference);
    }

    public async Task<Result<YearEndCloseDto>> PreviewYearEndAsync(DateOnly yearEnd, CancellationToken cancellationToken)
    {
        var retained = await RetainedEarningsAsync(cancellationToken);
        if (retained.IsFailure)
        {
            return retained.Error;
        }

        return await BuildClosingAsync(yearEnd, retained.Value, cancellationToken);
    }

    public async Task<Result<YearEndCloseDto>> CloseYearAsync(YearEndCloseRequest request, CancellationToken cancellationToken)
    {
        var retained = await RetainedEarningsAsync(cancellationToken);
        if (retained.IsFailure)
        {
            return retained.Error;
        }

        return await unitOfWork.InTransactionAsync<YearEndCloseDto>(async ct =>
        {
            // Lock the year-end period row so two closes for the same date run one after the other;
            // the second then sees the first's journal and finds nothing to close.
            var period = await periods.FindOverlappingAsync(request.YearEnd, request.YearEnd, ct);
            if (period is null || await periods.GetForUpdateAsync(period.Id, ct) is not { Status: FiscalPeriodStatus.Open })
            {
                return LedgerErrors.YearEndNoPeriod(request.YearEnd);
            }

            var built = await BuildClosingAsync(request.YearEnd, retained.Value, ct);
            if (built.IsFailure)
            {
                return built.Error;
            }

            var description = string.IsNullOrWhiteSpace(request.Description) ? $"Year-end close {request.YearEnd:yyyy-MM-dd}" : request.Description.Trim();
            var lines = built.Value.Lines.Select(l => new PostingLine(l.AccountCode, l.Debit, l.Credit)).ToList();
            var journal = await posting.PostAsync(new PostJournalCommand(request.YearEnd, YearEndReference(request.YearEnd), description, lines, FinancialStatements.YearEndSource), ct);
            return journal.IsFailure ? journal.Error : built.Value with { JournalId = journal.Value.JournalId, JournalNumber = journal.Value.Number };
        }, cancellationToken);
    }

    private static string YearEndReference(DateOnly yearEnd) => $"YE-{yearEnd:yyyy-MM-dd}";

    private async Task<Result<YearEndCloseDto>> BuildClosingAsync(DateOnly yearEnd, string retainedCode, CancellationToken cancellationToken)
    {
        var all = await balances.BalancesAsync(null, yearEnd, cancellationToken);
        var lines = FinancialStatements.YearEndClosing(all, retainedCode);
        if (lines.IsFailure)
        {
            return lines.Error;
        }

        var netProfit = FinancialStatements.ProfitAndLoss(all).NetProfit;
        return new YearEndCloseDto(yearEnd, retainedCode, netProfit, lines.Value.Select(l => new ClosingLineDto(l.Account, l.Debit, l.Credit)).ToList(), null, null);
    }

    private async Task<Result<string>> RetainedEarningsAsync(CancellationToken cancellationToken)
    {
        var code = options.CurrentValue.RetainedEarningsAccountCode?.Trim();
        if (string.IsNullOrEmpty(code))
        {
            return LedgerErrors.RetainedEarningsNotSet;
        }

        var account = (await accounts.GetByCodesAsync([code], cancellationToken)).FirstOrDefault();
        return account is { IsActive: true, Type: AccountType.Equity } ? account.Code : LedgerErrors.RetainedEarningsNotSet;
    }

    private DateOnly Today => DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

    private static List<StatementRowDto> Rows(StatementSection section) =>
        section.Accounts.Select(a => new StatementRowDto(a.Code, a.Name, a.Natural)).ToList();
}
