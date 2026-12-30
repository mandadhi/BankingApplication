using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Security;
using Banking.Modules.AccountManagement.Application.Authorization;
using Banking.Modules.AccountManagement.Application.DTOs;

namespace Banking.Modules.AccountManagement.Application.Features.Accounts.Queries.GetAccountBalance;

/// <summary>Reads the balance from the balance provider (future Ledger module). Read-only by design.</summary>
[RequiresPermission(AccountPermissions.ReadBalance)]
public sealed record GetAccountBalanceQuery(Guid AccountId) : IQuery<AccountBalanceDto>;
