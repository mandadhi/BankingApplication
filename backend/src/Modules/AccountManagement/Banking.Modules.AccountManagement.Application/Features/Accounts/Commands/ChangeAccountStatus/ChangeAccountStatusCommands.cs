using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Security;
using Banking.Modules.AccountManagement.Application.Authorization;

namespace Banking.Modules.AccountManagement.Application.Features.Accounts.Commands.ChangeAccountStatus;

[RequiresPermission(AccountPermissions.Freeze)]
public sealed record FreezeAccountCommand(Guid AccountId, string Reason) : ICommand, IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => AccountId.ToString();
}

[RequiresPermission(AccountPermissions.Freeze)]
public sealed record UnfreezeAccountCommand(Guid AccountId, string Reason) : ICommand, IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => AccountId.ToString();
}
