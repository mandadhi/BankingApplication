using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Banking.BuildingBlocks.Contracts;
using Banking.Modules.CustomerManagement.Application.DTOs;
using Banking.Platform.Identity.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using TransactionManagement.Testing;

namespace CustomerManagement.Testing;

/// <summary>The bank of the Transaction Management tests, with document storage set up and helpers for customers.</summary>
public class CustomerBankFactory : BankFactory
{
    public static readonly byte[] Pdf = [.. "%PDF-1.7 synthetic test document "u8, .. Enumerable.Repeat((byte)'x', 200)];
    private static int _identityNumber = 100_000;

    protected virtual string? DocumentKey => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Modules:CustomerManagement:DocumentEncryptionKey", DocumentKey);
    }

    public static Dictionary<string, object?> Details(string first = "Asha", string last = "Rao") => new()
    {
        ["firstName"] = first,
        ["lastName"] = last,
        ["email"] = $"{first}.{last}@example.com".ToLowerInvariant(),
        ["phone"] = "+1 555 0100",
        ["dateOfBirth"] = "1990-05-01",
        ["addressLine"] = "1 Main St",
        ["city"] = "Springfield",
        ["postalCode"] = "12345",
        ["country"] = "USA",
        ["nationalId"] = $"ID-{Interlocked.Increment(ref _identityNumber)}",
        ["occupation"] = "Engineer",
    };

    /// <summary>Someone who signs in online and has completed their profile.</summary>
    public async Task<(HttpClient Client, Guid Id)> SignUpAsync(string first = "Asha", string last = "Rao")
    {
        var id = Guid.NewGuid();
        var subject = $"customer-{id:N}";
        var client = As(subject, "Customer");
        await using (var scope = Services.CreateAsyncScope())
        {
            var identity = scope.ServiceProvider.GetRequiredService<IdentityAccessDbContext>();
            identity.UserAccessProfiles.Add(UserAccessProfile.Create(subject, id, [], DateTimeOffset.UtcNow));
            await identity.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        (await client.PutAsync("/api/v1/customers/me", JsonContent.Create(Details(first, last)))).EnsureSuccessStatusCode();
        return (client, id);
    }

    /// <summary>Signed up, documents verified, application approved: an active customer of the branch.</summary>
    public async Task<(HttpClient Client, Guid Id)> OnboardAsync(string first = "Asha", string last = "Rao", string branch = "BR001")
    {
        var (client, id) = await SignUpAsync(first, last);
        var manager = Manager(branch == "BR001" ? "manager-1" : "manager-2");
        var documents = await client.UploadBothAsync(id);
        var application = await (await client.PostAsync("customer-applications", new { branchCode = branch })).ReadAsync<CustomerApplicationDto>();
        foreach (var document in documents)
        {
            (await manager.PostAsync($"customer-documents/{document}/verify")).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        (await manager.PostAsync($"customer-applications/{application.ApplicationId}/start-review")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await manager.PostAsync($"customer-applications/{application.ApplicationId}/approve")).StatusCode.ShouldBe(HttpStatusCode.OK);
        return (client, id);
    }

    /// <summary>Hands an event to its handlers, as the outbox (switched off in tests) would.</summary>
    public async Task PublishAsync<T>(T integrationEvent)
        where T : IIntegrationEvent
    {
        await using var scope = Services.CreateAsyncScope();
        foreach (var handler in scope.ServiceProvider.GetServices<IIntegrationEventHandler<T>>())
        {
            await handler.HandleAsync(integrationEvent, TestContext.Current.CancellationToken);
        }
    }
}

public static class CustomerClientExtensions
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static Task<HttpResponseMessage> PostAsync(this HttpClient client, string path, object? body = null) =>
        client.PostAsync($"/api/v1/{path}", body is null ? null : JsonContent.Create(body), Ct);

    public static Task<HttpResponseMessage> PutAsync(this HttpClient client, string path, object body) =>
        client.PutAsync($"/api/v1/{path}", JsonContent.Create(body), Ct);

    public static async Task<HttpStatusCode> StatusOfAsync(this HttpClient client, string path) => (await client.GetAsync($"/api/v1/{path}", Ct)).StatusCode;

    public static async Task<HttpResponseMessage> UploadAsync(
        this HttpClient client, Guid customerId, string type = "Passport", byte[]? content = null, string? expiresOn = "2099-01-31", string? number = "AB 123-4567", string fileName = "scan.pdf")
    {
        using var form = new MultipartFormDataContent { { new StringContent(type), "type" } };
        if (expiresOn is not null)
        {
            form.Add(new StringContent(expiresOn), "expiresOn");
        }

        if (number is not null)
        {
            form.Add(new StringContent(number), "documentNumber");
        }

        var file = new ByteArrayContent(content ?? CustomerBankFactory.Pdf);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(file, "file", fileName);
        return await client.PostAsync($"/api/v1/customers/{customerId}/documents", form, Ct);
    }

    /// <summary>Uploads a passport and a utility bill; returns their ids.</summary>
    public static async Task<IReadOnlyList<Guid>> UploadBothAsync(this HttpClient client, Guid customerId)
    {
        var passport = await client.UploadAsync(customerId);
        var bill = await client.UploadAsync(customerId, "UtilityBill", expiresOn: null, number: null);
        (passport.StatusCode, bill.StatusCode).ShouldBe((HttpStatusCode.Created, HttpStatusCode.Created));
        return [(await passport.ReadAsync<CustomerDocumentDto>()).DocumentId, (await bill.ReadAsync<CustomerDocumentDto>()).DocumentId];
    }

    public static async Task ShouldFailAsync(this HttpResponseMessage response, HttpStatusCode status, string code)
    {
        var text = await response.TextAsync();
        response.StatusCode.ShouldBe(status, text);
        text.ShouldContain($"\"{code}\"");
    }
}
