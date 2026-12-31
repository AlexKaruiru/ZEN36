using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Inventory.Domain;

public enum StockDocumentKind
{
    /// <summary>Stock in at a unit cost. Dr inventory, Cr the contra account (payables clearing, bank, opening balances).</summary>
    Receipt,

    /// <summary>Stock out at average cost. Dr the contra account (expense, WIP), Cr inventory.</summary>
    Issue,

    /// <summary>Stock moves between warehouses at average cost. No journal: the value stays in the item's account.</summary>
    Transfer,

    /// <summary>Physical count: each line is the counted quantity; the difference goes to the item's adjustment account.</summary>
    Count,

    /// <summary>Costs added to goods received earlier (landed cost); no quantity moves. Made only by another module.</summary>
    CostChange,

    /// <summary>Goods of a transfer that travels come in; what is missing is written off to the item's adjustment account.</summary>
    Arrival,
}

/// <summary>
/// A stock movement document (approval per policy "inv.receipt", "inv.issue", "inv.transfer", "inv.count").
/// Quantities are fixed when it is created; values are worked out when it posts, from the balances at that moment,
/// so approving late never uses a stale average cost. Posting is a separate step: if the ledger refuses, the document
/// stays Approved with <see cref="PostingError"/> set and stock does not move.
/// </summary>
public sealed class StockDocument : ApprovableEntity
{
    public const int PostingErrorMaxLength = 500;

    public const int MaxLines = 500;

    private readonly List<StockDocumentLine> _lines = [];

    private StockDocument() { } // EF Core

    public string Number { get; private set; } = string.Empty;

    public StockDocumentKind Kind { get; private set; }

    public DateOnly Date { get; private set; }

    public Guid WarehouseId { get; private set; }

    public string WarehouseCode { get; private set; } = string.Empty;

    public Guid? ToWarehouseId { get; private set; }

    public string? ToWarehouseCode { get; private set; }

    /// <summary>Set for a transfer whose goods travel, and for its arrivals: where they are kept in between.</summary>
    public Guid? TransitWarehouseId { get; private set; }

    public string? ContraAccountCode { get; private set; }

    public string? Reference { get; private set; }

    public string? Notes { get; private set; }

    /// <summary>Value moved (sum of line values, unsigned); set when posted.</summary>
    public decimal? TotalValue { get; private set; }

    /// <summary>Null when posted without a journal (transfers, counts with no difference).</summary>
    public Guid? JournalId { get; private set; }

    public DateTimeOffset? PostedAt { get; private set; }

    public string? PostingError { get; private set; }

    /// <summary>Customer it went to or supplier it came from, when another module moved the stock: what a recall asks for.</summary>
    public string? Party { get; private set; }

    /// <summary>The earlier document whose goods come back or go back; for an arrival the transfer.</summary>
    public Guid? ReversesId { get; private set; }

    /// <summary>Set when another module created it (e.g. "proc:grn:&lt;id&gt;"); unique, so a retry finds it.</summary>
    public string? SourceKey { get; private set; }

    /// <summary>CostChange: debited for goods that are gone; null: the item's adjustment account.</summary>
    public string? SoldAccountCode { get; private set; }

    public IReadOnlyList<StockDocumentLine> Lines => _lines;

    public bool IsPosted => PostedAt is not null;

    /// <summary>A transfer that is received on arrival.</summary>
    public bool Travels => Kind == StockDocumentKind.Transfer && TransitWarehouseId is not null;

    /// <summary>Where a transfer puts the goods first.</summary>
    internal Guid? TransferTargetId => TransitWarehouseId ?? ToWarehouseId;

    public bool ReadyToPost => Status == ApprovalStatus.Approved && !IsPosted;

    public string RecordType => RecordTypeOf(Kind);

    public static string RecordTypeOf(StockDocumentKind kind) => "inv." + kind.ToString().ToLowerInvariant();

    public static string Prefix(StockDocumentKind kind) => kind switch
    {
        StockDocumentKind.Receipt => "SR",
        StockDocumentKind.Issue => "SI",
        StockDocumentKind.Transfer => "ST",
        StockDocumentKind.CostChange => "SV",
        StockDocumentKind.Arrival => "SA",
        _ => "SC",
    };

    public static Result<StockDocument> Create(
        string number, StockDocumentKind kind, DateOnly date, Warehouse warehouse, Warehouse? toWarehouse, string? contraAccount,
        string? reference, string? notes, IReadOnlyList<StockLineSpec> lines, bool sendsBack = false, Warehouse? transit = null)
    {
        if (warehouse.IsTransit || toWarehouse is { IsTransit: true })
        {
            return InvErrors.WarehouseIsTransit(warehouse.IsTransit ? warehouse.Code : toWarehouse!.Code);
        }

        if (transit is not null && kind != StockDocumentKind.Transfer)
        {
            return InvErrors.TravelsInvalid;
        }

        if (!warehouse.IsActive)
        {
            return InvErrors.WarehouseInactive(warehouse.Code);
        }

        if (kind == StockDocumentKind.Transfer)
        {
            if (toWarehouse is null || toWarehouse.Id == warehouse.Id)
            {
                return InvErrors.TransferWarehousesInvalid;
            }

            if (!toWarehouse.IsActive)
            {
                return InvErrors.WarehouseInactive(toWarehouse.Code);
            }
        }
        else if (toWarehouse is not null)
        {
            return InvErrors.ToWarehouseNotAllowed;
        }

        var needsContra = kind is StockDocumentKind.Receipt or StockDocumentKind.Issue or StockDocumentKind.CostChange;
        if (needsContra != !string.IsNullOrWhiteSpace(contraAccount) || contraAccount?.Trim().Length > 20)
        {
            return InvErrors.ContraAccountRequired;
        }

        if (reference?.Trim().Length > 50 || notes?.Trim().Length > 500)
        {
            return InvErrors.ReferenceTooLong;
        }

        if (lines.Count is 0 or > MaxLines || lines.Select(l => l.Item.Id).Distinct().Count() != lines.Count)
        {
            return InvErrors.LinesRequired;
        }

        var document = new StockDocument
        {
            Number = number,
            Kind = kind,
            Date = date,
            WarehouseId = warehouse.Id,
            WarehouseCode = warehouse.Code,
            ToWarehouseId = toWarehouse?.Id,
            ToWarehouseCode = toWarehouse?.Code,
            TransitWarehouseId = transit?.Id,
            ContraAccountCode = needsContra ? contraAccount!.Trim() : null,
            Reference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim(),
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };

        foreach (var (item, quantity, unitCost, given, addedCost) in lines)
        {
            if (!item.IsActive)
            {
                return InvErrors.ItemInactive(item.Code);
            }

            var minimum = kind == StockDocumentKind.Count ? 0m : 0.0001m;
            if (quantity < minimum || decimal.Round(quantity, 4) != quantity)
            {
                return InvErrors.QuantityInvalid;
            }

            if (kind == StockDocumentKind.Receipt && unitCost is null)
            {
                return InvErrors.UnitCostRequired(item.Code);
            }

            if (unitCost is not null && kind is not (StockDocumentKind.Receipt or StockDocumentKind.Count) && !(sendsBack && kind == StockDocumentKind.Issue))
            {
                return InvErrors.UnitCostNotAllowed(item.Code);
            }

            if (unitCost is < 0 || (unitCost is { } cost && decimal.Round(cost, 6) != cost))
            {
                return InvErrors.UnitCostInvalid;
            }

            if (kind == StockDocumentKind.CostChange != (addedCost is not null) || addedCost is < 0 || (addedCost is { } added && decimal.Round(added, 4) != added))
            {
                return InvErrors.CostChangeInvalid;
            }

            var batches = BatchRules.Check(kind, date, item, quantity, given, sendsBack);
            if (batches.IsFailure)
            {
                return batches.Error;
            }

            document._lines.Add(new StockDocumentLine(document.Id, item, quantity, unitCost, batches.Value, addedCost));
        }

        return document;
    }

    /// <summary>Goods of a transfer come in. They may come in parts, and go back to where they left.</summary>
    /// <param name="left">What no other arrival has, waiting ones included.</param>
    public static Result<StockDocument> Arrive(
        string number, DateOnly date, StockDocument transfer, Warehouse warehouse, string? notes, IReadOnlyList<OnTheWay> left, IReadOnlyList<ArrivalLineSpec> lines)
    {
        if (!transfer.Travels || !transfer.IsPosted)
        {
            return InvErrors.NotTravelling(transfer.Number);
        }

        if (warehouse.Id != transfer.ToWarehouseId && warehouse.Id != transfer.WarehouseId)
        {
            return InvErrors.ArrivalWarehouse(transfer.WarehouseCode, transfer.ToWarehouseCode!);
        }

        if (!warehouse.IsActive)
        {
            return InvErrors.WarehouseInactive(warehouse.Code);
        }

        if (date < transfer.Date)
        {
            return InvErrors.ArrivalTooEarly(transfer.Number, transfer.Date);
        }

        if (notes?.Trim().Length > 500)
        {
            return InvErrors.ReferenceTooLong;
        }

        if (lines.Count is 0 or > MaxLines || lines.Select(l => l.ItemCode).Distinct().Count() != lines.Count)
        {
            return InvErrors.LinesRequired;
        }

        var arrival = new StockDocument
        {
            Number = number,
            Kind = StockDocumentKind.Arrival,
            Date = date,
            WarehouseId = warehouse.Id,
            WarehouseCode = warehouse.Code,
            TransitWarehouseId = transfer.TransitWarehouseId,
            Reference = transfer.Number,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            ReversesId = transfer.Id,
        };
        foreach (var line in lines)
        {
            if (!Fits(line.Quantity) || !Fits(line.Missing) || line.Quantity + line.Missing == 0)
            {
                return InvErrors.ArrivalInvalid;
            }

            var from = left.FirstOrDefault(l => l.ItemCode == line.ItemCode);
            if (from is null || line.Quantity + line.Missing > from.Quantity)
            {
                return InvErrors.ArrivalTooMuch(line.ItemCode, from?.Quantity ?? 0);
            }

            var batches = from.BatchesOf(line);
            if (batches.IsFailure)
            {
                return batches.Error;
            }

            arrival._lines.Add(new StockDocumentLine(arrival.Id, from, line, batches.Value));
        }

        return arrival;
    }

    private static bool Fits(decimal quantity) => quantity >= 0 && decimal.Round(quantity, 4) == quantity;

    /// <summary>Takes over everything but the number and the kind from a freshly checked copy, while this one still waits for approval.</summary>
    public Result Correct(StockDocument copy)
    {
        var allowed = EnsureCanCorrect();
        if (allowed.IsFailure)
        {
            return allowed;
        }

        if (copy.Kind != Kind)
        {
            return InvErrors.KindFixed(Number);
        }

        Date = copy.Date;
        WarehouseId = copy.WarehouseId;
        WarehouseCode = copy.WarehouseCode;
        ToWarehouseId = copy.ToWarehouseId;
        ToWarehouseCode = copy.ToWarehouseCode;
        TransitWarehouseId = copy.TransitWarehouseId;
        ContraAccountCode = copy.ContraAccountCode;
        Reference = copy.Reference;
        Notes = copy.Notes;
        _lines.Clear();
        foreach (var line in copy._lines)
        {
            line.MoveTo(Id);
            _lines.Add(line);
        }

        MarkEdited();
        return Result.Success();
    }

    public void SetSource(string sourceKey, string? party, Guid? reversesId, string? soldAccount = null)
    {
        SoldAccountCode = string.IsNullOrWhiteSpace(soldAccount) ? null : soldAccount.Trim();
        SourceKey = sourceKey;
        Party = string.IsNullOrWhiteSpace(party) ? null : party.Trim()[..Math.Min(party.Trim().Length, 200)];
        ReversesId = reversesId;
    }

    internal void MarkPosted(Guid? journalId, decimal totalValue, DateTimeOffset now)
    {
        JournalId = journalId;
        TotalValue = totalValue;
        PostedAt = now;
        PostingError = null;
    }

    public void MarkPostingFailed(string reason) =>
        PostingError = reason.Length > PostingErrorMaxLength ? reason[..PostingErrorMaxLength] : reason;
}

/// <param name="UnitCost">Receipts need one, counts may have one.</param>
/// <param name="AddedCost">CostChange only: the costs of all of the quantity.</param>
public sealed record StockLineSpec(Item Item, decimal Quantity, decimal? UnitCost, IReadOnlyList<BatchQuantity>? Batches = null, decimal? AddedCost = null);

public sealed class StockDocumentLine : Entity
{
    private readonly List<StockDocumentLineBatch> _batches = [];

    private StockDocumentLine() { } // EF Core

    internal StockDocumentLine(Guid documentId, Item item, decimal quantity, decimal? unitCost, IReadOnlyList<BatchQuantity> batches, decimal? addedCost)
    {
        DocumentId = documentId;
        ItemId = item.Id;
        ItemCode = item.Code;
        Quantity = quantity;
        UnitCost = unitCost;
        AddedCost = addedCost;
        _batches.AddRange(batches.Select(b => new StockDocumentLineBatch(Id, b)));
    }

    internal StockDocumentLine(Guid documentId, OnTheWay from, ArrivalLineSpec line, IReadOnlyList<ArrivalBatch> batches)
    {
        DocumentId = documentId;
        ItemId = from.ItemId;
        ItemCode = from.ItemCode;
        Quantity = line.Quantity;
        Missing = line.Missing;
        _batches.AddRange(batches.Select(b => new StockDocumentLineBatch(Id, new BatchQuantity(b.Code, b.ExpiryDate, b.Quantity), b.Missing)));
    }

    internal void MoveTo(Guid documentId) => DocumentId = documentId;

    public Guid DocumentId { get; private set; }

    public Guid ItemId { get; private set; }

    public string ItemCode { get; private set; } = string.Empty;

    /// <summary>Moved quantity; for a count, the counted quantity.</summary>
    public decimal Quantity { get; private set; }

    /// <summary>Arrival: left with the transfer and will not come any more.</summary>
    public decimal Missing { get; private set; }

    /// <summary>For an issue only when goods go back to a supplier: what the supplier charged. They leave at average cost.</summary>
    public decimal? UnitCost { get; private set; }

    /// <summary>CostChange: the costs made for all of the quantity.</summary>
    public decimal? AddedCost { get; private set; }

    /// <summary>Signed change in the (source) warehouse; set when posted. For a count: counted minus on hand.</summary>
    public decimal? QuantityChange { get; private set; }

    /// <summary>Value moved, unsigned; set when posted. For an arrival with that of what is missing.</summary>
    public decimal? Value { get; private set; }

    /// <summary>As entered; filled in when posted if what expires first was taken.</summary>
    public IReadOnlyList<StockDocumentLineBatch> Batches => _batches;

    internal void AddBatch(BatchQuantity batch) => _batches.Add(new StockDocumentLineBatch(Id, batch));

    internal void SetPosted(decimal quantityChange, decimal value)
    {
        QuantityChange = quantityChange;
        Value = value;
    }
}

public sealed class StockDocumentLineBatch : Entity
{
    private StockDocumentLineBatch() { } // EF Core

    internal StockDocumentLineBatch(Guid lineId, BatchQuantity batch, decimal missing = 0) =>
        (LineId, Code, ExpiryDate, Quantity, Missing) = (lineId, batch.Code, batch.ExpiryDate, batch.Quantity, missing);

    public Guid LineId { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public DateOnly? ExpiryDate { get; private set; }

    public decimal Quantity { get; private set; }

    /// <summary>Arrival: of this batch, will not come any more.</summary>
    public decimal Missing { get; private set; }

    public BatchQuantity ToQuantity() => new(Code, ExpiryDate, Quantity);
}
