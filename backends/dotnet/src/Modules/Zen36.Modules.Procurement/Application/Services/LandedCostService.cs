using FluentValidation;
using Microsoft.Extensions.Options;
using Zen36.Modules.Inventory.Contracts;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Procurement.Application.Dtos;
using Zen36.Modules.Procurement.Application.Interfaces;
using Zen36.Modules.Procurement.Application.Validators;
using Zen36.Modules.Procurement.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Procurement.Application.Services;

/// <summary>Landed cost: shared here, added to stock by <see cref="IStockCosting"/>, which finds what it already did by the source key.</summary>
public sealed class LandedCostService(
    ILandedCostRepository store,
    IProcRepository purchasing,
    IPurchaseReturnRepository returns,
    IShipmentRepository shipments,
    IInventoryCatalog catalog,
    IStockCosting stock,
    IChartOfAccounts chart,
    IProcUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IClock clock,
    IApprovalPolicy approvals,
    IOptionsMonitor<ProcurementOptions> options,
    IValidator<CreateLandedCostRequest> validator) : ILandedCostService
{
    public async Task<IReadOnlyList<LandedCostDto>> ListAsync(CancellationToken cancellationToken) =>
        (await store.ListAsync(cancellationToken)).Select(c => c.ToDto()).ToList();

    public async Task<Result<LandedCostDto>> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await store.GetAsync(id, false, cancellationToken) is { } c ? c.ToDto() : ProcErrors.LandedCostNotFound(id);

    public async Task<Result<IReadOnlyList<LandedCostItemDto>>> PreviewAsync(CreateLandedCostRequest request, CancellationToken cancellationToken)
    {
        var made = await MakeAsync("LC", request, cancellationToken);
        return made.IsFailure ? made.Error : Result<IReadOnlyList<LandedCostItemDto>>.Success(made.Value.ToDto().Items);
    }

    public Task<Result<LandedCostDto>> CreateAsync(CreateLandedCostRequest request, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<LandedCostDto>(async ct =>
        {
            var made = await MakeAsync($"LC-{await unitOfWork.NextNumberAsync("LC", ct):D6}", request, ct);
            if (made.IsFailure)
            {
                return made.Error;
            }

            var landed = made.Value;
            if ((await purchasing.GetReceiptAsync(request.ReceiptIds[0], false, ct))?.ShipmentId is { } shipmentId)
            {
                await unitOfWork.LockAsync<Shipment>([shipmentId], ct); // it may be closed at this moment
                if (await shipments.GetAsync(shipmentId, false, ct) is { IsClosed: true } closed)
                {
                    return ProcErrors.ShipmentClosed(closed.Number);
                }
            }

            landed.ApplyApprovalPolicy(approvals, LandedCost.RecordType, currentUser, clock.UtcNow);
            store.Add(landed);
            await unitOfWork.SaveChangesAsync(ct);
            await PostIfApprovedAsync(landed, ct);
            return landed.ToDto();
        }, cancellationToken);

    public Task<Result<LandedCostDto>> ApproveAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        ChangeAsync(id, landed => landed.Approve(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt), cancellationToken);

    public Task<Result<LandedCostDto>> RejectAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        ChangeAsync(id, landed => landed.Reject(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt), cancellationToken);

    public async Task<Result<LandedCostDto>> PostAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await ChangeAsync(id, landed => landed.ReadyToPost ? Result.Success() : ProcErrors.NotPostable(landed.Number), cancellationToken);
        return result is { IsSuccess: true, Value.PostingError: { } reason } ? ProcErrors.PostingFailed(result.Value.Number, reason) : result;
    }

    private async Task<Result<LandedCost>> MakeAsync(string number, CreateLandedCostRequest request, CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var receipts = new List<GoodsReceipt>();
        foreach (var id in request.ReceiptIds)
        {
            if (await purchasing.GetReceiptAsync(id, false, ct) is not { } receipt)
            {
                return ProcErrors.ReceiptNotFound(id);
            }

            receipts.Add(receipt);
        }

        var back = new List<PurchaseReturn>();
        foreach (var orderId in receipts.Select(r => r.OrderId).Distinct())
        {
            back.AddRange(await returns.ListAsync(orderId, ct));
        }

        var codes = receipts.SelectMany(r => r.Lines).Select(l => l.ItemCode).OfType<string>().Distinct().ToList();
        var weights = (await catalog.GetItemsAsync(codes, ct)).ToDictionary(i => i.Code, i => i.Weight);
        var decimals = options.CurrentValue.AmountDecimals;
        var goods = LandedCost.Goods(receipts, back, weights, decimals);
        return goods.IsFailure
            ? goods.Error
            : LandedCost.Create(
                number, request.Date, request.Reference, request.Notes, receipts, goods.Value,
                request.Costs.Select(c => new CostInput(c.Description, c.Amount, c.Basis, c.ItemCode)).ToList(), decimals);
    }

    /// <summary>A refusal is kept on the record; <see cref="PostAsync"/> tries again.</summary>
    private async Task PostIfApprovedAsync(LandedCost landed, CancellationToken ct)
    {
        if (!landed.ReadyToPost)
        {
            return;
        }

        var added = await AddCostsAsync(landed, ct);
        if (added is { IsSuccess: true, Value: { Posted: true } done })
        {
            landed.MarkPosted(done.Number, done.Value ?? 0m, clock.UtcNow);
        }
        else
        {
            landed.MarkPostingFailed(added.IsFailure ? added.Error.Message : added.Value.PostingError ?? "not posted");
        }

        await unitOfWork.SaveChangesAsync(ct);
    }

    private async Task<Result<StockReceived>> AddCostsAsync(LandedCost landed, CancellationToken ct)
    {
        var account = await chart.LandedCostAsync(options.CurrentValue, ct);
        if (account.IsFailure)
        {
            return account.Error;
        }

        var sold = options.CurrentValue.SoldGoodsCostAccountCode?.Trim();
        return await stock.AddCostsAsync(
            new AddStockCostsCommand(
                landed.SourceKey, PurchasingService.SourceModule, landed.VerifiedBy ?? currentUser.UserName ?? "system", landed.Date, landed.WarehouseCode, account.Value,
                string.IsNullOrEmpty(sold) ? null : sold, landed.Number,
                landed.Items.Where(i => i.Share > 0).Select(i => new AddStockCostLine(i.ItemCode, i.Quantity, i.Share)).ToList()),
            ct);
    }

    private Task<Result<LandedCostDto>> ChangeAsync(Guid id, Func<LandedCost, Result> change, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<LandedCostDto>(async ct =>
        {
            await unitOfWork.LockAsync<LandedCost>([id], ct);
            if (await store.GetAsync(id, true, ct) is not { } landed)
            {
                return ProcErrors.LandedCostNotFound(id);
            }

            var done = change(landed);
            if (done.IsFailure)
            {
                return done.Error;
            }

            await unitOfWork.SaveChangesAsync(ct);
            await PostIfApprovedAsync(landed, ct);
            return landed.ToDto();
        }, cancellationToken);
}
