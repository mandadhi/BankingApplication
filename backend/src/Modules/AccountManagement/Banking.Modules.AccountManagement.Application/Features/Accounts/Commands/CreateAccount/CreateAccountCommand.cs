using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Security;
using Banking.Modules.AccountManagement.Application.Authorization;
using Banking.Modules.AccountManagement.Application.DTOs;

namespace Banking.Modules.AccountManagement.Application.Features.Accounts.Commands.CreateAccount;

/// <summary>
/// Staff request to open an account for an existing customer. The new account starts in PendingApproval and must
/// be approved by a different user. The requester is taken from the authenticated identity, not from the request.
/// </summary>
[RequiresPermission(AccountPermissions.Create)]
public sealed record CreateAccountCommand(Guid CustomerId, string AccountTypeCode, string Currency, string BranchCode)
    : ICommand<CreateAccountResult>;
