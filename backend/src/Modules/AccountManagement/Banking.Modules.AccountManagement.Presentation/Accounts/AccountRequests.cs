namespace Banking.Modules.AccountManagement.Presentation.Accounts;

/// <summary>
/// HTTP body for opening an account. The requester is the authenticated user and is not part of the body.
/// Validation is performed once, by the command's FluentValidation validator in the application pipeline.
/// </summary>
public sealed record CreateAccountRequest(Guid CustomerId, string AccountTypeCode, string Currency, string BranchCode);

/// <summary>A customer's own application. The customer is the authenticated caller.</summary>
public sealed record ApplyForAccountRequest(string AccountTypeCode, string Currency, string BranchCode);

/// <summary>Reason for a status change (reject, freeze, unfreeze). Shown in the account history.</summary>
public sealed record AccountReasonRequest(string Reason);
