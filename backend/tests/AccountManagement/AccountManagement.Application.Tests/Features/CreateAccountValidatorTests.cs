using Banking.Modules.AccountManagement.Application.Features.Accounts.Commands.CreateAccount;
using Shouldly;

namespace AccountManagement.Application.Tests.Features;

public sealed class CreateAccountValidatorTests
{
    private readonly CreateAccountValidator _validator = new();

    [Fact]
    public void Validate_ValidCommand_Passes() =>
        _validator.Validate(new CreateAccountCommand(Guid.NewGuid(), "SAVINGS", "USD", "BR001")).IsValid.ShouldBeTrue();

    [Theory]
    [InlineData("00000000-0000-0000-0000-000000000000", "SAVINGS", "USD", "BR001", "CustomerId")]
    [InlineData("8f2b6c1e-4a7d-4c3e-9b1a-2d5e6f708192", "", "USD", "BR001", "AccountTypeCode")]
    [InlineData("8f2b6c1e-4a7d-4c3e-9b1a-2d5e6f708192", "SAVINGS", "JPY", "BR001", "Currency")]
    [InlineData("8f2b6c1e-4a7d-4c3e-9b1a-2d5e6f708192", "SAVINGS", "USD", "B-1", "BranchCode")]
    public void Validate_InvalidField_ReportsThatField(string customerId, string type, string currency, string branch, string field)
    {
        var result = _validator.Validate(new CreateAccountCommand(Guid.Parse(customerId), type, currency, branch));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == field);
    }
}
