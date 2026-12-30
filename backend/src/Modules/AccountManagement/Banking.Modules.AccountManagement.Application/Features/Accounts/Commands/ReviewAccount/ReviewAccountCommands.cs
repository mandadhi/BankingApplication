using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Security;
using Banking.Modules.AccountManagement.Application.Authorization;

namespace Banking.Modules.AccountManagement.Application.Features.Accounts.Commands.ReviewAccount;

/// <summary>A bank employee approves a pending application (checker). The approver must differ from the requester.</summary>
[RequiresPermission(AccountPermissions.Approve)]
public sealed record ApproveAccountCommand(Guid AccountId) : ICommand, IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => AccountId.ToString();
}

/// <summary>A bank employee declines a pending application, with a reason the customer can see.</summary>
[RequiresPermission(AccountPermissions.Approve)]
public sealed record RejectAccountCommand(Guid AccountId, string Reason) : ICommand, IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => AccountId.ToString();
}
