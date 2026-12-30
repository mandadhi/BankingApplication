using System.Net.Mail;
using Banking.BuildingBlocks.Domain;

namespace Banking.Modules.CustomerManagement.Domain.Customers;

/// <summary>
/// A bank customer and the know-your-customer (KYC) details they supplied. The national identity number is never
/// stored: only a keyed hash (for duplicate detection) and its last four characters (for display).
/// </summary>
public sealed class Customer : AggregateRoot<Guid>
{
    private readonly List<CustomerAddress> _addresses = [];
    private readonly List<CustomerKycRecord> _kycRecords = [];

    private Customer()
    {
    }

    private Customer(Guid id)
        : base(id)
    {
    }

    /// <summary>Number quoted by people (e.g. <c>C00000042</c>). Assigned by the database on insert.</summary>
    public string CustomerNumber { get; private set; } = null!;

    public CustomerStatus Status { get; private set; }

    /// <summary>Branch that onboards and serves the customer. Null until an application or a branch registration names one.</summary>
    public string? HomeBranchCode { get; private set; }

    public string FirstName { get; private set; } = string.Empty;

    public string LastName { get; private set; } = string.Empty;

    public string Email { get; private set; } = string.Empty;

    public string Phone { get; private set; } = string.Empty;

    public DateOnly DateOfBirth { get; private set; }

    public string AddressLine { get; private set; } = string.Empty;

    public string City { get; private set; } = string.Empty;

    public string PostalCode { get; private set; } = string.Empty;

    public string Country { get; private set; } = string.Empty;

    public string Occupation { get; private set; } = string.Empty;

    public string NationalIdHash { get; private set; } = string.Empty;

    public string NationalIdLast4 { get; private set; } = string.Empty;

    /// <summary>The last decision. Use <see cref="EffectiveKycStatus"/> to take expiry into account.</summary>
    public KycStatus KycStatus { get; private set; }

    /// <summary>Last day the verification is valid. Null: does not expire (verified without documents).</summary>
    public DateOnly? KycExpiresOn { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public DateTimeOffset? VerifiedAtUtc { get; private set; }

    /// <summary>Mailing addresses, including superseded ones. The residential address is part of the profile itself.</summary>
    public IReadOnlyCollection<CustomerAddress> Addresses => _addresses.AsReadOnly();

    public IReadOnlyCollection<CustomerKycRecord> KycRecords => _kycRecords.AsReadOnly();

    public CustomerAddress? MailingAddress => _addresses.SingleOrDefault(a => a.ValidToUtc is null);

    public string FullName => $"{FirstName} {LastName}";

    /// <summary>Actor recorded for changes the platform makes by itself.</summary>
    public const string SystemActor = "system";

    public string DisplayName => $"{FirstName} {LastName[..1]}.";

    public static Customer Register(Guid id, PersonalDetails details, NationalIdentity identity, DateTimeOffset nowUtc)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException(CustomerErrors.InvalidId, "Customer id is required.");
        }

        Guard.Utc(nowUtc, nameof(nowUtc));
        var customer = new Customer(id)
        {
            Status = CustomerStatus.Prospect,
            KycStatus = KycStatus.Pending,
            CreatedAtUtc = nowUtc,
        };
        customer.Apply(details, nowUtc);
        customer.NationalIdHash = identity.Hash;
        customer.NationalIdLast4 = identity.Last4;
        customer.Raise(new CustomerRegisteredDomainEvent(id, nowUtc));
        return customer;
    }

    /// <summary>
    /// Updates contact and personal details and returns the names of the fields that changed. What identifies a
    /// verified customer (name, date of birth, identity number) can only change at a branch, and then has to be
    /// verified again.
    /// </summary>
    public IReadOnlyList<string> Update(PersonalDetails details, NationalIdentity? identity, string actor, bool atBranch, DateTimeOffset nowUtc)
    {
        Guard.Utc(nowUtc, nameof(nowUtc));
        EnsureNotClosed();
        var newIdentity = identity is not null && identity.Hash != NationalIdHash;
        var changed = ChangedFields(details);
        if (newIdentity)
        {
            changed.Add(nameof(NationalIdentity));
        }

        var identityChanged = newIdentity || changed.Any(f => f is nameof(FirstName) or nameof(LastName) or nameof(DateOfBirth));
        if (identityChanged && KycStatus == KycStatus.Verified)
        {
            if (!atBranch)
            {
                throw new DomainException(
                    CustomerErrors.VerifiedIdentityLocked, "A verified customer's name, date of birth and identity document can only be changed at a branch.");
            }

            DecideKyc(KycStatus.Pending, KycBasis.DetailsChanged, null, "Identity details changed", null, actor, nowUtc);
        }

        Apply(details, nowUtc);
        if (newIdentity)
        {
            NationalIdHash = identity!.Hash;
            NationalIdLast4 = identity.Last4;
        }

        return changed;
    }

    /// <summary>Replaces the mailing address; null means "same as the residential address". Returns false when nothing changed.</summary>
    public bool SetMailingAddress(PostalAddress? address, DateTimeOffset nowUtc)
    {
        Guard.Utc(nowUtc, nameof(nowUtc));
        EnsureNotClosed();
        var current = MailingAddress;
        if (current?.ToPostalAddress() == address?.Normalize())
        {
            return false;
        }

        current?.End(nowUtc);
        if (address is not null)
        {
            _addresses.Add(new CustomerAddress(Id, address.Normalize(), nowUtc));
        }

        UpdatedAtUtc = nowUtc;
        return true;
    }

    public void AssignHomeBranch(string branchCode)
    {
        Guard.NotNullOrWhiteSpace(branchCode, CustomerErrors.InvalidDetails, "A branch is required.");
        HomeBranchCode = branchCode;
    }

    /// <summary>Onboarding finished: the bank accepts the person as a customer. No effect when already active.</summary>
    public void Activate(DateTimeOffset nowUtc)
    {
        if (Status == CustomerStatus.Active)
        {
            return;
        }

        if (Status != CustomerStatus.Prospect)
        {
            throw InvalidStatus(CustomerStatus.Active);
        }

        SetStatus(CustomerStatus.Active, nowUtc);
    }

    /// <summary>Suspend, reinstate or close. A prospect becomes active only through onboarding.</summary>
    public void ChangeStatus(CustomerStatus target, DateTimeOffset nowUtc)
    {
        Guard.Utc(nowUtc, nameof(nowUtc));
        var allowed = (Status, target) switch
        {
            (CustomerStatus.Active, CustomerStatus.Suspended) => true,
            (CustomerStatus.Suspended, CustomerStatus.Active) => true,
            (CustomerStatus.Prospect or CustomerStatus.Active or CustomerStatus.Suspended, CustomerStatus.Closed) => true,
            _ => false,
        };
        if (!allowed)
        {
            throw InvalidStatus(target);
        }

        SetStatus(target, nowUtc);
    }

    /// <summary>
    /// KYC completed by the staff member who approved the customer's account, without documents on file. A customer
    /// whose documents were rejected stays rejected: that decision is only undone by verifying new documents.
    /// </summary>
    public void MarkVerified(DateTimeOffset nowUtc, string actor = SystemActor)
    {
        if (KycStatus != KycStatus.Pending)
        {
            return;
        }

        DecideKyc(KycStatus.Verified, KycBasis.AccountApproval, null, null, null, actor, nowUtc);
    }

    /// <summary>Verifies the customer once a valid identity and a valid address document are both verified. Returns true if it did.</summary>
    public bool ApplyVerifiedDocuments(IReadOnlyCollection<CustomerDocument> documents, Guid decidingDocumentId, string actor, DateTimeOffset nowUtc)
    {
        var today = DateOnly.FromDateTime(nowUtc.UtcDateTime);
        DateOnly? expiresOn = null;
        foreach (var category in Enum.GetValues<DocumentCategory>())
        {
            var valid = documents.Where(d => d.Category == category && d.EffectiveStatus(today) == DocumentStatus.Verified).ToList();
            if (valid.Count == 0)
            {
                return false;
            }

            // The best document of each kind counts; the verification lasts as long as the shorter of the two.
            var lasts = valid.Any(d => d.ExpiresOn is null) ? null : valid.Max(d => d.ExpiresOn);
            if (lasts is not null && (expiresOn is null || lasts < expiresOn))
            {
                expiresOn = lasts;
            }
        }

        DecideKyc(KycStatus.Verified, KycBasis.Documents, decidingDocumentId, null, expiresOn, actor, nowUtc);
        return true;
    }

    /// <summary>A document was rejected. A verification that is still valid is not affected. Returns true if KYC is now rejected.</summary>
    public bool ApplyRejectedDocument(Guid documentId, string reason, string actor, DateTimeOffset nowUtc)
    {
        if (EffectiveKycStatus(DateOnly.FromDateTime(nowUtc.UtcDateTime)) == KycStatus.Verified)
        {
            return false;
        }

        DecideKyc(KycStatus.Rejected, KycBasis.Documents, documentId, reason, null, actor, nowUtc);
        return true;
    }

    /// <summary>A new document after a rejection puts the customer back in the queue.</summary>
    public void ApplySubmittedDocument(Guid documentId, string actor, DateTimeOffset nowUtc)
    {
        EnsureNotClosed();
        if (KycStatus == KycStatus.Rejected)
        {
            DecideKyc(KycStatus.Pending, KycBasis.Documents, documentId, "New document supplied", null, actor, nowUtc);
        }
    }

    public KycStatus EffectiveKycStatus(DateOnly today) =>
        KycStatus == KycStatus.Verified && KycExpiresOn < today ? KycStatus.Expired : KycStatus;

    /// <summary>May the customer open new products?</summary>
    /// <param name="requireOnboarding">Bank policy: only fully onboarded customers. Otherwise a complete profile is enough.</param>
    /// <param name="today">UTC day, for KYC expiry.</param>
    public bool IsEligibleForProducts(bool requireOnboarding, DateOnly today) => requireOnboarding
        ? Status == CustomerStatus.Active && EffectiveKycStatus(today) == KycStatus.Verified
        : Status is CustomerStatus.Prospect or CustomerStatus.Active && KycStatus != KycStatus.Rejected;

    public void EnsureNotClosed()
    {
        if (Status == CustomerStatus.Closed)
        {
            throw new DomainException(CustomerErrors.Closed, "This customer relationship is closed.");
        }
    }

    private void DecideKyc(KycStatus status, KycBasis basis, Guid? documentId, string? reason, DateOnly? expiresOn, string actor, DateTimeOffset nowUtc)
    {
        var newlyVerified = status == KycStatus.Verified && KycStatus != KycStatus.Verified;
        KycStatus = status;
        KycExpiresOn = expiresOn;
        VerifiedAtUtc = status == KycStatus.Verified ? nowUtc : VerifiedAtUtc;
        UpdatedAtUtc = nowUtc;
        _kycRecords.Add(new CustomerKycRecord(Id, status, basis, documentId, reason, expiresOn, actor, nowUtc));
        if (newlyVerified)
        {
            Raise(new CustomerVerifiedDomainEvent(Id, nowUtc));
        }
    }

    private void SetStatus(CustomerStatus status, DateTimeOffset nowUtc)
    {
        Status = status;
        UpdatedAtUtc = nowUtc;
        Raise(new CustomerStatusChangedDomainEvent(Id, status, nowUtc));
    }

    private DomainException InvalidStatus(CustomerStatus target) =>
        new(CustomerErrors.InvalidStatusTransition, $"A customer cannot go from {Status} to {target}.");

    private List<string> ChangedFields(PersonalDetails d)
    {
        (string Name, bool Changed)[] fields =
        [
            (nameof(FirstName), FirstName != d.FirstName.Trim()),
            (nameof(LastName), LastName != d.LastName.Trim()),
            (nameof(Email), !string.Equals(Email, d.Email.Trim(), StringComparison.OrdinalIgnoreCase)),
            (nameof(Phone), Phone != d.Phone.Trim()),
            (nameof(DateOfBirth), DateOfBirth != d.DateOfBirth),
            (nameof(AddressLine), AddressLine != d.AddressLine.Trim()),
            (nameof(City), City != d.City.Trim()),
            (nameof(PostalCode), PostalCode != d.PostalCode.Trim()),
            (nameof(Country), Country != d.Country.Trim()),
            (nameof(Occupation), Occupation != d.Occupation.Trim()),
        ];
        return [.. fields.Where(f => f.Changed).Select(f => f.Name)];
    }

    private void Apply(PersonalDetails details, DateTimeOffset nowUtc)
    {
        details.Validate(DateOnly.FromDateTime(nowUtc.UtcDateTime));
        FirstName = details.FirstName.Trim();
        LastName = details.LastName.Trim();
        Email = details.Email.Trim().ToLowerInvariant();
        Phone = details.Phone.Trim();
        DateOfBirth = details.DateOfBirth;
        AddressLine = details.AddressLine.Trim();
        City = details.City.Trim();
        PostalCode = details.PostalCode.Trim();
        Country = details.Country.Trim();
        Occupation = details.Occupation.Trim();
        UpdatedAtUtc = nowUtc;
    }
}

/// <summary>Persisted values; never renumber.</summary>
public enum CustomerStatus
{
    /// <summary>Registered; onboarding not finished.</summary>
    Prospect = 1,
    Active = 2,

    /// <summary>No new products. Existing accounts are frozen, if needed, in Account Management.</summary>
    Suspended = 3,
    Closed = 4,
}

/// <summary>Persisted values; never renumber.</summary>
public enum KycStatus
{
    Pending = 1,
    Verified = 2,
    Rejected = 3,

    /// <summary>Verified, but past the expiry date. Always derived from the date, never stored.</summary>
    Expired = 4,
}

/// <summary>Details a customer supplies about themselves.</summary>
public sealed record PersonalDetails(
    string FirstName,
    string LastName,
    string Email,
    string Phone,
    DateOnly DateOfBirth,
    string AddressLine,
    string City,
    string PostalCode,
    string Country,
    string Occupation)
{
    public const int MinimumAge = 18;

    internal void Validate(DateOnly today)
    {
        Guard.NotNullOrWhiteSpace(FirstName, CustomerErrors.InvalidDetails, "First name is required.");
        Guard.NotNullOrWhiteSpace(LastName, CustomerErrors.InvalidDetails, "Last name is required.");
        if (!MailAddress.TryCreate(Email, out _))
        {
            throw new DomainException(CustomerErrors.InvalidDetails, "Email address is not valid.");
        }

        if (DateOfBirth.AddYears(MinimumAge) > today)
        {
            throw new DomainException(CustomerErrors.Underage, $"Customers must be at least {MinimumAge} years old.");
        }
    }
}

/// <summary>A national identity number reduced to what the bank keeps: a keyed hash and the last four characters.</summary>
public sealed record NationalIdentity(string Hash, string Last4);

public sealed record CustomerRegisteredDomainEvent(Guid CustomerId, DateTimeOffset OccurredOnUtc) : DomainEvent(OccurredOnUtc);

public sealed record CustomerVerifiedDomainEvent(Guid CustomerId, DateTimeOffset OccurredOnUtc) : DomainEvent(OccurredOnUtc);

public sealed record CustomerStatusChangedDomainEvent(Guid CustomerId, CustomerStatus Status, DateTimeOffset OccurredOnUtc) : DomainEvent(OccurredOnUtc);

public static class CustomerErrors
{
    public const string InvalidId = "customer.invalid_id";
    public const string InvalidDetails = "customer.invalid_details";
    public const string Underage = "customer.underage";
    public const string NationalIdRequired = "customer.national_id_required";
    public const string VerifiedIdentityLocked = "customer.verified_identity_locked";
    public const string NationalIdInUse = "customer.national_id_in_use";
    public const string Closed = "customer.closed";
    public const string InvalidStatusTransition = "customer.invalid_status_transition";
    public const string HasOpenAccounts = "customer.has_open_accounts";
    public const string HasOpenApplication = "customer.has_open_application";
    public const string MakerChecker = "customer.maker_checker_violation";
    public const string ApplicationNotNeeded = "customer.application_not_needed";
    public const string InvalidApplicationTransition = "customer.invalid_application_transition";
    public const string DocumentsMissing = "customer.documents_missing";
    public const string KycNotVerified = "customer.kyc_not_verified";
    public const string InvalidDocument = "customer.invalid_document";
    public const string DocumentAlreadyReviewed = "customer.document_already_reviewed";
    public const string TooManyDocuments = "customer.too_many_pending_documents";
    public const string InvalidHolder = "customer.invalid_joint_holder";
    public const string RelationshipEnded = "customer.relationship_ended";
}
