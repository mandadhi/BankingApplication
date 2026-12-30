// xUnit1051 flags NSubstitute Received(...) verifications, which match any token by design.
#pragma warning disable xUnit1051
using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Application.Security;
using Banking.BuildingBlocks.Domain;
using Banking.Modules.AccountManagement.Application.Abstractions;
using Banking.Modules.AccountManagement.Application.Features.Accounts.Commands.CreateAccount;
using Banking.Modules.AccountManagement.Domain.Accounts;
using Banking.Modules.AccountManagement.Domain.AccountTypes;
using Banking.Modules.AccountManagement.Domain.Common;
using NSubstitute;
using Shouldly;

namespace AccountManagement.Application.Tests.Features;

public sealed class CreateAccountHandlerTests
{
    private static readonly Guid Customer = Guid.Parse("8f2b6c1e-4a7d-4c3e-9b1a-2d5e6f708192");

    private readonly ICurrentUser _user = Substitute.For<ICurrentUser>();
    private readonly IAccountTypeRepository _types = Substitute.For<IAccountTypeRepository>();
    private readonly IBankAccountRepository _accounts = Substitute.For<IBankAccountRepository>();
    private readonly IAccountNumberGenerator _numbers = Substitute.For<IAccountNumberGenerator>();
    private readonly ICustomerEligibilityService _eligibility = Substitute.For<ICustomerEligibilityService>();
    private readonly IAccountManagementUnitOfWork _unitOfWork = Substitute.For<IAccountManagementUnitOfWork>();

    public CreateAccountHandlerTests()
    {
        _user.SubjectId.Returns("teller-1");
        _user.GetAccessScopeAsync(Arg.Any<CancellationToken>())
            .Returns(new UserAccessScope(false, null, new HashSet<string> { "BR001" }));
        _types.GetByCodeAsync("SAVINGS", Arg.Any<CancellationToken>())
            .Returns(new AccountType("SAVINGS", "Savings", AccountCategory.Savings, true));
        _numbers.NextAsync(Arg.Any<CancellationToken>()).Returns(AccountIdentifier.FromSequence(10_000_000_001));
        _eligibility.CheckAsync(Arg.Any<CustomerId>(), Arg.Any<CancellationToken>()).Returns(CustomerEligibility.Eligible);
    }

    private CreateAccountHandler Handler() =>
        new(_user, _types, _accounts, _numbers, _eligibility, _unitOfWork, TimeProvider.System);

    [Fact]
    public async Task Handle_ValidRequestInOwnBranch_PersistsPendingAccountRequestedByCaller()
    {
        var result = await Handler().Handle(new CreateAccountCommand(Customer, "savings", "usd", "br001"), TestContext.Current.CancellationToken);

        result.Status.ShouldBe(nameof(AccountStatus.PendingApproval));
        result.MaskedAccountNumber.ShouldStartWith("********");
        _accounts.Received(1).Add(Arg.Is<BankAccount>(a => a.RequestedBy == "teller-1" && a.Branch.Code == "BR001"));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_BranchOutsideCallerScope_IsForbiddenAndNothingSaved()
    {
        await Should.ThrowAsync<ForbiddenAccessException>(() =>
            Handler().Handle(new CreateAccountCommand(Customer, "SAVINGS", "USD", "BR999"), TestContext.Current.CancellationToken));

        _accounts.DidNotReceiveWithAnyArgs().Add(default!);
        await _unitOfWork.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    [Fact]
    public async Task Handle_IneligibleCustomer_ThrowsBusinessRuleViolation()
    {
        _eligibility.CheckAsync(Arg.Any<CustomerId>(), Arg.Any<CancellationToken>())
            .Returns(new CustomerEligibility(CustomerEligibilityStatus.Ineligible, "Customer is deceased."));

        var ex = await Should.ThrowAsync<DomainException>(() =>
            Handler().Handle(new CreateAccountCommand(Customer, "SAVINGS", "USD", "BR001"), TestContext.Current.CancellationToken));

        ex.Code.ShouldBe(AccountErrors.CustomerNotEligible);
    }

    [Fact]
    public async Task Handle_UnknownAccountType_ThrowsBusinessRuleViolation()
    {
        var ex = await Should.ThrowAsync<DomainException>(() =>
            Handler().Handle(new CreateAccountCommand(Customer, "PLATINUM", "USD", "BR001"), TestContext.Current.CancellationToken));

        ex.Code.ShouldBe(AccountErrors.AccountTypeNotFound);
    }

    [Fact]
    public async Task Handle_CustomerVerificationUnavailable_FailsClosed()
    {
        _eligibility.CheckAsync(Arg.Any<CustomerId>(), Arg.Any<CancellationToken>())
            .Returns<CustomerEligibility>(_ => throw new DependencyUnavailableException("CustomerManagement", "down"));

        await Should.ThrowAsync<DependencyUnavailableException>(() =>
            Handler().Handle(new CreateAccountCommand(Customer, "SAVINGS", "USD", "BR001"), TestContext.Current.CancellationToken));
        _accounts.DidNotReceiveWithAnyArgs().Add(default!);
    }
}
