using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Procurement.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Procurement.Application.Services;

internal static class ProcAccounts
{
    private static readonly string[] Liability = ["Liability"];

    /// <summary>Where the bills of carriers and agents wait: its own account, or the one of goods received.</summary>
    public static async Task<Result<string>> LandedCostAsync(this IChartOfAccounts chart, ProcurementOptions options, CancellationToken ct)
    {
        var code = options.LandedCostAccountCode?.Trim();
        if (string.IsNullOrEmpty(code))
        {
            return await chart.GrniAsync(options, ct);
        }

        var account = await chart.CheckAsync([(code, Liability)], ct);
        return account.IsFailure ? account.Error : code;
    }

    public static async Task<Result<string>> GrniAsync(this IChartOfAccounts chart, ProcurementOptions options, CancellationToken ct)
    {
        var code = options.GoodsReceivedNotInvoicedAccountCode?.Trim();
        if (string.IsNullOrEmpty(code))
        {
            return ProcErrors.GrniAccountNotSet;
        }

        var account = await chart.CheckAsync([(code, Liability)], ct);
        return account.IsFailure ? account.Error : code;
    }

    public static async Task<Result> CheckAsync(this IChartOfAccounts chart, IReadOnlyList<(string Code, string[] Types)> wanted, CancellationToken ct)
    {
        var found = (await chart.GetAsync(wanted.Select(w => w.Code).Distinct().ToList(), ct)).ToDictionary(a => a.Code);
        foreach (var (code, types) in wanted)
        {
            if (!found.TryGetValue(code, out var account))
            {
                return ProcErrors.AccountNotFound(code);
            }

            if (!account.IsActive)
            {
                return ProcErrors.AccountInactive(code);
            }

            if (!types.Contains(account.Type))
            {
                return ProcErrors.AccountWrongType(code, string.Join(" or ", types));
            }
        }

        return Result.Success();
    }
}
