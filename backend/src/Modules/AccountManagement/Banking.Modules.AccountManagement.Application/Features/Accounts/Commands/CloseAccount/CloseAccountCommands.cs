using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Security;
using Banking.Modules.AccountManagement.Application.Authorization;
using Banking.Modules.AccountManagement.Application.DTOs;

namespace Banking.Modules.AccountManagement.Application.Features.Accounts.Commands.CloseAccount;

/// <summary>A customer asks to close one of their own accounts.</summary>
[RequiresPermission(AccountPermissions.RequestClosure)]
public sealed record RequestAccountClosureCommand(Guid AccountId, string Reason) : ICommand, IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => AccountId.ToString();
}

[RequiresPermission(AccountPermissions.RequestClosure)]
public sealed record WithdrawAccountClosureCommand(Guid AccountId) : ICommand, IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => AccountId.ToString();
}

/// <summary>A manager approves the request, which closes the account for good.</summary>
[RequiresPermission(AccountPermissions.Close)]
public sealed record ApproveAccountClosureCommand(Guid AccountId) : ICommand, IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => AccountId.ToString();
}

/// <summary>A manager keeps the account open, with a reason the customer can see.</summary>
[RequiresPermission(AccountPermissions.Close)]
public sealed record DeclineAccountClosureCommand(Guid AccountId, string Reason) : ICommand, IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => AccountId.ToString();
}

[RequiresPermission(AccountPermissions.Close)]
public sealed record GetPendingClosuresQuery : IQuery<IReadOnlyList<ClosureQueueItemDto>>;
