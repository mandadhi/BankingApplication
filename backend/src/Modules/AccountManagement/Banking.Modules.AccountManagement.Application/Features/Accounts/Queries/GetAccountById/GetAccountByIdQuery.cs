using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Security;
using Banking.Modules.AccountManagement.Application.Authorization;
using Banking.Modules.AccountManagement.Application.DTOs;

namespace Banking.Modules.AccountManagement.Application.Features.Accounts.Queries.GetAccountById;

[RequiresPermission(AccountPermissions.Read)]
public sealed record GetAccountByIdQuery(Guid AccountId) : IQuery<AccountDetailsDto>, IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => AccountId.ToString();
}
