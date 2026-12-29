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

    public string? ContraAccountCode { get; private set; }

    public string? Reference { get; private set; }

    public string? Notes { get; private set; }

    /// <summary>Value moved (sum of line values, unsigned); set when posted.</summary>
    public decimal? TotalValue { get; private set; }

    /// <summary>Null when posted without a journal (transfers, counts with no difference).</summary>
    public Guid? JournalId { get; private set; }

    public DateTimeOffset? PostedAt { get; private set; }

    public string? PostingError { get; private set; }

    /// <summary>Set when another module created it (e.g. "proc:grn:&lt;id&gt;"); unique, so a retry finds it.</summary>
    public string? SourceKey { get; private set; }

    public IReadOnlyList<StockDocumentLine> Lines => _lines;

    public bool IsPosted => PostedAt is not null;

    public bool ReadyToPost => Status == ApprovalStatus.Approved && !IsPosted;

    public string RecordType => RecordTypeOf(Kind);

    public static string RecordTypeOf(StockDocumentKind kind) => "inv." + kind.ToString().ToLowerInvariant();

    public static string Prefix(StockDocumentKind kind) => kind switch
    {
        StockDocumentKind.Receipt => "SR",
        StockDocumentKind.Issue => "SI",
        StockDocumentKind.Transfer => "ST",
        _ => "SC",
    };

    public static Result<StockDocument> Create(
        string number, StockDocumentKind kind, DateOnly date, Warehouse warehouse, Warehouse? toWarehouse, string? contraAccount,
        string? reference, string? notes, IReadOnlyList<(Item Item, decimal Quantity, decimal? UnitCost)> lines, bool sendsBack = false)
    {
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

        var needsContra = kind is StockDocumentKind.Receipt or StockDocumentKind.Issue;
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
            ContraAccountCode = needsContra ? contraAccount!.Trim() : null,
            Reference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim(),
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };

        foreach (var (item, quantity, unitCost) in lines)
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

            document._lines.Add(new StockDocumentLine(document.Id, item, quantity, unitCost));
        }

        return document;
    }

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

    public void SetSource(string sourceKey) => SourceKey = sourceKey;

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

public sealed class StockDocumentLine : Entity
{
    private StockDocumentLine() { } // EF Core

    internal StockDocumentLine(Guid documentId, Item item, decimal quantity, decimal? unitCost)
    {
        DocumentId = documentId;
        ItemId = item.Id;
        ItemCode = item.Code;
        Quantity = quantity;
        UnitCost = unitCost;
    }

    internal void MoveTo(Guid documentId) => DocumentId = documentId;

    public Guid DocumentId { get; private set; }

    public Guid ItemId { get; private set; }

    public string ItemCode { get; private set; } = string.Empty;

    /// <summary>Moved quantity; for a count, the counted quantity.</summary>
    public decimal Quantity { get; private set; }

    /// <summary>For an issue only when goods go back to a supplier: what the supplier charged. They leave at average cost.</summary>
    public decimal? UnitCost { get; private set; }

    /// <summary>Signed change in the (source) warehouse; set when posted. For a count: counted minus on hand.</summary>
    public decimal? QuantityChange { get; private set; }

    /// <summary>Value moved, unsigned; set when posted.</summary>
    public decimal? Value { get; private set; }

    internal void SetPosted(decimal quantityChange, decimal value)
    {
        QuantityChange = quantityChange;
        Value = value;
    }
}
