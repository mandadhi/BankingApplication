using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Security;
using Banking.Modules.AccountManagement.Application.Authorization;
using Banking.Modules.AccountManagement.Application.DTOs;

namespace Banking.Modules.AccountManagement.Application.Features.Accounts.Commands.ApplyForAccount;

/// <summary>
/// A customer applies for an account for themselves. The customer comes from the caller's access profile, never
/// from the request. The account starts in PendingApproval and a bank employee must approve it.
/// </summary>
[RequiresPermission(AccountPermissions.Apply)]
public sealed record ApplyForAccountCommand(string AccountTypeCode, string Currency, string BranchCode) : ICommand<CreateAccountResult>;
