using Banking.BuildingBlocks.Application.Modules;
using Banking.Modules.FundTransfer.Application;
using Banking.Modules.FundTransfer.Domain.Banks;
using Banking.Modules.FundTransfer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Banking.Modules.FundTransfer.Infrastructure.Seeding;

/// <summary>Development only: the partner banks listed in configuration, when none exist yet. The administrator manages them afterwards.</summary>
internal sealed class DevelopmentPartnerBankSeeder(FundTransferDbContext db, FundTransferOptions options) : IDevelopmentDataSeeder
{
    public int Order => 210;

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        if (await db.PartnerBanks.AnyAsync(cancellationToken) || options.PartnerBanks.Count == 0)
        {
            return;
        }

        db.PartnerBanks.AddRange(options.PartnerBanks.Select(b => new PartnerBank(b.Code, b.Name, isEnabled: true)));
        await db.SaveChangesAsync(cancellationToken);
    }
}
