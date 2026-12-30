using System.Reflection;
using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Application.Security;
using Banking.BuildingBlocks.Application.Settings;
using Banking.BuildingBlocks.Domain;
using Banking.Modules.AccountManagement.Contracts.IntegrationEvents;
using Banking.Modules.AccountManagement.Contracts.Services;
using Banking.Modules.CustomerManagement.Application;
using Banking.Modules.CustomerManagement.Application.Abstractions;
using Banking.Modules.CustomerManagement.Application.Authorization;
using Banking.Modules.CustomerManagement.Application.Features.Customers;
using Banking.Modules.CustomerManagement.Application.Features.Documents;
using Banking.Modules.CustomerManagement.Application.IntegrationEvents;
using Banking.Modules.CustomerManagement.Domain.Auditing;
using Banking.Modules.CustomerManagement.Domain.Customers;
using MediatR;
using NSubstitute;
using Shouldly;

namespace CustomerManagement.Application.Tests;

public sealed class CustomerAccessTests
{
    private readonly ICurrentUser _user = Substitute.For<ICurrentUser>();
    private readonly ICustomerRepository _customers = Substitute.For<ICustomerRepository>();
    private readonly IAccountModuleApi _accounts = Substitute.For<IAccountModuleApi>();
    private readonly Customer _customer = TestCustomers.Create();

    public CustomerAccessTests()
    {
        _customers.GetByIdAsync(_customer.Id, Arg.Any<CancellationToken>()).Returns(_customer);
        HasAccountAt();
    }

    private CustomerAccess Access => new(_user, _customers, _accounts);

    [Fact]
    public async Task ACustomer_SeesOnlyThemselves()
    {
        SignIn(customer: _customer.Id);
        (await Access.RequireServedAsync(_customer.Id, TestContext.Current.CancellationToken)).ShouldBe(_customer);
        SignIn(customer: Guid.NewGuid());
        await Should.ThrowAsync<NotFoundException>(() => Access.RequireVisibleAsync(_customer.Id, TestContext.Current.CancellationToken));
        await Should.ThrowAsync<NotFoundException>(() => Access.RequireServedAsync(_customer.Id, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AnEmployee_LooksUpEveryone_ButServesOnlyTheirBranch()
    {
        _customer.AssignHomeBranch("BR001");
        SignIn(staff: true, branches: ["BR002"]);
        (await Access.RequireVisibleAsync(_customer.Id, TestContext.Current.CancellationToken)).ShouldBe(_customer);
        await Should.ThrowAsync<NotFoundException>(() => Access.RequireServedAsync(_customer.Id, TestContext.Current.CancellationToken));

        HasAccountAt("BR002");
        (await Access.RequireServedAsync(_customer.Id, TestContext.Current.CancellationToken)).ShouldBe(_customer);
    }

    [Fact]
    public async Task SomeoneNoBranchKnowsYet_CanBeHelpedAnywhere_UntilTheyHaveAnAccountSomewhere()
    {
        SignIn(staff: true, branches: ["BR002"]);
        (await Access.RequireServedAsync(_customer.Id, TestContext.Current.CancellationToken)).ShouldBe(_customer);
        HasAccountAt("BR001");
        await Should.ThrowAsync<NotFoundException>(() => Access.RequireServedAsync(_customer.Id, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AnEmployeeWithoutABranch_SeesNobody()
    {
        SignIn(staff: true);
        await Should.ThrowAsync<NotFoundException>(() => Access.RequireVisibleAsync(_customer.Id, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AnEmployeeWhoIsACustomer_DoesNotDecideOnThemselves()
    {
        SignIn(customer: _customer.Id, staff: true, branches: ["BR001"]);
        await Should.ThrowAsync<ForbiddenAccessException>(() => Access.RequireServedByStaffAsync(_customer.Id, TestContext.Current.CancellationToken));
    }

    private void SignIn(Guid? customer = null, bool staff = false, params string[] branches)
    {
        _user.HasPermission(CustomerPermissions.Read).Returns(staff);
        _user.GetAccessScopeAsync(Arg.Any<CancellationToken>()).Returns(new UserAccessScope(false, customer, branches.ToHashSet()));
    }

    private void HasAccountAt(params string[] branches) =>
        _accounts.ListCustomerAccountsAsync(_customer.Id, Arg.Any<CancellationToken>()).Returns([.. branches.Select(b => TestCustomers.Account(_customer.Id, b))]);
}

public sealed class AccountEventTests
{
    private readonly ICustomerRepository _customers = Substitute.For<ICustomerRepository>();
    private readonly ICustomerManagementUnitOfWork _unitOfWork = Substitute.For<ICustomerManagementUnitOfWork>();
    private readonly IBankSettings _settings = Substitute.For<IBankSettings>();
    private readonly AuditSink _audit = new();
    private readonly Customer _customer = TestCustomers.Create();

    public AccountEventTests() => _customers.GetByIdAsync(_customer.Id, Arg.Any<CancellationToken>()).Returns(_customer);

    [Fact]
    public async Task ApprovingTheFirstAccount_VerifiesAndActivates_Once()
    {
        await ActivateAccountAsync();
        await ActivateAccountAsync();
        (_customer.Status, _customer.KycStatus).ShouldBe((CustomerStatus.Active, KycStatus.Verified));
        _customer.KycRecords.ShouldHaveSingleItem().DecidedBy.ShouldBe("manager");
        _audit.Entries.Select(e => e.Action).ShouldBe([CustomerAuditAction.KycVerified, CustomerAuditAction.StatusChanged]);
    }

    [Fact]
    public async Task WhenOnboardingIsRequired_AnAccountDecidesNothing()
    {
        _settings.GetBooleanAsync(CustomerSettings.RequireOnboarding, Arg.Any<CancellationToken>()).Returns(true);
        await ActivateAccountAsync();
        (_customer.Status, _customer.KycStatus).ShouldBe((CustomerStatus.Prospect, KycStatus.Pending));
    }

    [Fact]
    public async Task ClosingAnAccount_EndsItsJointHoldings()
    {
        await ActivateAccountAsync();
        var relationships = Substitute.For<ICustomerRelationshipRepository>();
        var joint = CustomerRelationship.AddJointHolder(_customer, Guid.NewGuid(), Guid.NewGuid(), "manager", DateTimeOffset.UtcNow);
        relationships.ListCurrentAsync(joint.AccountId, Arg.Any<CancellationToken>()).Returns([joint]);

        await new EndRelationshipsOnAccountClosed(relationships, _unitOfWork, _audit.Writer)
            .HandleAsync(new AccountClosedIntegrationEvent(Guid.NewGuid(), DateTimeOffset.UtcNow, joint.AccountId, Guid.NewGuid()), TestContext.Current.CancellationToken);

        joint.EndedBy.ShouldBe(Customer.SystemActor);
        joint.EndReason.ShouldBe("Account closed");
    }

    private Task ActivateAccountAsync() => new VerifyCustomerOnAccountActivated(_customers, _unitOfWork, _audit.Writer, _settings)
        .HandleAsync(TestCustomers.AccountActivated(_customer.Id, "manager"), TestContext.Current.CancellationToken);
}

public sealed class DocumentFileTests
{
    [Fact]
    public void TheContentDecidesTheType_NotTheName()
    {
        var info = DocumentFile.Inspect(@"C:\scans\..\pass<port>.exe", [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A, 1]);
        (info.FileName, info.ContentType, info.SizeBytes).ShouldBe(("passport.png", "image/png", 9));
    }

    [Theory]
    [InlineData("<html><script>")]
    [InlineData("MZ")]
    [InlineData("")]
    public void OtherContent_IsRefused(string content) =>
        Should.Throw<DomainException>(() => DocumentFile.Inspect("passport.pdf", System.Text.Encoding.ASCII.GetBytes(content))).Code.ShouldBe(CustomerErrors.InvalidDocument);

    [Fact]
    public void LongAndEmptyNames_AreMadeUsable()
    {
        var pdf = "%PDF-1.7"u8.ToArray();
        DocumentFile.Inspect(new string('a', 400) + ".pdf", pdf).FileName.Length.ShouldBe(CustomerDocument.MaxFileNameLength);
        DocumentFile.Inspect("///", pdf).FileName.ShouldBe("document.pdf");
    }
}

public sealed class PermissionTests
{
    private static readonly ILookup<string, string> RolesByPermission =
        new CustomerManagementPermissionProvider().GetGrants().ToLookup(g => g.Permission, g => g.Role);

    [Theory]
    [InlineData(CustomerPermissions.Self, "Customer")]
    [InlineData(CustomerPermissions.Read, "Auditor,BankAdmin,BranchManager,Teller")]
    [InlineData(CustomerPermissions.View, "Auditor,BankAdmin,BranchManager,Customer,Teller")]
    [InlineData(CustomerPermissions.Contribute, "BankAdmin,BranchManager,Customer,Teller")]
    [InlineData(CustomerPermissions.Register, "BankAdmin,BranchManager,Teller")]
    [InlineData(CustomerPermissions.Manage, "BankAdmin,BranchManager")]
    [InlineData(CustomerPermissions.ReviewApplications, "BankAdmin,BranchManager")]
    [InlineData(CustomerPermissions.ReviewKyc, "BankAdmin,BranchManager")]
    [InlineData(CustomerPermissions.ReadAudit, "Auditor,BankAdmin,BranchManager")]
    public void Matrix(string permission, string roles) => string.Join(',', RolesByPermission[permission].Order()).ShouldBe(roles);

    [Fact]
    public void EveryRequest_DeclaresAPermissionThatSomeoneHas()
    {
        var requests = typeof(GetCustomerByIdQuery).Assembly.GetTypes().Where(t => !t.IsAbstract && t.IsAssignableTo(typeof(IBaseRequest))).ToList();
        requests.Count.ShouldBeGreaterThan(25);
        requests.ShouldAllBe(t => RolesByPermission.Contains(t.GetCustomAttribute<RequiresPermissionAttribute>()!.Permission));
    }
}

public sealed class ValidatorTests
{
    private static readonly RegisterCustomerCommand Valid = new(
        "BR001", "Asha", "Rao", "asha@example.com", "+1 555 0100", new DateOnly(1990, 5, 1), "1 Main St", "Springfield", "12345", "USA", "AB-1234", "Engineer");

    [Fact]
    public void Registration()
    {
        var validator = new RegisterCustomerValidator();
        validator.Validate(Valid).IsValid.ShouldBeTrue();
        Fields(validator.Validate(Valid with { BranchCode = "B!", Email = "x", Phone = "call me", NationalId = "------", FirstName = "" }))
            .ShouldBe(["BranchCode", "Email", "FirstName", "NationalId", "Phone"]);
        Fields(validator.Validate(Valid with { NationalId = null })).ShouldBe(["NationalId"]);
    }

    [Fact]
    public void Upload()
    {
        var validator = new UploadDocumentValidator();
        var bill = new UploadDocumentCommand(Guid.NewGuid(), DocumentType.UtilityBill, null, null, "bill.pdf", new byte[10]);
        validator.Validate(bill).IsValid.ShouldBeTrue();
        Fields(validator.Validate(bill with { Type = DocumentType.Passport })).ShouldBe(["DocumentNumber", "ExpiresOn"]);
        Fields(validator.Validate(bill with { DocumentNumber = "- - - -", Content = new byte[CustomerDocument.MaxFileBytes + 1] })).ShouldBe(["DocumentNumber", "file"]);
        Fields(validator.Validate(bill with { Type = 0 })).ShouldContain("Type");
    }

    [Fact]
    public void Status_CannotBeSetBackToProspect() =>
        new ChangeCustomerStatusValidator().Validate(new ChangeCustomerStatusCommand(Guid.NewGuid(), CustomerStatus.Prospect, "x")).IsValid.ShouldBeFalse();

    private static string[] Fields(FluentValidation.Results.ValidationResult result) => [.. result.Errors.Select(e => e.PropertyName).Distinct().Order(StringComparer.Ordinal)];
}
