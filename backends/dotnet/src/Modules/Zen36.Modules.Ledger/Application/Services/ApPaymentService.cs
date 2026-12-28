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
// Not yet: allocating a supplier advance to bills later, supplier refunds, payment runs. See STATE.md.
public sealed class ApPaymentService(
    IApPaymentRepository payments,
    IApBillRepository bills,
    ISupplierRepository suppliers,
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
    IValidator<CreatePaymentRequest> validator) : IApPaymentService
{
    public async Task<IReadOnlyList<PaymentDto>> ListAsync(string? supplierCode, CancellationToken cancellationToken) =>
        (await payments.ListAsync(supplierCode?.Trim().ToUpperInvariant(), cancellationToken)).Select(r => r.ToDto()).ToList();

    public async Task<Result<PaymentDto>> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await payments.GetAsync(id, false, cancellationToken) is { } r ? r.ToDto() : LedgerErrors.PaymentNotFound(id);

    public Task<Result<PaymentDto>> CreateAsync(CreatePaymentRequest request, CancellationToken cancellationToken) =>
        SaveAsync(null, request, cancellationToken);

    public Task<Result<PaymentDto>> CorrectAsync(Guid id, CreatePaymentRequest request, CancellationToken cancellationToken) =>
        SaveAsync(id, request, cancellationToken);

    /// <summary>A new one, or one that waits for approval corrected (<paramref name="correctId"/>): the same checks.</summary>
    private async Task<Result<PaymentDto>> SaveAsync(Guid? correctId, CreatePaymentRequest request, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var code = request.SupplierCode.Trim().ToUpperInvariant();
        var supplier = await suppliers.GetAsync(code, false, cancellationToken);
        if (supplier is null)
        {
            return LedgerErrors.SupplierNotFound(code);
        }

        var currency = await currencies.GetAsync(supplier.CurrencyCode, false, cancellationToken);
        if (currency is null)
        {
            return LedgerErrors.CurrencyNotFound(supplier.CurrencyCode);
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

        var allocations = (request.Allocations ?? []).Select(a => new AllocationSpec(a.BillId, a.Amount)).ToList();

        // Early check for a clear error; the real check runs again under row locks when the payment posts.
        var allocationsOk = Check(await bills.GetManyAsync(allocations.Select(a => a.DocumentId).ToList(), cancellationToken), supplier, allocations, apply: false);
        if (allocationsOk.IsFailure)
        {
            return allocationsOk.Error;
        }

        return await unitOfWork.InTransactionAsync<PaymentDto>(async ct =>
        {
            ApPayment? existing = null;
            if (correctId is { } id)
            {
                await unitOfWork.LockAsync<ApPayment>(id, ct);
                existing = await payments.GetAsync(id, true, ct);
                if (existing is null)
                {
                    return LedgerErrors.PaymentNotFound(id);
                }
            }

            var number = existing?.Number ?? $"PAY-{await numbers.NextAsync("ap_payment", ct):D6}";
            var created = ApPayment.Create(number, supplier, request.PaymentDate, request.Amount, currency.DecimalPlaces, bank.Code, request.Reference, allocations);
            if (created.IsFailure)
            {
                return created.Error;
            }

            var payment = existing ?? created.Value;
            if (existing is null)
            {
                payments.Add(payment);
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

            payment.ApplyApprovalPolicy(approvals, ApPayment.RecordType, currentUser, clock.UtcNow);
            if (payment.Status == ApprovalStatus.Approved)
            {
                var posted = await PostAsync(payment, ct);
                return posted.IsFailure ? posted.Error : payment.ToDto();
            }

            await unitOfWork.SaveChangesAsync(ct);
            return payment.ToDto();
        }, cancellationToken);
    }

    public Task<Result<PaymentDto>> ApproveAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<PaymentDto>(async ct =>
        {
            await unitOfWork.LockAsync<ApPayment>(id, ct);
            var payment = await payments.GetAsync(id, true, ct);
            if (payment is null)
            {
                return LedgerErrors.PaymentNotFound(id);
            }

            var approved = payment.Approve(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt);
            if (approved.IsFailure)
            {
                return approved.Error;
            }

            var posted = await PostAsync(payment, ct);
            return posted.IsFailure ? posted.Error : payment.ToDto();
        }, cancellationToken);

    public Task<Result<PaymentDto>> RejectAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<PaymentDto>(async ct =>
        {
            await unitOfWork.LockAsync<ApPayment>(id, ct);
            var payment = await payments.GetAsync(id, true, ct);
            if (payment is null)
            {
                return LedgerErrors.PaymentNotFound(id);
            }

            var rejected = payment.Reject(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt);
            if (rejected.IsFailure)
            {
                return rejected.Error;
            }

            await unitOfWork.SaveChangesAsync(ct);
            return payment.ToDto();
        }, cancellationToken);

    /// <summary>Settles the allocated bills under row locks and posts Dr payable, Cr bank, +/- realised FX.</summary>
    private async Task<Result> PostAsync(ApPayment payment, CancellationToken ct)
    {
        var supplier = await suppliers.GetAsync(payment.SupplierCode, false, ct);
        var baseCurrency = await currencies.GetBaseAsync(ct);
        if (supplier is null || baseCurrency is null)
        {
            return supplier is null ? LedgerErrors.SupplierNotFound(payment.SupplierCode) : LedgerErrors.BaseCurrencyMissing;
        }

        var allocations = payment.Allocations.Select(a => new AllocationSpec(a.ApBillId, a.Amount)).ToList();
        var locked = await bills.LockAsync(allocations.Select(a => a.DocumentId).ToList(), ct);
        var settled = Check(locked, supplier, allocations, apply: true);
        if (settled.IsFailure)
        {
            return settled;
        }

        var conversion = await exchange.ConvertToBaseAsync(payment.CurrencyCode, payment.Amount, payment.PaymentDate, ct);
        if (conversion.IsFailure)
        {
            return conversion.Error;
        }

        var byId = locked.ToDictionary(i => i.Id);
        var split = SettlementPosting.Split(
            payment.Amount,
            conversion.Value.Rate,
            allocations.Select(a => new SettlementPosting.AllocatedDocument(a.Amount, byId[a.DocumentId].ExchangeRate ?? 1m)).ToList(),
            baseCurrency);

        var lines = new List<PostingLine>
        {
            new(supplier.PayableAccountCode, split.Control, 0, $"{payment.SupplierCode} {payment.Number}"),
            new(payment.BankAccountCode, 0, split.Cash, $"{payment.SupplierCode} {payment.Number}"),
        };
        if (split.Difference != 0)
        {
            var fx = options.CurrentValue.RealizedFxAccountCode;
            if (string.IsNullOrWhiteSpace(fx))
            {
                return LedgerErrors.FxAccountMissing;
            }

            lines.Add(split.Difference > 0 ? new PostingLine(fx, split.Difference, 0, "Realised FX loss") : new PostingLine(fx, 0, -split.Difference, "Realised FX gain"));
        }

        var journal = await posting.PostAsync(
            new PostJournalCommand(payment.PaymentDate, payment.Number, $"AP payment {payment.Number} {payment.SupplierCode}", lines, "fin"), ct);
        if (journal.IsFailure)
        {
            return journal.Error;
        }

        var marked = payment.MarkPosted(journal.Value.JournalId, conversion.Value.Rate, conversion.Value.RateDate);
        if (marked.IsFailure)
        {
            return marked;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }

    private static Result Check(IReadOnlyList<ApBill> found, Supplier supplier, IReadOnlyList<AllocationSpec> allocations, bool apply)
    {
        var byId = found.ToDictionary(i => i.Id);
        foreach (var a in allocations)
        {
            if (!byId.TryGetValue(a.DocumentId, out var bill))
            {
                return LedgerErrors.BillNotFound(a.DocumentId);
            }

            if (bill.SupplierId != supplier.Id)
            {
                return LedgerErrors.AllocationWrongSupplier(a.DocumentId);
            }

            if (!bill.IsPosted)
            {
                return LedgerErrors.BillNotPosted(bill.Number);
            }

            if (a.Amount > bill.Outstanding)
            {
                return LedgerErrors.AllocationTooLarge(bill.Number, bill.Outstanding);
            }

            if (apply)
            {
                var applied = bill.ApplyPayment(a.Amount);
                if (applied.IsFailure)
                {
                    return applied;
                }
            }
        }

        return Result.Success();
    }
}
