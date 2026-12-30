using Banking.BuildingBlocks.Domain;

namespace Banking.Modules.CustomerManagement.Domain.Customers;

/// <summary>What a KYC decision was based on. Persisted values; never renumber.</summary>
public enum KycBasis
{
    Documents = 1,
    AccountApproval = 2,

    /// <summary>Identity details changed after verification, so it has to be done again.</summary>
    DetailsChanged = 3,

    /// <summary>Verified before KYC records existed.</summary>
    Imported = 4,
}

/// <summary>One KYC decision. Append-only: together they are the customer's KYC history.</summary>
public sealed class CustomerKycRecord : Entity<Guid>
{
    private CustomerKycRecord()
    {
    }

    internal CustomerKycRecord(
        Guid customerId, KycStatus status, KycBasis basis, Guid? documentId, string? reason, DateOnly? expiresOn, string decidedBy, DateTimeOffset decidedAtUtc)
        : base(Guid.CreateVersion7())
    {
        CustomerId = customerId;
        Status = status;
        Basis = basis;
        DocumentId = documentId;
        Reason = reason;
        ExpiresOn = expiresOn;
        DecidedBy = decidedBy;
        DecidedAtUtc = decidedAtUtc;
    }

    public Guid CustomerId { get; private set; }

    public KycStatus Status { get; private set; }

    public KycBasis Basis { get; private set; }

    public Guid? DocumentId { get; private set; }

    public string? Reason { get; private set; }

    public DateOnly? ExpiresOn { get; private set; }

    public string DecidedBy { get; private set; } = string.Empty;

    public DateTimeOffset DecidedAtUtc { get; private set; }
}
