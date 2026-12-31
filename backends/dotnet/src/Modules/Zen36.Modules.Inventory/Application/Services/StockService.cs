using FluentValidation;
using Microsoft.Extensions.Options;
using Zen36.Modules.Inventory.Application.Dtos;
using Zen36.Modules.Inventory.Application.Interfaces;
using Zen36.Modules.Inventory.Application.Validators;
using Zen36.Modules.Inventory.Contracts;
using Zen36.Modules.Inventory.Domain;
using Zen36.Modules.Ledger.Contracts;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Inventory.Application.Services;

/// <summary>
/// Stock documents: create → approve → post. Posting takes one module-wide lock, works out values from the current
/// balances, sends the journal to the ledger (idempotency key "inv:&lt;recordType&gt;:&lt;id&gt;") and only then moves stock.
/// A ledger refusal is stored on the document and committed; stock does not move; POST /post retries.
/// If stock is short when approving, the approval is refused (and rolled back) with the reason.
/// </summary>
// Not yet: FIFO valuation, serial numbers.
// TODO(auth): approve/reject should also need a permission once roles exist.
public sealed class StockService(
    IStockRepository stock,
    IStockQueries queries,
    IEnumerable<IStockReservations> reservations,
    IItemRepository items,
    IWarehouseRepository warehouses,
    IChartOfAccounts chart,
    IPostingService posting,
    IInvUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IClock clock,
    IApprovalPolicy approvals,
    IOptionsMonitor<InventoryOptions> options,
    IValidator<CreateStockDocumentRequest> validator,
    IValidator<CreateArrivalRequest> arrivalValidator) : IStockService, IStockReceiving, IStockIssuing, IStockTakeBack, IStockSendBack, IStockCosting, IInventoryCatalog, IInventoryList, IStockOnHand, IItemSelling
{
    public const string SourceModule = "inv";

    /// <summary>Serialises stock posting (and item account changes), so balances and averages never race.</summary>
    public const string PostingLock = "inv.stock_posting";

    public async Task<IReadOnlyList<StockDocumentDto>> ListAsync(StockDocumentKind? kind, CancellationToken cancellationToken) =>
        (await stock.ListDocumentsAsync(kind, cancellationToken)).Select(d => d.ToDto()).ToList();

    public async Task<Result<StockDocumentDto>> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await stock.GetDocumentAsync(id, false, cancellationToken) is { } d ? d.ToDto() : InvErrors.DocumentNotFound(id);

    public Task<Result<StockDocumentDto>> CreateAsync(CreateStockDocumentRequest request, CancellationToken cancellationToken) =>
        SaveAsync(null, request, cancellationToken);

    public Task<Result<StockDocumentDto>> CorrectAsync(Guid id, CreateStockDocumentRequest request, CancellationToken cancellationToken) =>
        SaveAsync(id, request, cancellationToken); // the kind stays, so the permission of the request's kind is the document's

    private async Task<Result<StockDocumentDto>> SaveAsync(Guid? correctId, CreateStockDocumentRequest request, CancellationToken cancellationToken)
    {
        if (request.Kind is StockDocumentKind.CostChange or StockDocumentKind.Arrival)
        {
            return request.Kind == StockDocumentKind.Arrival ? InvErrors.TravelsInvalid : InvErrors.CostChangeInvalid;
        }

        var needed = request.Kind switch
        {
            StockDocumentKind.Receipt => "inv.receipts.edit",
            StockDocumentKind.Issue => "inv.issues.edit",
            StockDocumentKind.Transfer => "inv.transfers.edit",
            _ => "inv.counts.edit",
        };
        if (!currentUser.HasPermission(needed))
        {
            return Error.Forbidden("auth.permission_required", $"You need the permission {needed}.");
        }

        var created = await CreateCoreAsync(request, null, cancellationToken, correctId);
        return created.IsFailure ? created.Error : created.Value.ToDto();
    }

    public async Task<Result> CheckAsync(DateOnly date, IReadOnlyList<ReceiveStockLine> lines, CancellationToken cancellationToken)
    {
        var found = (await items.GetByCodesAsync(lines.Select(l => Normalize(l.ItemCode)).Distinct().ToList(), cancellationToken)).ToDictionary(i => i.Code);
        var specs = new List<StockLineSpec>();
        foreach (var line in lines)
        {
            if (!found.TryGetValue(Normalize(line.ItemCode), out var item))
            {
                return InvErrors.ItemNotFound(line.ItemCode);
            }

            var batches = BatchRules.Check(
                StockDocumentKind.Receipt, date, item, line.Quantity, line.Batches?.Select(b => new BatchQuantity(b.Code, b.ExpiryDate, b.Quantity)).ToList(), returns: false);
            if (batches.IsFailure)
            {
                return batches.Error;
            }

            specs.Add(new StockLineSpec(item, line.Quantity, line.UnitCost, batches.Value));
        }

        return await CheckExpiryAsync(StockDocumentKind.Receipt, specs, cancellationToken);
    }

    /// <summary>Said when it is entered, not only when it is approved: a known batch with another expiry date.</summary>
    private async Task<Result> CheckExpiryAsync(StockDocumentKind kind, IReadOnlyList<StockLineSpec> lines, CancellationToken cancellationToken)
    {
        var named = lines.SelectMany(l => (l.Batches ?? []).Select(b => (l.Item, Batch: b with { Code = Normalize(b.Code) }))).ToList();
        if (named.Count == 0)
        {
            return Result.Success();
        }

        var known = (await stock.GetBatchesAsync(named.Select(n => n.Item.Id).Distinct().ToList(), named.Select(n => n.Batch.Code).Distinct().ToList(), [], cancellationToken))
            .ToDictionary(b => (b.ItemId, b.Code));
        return named.Select(n => BatchRules.SameExpiry(kind, n.Item.Code, n.Batch, known.GetValueOrDefault((n.Item.Id, n.Batch.Code)))).FirstOrDefault(r => r.IsFailure) ?? Result.Success();
    }

    public Task<Result<StockReceived>> ReceiveAsync(ReceiveStockCommand command, CancellationToken cancellationToken) =>
        FromSourceAsync(
            new StockSource(command.SourceKey, command.SourceModule, command.ApprovedBy, command.Reference, command.Party),
            new CreateStockDocumentRequest(
                StockDocumentKind.Receipt, command.Date, command.WarehouseCode, null, command.ContraAccountCode, command.Reference,
                $"From {command.SourceModule}", command.Lines.Select(l => new StockDocumentLineRequest(l.ItemCode, l.Quantity, l.UnitCost, l.Batches?.Select(b => new BatchQuantityDto(b.Code, b.ExpiryDate, b.Quantity)).ToList())).ToList()),
            cancellationToken);

    public Task<Result<StockReceived>> IssueAsync(IssueStockCommand command, CancellationToken cancellationToken) =>
        FromSourceAsync(
            new StockSource(command.SourceKey, command.SourceModule, command.ApprovedBy, command.Reference, command.Party),
            new CreateStockDocumentRequest(
                StockDocumentKind.Issue, command.Date, command.WarehouseCode, null, command.ContraAccountCode, command.Reference,
                $"For {command.SourceModule}", command.Lines.Select(l => new StockDocumentLineRequest(l.ItemCode, l.Quantity, null)).ToList()),
            cancellationToken);

    public Task<Result<StockReceived>> TakeBackAsync(TakeBackStockCommand command, CancellationToken cancellationToken) =>
        ReverseAsync(
            command.IssueSourceKey, StockDocumentKind.Issue, command.Lines, l => decimal.Round(Math.Abs(l.Value ?? 0m) / l.Quantity, 6),
            new StockSource(command.SourceKey, command.SourceModule, command.ApprovedBy, command.Reference),
            (warehouse, lines) => new CreateStockDocumentRequest(
                StockDocumentKind.Receipt, command.Date, warehouse, null, command.ContraAccountCode, command.Reference, $"Returned to {command.SourceModule}", lines),
            cancellationToken);

    public Task<Result<StockReceived>> SendBackAsync(SendBackStockCommand command, CancellationToken cancellationToken) =>
        ReverseAsync(
            command.ReceiptSourceKey, StockDocumentKind.Receipt, command.Lines, l => l.UnitCost ?? 0m,
            new StockSource(command.SourceKey, command.SourceModule, command.ApprovedBy, command.Reference),
            (warehouse, lines) => new CreateStockDocumentRequest(
                StockDocumentKind.Issue, command.Date, warehouse, null, command.ContraAccountCode, command.Reference, $"Sent back by {command.SourceModule}", lines),
            cancellationToken);

    public async Task<Result<StockReceived>> AddCostsAsync(AddStockCostsCommand command, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(command.SoldAccountCode))
        {
            var sold = await chart.CheckAsync([(command.SoldAccountCode, AccountChecks.IssueTarget)], cancellationToken);
            if (sold.IsFailure)
            {
                return sold.Error;
            }
        }

        return await FromSourceAsync(
            new StockSource(command.SourceKey, command.SourceModule, command.ApprovedBy, command.Reference)
            {
                SoldAccount = command.SoldAccountCode,
                AddedCosts = command.Lines.Select(l => l.Amount).ToList(),
            },
            new CreateStockDocumentRequest(
                StockDocumentKind.CostChange, command.Date, command.WarehouseCode, null, command.ContraAccountCode, command.Reference,
                $"From {command.SourceModule}", command.Lines.Select(l => new StockDocumentLineRequest(l.ItemCode, l.Quantity, null)).ToList()),
            cancellationToken);
    }

    /// <summary>The opposite of an earlier document of the same module, for all or part of its lines, at a cost taken from that document.</summary>
    private async Task<Result<StockReceived>> ReverseAsync(
        string earlierKey, StockDocumentKind earlierKind, IReadOnlyList<IssueStockLine> wanted, Func<StockDocumentLine, decimal> costOf, StockSource source,
        Func<string, IReadOnlyList<StockDocumentLineRequest>, CreateStockDocumentRequest> request, CancellationToken cancellationToken)
    {
        var found = await stock.FindBySourceKeyAsync(earlierKey, cancellationToken);
        var earlier = found is null ? null : await stock.GetDocumentAsync(found.Id, false, cancellationToken); // with its lines
        if (earlier is not { PostedAt: not null } || earlier.Kind != earlierKind)
        {
            return InvErrors.SourceInvalid;
        }

        var moved = earlier.Lines.ToDictionary(l => l.ItemCode);
        var returned = (await stock.GetReversalsAsync(earlier.Id, cancellationToken)).SelectMany(d => d.Lines).SelectMany(l => l.Batches.Select(b => (l.ItemCode, b.Code, b.Quantity)))
            .ToLookup(b => (b.ItemCode, b.Code), b => b.Quantity);
        var inBatches = (await items.GetByCodesAsync(moved.Keys, cancellationToken)).Where(i => i.TracksBatches).Select(i => i.Code).ToHashSet();
        var here = (await stock.GetBatchesAsync(moved.Values.Select(l => l.ItemId).ToList(), [], [earlier.WarehouseId], cancellationToken)).ToDictionary(b => b.Id);
        var held = (await stock.GetBatchBalancesAsync(here.Keys, [earlier.WarehouseId], cancellationToken)).ToDictionary(b => (b.ItemId, here[b.BatchId].Code), b => b.Quantity);
        var lines = new List<StockDocumentLineRequest>();
        foreach (var line in wanted)
        {
            if (!moved.TryGetValue(Normalize(line.ItemCode), out var before) || line.Quantity > before.Quantity)
            {
                return InvErrors.SourceInvalid;
            }

            // The batches it moved in, less what came back or went back before.
            var batches = new List<BatchQuantityDto>();
            var left = inBatches.Contains(before.ItemCode) ? line.Quantity : 0;
            foreach (var batch in before.Batches.OrderByDescending(b => b.ExpiryDate ?? DateOnly.MaxValue).ThenBy(b => b.Code, StringComparer.Ordinal))
            {
                var take = Math.Min(left, batch.Quantity - returned[(before.ItemCode, batch.Code)].Sum());
                if (earlierKind == StockDocumentKind.Receipt)
                {
                    take = Math.Min(take, held.GetValueOrDefault((before.ItemId, batch.Code))); // only what is still here can go back
                }

                if (take > 0)
                {
                    batches.Add(new BatchQuantityDto(batch.Code, batch.ExpiryDate, take));
                    left -= take;
                }
            }

            if (left > 0 && earlierKind == StockDocumentKind.Receipt && before.Batches.Count > 0)
            {
                return InvErrors.BatchesGone(before.ItemCode, earlier.WarehouseCode);
            }

            if (left > 0 && earlierKind == StockDocumentKind.Issue)
            {
                batches.Add(new BatchQuantityDto(StockBatch.Unknown, null, left)); // it went out before the item was kept in batches
            }

            lines.Add(new StockDocumentLineRequest(before.ItemCode, line.Quantity, costOf(before), batches));
        }

        return await FromSourceAsync(source with { Party = earlier.Party, ReversesId = earlier.Id }, request(earlier.WarehouseCode, lines), cancellationToken);
    }

    private async Task<Result<StockReceived>> FromSourceAsync(StockSource source, CreateStockDocumentRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(source.SourceKey) || source.SourceKey.Length > 100 || string.IsNullOrWhiteSpace(source.ApprovedBy))
        {
            return InvErrors.SourceInvalid;
        }

        if (await stock.FindBySourceKeyAsync(source.SourceKey, cancellationToken) is { } existing)
        {
            if (existing.Kind != request.Kind)
            {
                return InvErrors.SourceInvalid;
            }

            if (existing.ReadyToPost)
            {
                var retried = await WithLockedAsync(existing.Id, (d, ct) => d.ReadyToPost ? PostIfApprovedAsync(d, ct) : Task.FromResult(Result.Success()), cancellationToken);
                return retried.IsFailure ? retried.Error : Done(retried.Value);
            }

            return Done(existing.ToDto());
        }

        var created = await CreateCoreAsync(request, source, cancellationToken);
        return created.IsFailure ? created.Error : Done(created.Value.ToDto());

        static StockReceived Done(StockDocumentDto d) => new(d.Id, d.Number, d.PostedAt is not null, d.PostingError, d.TotalValue);
    }

    public async Task<IReadOnlyList<InventoryItemInfo>> GetItemsAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
        (await items.GetByCodesAsync(codes.Select(Normalize).Distinct().ToList(), cancellationToken)).Select(i => new InventoryItemInfo(i.Code, i.Name, i.Unit, i.IsActive, i.TracksBatches, i.Weight)).ToList();

    public async Task<IReadOnlyList<InventoryItemInfo>> ListItemsAsync(CancellationToken cancellationToken) =>
        (await items.ListAsync(true, cancellationToken)).OrderBy(i => i.Code, StringComparer.Ordinal).Select(i => new InventoryItemInfo(i.Code, i.Name, i.Unit, i.IsActive, i.TracksBatches, i.Weight)).ToList();

    public async Task<IReadOnlyList<InventoryWarehouseInfo>> ListWarehousesAsync(CancellationToken cancellationToken) =>
        (await warehouses.ListAsync(cancellationToken)).Where(w => !w.IsTransit).OrderBy(w => w.Code, StringComparer.Ordinal).Select(w => new InventoryWarehouseInfo(w.Code, w.Name, w.IsActive)).ToList();

    async Task<IReadOnlyList<StockOnHandInfo>> IStockOnHand.ListAsync(string warehouseCode, CancellationToken cancellationToken)
    {
        var held = (await queries.BalancesAsync(null, Normalize(warehouseCode), false, cancellationToken)).ToDictionary(b => b.ItemCode, b => b.Quantity);
        var expired = (await queries.BatchesAsync(null, Normalize(warehouseCode), clock.Today.AddDays(-1), false, clock.Today, cancellationToken))
            .GroupBy(b => b.ItemCode).ToDictionary(g => g.Key, g => g.Sum(b => b.Quantity));
        return (await items.ListAsync(false, cancellationToken)).OrderBy(i => i.Code, StringComparer.Ordinal)
            .Select(i => new StockOnHandInfo(i.Code, i.Name, i.Unit, held.GetValueOrDefault(i.Code) - expired.GetValueOrDefault(i.Code))).ToList();
    }

    async Task<IReadOnlyList<ItemSellingInfo>> IItemSelling.ListAsync(IReadOnlyCollection<string>? codes, CancellationToken cancellationToken)
    {
        var found = codes is null ? await items.ListAsync(false, cancellationToken) : (await items.GetByCodesAsync(codes, cancellationToken)).Where(i => i.IsActive).ToList();
        var groups = (await items.ListGroupsAsync(cancellationToken)).ToDictionary(g => g.Code, g => g.Name);
        return found.Select(i => new ItemSellingInfo(
            i.Code, i.GroupCode, i.GroupCode is { } g ? groups[g] : null, i.Price, i.TaxCode, i.BarcodesOf(null),
            i.Packs.OrderBy(p => p.Quantity).Select(p => new ItemPackInfo(p.Name, p.Quantity, p.PriceWith(i.Price), i.BarcodesOf(p.Name))).ToList())).ToList();
    }

    public async Task<InventoryWarehouseInfo?> GetWarehouseAsync(string code, CancellationToken cancellationToken) =>
        await warehouses.GetAsync(Normalize(code), false, cancellationToken) is { IsTransit: false } w ? new InventoryWarehouseInfo(w.Code, w.Name, w.IsActive) : null;

    private async Task<Result<StockDocument>> CreateCoreAsync(
        CreateStockDocumentRequest request, StockSource? source, CancellationToken cancellationToken, Guid? correctId = null)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var warehouse = await warehouses.GetAsync(Normalize(request.WarehouseCode), false, cancellationToken);
        if (warehouse is null)
        {
            return InvErrors.WarehouseNotFound(request.WarehouseCode);
        }

        Warehouse? toWarehouse = null;
        if (!string.IsNullOrWhiteSpace(request.ToWarehouseCode))
        {
            toWarehouse = await warehouses.GetAsync(Normalize(request.ToWarehouseCode), false, cancellationToken);
            if (toWarehouse is null)
            {
                return InvErrors.WarehouseNotFound(request.ToWarehouseCode);
            }
        }

        var codes = request.Lines.Select(l => Normalize(l.ItemCode)).ToList();
        var found = (await items.GetByCodesAsync(codes.Distinct().ToList(), cancellationToken)).ToDictionary(i => i.Code);
        var lines = new List<StockLineSpec>();
        for (var i = 0; i < codes.Count; i++)
        {
            if (!found.TryGetValue(codes[i], out var item))
            {
                return InvErrors.ItemNotFound(request.Lines[i].ItemCode);
            }

            lines.Add(new StockLineSpec(
                item, request.Lines[i].Quantity, request.Lines[i].UnitCost, request.Lines[i].Batches?.Select(b => new BatchQuantity(b.Batch, b.ExpiryDate, b.Quantity)).ToList(), source?.AddedCosts?[i]));
        }

        var expiry = await CheckExpiryAsync(request.Kind, lines, cancellationToken);
        if (expiry.IsFailure)
        {
            return expiry.Error;
        }

        var contraTypes = request.Kind switch
        {
            StockDocumentKind.Receipt when source is { Reverses: true } => AccountChecks.IssueTarget, // where it was issued to
            StockDocumentKind.Receipt or StockDocumentKind.CostChange => AccountChecks.ReceiptSource,
            StockDocumentKind.Issue when source is { Reverses: true } => AccountChecks.ReceiptSource,
            StockDocumentKind.Issue => AccountChecks.IssueTarget,
            _ => null,
        };
        if (contraTypes is not null && !string.IsNullOrWhiteSpace(request.ContraAccountCode))
        {
            var contra = await chart.CheckAsync([(request.ContraAccountCode, contraTypes)], cancellationToken);
            if (contra.IsFailure)
            {
                return contra.Error;
            }
        }

        return await unitOfWork.InTransactionAsync<StockDocument>(async ct =>
        {
            StockDocument? existing = null;
            if (correctId is { } id)
            {
                await unitOfWork.LockAsync<StockDocument>([id], ct);
                existing = await stock.GetDocumentAsync(id, true, ct);
                if (existing is null)
                {
                    return InvErrors.DocumentNotFound(id);
                }
            }

            var prefix = StockDocument.Prefix(request.Kind);
            var number = existing?.Number ?? $"{prefix}-{await unitOfWork.NextNumberAsync(prefix, ct):D6}";
            var created = StockDocument.Create(
                number, request.Kind, request.Date, warehouse, toWarehouse, request.ContraAccountCode, request.Reference, request.Notes, lines,
                sendsBack: source is { Reverses: true }, transit: request.Travels ? await TransitAsync(ct) : null);
            if (created.IsFailure)
            {
                return created.Error;
            }

            var document = existing ?? created.Value;
            if (existing is not null)
            {
                var corrected = existing.Correct(created.Value);
                if (corrected.IsFailure)
                {
                    return corrected.Error;
                }

                await unitOfWork.SaveChangesAsync(ct); // before it can be approved by policy: lines change only while it waits
            }

            if (source is null)
            {
                document.ApplyApprovalPolicy(approvals, document.RecordType, currentUser, clock.UtcNow);
            }
            else
            {
                // Approved in the calling module; its maker/checker trail lives there.
                document.SetSource(source.SourceKey, source.Party, source.ReversesId, source.SoldAccount);
                document.AutoApprove(source.ApprovedBy, $"Approved in {source.SourceModule} ({source.Reference}).", clock.UtcNow);
            }

            if (existing is null)
            {
                stock.Add(document);
            }

            if (source is not null && !await unitOfWork.TrySaveChangesAsync(ct))
            {
                return InvErrors.SourceRace(source.SourceKey); // the same source document is being received right now
            }

            await unitOfWork.SaveChangesAsync(ct);
            var posted = await PostIfApprovedAsync(document, ct);
            return posted.IsFailure ? posted.Error : document;
        }, cancellationToken);
    }

    /// <summary>Made once, when the first transfer travels.</summary>
    private async Task<Warehouse> TransitAsync(CancellationToken ct)
    {
        await unitOfWork.LockAsync("inv.transit_warehouse", ct);
        if (await warehouses.GetTransitAsync(ct) is { } known)
        {
            return known;
        }

        var code = "IN-TRANSIT";
        for (var i = 2; await warehouses.GetAsync(code, false, ct) is not null; i++)
        {
            code = $"IN-TRANSIT-{i}"; // the company has a warehouse of this name
        }

        var transit = Warehouse.Transit(code);
        warehouses.Add(transit);
        await unitOfWork.SaveChangesAsync(ct);
        return transit;
    }

    public async Task<Result<StockDocumentDto>> ArriveAsync(CreateArrivalRequest request, CancellationToken cancellationToken)
    {
        var validation = await arrivalValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        return await unitOfWork.InTransactionAsync<StockDocumentDto>(async ct =>
        {
            await unitOfWork.LockAsync<StockDocument>([request.TransferId], ct); // two arrivals at one moment do not both take what is left
            if (await stock.GetDocumentAsync(request.TransferId, false, ct) is not { } transfer)
            {
                return InvErrors.DocumentNotFound(request.TransferId);
            }

            var code = string.IsNullOrWhiteSpace(request.WarehouseCode) ? transfer.ToWarehouseCode ?? transfer.WarehouseCode : request.WarehouseCode;
            if (await warehouses.GetAsync(Normalize(code), false, ct) is not { } warehouse)
            {
                return InvErrors.WarehouseNotFound(code);
            }

            var prefix = StockDocument.Prefix(StockDocumentKind.Arrival);
            var created = StockDocument.Arrive(
                $"{prefix}-{await unitOfWork.NextNumberAsync(prefix, ct):D6}", request.Date, transfer, warehouse, request.Notes, OnTheWay.Of(transfer, await ArrivalsAsync(transfer.Id, ct)),
                request.Lines.Select(l => new ArrivalLineSpec(
                    Normalize(l.ItemCode), l.Quantity, l.Missing, l.Batches?.Select(b => new ArrivalBatch(b.Batch, null, b.Quantity, b.Missing)).ToList())).ToList());
            if (created.IsFailure)
            {
                return created.Error;
            }

            var arrival = created.Value;
            arrival.ApplyApprovalPolicy(approvals, arrival.RecordType, currentUser, clock.UtcNow);
            stock.Add(arrival);
            await unitOfWork.SaveChangesAsync(ct);
            var posted = await PostIfApprovedAsync(arrival, ct);
            return posted.IsFailure ? posted.Error : arrival.ToDto();
        }, cancellationToken);
    }

    /// <summary>All but the rejected ones.</summary>
    private async Task<List<StockDocument>> ArrivalsAsync(Guid transferId, CancellationToken ct) =>
        (await stock.GetReversalsAsync(transferId, ct)).Where(a => a.Kind == StockDocumentKind.Arrival && a.Status != ApprovalStatus.Rejected).ToList();

    public async Task<IReadOnlyList<OnTheWayDto>> OnTheWayAsync(CancellationToken cancellationToken)
    {
        var transfers = await stock.ListTravellingAsync(cancellationToken);
        var byId = (await items.GetManyAsync(transfers.SelectMany(t => t.Lines).Select(l => l.ItemId).Distinct().ToList(), cancellationToken)).ToDictionary(i => i.Id);
        var rows = new List<OnTheWayDto>();
        foreach (var transfer in transfers)
        {
            rows.Add(transfer.ToOnTheWay(await ArrivalsAsync(transfer.Id, cancellationToken), byId));
        }

        return rows;
    }

    public async Task<Result<OnTheWayDto>> OnTheWayAsync(Guid transferId, CancellationToken cancellationToken)
    {
        if (await stock.GetDocumentAsync(transferId, false, cancellationToken) is not { } transfer)
        {
            return InvErrors.DocumentNotFound(transferId);
        }

        if (!transfer.Travels || !transfer.IsPosted)
        {
            return InvErrors.NotTravelling(transfer.Number);
        }

        var byId = (await items.GetManyAsync(transfer.Lines.Select(l => l.ItemId).ToList(), cancellationToken)).ToDictionary(i => i.Id);
        return transfer.ToOnTheWay(await ArrivalsAsync(transferId, cancellationToken), byId);
    }

    public Task<Result<StockDocumentDto>> ApproveAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        WithLockedAsync(id, async (document, ct) =>
        {
            var approved = document.Approve(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt);
            return approved.IsFailure ? approved : await PostIfApprovedAsync(document, ct);
        }, cancellationToken);

    public Task<Result<StockDocumentDto>> RejectAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        WithLockedAsync(id, async (document, ct) =>
        {
            var rejected = document.Reject(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt);
            if (rejected.IsSuccess)
            {
                await unitOfWork.SaveChangesAsync(ct);
            }

            return rejected;
        }, cancellationToken);

    public async Task<Result<StockDocumentDto>> PostAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await WithLockedAsync(id, (document, ct) =>
            document.ReadyToPost ? PostIfApprovedAsync(document, ct) : Task.FromResult<Result>(InvErrors.NotPostable(document.Number)), cancellationToken);
        return result is { IsSuccess: true, Value.PostingError: { } reason } ? InvErrors.PostingFailed(result.Value.Number, reason) : result;
    }

    public async Task<IReadOnlyList<StockBalanceDto>> BalancesAsync(string? itemCode, string? warehouseCode, bool includeZero, CancellationToken cancellationToken)
    {
        var rows = await queries.BalancesAsync(itemCode is null ? null : Normalize(itemCode), warehouseCode is null ? null : Normalize(warehouseCode), includeZero, cancellationToken);
        var reserved = new Dictionary<(string, string), decimal>();
        foreach (var source in reservations)
        {
            foreach (var r in await source.ListAsync(cancellationToken))
            {
                reserved[(r.ItemCode, r.WarehouseCode)] = reserved.GetValueOrDefault((r.ItemCode, r.WarehouseCode)) + r.Quantity;
            }
        }

        return rows.Select(b => b with { Reserved = reserved.GetValueOrDefault((b.ItemCode, b.WarehouseCode)) }).ToList();
    }

    public async Task<Result<IReadOnlyList<StockMoveDto>>> MovesAsync(string itemCode, string? warehouseCode, DateOnly? start, DateOnly? end, CancellationToken cancellationToken)
    {
        var item = await items.GetAsync(Normalize(itemCode), false, cancellationToken);
        return item is null
            ? InvErrors.ItemNotFound(itemCode)
            : Result<IReadOnlyList<StockMoveDto>>.Success(await queries.MovesAsync(item.Id, warehouseCode is null ? null : Normalize(warehouseCode), start, end, cancellationToken));
    }

    public Task<IReadOnlyList<BatchOnHandDto>> BatchesAsync(string? itemCode, string? warehouseCode, int? expiringInDays, bool includeZero, CancellationToken cancellationToken) =>
        queries.BatchesAsync(
            itemCode is null ? null : Normalize(itemCode), warehouseCode is null ? null : Normalize(warehouseCode),
            expiringInDays is { } days ? clock.Today.AddDays(Math.Clamp(days, 0, 3650)) : null, includeZero, clock.Today, cancellationToken);

    public async Task<Result<IReadOnlyList<BatchMoveDto>>> BatchMovesAsync(string itemCode, string batch, CancellationToken cancellationToken)
    {
        if (await items.GetAsync(Normalize(itemCode), false, cancellationToken) is not { } item)
        {
            return InvErrors.ItemNotFound(itemCode);
        }

        return await queries.BatchMovesAsync(item.Id, Normalize(batch), cancellationToken) is { } moves
            ? Result<IReadOnlyList<BatchMoveDto>>.Success(moves)
            : InvErrors.BatchNotFound(item.Code, batch);
    }

    public Task<IReadOnlyList<ReorderRowDto>> ReorderAsync(CancellationToken cancellationToken) => queries.ReorderAsync(cancellationToken);

    private async Task<Result> PostIfApprovedAsync(StockDocument document, CancellationToken ct)
    {
        if (!document.ReadyToPost)
        {
            return Result.Success();
        }

        await unitOfWork.LockAsync(PostingLock, ct);
        var itemIds = document.Lines.Select(l => l.ItemId).ToList();
        var warehouseIds = new[] { document.WarehouseId, document.ToWarehouseId, document.TransitWarehouseId }.OfType<Guid>().ToList();
        var byId = (await items.GetManyAsync(itemIds, ct)).ToDictionary(i => i.Id);
        var balances = (await stock.GetBalancesAsync(itemIds, warehouseIds, ct)).ToDictionary(b => (b.ItemId, b.WarehouseId));

        var planned = StockPlan.Create(document, byId, balances, options.CurrentValue.AmountDecimals, await LeftOnTheWayAsync(document, ct));
        if (planned.IsFailure)
        {
            return planned.Error;
        }

        var batches = await PlanBatchesAsync(document, byId, warehouseIds, ct);
        if (batches.IsFailure)
        {
            return batches.Error;
        }

        var plan = planned.Value;
        Guid? journalId = null;
        if (plan.JournalLines.Count > 0)
        {
            var command = new PostJournalCommand(
                document.Date, document.Number, $"{document.Kind} {document.Number}" + (document.Reference is null ? string.Empty : $" ({document.Reference})"),
                plan.JournalLines.Select(l => new PostingLine(l.Account, l.Debit, l.Credit)).ToList(),
                SourceModule, $"inv:{document.RecordType}:{document.Id:N}");
            var journal = await posting.PostAsync(command, ct);
            if (journal.IsFailure)
            {
                document.MarkPostingFailed(journal.Error.Message);
                await unitOfWork.SaveChangesAsync(ct);
                return Result.Success();
            }

            journalId = journal.Value.JournalId;
        }

        plan.Apply(balances, stock.Add, stock.Add, journalId, clock.UtcNow);
        batches.Value.Apply(stock.Add, stock.Add, stock.Add);
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }

    /// <summary>For an arrival: what is there to come in, now that nothing else posts.</summary>
    private async Task<IReadOnlyList<OnTheWay>?> LeftOnTheWayAsync(StockDocument document, CancellationToken ct) =>
        document.Kind == StockDocumentKind.Arrival && await stock.GetDocumentAsync(document.ReversesId!.Value, false, ct) is { } transfer
            ? OnTheWay.Of(transfer, (await ArrivalsAsync(transfer.Id, ct)).Where(a => a.IsPosted))
            : null;

    private async Task<Result<BatchPlan>> PlanBatchesAsync(StockDocument document, Dictionary<Guid, Item> byId, List<Guid> warehouseIds, CancellationToken ct)
    {
        var inBatches = byId.Values.Where(i => i.TracksBatches).Select(i => i.Id).ToList();
        if (inBatches.Count == 0)
        {
            return BatchPlan.Create(document, byId, [], []);
        }

        var named = document.Lines.SelectMany(l => l.Batches).Select(b => b.Code).Distinct().ToList();
        var known = await stock.GetBatchesAsync(inBatches, named, warehouseIds, ct);
        return BatchPlan.Create(document, byId, known, await stock.GetBatchBalancesAsync(known.Select(b => b.Id).ToList(), warehouseIds, ct));
    }

    private Task<Result<StockDocumentDto>> WithLockedAsync(Guid id, Func<StockDocument, CancellationToken, Task<Result>> work, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<StockDocumentDto>(async ct =>
        {
            await unitOfWork.LockAsync<StockDocument>([id], ct);
            var document = await stock.GetDocumentAsync(id, true, ct);
            if (document is null)
            {
                return InvErrors.DocumentNotFound(id);
            }

            var done = await work(document, ct);
            return done.IsFailure ? done.Error : document.ToDto();
        }, cancellationToken);

    private static string Normalize(string code) => (code ?? string.Empty).Trim().ToUpperInvariant();
}

internal sealed record StockSource(string SourceKey, string SourceModule, string ApprovedBy, string Reference, string? Party = null, Guid? ReversesId = null)
{
    public bool Reverses => ReversesId is not null;

    public string? SoldAccount { get; init; }

    /// <summary>CostChange only, one for each line.</summary>
    public IReadOnlyList<decimal>? AddedCosts { get; init; }
}
