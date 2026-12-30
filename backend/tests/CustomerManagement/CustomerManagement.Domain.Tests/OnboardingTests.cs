using Banking.BuildingBlocks.Domain;
using Banking.Modules.CustomerManagement.Domain.Customers;
using Shouldly;

namespace CustomerManagement.Domain.Tests;

public sealed class OnboardingTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 30, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 30);
    private static readonly DocumentFileInfo File = new("a.pdf", "application/pdf", 10, new string('A', 64));

    public static TheoryData<ApplicationStatus, string> AllowedSteps => new()
    {
        { ApplicationStatus.Submitted, "review" },
        { ApplicationStatus.Submitted, "withdraw" },
        { ApplicationStatus.UnderReview, "ask" },
        { ApplicationStatus.UnderReview, "approve" },
        { ApplicationStatus.UnderReview, "reject" },
        { ApplicationStatus.UnderReview, "withdraw" },
        { ApplicationStatus.InformationRequested, "resubmit" },
        { ApplicationStatus.InformationRequested, "withdraw" },
    };

    [Fact]
    public void OnlyTheDocumentedStepsArePossible()
    {
        var allowed = AllowedSteps.Select(r => r.Data).ToHashSet();
        foreach (var from in Enum.GetValues<ApplicationStatus>())
        {
            foreach (var step in new[] { "review", "ask", "resubmit", "approve", "reject", "withdraw" })
            {
                var application = In(from);
                if (allowed.Contains((from, step)))
                {
                    Do(application, step);
                    application.Status.ShouldNotBe(from);
                    application.History.Last().ToStatus.ShouldBe(application.Status);
                }
                else
                {
                    Code(() => Do(application, step)).ShouldBe(CustomerErrors.InvalidApplicationTransition, $"{from} {step}");
                    application.Status.ShouldBe(from);
                }
            }
        }
    }

    [Theory]
    [InlineData(KycStatus.Pending)]
    [InlineData(KycStatus.Rejected)]
    [InlineData(KycStatus.Expired)]
    public void Approval_NeedsVerifiedKyc(KycStatus kyc)
    {
        var application = In(ApplicationStatus.UnderReview);
        Code(() => application.Approve("manager", kyc, Now)).ShouldBe(CustomerErrors.KycNotVerified);
        application.DecidedAtUtc.ShouldBeNull();
    }

    [Fact]
    public void TheSubmitter_CannotReview()
    {
        var application = CustomerApplication.Submit(Guid.NewGuid(), "BR001", ApplicationChannel.Branch, "manager", Now);
        Code(() => application.StartReview("manager", Now)).ShouldBe(CustomerErrors.MakerChecker);
        application.StartReview("other", Now);
        Code(() => application.Approve("manager", KycStatus.Verified, Now)).ShouldBe(CustomerErrors.MakerChecker);
        Code(() => application.Reject("no", "manager", Now)).ShouldBe(CustomerErrors.MakerChecker);
    }

    [Fact]
    public void IdentityDocument_NeedsAFutureExpiry_AddressDocumentDoesNot()
    {
        Code(() => Upload(DocumentType.Passport, null)).ShouldBe(CustomerErrors.InvalidDocument);
        Code(() => Upload(DocumentType.Passport, Today.AddDays(-1))).ShouldBe(CustomerErrors.InvalidDocument);
        Upload(DocumentType.Passport, Today).Category.ShouldBe(DocumentCategory.Identity);
        Upload(DocumentType.UtilityBill, null).Category.ShouldBe(DocumentCategory.Address);
    }

    [Fact]
    public void Document_IsReviewedOnce_BySomeoneElse()
    {
        var document = Upload(DocumentType.Passport, Today.AddDays(5));
        Code(() => document.Verify("me", Now)).ShouldBe(CustomerErrors.MakerChecker);
        Code(() => document.Verify("m", Now.AddDays(6))).ShouldBe(CustomerErrors.InvalidDocument);
        document.Verify("m", Now);
        Code(() => document.Reject("late", "m", Now)).ShouldBe(CustomerErrors.DocumentAlreadyReviewed);
        document.EffectiveStatus(Today.AddDays(5)).ShouldBe(DocumentStatus.Verified);
        document.EffectiveStatus(Today.AddDays(6)).ShouldBe(DocumentStatus.Expired);
    }

    private static CustomerDocument Upload(DocumentType type, DateOnly? expiresOn) => CustomerDocument.Upload(Guid.NewGuid(), type, "1234", expiresOn, File, "me", Now);

    private static CustomerApplication In(ApplicationStatus status)
    {
        var application = CustomerApplication.Submit(Guid.NewGuid(), "BR001", ApplicationChannel.Online, "me", Now);
        string[] steps = status switch
        {
            ApplicationStatus.Submitted => [],
            ApplicationStatus.UnderReview => ["review"],
            ApplicationStatus.InformationRequested => ["review", "ask"],
            ApplicationStatus.Approved => ["review", "approve"],
            ApplicationStatus.Rejected => ["review", "reject"],
            _ => ["withdraw"],
        };
        foreach (var step in steps)
        {
            Do(application, step);
        }

        return application;
    }

    private static void Do(CustomerApplication application, string step)
    {
        switch (step)
        {
            case "review": application.StartReview("manager", Now); break;
            case "ask": application.RequestInformation("Which address?", "manager", Now); break;
            case "resubmit": application.Resubmit(null, "me", Now); break;
            case "approve": application.Approve("manager", KycStatus.Verified, Now); break;
            case "reject": application.Reject("Not convincing", "manager", Now); break;
            default: application.Withdraw("me", Now); break;
        }
    }

    private static string Code(Action action) => Should.Throw<DomainException>(action).Code;
}
