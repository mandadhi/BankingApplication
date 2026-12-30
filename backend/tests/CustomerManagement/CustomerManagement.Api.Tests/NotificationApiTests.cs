using System.Net;
using Banking.Modules.AccountManagement.Contracts.IntegrationEvents;
using Banking.Modules.CustomerManagement.Application.DTOs;
using Banking.Modules.FundTransfer.Contracts.IntegrationEvents;
using CustomerManagement.Testing;
using Shouldly;
using TransactionManagement.Testing;

namespace CustomerManagement.Api.Tests;

public sealed class NotificationApiTests(CustomerBankFactory bank) : IClassFixture<CustomerBankFactory>
{
    private static Task<CustomerNotificationsDto> ReadAsync(HttpClient client) => client.GetAsync<CustomerNotificationsDto>("customers/me/notifications");

    [Fact]
    public async Task DecisionsAboutAccountsAndTransfers_ReachTheirCustomerOnce()
    {
        var (client, id) = await bank.SignUpAsync();
        var (other, _) = await bank.SignUpAsync();
        var account = await bank.OpenAccountAsync(customer: id);
        var now = DateTimeOffset.UtcNow;
        var transfer = new TransferSummary(id, "TRF1", 1250.5m, "USD");

        var declined = new AccountClosureDeclinedIntegrationEvent(Guid.NewGuid(), now, account, id);
        await bank.PublishAsync(declined);
        await bank.PublishAsync(declined);
        await bank.PublishAsync(new TransferCompletedIntegrationEvent(Guid.NewGuid(), now, Guid.NewGuid(), "Internal") { Transfer = transfer });
        await bank.PublishAsync(new TransferReviewedIntegrationEvent(Guid.NewGuid(), now, Guid.NewGuid(), true, "manager-1") { Transfer = transfer });
        await bank.PublishAsync(new TransferReviewedIntegrationEvent(Guid.NewGuid(), now, Guid.NewGuid(), false, "manager-1"));
        await bank.PublishAsync(new TransferCompletedIntegrationEvent(Guid.NewGuid(), now, Guid.NewGuid(), "Internal") { Transfer = transfer, WasDelayed = true });
        await bank.PublishAsync(new AccountActivatedIntegrationEvent(Guid.NewGuid(), now, account, Guid.NewGuid(), "manager-1", "BR001"));

        var mine = await ReadAsync(client);
        mine.Unread.ShouldBe(2);
        mine.Items.Select(n => (n.Kind, n.Detail)).ShouldBe([("TransferCompleted", "USD 1,250.50"), ("ClosureDeclined", mine.Items[1].Detail)]);
        mine.Items[1].RelatedId.ShouldBe(account);
        mine.Items[1].Detail!.Length.ShouldBe(4);
        (await ReadAsync(other)).Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task OnlyTheOwnerMarksNotificationsAsRead()
    {
        var (client, id) = await bank.SignUpAsync();
        var (other, _) = await bank.SignUpAsync();
        var documents = await client.UploadBothAsync(id);
        (await bank.Manager().PostAsync($"customer-documents/{documents[0]}/reject", new { reason = "Unreadable" })).EnsureSuccessStatusCode();
        var notification = (await ReadAsync(client)).Items.ShouldHaveSingleItem();
        (notification.Kind, notification.RelatedId, notification.IsRead).ShouldBe(("DocumentRejected", documents[0], false));

        var ids = new { ids = new[] { notification.Id } };
        (await other.PostAsync("customers/me/notifications/read", ids)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ReadAsync(client)).Unread.ShouldBe(1);
        (await client.PostAsync("customers/me/notifications/read", ids)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ReadAsync(client)).Unread.ShouldBe(0);
        (await client.PostAsync("customers/me/notifications/read", new { ids = Array.Empty<Guid>() })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await bank.Manager().StatusOfAsync("customers/me/notifications")).ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task ApplicationDecisions_NotifyTheApplicant()
    {
        var (client, _) = await bank.OnboardAsync();
        (await ReadAsync(client)).Items.ShouldHaveSingleItem().Kind.ShouldBe("ApplicationApproved");
    }
}
