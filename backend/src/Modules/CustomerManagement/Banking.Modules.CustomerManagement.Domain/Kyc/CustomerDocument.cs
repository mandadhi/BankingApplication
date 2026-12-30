using Banking.BuildingBlocks.Domain;

namespace Banking.Modules.CustomerManagement.Domain.Customers;

/// <summary>A verified customer has one valid document of each category. Persisted values; never renumber.</summary>
public enum DocumentCategory
{
    Identity = 1,
    Address = 2,
}

/// <summary>Persisted values; never renumber. Below 20: identity documents; from 20: address documents.</summary>
public enum DocumentType
{
    Passport = 1,
    NationalIdCard = 2,
    DrivingLicence = 3,
    UtilityBill = 20,
    BankStatement = 21,
    TenancyAgreement = 22,
}

/// <summary>Persisted values; never renumber.</summary>
public enum DocumentStatus
{
    Pending = 1,
    Verified = 2,
    Rejected = 3,

    /// <summary>Past its expiry date. Always derived from the date, never stored.</summary>
    Expired = 4,
}

/// <summary>What was uploaded. The file itself is stored encrypted, apart from this metadata.</summary>
/// <param name="FileName">Name shown to people; never used as a path.</param>
/// <param name="ContentType">Detected from the content, not taken from the client.</param>
/// <param name="SizeBytes">Size of the original file.</param>
/// <param name="Sha256">Hex hash of the original file.</param>
public sealed record DocumentFileInfo(string FileName, string ContentType, int SizeBytes, string Sha256);

/// <summary>An identity or address document a customer supplied, and what the bank decided about it.</summary>
public sealed class CustomerDocument : AggregateRoot<Guid>
{
    public const int MaxFileBytes = 5 * 1024 * 1024;
    public const int MaxFileNameLength = 120;
    public const int MaxReasonLength = 500;

    private CustomerDocument()
    {
    }

    private CustomerDocument(Guid id)
        : base(id)
    {
    }

    public Guid CustomerId { get; private set; }

    public DocumentCategory Category { get; private set; }

    public DocumentType Type { get; private set; }

    /// <summary>Last four characters of the document's own number. The full number is not kept.</summary>
    public string? NumberLast4 { get; private set; }

    public DateOnly? ExpiresOn { get; private set; }

    public string FileName { get; private set; } = string.Empty;

    public string ContentType { get; private set; } = string.Empty;

    public int SizeBytes { get; private set; }

    public string Sha256 { get; private set; } = string.Empty;

    public DocumentStatus Status { get; private set; }

    public string UploadedBy { get; private set; } = string.Empty;

    public DateTimeOffset UploadedAtUtc { get; private set; }

    public string? ReviewedBy { get; private set; }

    public DateTimeOffset? ReviewedAtUtc { get; private set; }

    public string? RejectionReason { get; private set; }

    public static DocumentCategory CategoryOf(DocumentType type) => (int)type < 20 ? DocumentCategory.Identity : DocumentCategory.Address;

    public static CustomerDocument Upload(
        Guid customerId, DocumentType type, string? numberLast4, DateOnly? expiresOn, DocumentFileInfo file, string uploadedBy, DateTimeOffset nowUtc)
    {
        Guard.Utc(nowUtc, nameof(nowUtc));
        var category = CategoryOf(type);
        if (category == DocumentCategory.Identity && expiresOn is null)
        {
            throw new DomainException(CustomerErrors.InvalidDocument, "An identity document needs its expiry date.");
        }

        if (expiresOn < Day(nowUtc))
        {
            throw new DomainException(CustomerErrors.InvalidDocument, "This document has expired. Use one that is still valid.");
        }

        if (file.SizeBytes is <= 0 or > MaxFileBytes)
        {
            throw new DomainException(CustomerErrors.InvalidDocument, "The file must not be empty or larger than 5 MB.");
        }

        return new CustomerDocument(Guid.CreateVersion7())
        {
            CustomerId = customerId,
            Category = category,
            Type = type,
            NumberLast4 = numberLast4,
            ExpiresOn = expiresOn,
            FileName = file.FileName,
            ContentType = file.ContentType,
            SizeBytes = file.SizeBytes,
            Sha256 = file.Sha256,
            Status = DocumentStatus.Pending,
            UploadedBy = uploadedBy,
            UploadedAtUtc = nowUtc,
        };
    }

    public void Verify(string reviewer, DateTimeOffset nowUtc)
    {
        if (ExpiresOn < Day(nowUtc))
        {
            throw new DomainException(CustomerErrors.InvalidDocument, "This document has expired in the meantime. Reject it and ask for a valid one.");
        }

        Review(DocumentStatus.Verified, reviewer, nowUtc);
    }

    public void Reject(string reason, string reviewer, DateTimeOffset nowUtc)
    {
        Guard.NotNullOrWhiteSpace(reason, CustomerErrors.InvalidDocument, "A reason is required.");
        Review(DocumentStatus.Rejected, reviewer, nowUtc);
        RejectionReason = reason.Trim();
    }

    public DocumentStatus EffectiveStatus(DateOnly today) =>
        Status == DocumentStatus.Verified && ExpiresOn < today ? DocumentStatus.Expired : Status;

    private void Review(DocumentStatus decision, string reviewer, DateTimeOffset nowUtc)
    {
        Guard.Utc(nowUtc, nameof(nowUtc));
        if (Status != DocumentStatus.Pending)
        {
            throw new DomainException(CustomerErrors.DocumentAlreadyReviewed, "This document has already been reviewed.");
        }

        if (string.Equals(reviewer, UploadedBy, StringComparison.Ordinal))
        {
            throw new DomainException(CustomerErrors.MakerChecker, "Someone other than the person who uploaded the document has to review it.");
        }

        Status = decision;
        ReviewedBy = reviewer;
        ReviewedAtUtc = nowUtc;
    }

    private static DateOnly Day(DateTimeOffset at) => DateOnly.FromDateTime(at.UtcDateTime);
}
