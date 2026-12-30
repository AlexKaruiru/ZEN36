using Microsoft.Extensions.Options;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Hr.Application.Interfaces;

namespace Zen36.Modules.Hr.Infrastructure;

internal sealed class ContractFileStore(IOptionsMonitor<HrOptions> options) : FileFolder(() => options.CurrentValue.StoragePath), IContractFileStore;
