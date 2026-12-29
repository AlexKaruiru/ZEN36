using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Sales.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Sales.Application.Services;

internal static class SalesAccounts
{
    private static readonly string[] Expense = ["Expense"];

    public static async Task<Result<string>> CostOfSalesAsync(this IChartOfAccounts chart, SalesOptions options, CancellationToken ct)
    {
        var code = options.CostOfSalesAccountCode?.Trim();
        if (string.IsNullOrEmpty(code))
        {
            return SalesErrors.CostOfSalesAccountNotSet;
        }

        var account = await chart.CheckAsync([(code, Expense)], ct);
        return account.IsFailure ? account.Error : code;
    }

    public static async Task<Result> CheckAsync(this IChartOfAccounts chart, IReadOnlyList<(string Code, string[] Types)> wanted, CancellationToken ct)
    {
        var found = (await chart.GetAsync(wanted.Select(w => w.Code).Distinct().ToList(), ct)).ToDictionary(a => a.Code);
        foreach (var (code, types) in wanted)
        {
            if (!found.TryGetValue(code, out var account))
            {
                return SalesErrors.AccountNotFound(code);
            }

            if (!account.IsActive)
            {
                return SalesErrors.AccountInactive(code);
            }

            if (!types.Contains(account.Type))
            {
                return SalesErrors.AccountWrongType(code, string.Join(" or ", types));
            }
        }

        return Result.Success();
    }
}
