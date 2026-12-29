using Zen36.Modules.Sales.Application.Dtos;
using Zen36.Modules.Sales.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Sales.Application.Interfaces;

public interface IQuoteRepository
{
    /// <summary>Newest 500.</summary>
    Task<IReadOnlyList<SalesQuote>> ListAsync(QuoteOutcome? outcome, CancellationToken cancellationToken);

    /// <summary>Approved, not answered, and ending in these days.</summary>
    Task<IReadOnlyList<SalesQuote>> ListEndingAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken);

    Task<SalesQuote?> GetAsync(Guid id, bool track, CancellationToken cancellationToken);

    void Add(SalesQuote quote);
}

public interface IPriceRepository
{
    /// <summary>Without their prices.</summary>
    Task<IReadOnlyList<PriceList>> ListAsync(bool track, CancellationToken cancellationToken);

    Task<PriceList?> GetAsync(string code, bool track, CancellationToken cancellationToken);

    Task<PriceList?> GetAsync(Guid id, CancellationToken cancellationToken);

    void Add(PriceList list);

    Task<IReadOnlyList<CustomerTerms>> ListTermsAsync(CancellationToken cancellationToken);

    Task<CustomerTerms?> GetTermsAsync(string customerCode, bool track, CancellationToken cancellationToken);

    void Add(CustomerTerms terms);

    void Remove(CustomerTerms terms);
}

public interface IQuoteService
{
    Task<IReadOnlyList<SalesQuoteDto>> ListAsync(QuoteOutcome? outcome, CancellationToken cancellationToken);

    Task<Result<SalesQuoteDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<SalesQuoteDto>> CreateAsync(CreateSalesQuoteRequest request, CancellationToken cancellationToken);

    /// <summary>While it waits for approval.</summary>
    Task<Result<SalesQuoteDto>> CorrectAsync(Guid id, CreateSalesQuoteRequest request, CancellationToken cancellationToken);

    Task<Result<SalesQuoteDto>> ApproveAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<SalesQuoteDto>> RejectAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<SalesQuoteDto>> DeclineAsync(Guid id, DeclineQuoteRequest request, CancellationToken cancellationToken);

    Task<Result<SalesQuoteDto>> ExtendAsync(Guid id, ExtendQuoteRequest request, CancellationToken cancellationToken);
}

public interface IPriceService
{
    Task<IReadOnlyList<PriceListDto>> ListAsync(CancellationToken cancellationToken);

    Task<Result<PriceListPricesDto>> GetAsync(string code, CancellationToken cancellationToken);

    Task<Result<PriceListPricesDto>> CreateAsync(CreatePriceListRequest request, CancellationToken cancellationToken);

    Task<Result<PriceListPricesDto>> UpdateAsync(string code, UpdatePriceListRequest request, CancellationToken cancellationToken);

    /// <summary>Adds prices, or corrects those with the same item, quantity and day. All of them or none.</summary>
    Task<Result<PriceListPricesDto>> SetPricesAsync(string code, SetPricesRequest request, CancellationToken cancellationToken);

    Task<Result<PriceListPricesDto>> RemovePriceAsync(string code, Guid priceId, CancellationToken cancellationToken);

    Task<IReadOnlyList<CustomerTermsDto>> ListTermsAsync(CancellationToken cancellationToken);

    Task<Result<CustomerTermsDto>> SetTermsAsync(string customerCode, SetCustomerTermsRequest request, CancellationToken cancellationToken);

    /// <summary>What to propose, for a customer or (without one) for anybody in a currency.</summary>
    Task<Result<SalePricesDto>> ProposeAsync(string? customerCode, string? currencyCode, DateOnly date, CancellationToken cancellationToken);

    Task<PricesFor> ForAsync(string? customerCode, string currencyCode, DateOnly date, CancellationToken cancellationToken);
}
