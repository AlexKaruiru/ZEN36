using System.Text.Json.Nodes;
using Zen36.Modules.Identity.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Identity.Application.Dtos;

public sealed record ImportTargetDto(string Code, string Permission, IReadOnlyList<ImportField> Fields);

public sealed record SaveImportHookRequest(string Name, string Target, string? RowsAt, IReadOnlyList<ImportHookField> Fields, bool IsActive);

public sealed record TryImportHookRequest(string Target, string? RowsAt, IReadOnlyList<ImportHookField> Fields, string Sample);

public sealed record ImportHookTrialDto(JsonArray Rows, IReadOnlyList<ImportProblem> Problems);

public sealed record ImportHookDto(
    Guid Id, string Name, string Target, string? RowsAt, IReadOnlyList<ImportHookField> Fields, bool IsActive, string Address, int Refused, string CreatedBy, DateTimeOffset CreatedAt);

public sealed record ImportDeliveryDto(
    Guid Id, DateTimeOffset ReceivedAt, ImportDeliveryStatus Status, int Rows, IReadOnlyList<ImportProblem> Problems, int Tries, string? HandledBy, DateTimeOffset? HandledAt);

public sealed record ImportDeliveryDetailDto(ImportDeliveryDto Delivery, string? Body);
