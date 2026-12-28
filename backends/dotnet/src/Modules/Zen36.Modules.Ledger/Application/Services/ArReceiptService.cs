using FluentValidation;
using Microsoft.Extensions.Options;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;
using Zen36.Modules.Ledger.Application.Validators;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Ledger.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Ledger.Application.Services;

// TODO(auth): approve/reject should also need a permission once roles exist.
// Not yet: allocating a receipt's unallocated credit later, refunds. See STATE.md.
public sealed class ArReceiptService(
    IArReceiptRepository receipts,
    IArInvoiceRepository invoices,
    ICustomerRepository customers,
    ICurrencyRepository currencies,
    IAccountRepository accounts,
    IDocumentNumbers numbers,
    IExchangeRateService exchange,
    IPostingService posting,
    ILedgerUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IClock clock,
    IApprovalPolicy approvals,
    IOptionsMonitor<LedgerOptions> options,
    IValidator<CreateReceiptRequest> validator) : IArReceiptService
{
    public async Task<IReadOnlyList<ReceiptDto>> ListAsync(string? customerCode, CancellationToken cancellationToken) =>
        (await receipts.ListAsync(customerCode?.Trim().ToUpperInvariant(), cancellationToken)).Select(r => r.ToDto()).ToList();

    public async Task<Result<ReceiptDto>> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await receipts.GetAsync(id, false, cancellationToken) is { } r ? r.ToDto() : LedgerErrors.ReceiptNotFound(id);

    public Task<Result<ReceiptDto>> CreateAsync(CreateReceiptRequest request, CancellationToken cancellationToken) =>
        SaveAsync(null, request, cancellationToken);

    public Task<Result<ReceiptDto>> CorrectAsync(Guid id, CreateReceiptRequest request, CancellationToken cancellationToken) =>
        SaveAsync(id, request, cancellationToken);

    /// <summary>A new one, or one that waits for approval corrected (<paramref name="correctId"/>): the same checks.</summary>
    private async Task<Result<ReceiptDto>> SaveAsync(Guid? correctId, CreateReceiptRequest request, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var code = request.CustomerCode.Trim().ToUpperInvariant();
        var customer = await customers.GetAsync(code, false, cancellationToken);
        if (customer is null)
        {
            return LedgerErrors.CustomerNotFound(code);
        }

        var currency = await currencies.GetAsync(customer.CurrencyCode, false, cancellationToken);
        if (currency is null)
        {
            return LedgerErrors.CurrencyNotFound(customer.CurrencyCode);
        }

        var bank = (await accounts.GetByCodesAsync([request.BankAccountCode.Trim()], cancellationToken)).FirstOrDefault();
        if (bank is null)
        {
            return LedgerErrors.AccountNotFound(request.BankAccountCode);
        }

        if (bank.Type != AccountType.Asset)
        {
            return LedgerErrors.AccountWrongType(bank.Code, nameof(AccountType.Asset));
        }

        var allocations = (request.Allocations ?? []).Select(a => new AllocationSpec(a.InvoiceId, a.Amount)).ToList();

        // Early check for a clear error; the real check runs again under row locks when the receipt posts.
        var allocationsOk = Check(await invoices.GetManyAsync(allocations.Select(a => a.DocumentId).ToList(), cancellationToken), customer, allocations, apply: false);
        if (allocationsOk.IsFailure)
        {
            return allocationsOk.Error;
        }

        return await unitOfWork.InTransactionAsync<ReceiptDto>(async ct =>
        {
            ArReceipt? existing = null;
            if (correctId is { } id)
            {
                await unitOfWork.LockAsync<ArReceipt>(id, ct);
                existing = await receipts.GetAsync(id, true, ct);
                if (existing is null)
                {
                    return LedgerErrors.ReceiptNotFound(id);
                }
            }

            var number = existing?.Number ?? $"RCT-{await numbers.NextAsync("ar_receipt", ct):D6}";
            var created = ArReceipt.Create(number, customer, request.ReceiptDate, request.Amount, currency.DecimalPlaces, bank.Code, request.Reference, allocations);
            if (created.IsFailure)
            {
                return created.Error;
            }

            var receipt = existing ?? created.Value;
            if (existing is null)
            {
                receipts.Add(receipt);
            }
            else
            {
                var corrected = existing.Correct(created.Value);
                if (corrected.IsFailure)
                {
                    return corrected.Error;
                }

                await unitOfWork.SaveChangesAsync(ct); // before it can be approved by policy: content changes only while it waits
            }

            receipt.ApplyApprovalPolicy(approvals, ArReceipt.RecordType, currentUser, clock.UtcNow);
            if (receipt.Status == ApprovalStatus.Approved)
            {
                var posted = await PostAsync(receipt, ct);
                return posted.IsFailure ? posted.Error : receipt.ToDto();
            }

            await unitOfWork.SaveChangesAsync(ct);
            return receipt.ToDto();
        }, cancellationToken);
    }

    public Task<Result<ReceiptDto>> ApproveAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<ReceiptDto>(async ct =>
        {
            await unitOfWork.LockAsync<ArReceipt>(id, ct);
            var receipt = await receipts.GetAsync(id, true, ct);
            if (receipt is null)
            {
                return LedgerErrors.ReceiptNotFound(id);
            }

            var approved = receipt.Approve(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt);
            if (approved.IsFailure)
            {
                return approved.Error;
            }

            var posted = await PostAsync(receipt, ct);
            return posted.IsFailure ? posted.Error : receipt.ToDto();
        }, cancellationToken);

    public Task<Result<ReceiptDto>> RejectAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<ReceiptDto>(async ct =>
        {
            await unitOfWork.LockAsync<ArReceipt>(id, ct);
            var receipt = await receipts.GetAsync(id, true, ct);
            if (receipt is null)
            {
                return LedgerErrors.ReceiptNotFound(id);
            }

            var rejected = receipt.Reject(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt);
            if (rejected.IsFailure)
            {
                return rejected.Error;
            }

            await unitOfWork.SaveChangesAsync(ct);
            return receipt.ToDto();
        }, cancellationToken);

    /// <summary>Settles the allocated invoices under row locks and posts Dr bank, Cr receivable, +/- realised FX.</summary>
    private async Task<Result> PostAsync(ArReceipt receipt, CancellationToken ct)
    {
        var customer = await customers.GetAsync(receipt.CustomerCode, false, ct);
        var baseCurrency = await currencies.GetBaseAsync(ct);
        if (customer is null || baseCurrency is null)
        {
            return customer is null ? LedgerErrors.CustomerNotFound(receipt.CustomerCode) : LedgerErrors.BaseCurrencyMissing;
        }

        var allocations = receipt.Allocations.Select(a => new AllocationSpec(a.ArInvoiceId, a.Amount)).ToList();
        var locked = await invoices.LockAsync(allocations.Select(a => a.DocumentId).ToList(), ct);
        var settled = Check(locked, customer, allocations, apply: true);
        if (settled.IsFailure)
        {
            return settled;
        }

        var conversion = await exchange.ConvertToBaseAsync(receipt.CurrencyCode, receipt.Amount, receipt.ReceiptDate, ct);
        if (conversion.IsFailure)
        {
            return conversion.Error;
        }

        var byId = locked.ToDictionary(i => i.Id);
        var split = SettlementPosting.Split(
            receipt.Amount,
            conversion.Value.Rate,
            allocations.Select(a => new SettlementPosting.AllocatedDocument(a.Amount, byId[a.DocumentId].ExchangeRate ?? 1m)).ToList(),
            baseCurrency);

        var lines = new List<PostingLine>
        {
            new(receipt.BankAccountCode, split.Cash, 0, $"{receipt.CustomerCode} {receipt.Number}"),
            new(customer.ReceivableAccountCode, 0, split.Control, $"{receipt.CustomerCode} {receipt.Number}"),
        };
        if (split.Difference != 0)
        {
            var fx = options.CurrentValue.RealizedFxAccountCode;
            if (string.IsNullOrWhiteSpace(fx))
            {
                return LedgerErrors.FxAccountMissing;
            }

            lines.Add(split.Difference > 0 ? new PostingLine(fx, 0, split.Difference, "Realised FX gain") : new PostingLine(fx, -split.Difference, 0, "Realised FX loss"));
        }

        var journal = await posting.PostAsync(
            new PostJournalCommand(receipt.ReceiptDate, receipt.Number, $"AR receipt {receipt.Number} {receipt.CustomerCode}", lines, "fin"), ct);
        if (journal.IsFailure)
        {
            return journal.Error;
        }

        var marked = receipt.MarkPosted(journal.Value.JournalId, conversion.Value.Rate, conversion.Value.RateDate);
        if (marked.IsFailure)
        {
            return marked;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }

    private static Result Check(IReadOnlyList<ArInvoice> found, Customer customer, IReadOnlyList<AllocationSpec> allocations, bool apply)
    {
        var byId = found.ToDictionary(i => i.Id);
        foreach (var a in allocations)
        {
            if (!byId.TryGetValue(a.DocumentId, out var invoice))
            {
                return LedgerErrors.InvoiceNotFound(a.DocumentId);
            }

            if (invoice.CustomerId != customer.Id)
            {
                return LedgerErrors.AllocationWrongCustomer(a.DocumentId);
            }

            if (!invoice.IsPosted)
            {
                return LedgerErrors.InvoiceNotPosted(invoice.Number);
            }

            if (a.Amount > invoice.Outstanding)
            {
                return LedgerErrors.AllocationTooLarge(invoice.Number, invoice.Outstanding);
            }

            if (apply)
            {
                var applied = invoice.ApplyPayment(a.Amount);
                if (applied.IsFailure)
                {
                    return applied;
                }
            }
        }

        return Result.Success();
    }
}
