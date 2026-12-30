using Banking.BuildingBlocks.Domain;
using Banking.Modules.CustomerManagement.Domain.Customers;
using Shouldly;

namespace CustomerManagement.Domain.Tests;

public sealed class CustomerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 30, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 30);
    private static readonly PersonalDetails Details = new(
        "Asha", "Rao", "asha@example.com", "+1 555 0100", new DateOnly(1990, 5, 1), "1 Main St", "Springfield", "12345", "USA", "Engineer");

    [Fact]
    public void Registered_IsAProspect_WithPendingKyc()
    {
        var customer = Register();
        (customer.Status, customer.KycStatus).ShouldBe((CustomerStatus.Prospect, KycStatus.Pending));
        customer.IsEligibleForProducts(requireOnboarding: false, Today).ShouldBeTrue();
        customer.IsEligibleForProducts(requireOnboarding: true, Today).ShouldBeFalse();
    }

    [Theory]
    [InlineData(CustomerStatus.Prospect, CustomerStatus.Active, false)]
    [InlineData(CustomerStatus.Prospect, CustomerStatus.Suspended, false)]
    [InlineData(CustomerStatus.Prospect, CustomerStatus.Closed, true)]
    [InlineData(CustomerStatus.Active, CustomerStatus.Suspended, true)]
    [InlineData(CustomerStatus.Active, CustomerStatus.Prospect, false)]
    [InlineData(CustomerStatus.Active, CustomerStatus.Closed, true)]
    [InlineData(CustomerStatus.Suspended, CustomerStatus.Active, true)]
    [InlineData(CustomerStatus.Suspended, CustomerStatus.Closed, true)]
    [InlineData(CustomerStatus.Closed, CustomerStatus.Active, false)]
    public void StatusTransitions(CustomerStatus from, CustomerStatus to, bool allowed)
    {
        var customer = In(from);
        if (allowed)
        {
            customer.ChangeStatus(to, Now);
            customer.Status.ShouldBe(to);
        }
        else
        {
            Code(() => customer.ChangeStatus(to, Now)).ShouldBe(CustomerErrors.InvalidStatusTransition);
            customer.Status.ShouldBe(from);
        }
    }

    [Fact]
    public void Closed_CannotBeChangedAnyMore()
    {
        var customer = In(CustomerStatus.Closed);
        Code(() => customer.Update(Details with { City = "X" }, null, "t", atBranch: true, Now)).ShouldBe(CustomerErrors.Closed);
        Code(() => customer.SetMailingAddress(null, Now)).ShouldBe(CustomerErrors.Closed);
        Code(() => customer.ApplySubmittedDocument(Guid.NewGuid(), "t", Now)).ShouldBe(CustomerErrors.Closed);
    }

    [Fact]
    public void Update_ReportsWhatChanged_WithoutTheValues()
    {
        var changed = Register().Update(Details with { City = "Shelbyville", Phone = "+1 555 0199" }, new NationalIdentity("other", "9999"), "t", atBranch: false, Now);
        changed.ShouldBe(["Phone", "City", "NationalIdentity"]);
    }

    [Fact]
    public void VerifiedIdentity_IsLockedOnline_AndResetsKycAtTheBranch()
    {
        var customer = Register();
        customer.MarkVerified(Now);

        customer.Update(Details with { Email = "new@example.com" }, null, "me", atBranch: false, Now).ShouldBe(["Email"]);
        customer.KycStatus.ShouldBe(KycStatus.Verified);
        Code(() => customer.Update(Details with { LastName = "Iyer" }, null, "me", atBranch: false, Now)).ShouldBe(CustomerErrors.VerifiedIdentityLocked);
        customer.LastName.ShouldBe("Rao");

        customer.Update(Details with { LastName = "Iyer" }, null, "manager", atBranch: true, Now);
        customer.KycStatus.ShouldBe(KycStatus.Pending);
        customer.KycRecords.Select(r => (r.Status, r.Basis)).ShouldBe([(KycStatus.Verified, KycBasis.AccountApproval), (KycStatus.Pending, KycBasis.DetailsChanged)]);
    }

    [Fact]
    public void MailingAddress_IsReplaced_AndTheOldOneIsKept()
    {
        var customer = Register();
        var first = new PostalAddress("PO Box 1", "Springfield", "12345", "USA");
        customer.SetMailingAddress(first, Now).ShouldBeTrue();
        customer.SetMailingAddress(first, Now).ShouldBeFalse();
        customer.SetMailingAddress(first with { AddressLine = "PO Box 2" }, Now.AddDays(1)).ShouldBeTrue();
        customer.MailingAddress!.AddressLine.ShouldBe("PO Box 2");
        customer.SetMailingAddress(null, Now.AddDays(2)).ShouldBeTrue();
        customer.MailingAddress.ShouldBeNull();
        customer.Addresses.Count.ShouldBe(2);
        customer.Addresses.ShouldAllBe(a => a.ValidToUtc != null);
    }

    [Fact]
    public void Kyc_NeedsBothKindsOfDocument_AndLastsAsLongAsTheShorter()
    {
        var customer = Register();
        var passport = Verified(DocumentType.Passport, Today.AddDays(10));
        var bill = Verified(DocumentType.UtilityBill, null);

        customer.ApplyVerifiedDocuments([passport], passport.Id, "m", Now).ShouldBeFalse();
        customer.KycStatus.ShouldBe(KycStatus.Pending);

        customer.ApplyVerifiedDocuments([passport, bill], bill.Id, "m", Now).ShouldBeTrue();
        customer.KycExpiresOn.ShouldBe(Today.AddDays(10));
        customer.EffectiveKycStatus(Today.AddDays(10)).ShouldBe(KycStatus.Verified);
        customer.EffectiveKycStatus(Today.AddDays(11)).ShouldBe(KycStatus.Expired);

        var renewed = Verified(DocumentType.NationalIdCard, Today.AddDays(500));
        customer.ApplyVerifiedDocuments([passport, renewed, bill], renewed.Id, "m", Now).ShouldBeTrue();
        customer.KycExpiresOn.ShouldBe(Today.AddDays(500));
    }

    [Fact]
    public void RejectedDocument_RejectsKyc_UntilANewOneIsSupplied()
    {
        var customer = Register();
        customer.ApplyRejectedDocument(Guid.NewGuid(), "Unreadable", "m", Now).ShouldBeTrue();
        customer.KycStatus.ShouldBe(KycStatus.Rejected);
        customer.IsEligibleForProducts(requireOnboarding: false, Today).ShouldBeFalse();

        customer.MarkVerified(Now); // approving an account does not override the rejection
        customer.KycStatus.ShouldBe(KycStatus.Rejected);

        customer.ApplySubmittedDocument(Guid.NewGuid(), "me", Now);
        customer.KycStatus.ShouldBe(KycStatus.Pending);
    }

    [Fact]
    public void RejectedDocument_DoesNotTouchAValidVerification()
    {
        var customer = Register();
        customer.MarkVerified(Now);
        customer.ApplyRejectedDocument(Guid.NewGuid(), "Unreadable", "m", Now).ShouldBeFalse();
        customer.KycStatus.ShouldBe(KycStatus.Verified);
    }

    [Fact]
    public void JointHolder_MustBeActiveVerified_AndNotThePrimaryHolder()
    {
        var account = Guid.NewGuid();
        Code(() => CustomerRelationship.AddJointHolder(Register(), account, Guid.NewGuid(), "m", Now)).ShouldBe(CustomerErrors.InvalidHolder);

        var customer = In(CustomerStatus.Active);
        Code(() => CustomerRelationship.AddJointHolder(customer, account, customer.Id, "m", Now)).ShouldBe(CustomerErrors.InvalidHolder);

        var relationship = CustomerRelationship.AddJointHolder(customer, account, Guid.NewGuid(), "m", Now);
        relationship.End("Requested", "m", Now);
        Code(() => relationship.End("Again", "m", Now)).ShouldBe(CustomerErrors.RelationshipEnded);
    }

    internal static Customer Register() => Customer.Register(Guid.NewGuid(), Details, new NationalIdentity("hash", "1234"), Now);

    private static Customer In(CustomerStatus status)
    {
        var customer = Register();
        if (status != CustomerStatus.Prospect)
        {
            customer.MarkVerified(Now);
            customer.Activate(Now);
        }

        if (status is CustomerStatus.Suspended or CustomerStatus.Closed)
        {
            customer.ChangeStatus(status, Now);
        }

        return customer;
    }

    private static CustomerDocument Verified(DocumentType type, DateOnly? expiresOn)
    {
        var document = CustomerDocument.Upload(Guid.NewGuid(), type, "1234", expiresOn, new DocumentFileInfo("a.pdf", "application/pdf", 10, new string('A', 64)), "me", Now);
        document.Verify("m", Now);
        return document;
    }

    private static string Code(Action action) => Should.Throw<DomainException>(action).Code;
}
