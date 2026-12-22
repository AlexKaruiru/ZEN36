using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;

namespace Zen36.Modules.Ledger.Api.Controllers;

[Route("ledger")]
public sealed class FinancialReportsController(IFinancialReportService reports) : ApiControllerBase
{
    /// <summary>Balances as of <paramref name="to"/> (default today); with <paramref name="from"/>, movements in the range.</summary>
    [RequirePermission("fin.reports.view")]
    [HttpGet("reports/trial-balance")]
    public async Task<ActionResult<TrialBalanceDto>> TrialBalance([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken cancellationToken) =>
        Respond(await reports.TrialBalanceAsync(from, to, cancellationToken));

    [RequirePermission("fin.reports.view")]

    [HttpGet("reports/profit-and-loss")]
    public async Task<ActionResult<ProfitAndLossDto>> ProfitAndLoss([FromQuery] DateOnly from, [FromQuery] DateOnly to, CancellationToken cancellationToken) =>
        Respond(await reports.ProfitAndLossAsync(from, to, cancellationToken));

    [RequirePermission("fin.reports.view")]

    [HttpGet("reports/balance-sheet")]
    public async Task<ActionResult<BalanceSheetDto>> BalanceSheet([FromQuery] DateOnly? asOf, CancellationToken cancellationToken) =>
        Ok(await reports.BalanceSheetAsync(asOf, cancellationToken));

    [RequirePermission("fin.reports.view")]

    [HttpGet("year-end-close/preview")]
    public async Task<ActionResult<YearEndCloseDto>> PreviewYearEnd([FromQuery] DateOnly yearEnd, CancellationToken cancellationToken) =>
        Respond(await reports.PreviewYearEndAsync(yearEnd, cancellationToken));

    /// <summary>Posts one closing journal dated the year end: income and expense to zero, net to retained earnings.</summary>
    [RequirePermission("fin.periods.close")]
    [HttpPost("year-end-close")]
    public async Task<ActionResult<YearEndCloseDto>> CloseYear(YearEndCloseRequest request, CancellationToken cancellationToken) =>
        Respond(await reports.CloseYearAsync(request, cancellationToken));

    private ActionResult<T> Respond<T>(SharedKernel.Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}
