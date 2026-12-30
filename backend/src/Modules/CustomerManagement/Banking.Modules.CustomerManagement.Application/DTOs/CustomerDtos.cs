using Banking.BuildingBlocks.Application.Auditing;
using Banking.Modules.CustomerManagement.Domain.Customers;

namespace Banking.Modules.CustomerManagement.Application.DTOs;

public sealed record CustomerProfileDto(
    Guid CustomerId,
    string FirstName,
    string LastName,
    string FullName,
    string Email,
    string Phone,
    DateOnly DateOfBirth,
    string AddressLine,
    string City,
    string PostalCode,
    string Country,
    string NationalIdMasked,
    string Occupation,
    string KycStatus,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc) : IAuditableRequest
{
    public string CustomerNumber { get; init; } = string.Empty;

    public string Status { get; init; } = string.Empty;

    public string? HomeBranchCode { get; init; }

    public DateOnly? KycExpiresOn { get; init; }

    /// <summary>Null: mail goes to the residential address.</summary>
    public PostalAddress? MailingAddress { get; init; }

    string? IAuditableRequest.AuditResourceId => CustomerId.ToString();
}

public sealed record CustomerSummaryDto(Guid CustomerId, string FullName, string Email, string Phone, string KycStatus, DateTimeOffset CreatedAtUtc)
{
    public string CustomerNumber { get; init; } = string.Empty;

    public string Status { get; init; } = string.Empty;

    public DateOnly? KycExpiresOn { get; init; }
}

/// <remarks>SubmittedBy, ReviewedBy and the actors in the history are null for customers.</remarks>
public sealed record CustomerApplicationDto(
    Guid ApplicationId,
    Guid CustomerId,
    string CustomerNumber,
    string CustomerName,
    string BranchCode,
    string Channel,
    string Status,
    string? Note,
    string? SubmittedBy,
    DateTimeOffset SubmittedAtUtc,
    string? ReviewedBy,
    DateTimeOffset? DecidedAtUtc) : IAuditableRequest
{
    /// <summary>Oldest first. Only filled in when one application is requested.</summary>
    public IReadOnlyList<ApplicationEventDto> History { get; init; } = [];

    string? IAuditableRequest.AuditResourceId => ApplicationId.ToString();
}

public sealed record ApplicationEventDto(string? FromStatus, string ToStatus, string? Note, string? Actor, DateTimeOffset OccurredAtUtc);

/// <remarks>UploadedBy and ReviewedBy are null for customers.</remarks>
public sealed record CustomerDocumentDto(
    Guid DocumentId,
    Guid CustomerId,
    string Category,
    string Type,
    string? NumberMasked,
    DateOnly? ExpiresOn,
    string FileName,
    string ContentType,
    int SizeBytes,
    string Status,
    string? RejectionReason,
    string? UploadedBy,
    DateTimeOffset UploadedAtUtc,
    string? ReviewedBy,
    DateTimeOffset? ReviewedAtUtc) : IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => DocumentId.ToString();
}

public sealed record DocumentContentDto(string FileName, string ContentType, byte[] Content);

public sealed record CustomerKycDto(string Status, DateOnly? ExpiresOn, IReadOnlyList<KycRequirementDto> Requirements, IReadOnlyList<KycRecordDto> History);

/// <param name="Category">Identity or Address.</param>
/// <param name="Status">Best status among the customer's documents of this category, or Missing.</param>
public sealed record KycRequirementDto(string Category, string Status);

/// <remarks>DecidedBy is null for customers.</remarks>
public sealed record KycRecordDto(string Status, string Basis, string? Reason, DateOnly? ExpiresOn, string? DecidedBy, DateTimeOffset DecidedAtUtc);

/// <summary><c>HolderRole</c> is Primary or Secondary.</summary>
public sealed record CustomerAccountDto(
    Guid AccountId, string MaskedAccountNumber, string AccountTypeCode, string Currency, string BranchCode, string Status, string HolderRole);

/// <summary><c>Amount</c> is signed: credits positive, debits negative.</summary>
public sealed record CustomerTransactionDto(
    Guid EntryId, Guid AccountId, string MaskedAccountNumber, string Kind, decimal Amount, string Currency, string Description, DateTimeOffset PostedAtUtc);

/// <remarks>
/// RelationshipId is null for the primary holder, who comes from Account Management. HolderName is shortened and the actors
/// are null for customers.
/// </remarks>
public sealed record CustomerRelationshipDto(
    Guid? RelationshipId,
    Guid AccountId,
    string MaskedAccountNumber,
    Guid HolderCustomerId,
    string HolderName,
    string HolderRole,
    DateTimeOffset? StartedAtUtc,
    string? StartedBy,
    DateTimeOffset? EndedAtUtc,
    string? EndedBy,
    string? EndReason);

public sealed record CustomerAuditDto(string Action, Guid? RelatedId, string? Details, string Actor, string? CorrelationId, DateTimeOffset OccurredAtUtc);

public sealed record CustomerNotificationsDto(int Unread, IReadOnlyList<CustomerNotificationDto> Items);

/// <summary><c>Detail</c>: the last digits of an account, or the amount of a transfer.</summary>
public sealed record CustomerNotificationDto(Guid Id, string Kind, Guid RelatedId, string? Detail, DateTimeOffset CreatedAtUtc, bool IsRead);
