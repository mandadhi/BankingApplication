using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Security;
using Banking.BuildingBlocks.Application.Settings;
using Banking.Modules.FundTransfer.Application.Abstractions;
using Banking.Modules.FundTransfer.Application.DTOs;
using Banking.Modules.FundTransfer.Domain.Banks;
using FluentValidation;
using MediatR;

namespace Banking.Modules.FundTransfer.Application.Features.Banks;

/// <summary>All partner banks, including switched-off ones, for the administrator.</summary>
[RequiresPermission(SettingsPermissions.Manage)]
public sealed record ListPartnerBanksForAdminQuery : IQuery<IReadOnlyList<PartnerBankAdminDto>>;

/// <summary>Adds a partner bank or renames / switches one on or off.</summary>
[RequiresPermission(SettingsPermissions.Manage)]
public sealed record SavePartnerBankCommand(string Code, string Name, bool IsEnabled) : ICommand<PartnerBankAdminDto>;

internal sealed class ListPartnerBanksForAdminHandler(IPartnerBankRepository banks) : IRequestHandler<ListPartnerBanksForAdminQuery, IReadOnlyList<PartnerBankAdminDto>>
{
    public async Task<IReadOnlyList<PartnerBankAdminDto>> Handle(ListPartnerBanksForAdminQuery query, CancellationToken cancellationToken) =>
        (await banks.ListAsync(enabledOnly: false, cancellationToken)).Select(b => new PartnerBankAdminDto(b.Code, b.Name, b.IsEnabled)).ToList();
}

internal sealed class SavePartnerBankHandler(IPartnerBankRepository banks, IFundTransferUnitOfWork unitOfWork) : IRequestHandler<SavePartnerBankCommand, PartnerBankAdminDto>
{
    public async Task<PartnerBankAdminDto> Handle(SavePartnerBankCommand command, CancellationToken cancellationToken)
    {
        var code = command.Code.Trim().ToUpperInvariant();
        var bank = await banks.GetAsync(code, cancellationToken);
        if (bank is null)
        {
            bank = new PartnerBank(code, command.Name, command.IsEnabled);
            banks.Add(bank);
        }
        else
        {
            bank.Update(command.Name, command.IsEnabled);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new PartnerBankAdminDto(bank.Code, bank.Name, bank.IsEnabled);
    }
}

internal sealed class SavePartnerBankValidator : AbstractValidator<SavePartnerBankCommand>
{
    public SavePartnerBankValidator()
    {
        RuleFor(c => c.Code).NotEmpty().Matches("^[A-Za-z0-9]{2,11}$").WithMessage("Use 2 to 11 letters or digits.");
        RuleFor(c => c.Name).NotEmpty().MaximumLength(100);
    }
}
