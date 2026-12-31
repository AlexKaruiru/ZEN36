using Zen36.SharedKernel;

namespace Zen36.Modules.Inventory.Domain;

/// <summary>So much of one batch.</summary>
/// <param name="ExpiryDate">Last day it may be used or sold; null: it does not expire.</param>
public sealed record BatchQuantity(string Code, DateOnly? ExpiryDate, decimal Quantity);

/// <summary>What the supplier made in one go: one number on the box, one expiry date. Neither ever changes.</summary>
public sealed class StockBatch : Entity
{
    public const int CodeMaxLength = 50;

    /// <summary>For stock that comes back from before the item was kept in batches.</summary>
    public const string Unknown = "UNKNOWN";

    private StockBatch() { } // EF Core

    internal StockBatch(Guid itemId, string code, DateOnly? expiryDate) => (ItemId, Code, ExpiryDate) = (itemId, code, expiryDate);

    public Guid ItemId { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public DateOnly? ExpiryDate { get; private set; }

    public bool ExpiredOn(DateOnly date) => ExpiryDate < date;
}

/// <summary>On hand of one batch in one warehouse. All batches of an item there together are its <see cref="StockBalance"/>, which has the value.</summary>
public sealed class BatchBalance : Entity
{
    private BatchBalance() { } // EF Core

    internal BatchBalance(StockBatch batch, Guid warehouseId) => (BatchId, ItemId, WarehouseId) = (batch.Id, batch.ItemId, warehouseId);

    public Guid BatchId { get; private set; }

    public Guid ItemId { get; private set; }

    public Guid WarehouseId { get; private set; }

    public decimal Quantity { get; private set; }

    internal void Move(decimal quantity) => Quantity += quantity;
}

/// <summary>One batch in or out of one warehouse. Written once, never changed: this is what a recall reads.</summary>
public sealed class BatchMove : Entity
{
    private BatchMove() { } // EF Core

    internal BatchMove(StockDocument document, StockBatch batch, Guid warehouseId, decimal quantity)
    {
        DocumentId = document.Id;
        BatchId = batch.Id;
        ItemId = batch.ItemId;
        WarehouseId = warehouseId;
        Date = document.Date;
        Quantity = quantity;
    }

    public Guid DocumentId { get; private set; }

    public Guid BatchId { get; private set; }

    public Guid ItemId { get; private set; }

    public Guid WarehouseId { get; private set; }

    public DateOnly Date { get; private set; }

    /// <summary>Signed: positive in, negative out.</summary>
    public decimal Quantity { get; private set; }
}

public static class BatchRules
{
    public const int MaxPerLine = 50;

    /// <summary>
    /// The batches of one line, tidied. Receipts and counts of an item kept in batches must name them; issues and transfers may leave them out, then
    /// what expires first goes. Together they are the quantity of the line.
    /// </summary>
    /// <param name="returns">Goods that come back or go back: they may have expired.</param>
    public static Result<IReadOnlyList<BatchQuantity>> Check(
        StockDocumentKind kind, DateOnly date, Item item, decimal quantity, IReadOnlyList<BatchQuantity>? given, bool returns)
    {
        if (given is not { Count: > 0 })
        {
            var needed = item.TracksBatches && (kind == StockDocumentKind.Receipt || (kind == StockDocumentKind.Count && quantity > 0));
            return needed ? InvErrors.BatchesRequired(item.Code) : Result<IReadOnlyList<BatchQuantity>>.Success([]);
        }

        if (!item.TracksBatches)
        {
            return InvErrors.BatchesNotAllowed(item.Code);
        }

        var batches = given.Select(b => b with { Code = (b.Code ?? string.Empty).Trim().ToUpperInvariant() }).ToList();
        if (batches.Count > MaxPerLine || batches.Any(b => b.Code.Length is 0 or > StockBatch.CodeMaxLength || !b.Code.All(c => c is >= ' ' and <= '~'))
            || batches.Select(b => b.Code).Distinct().Count() != batches.Count
            || batches.Any(b => b.Quantity < 0 || (b.Quantity == 0 && kind != StockDocumentKind.Count) || decimal.Round(b.Quantity, 4) != b.Quantity)
            || batches.Sum(b => b.Quantity) != quantity)
        {
            return InvErrors.BatchesInvalid(item.Code);
        }

        if (kind == StockDocumentKind.Receipt && !returns && batches.Find(b => b.ExpiryDate < date) is { } expired)
        {
            return InvErrors.BatchAlreadyExpired(item.Code, expired.Code, expired.ExpiryDate!.Value);
        }

        return batches;
    }

    /// <summary>One batch, one expiry date. When taking stock out, leaving the date out is fine.</summary>
    public static Result SameExpiry(StockDocumentKind kind, string item, BatchQuantity given, StockBatch? known) =>
        known is null || known.ExpiryDate == given.ExpiryDate || (given.ExpiryDate is null && kind is StockDocumentKind.Issue or StockDocumentKind.Transfer)
            ? Result.Success()
            : InvErrors.BatchExpiryDiffers(item, known.Code, known.ExpiryDate);
}

/// <summary>
/// Which batches a stock document moves, beside <see cref="StockPlan"/>, which works out quantities and values: batches never change what stock is
/// worth. Changes nothing until <see cref="Apply"/>.
/// </summary>
public sealed class BatchPlan
{
    private readonly StockDocument _document;
    private readonly Dictionary<(Guid Item, string Code), StockBatch> _batches;
    private readonly Dictionary<(Guid Batch, Guid Warehouse), BatchBalance> _balances;
    private readonly List<StockBatch> _new = [];
    private readonly List<(StockBatch Batch, Guid Warehouse, decimal Quantity)> _moves = [];
    private readonly List<(StockDocumentLine Line, BatchQuantity Batch)> _taken = [];

    private BatchPlan(StockDocument document, IEnumerable<StockBatch> batches, IEnumerable<BatchBalance> balances)
    {
        _document = document;
        _batches = batches.ToDictionary(b => (b.ItemId, b.Code));
        _balances = balances.ToDictionary(b => (b.BatchId, b.WarehouseId));
    }

    /// <param name="batches">Of these items: those named in the document and those with stock in its warehouses.</param>
    public static Result<BatchPlan> Create(
        StockDocument document, IReadOnlyDictionary<Guid, Item> items, IEnumerable<StockBatch> batches, IEnumerable<BatchBalance> balances)
    {
        var plan = new BatchPlan(document, batches, balances);
        foreach (var line in document.Lines)
        {
            var item = items[line.ItemId];
            if (document.Kind == StockDocumentKind.Arrival)
            {
                var arrived = plan.Arrive(line, item);
                if (arrived.IsFailure)
                {
                    return arrived.Error;
                }

                continue;
            }

            // Again: the item may have been switched to batches, or back, since the document was entered.
            var given = BatchRules.Check(document.Kind, document.Date, item, line.Quantity, line.Batches.Select(b => b.ToQuantity()).ToList(), document.ReversesId is not null);
            if (given.IsFailure)
            {
                return given.Error;
            }

            if (item.TracksBatches && document.Kind != StockDocumentKind.CostChange)
            {
                var added = plan.Add(line, item, given.Value);
                if (added.IsFailure)
                {
                    return added.Error;
                }
            }
        }

        return plan;
    }

    /// <summary>Call only after the ledger accepted, together with the stock plan.</summary>
    public void Apply(Action<StockBatch> addBatch, Action<BatchBalance> addBalance, Action<BatchMove> addMove)
    {
        _new.ForEach(addBatch);
        foreach (var (batch, warehouse, quantity) in _moves)
        {
            if (!_balances.TryGetValue((batch.Id, warehouse), out var balance))
            {
                balance = _balances[(batch.Id, warehouse)] = new BatchBalance(batch, warehouse);
                addBalance(balance);
            }

            balance.Move(quantity);
            addMove(new BatchMove(_document, batch, warehouse, quantity));
        }

        _taken.ForEach(t => t.Line.AddBatch(t.Batch));
    }

    private Result Add(StockDocumentLine line, Item item, IReadOnlyList<BatchQuantity> given)
    {
        foreach (var one in given)
        {
            var same = BatchRules.SameExpiry(_document.Kind, item.Code, one, _batches.GetValueOrDefault((item.Id, one.Code)));
            if (same.IsFailure)
            {
                return same;
            }
        }

        switch (_document.Kind)
        {
            case StockDocumentKind.Receipt:
                foreach (var one in given)
                {
                    _moves.Add((Batch(item, one), _document.WarehouseId, one.Quantity));
                }

                return Result.Success();

            case StockDocumentKind.Count:
                var counted = given.ToDictionary(b => Batch(item, b), b => b.Quantity);
                foreach (var batch in _batches.Values.Where(b => b.ItemId == item.Id).OrderBy(b => b.Code, StringComparer.Ordinal))
                {
                    var difference = counted.GetValueOrDefault(batch) - Held(batch); // not found: none left
                    if (difference != 0)
                    {
                        _moves.Add((batch, _document.WarehouseId, difference));
                    }
                }

                return Result.Success();

            default:
                return Take(line, item, given);
        }
    }

    private Result Arrive(StockDocumentLine line, Item item)
    {
        foreach (var one in line.Batches)
        {
            var batch = _batches.GetValueOrDefault((item.Id, one.Code));
            var held = batch is null ? 0 : _balances.GetValueOrDefault((batch.Id, _document.TransitWarehouseId!.Value))?.Quantity ?? 0;
            if (held < one.Quantity + one.Missing)
            {
                return InvErrors.ArrivalTooMuch($"{item.Code} batch {one.Code}", held);
            }

            _moves.Add((batch!, _document.TransitWarehouseId!.Value, -(one.Quantity + one.Missing)));
            if (one.Quantity > 0)
            {
                _moves.Add((batch!, _document.WarehouseId, one.Quantity));
            }
        }

        return Result.Success();
    }

    private Result Take(StockDocumentLine line, Item item, IReadOnlyList<BatchQuantity> given)
    {
        if (given.Count == 0)
        {
            var left = line.Quantity;
            var usable = _batches.Values.Where(b => b.ItemId == item.Id && Held(b) > 0 && !b.ExpiredOn(_document.Date))
                .OrderBy(b => b.ExpiryDate ?? DateOnly.MaxValue).ThenBy(b => b.Code, StringComparer.Ordinal).ToList();
            var inDate = usable.Sum(Held);
            if (inDate < left)
            {
                return InvErrors.RestExpired(item.Code, _document.WarehouseCode, inDate, left);
            }

            foreach (var batch in usable.TakeWhile(_ => left > 0))
            {
                var taken = Math.Min(left, Held(batch));
                left -= taken;
                Out(batch, taken);
                _taken.Add((line, new BatchQuantity(batch.Code, batch.ExpiryDate, taken)));
            }

            return Result.Success();
        }

        foreach (var one in given)
        {
            var batch = _batches.GetValueOrDefault((item.Id, one.Code));
            var held = batch is null ? 0 : Held(batch);
            if (held < one.Quantity)
            {
                return InvErrors.BatchShort(item.Code, one.Code, _document.WarehouseCode, held, one.Quantity);
            }

            Out(batch!, one.Quantity);
        }

        return Result.Success();
    }

    private void Out(StockBatch batch, decimal quantity)
    {
        _moves.Add((batch, _document.WarehouseId, -quantity));
        if (_document.TransferTargetId is { } to)
        {
            _moves.Add((batch, to, quantity));
        }
    }

    private decimal Held(StockBatch batch) => _balances.GetValueOrDefault((batch.Id, _document.WarehouseId))?.Quantity ?? 0;

    private StockBatch Batch(Item item, BatchQuantity given)
    {
        if (!_batches.TryGetValue((item.Id, given.Code), out var batch))
        {
            batch = _batches[(item.Id, given.Code)] = new StockBatch(item.Id, given.Code, given.ExpiryDate);
            _new.Add(batch);
        }

        return batch;
    }
}
