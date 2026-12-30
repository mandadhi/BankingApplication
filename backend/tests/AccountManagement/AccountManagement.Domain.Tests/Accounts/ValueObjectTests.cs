using Banking.BuildingBlocks.Domain;
using Banking.Modules.AccountManagement.Domain.Accounts;
using Banking.Modules.AccountManagement.Domain.Common;
using Shouldly;

namespace AccountManagement.Domain.Tests.Accounts;

public sealed class ValueObjectTests
{
    [Fact]
    public void AccountIdentifier_FromSequence_AppendsValidLuhnCheckDigit()
    {
        var number = AccountIdentifier.FromSequence(10_000_000_001);

        number.Value.Length.ShouldBe(AccountIdentifier.Length);
        AccountIdentifier.Parse(number.Value).ShouldBe(number);
    }

    [Theory]
    [InlineData("100000000011")] // wrong check digit
    [InlineData("12345")]
    [InlineData("10000000001A")]
    [InlineData(null)]
    public void AccountIdentifier_Parse_RejectsInvalidValues(string? value) =>
        Should.Throw<DomainException>(() => AccountIdentifier.Parse(value));

    [Fact]
    public void AccountIdentifier_ToString_IsMasked()
    {
        var number = AccountIdentifier.FromSequence(12_345_678_901);

        number.ToString().ShouldBe("********" + number.Value[^4..]);
        $"{number}".ShouldNotContain(number.Value);
    }

    [Theory]
    [InlineData("US")]
    [InlineData("USDX")]
    [InlineData("U1D")]
    [InlineData("")]
    public void Currency_RejectsNonIsoCodes(string code) => Should.Throw<DomainException>(() => Currency.From(code));

    [Theory]
    [InlineData("B1")]
    [InlineData("BRANCH-001")]
    [InlineData("ABCDEFGHIJK")]
    public void BranchReference_RejectsInvalidCodes(string code) => Should.Throw<DomainException>(() => BranchReference.From(code));

    [Fact]
    public void CustomerId_RejectsEmptyGuid() => Should.Throw<DomainException>(() => CustomerId.From(Guid.Empty));

    [Fact]
    public void Money_EnsureSameCurrency_RejectsMismatch() =>
        Should.Throw<DomainException>(() => new Money(1m, Currency.From("USD")).EnsureSameCurrency(new Money(1m, Currency.From("EUR"))));
}
