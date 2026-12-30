using System.Net;
using Banking.BuildingBlocks.Application.Pagination;
using Banking.Modules.AccountManagement.Contracts.IntegrationEvents;
using Banking.Modules.CustomerManagement.Application.DTOs;
using Banking.Modules.CustomerManagement.Domain.Customers;
using CustomerManagement.Testing;
using Shouldly;
using TransactionManagement.Testing;

namespace CustomerManagement.Api.Tests;

public sealed class OnboardingApiTests(CustomerBankFactory bank) : IClassFixture<CustomerBankFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task OnlineOnboarding_FromProfileToActiveCustomer()
    {
        var (client, id) = await bank.SignUpAsync();
        await (await client.PostAsync("customer-applications", new { branchCode = "BR001" })).ShouldFailAsync(HttpStatusCode.UnprocessableEntity, CustomerErrors.DocumentsMissing);
        var documents = await client.UploadBothAsync(id);
        var submitted = await client.PostAsync("customer-applications", new { branchCode = "BR001" });
        submitted.StatusCode.ShouldBe(HttpStatusCode.Created);
        var application = await submitted.ReadAsync<CustomerApplicationDto>();
        (application.Status, application.Channel, application.SubmittedBy).ShouldBe(("Submitted", "Online", null));
        await (await client.PostAsync("customer-applications", new { branchCode = "BR001" })).ShouldFailAsync(HttpStatusCode.Conflict, CustomerErrors.HasOpenApplication);

        var manager = bank.Manager();
        var path = $"customer-applications/{application.ApplicationId}";
        await (await manager.PostAsync($"{path}/approve")).ShouldFailAsync(HttpStatusCode.UnprocessableEntity, CustomerErrors.InvalidApplicationTransition);
        (await manager.PostAsync($"{path}/start-review")).StatusCode.ShouldBe(HttpStatusCode.OK);
        await (await manager.PostAsync($"{path}/approve")).ShouldFailAsync(HttpStatusCode.UnprocessableEntity, CustomerErrors.KycNotVerified);
        (await manager.PostAsync($"{path}/request-information", new { note = "Please confirm your occupation." })).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetAsync<CustomerApplicationDto>(path)).Note.ShouldBe("Please confirm your occupation.");
        (await client.PostAsync($"{path}/resubmit", new { note = "Confirmed." })).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await manager.PostAsync($"{path}/start-review")).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await manager.PostAsync($"customer-documents/{documents[0]}/verify")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetAsync<CustomerKycDto>($"customers/{id}/kyc")).Status.ShouldBe("Pending");
        (await manager.PostAsync($"customer-documents/{documents[1]}/verify")).StatusCode.ShouldBe(HttpStatusCode.OK);
        var approved = await (await manager.PostAsync($"{path}/approve")).ReadAsync<CustomerApplicationDto>();
        approved.History.Select(h => h.ToStatus).ShouldBe(["Submitted", "UnderReview", "InformationRequested", "Submitted", "UnderReview", "Approved"]);
        approved.History.ShouldAllBe(h => h.Actor != null);

        var profile = await client.GetAsync<CustomerProfileDto>("customers/me");
        (profile.Status, profile.KycStatus, profile.KycExpiresOn, profile.HomeBranchCode).ShouldBe(("Active", "Verified", new DateOnly(2099, 1, 31), "BR001"));
        var own = await client.GetAsync<CustomerApplicationDto>(path);
        own.ReviewedBy.ShouldBeNull();
        own.History.ShouldAllBe(h => h.Actor == null);
        await (await client.PostAsync("customer-applications", new { branchCode = "BR001" })).ShouldFailAsync(HttpStatusCode.UnprocessableEntity, CustomerErrors.ApplicationNotNeeded);
    }

    [Fact]
    public async Task Applications_AreVisibleToTheirBranch_AndDecidedByManagersOnly()
    {
        var (client, id) = await bank.SignUpAsync();
        await client.UploadBothAsync(id);
        var application = (await (await client.PostAsync("customer-applications", new { branchCode = "BR001" })).ReadAsync<CustomerApplicationDto>()).ApplicationId;
        var (stranger, _) = await bank.SignUpAsync();

        foreach (var allowed in new[] { client, bank.Teller(), bank.Manager(), bank.As("admin", "BankAdmin"), bank.As("auditor", "Auditor") })
        {
            (await allowed.StatusOfAsync($"customer-applications/{application}")).ShouldBe(HttpStatusCode.OK);
            (await List(allowed)).ShouldContain(application);
        }

        foreach (var outside in new[] { stranger, bank.Teller("teller-2"), bank.Manager("manager-2") })
        {
            (await outside.StatusOfAsync($"customer-applications/{application}")).ShouldBe(HttpStatusCode.NotFound);
            (await List(outside)).ShouldNotContain(application);
        }

        foreach (var step in new[] { "start-review", "approve" })
        {
            (await bank.Manager("manager-2").PostAsync($"customer-applications/{application}/{step}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
            foreach (var other in new[] { client, bank.Teller(), bank.As("auditor", "Auditor") })
            {
                (await other.PostAsync($"customer-applications/{application}/{step}")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            }
        }

        (await stranger.PostAsync($"customer-applications/{application}/withdraw")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await (await client.PostAsync($"customer-applications/{application}/withdraw")).ReadAsync<CustomerApplicationDto>()).Status.ShouldBe("Withdrawn");

        async Task<IEnumerable<Guid>> List(HttpClient who) =>
            (await who.GetAsync<PagedResult<CustomerApplicationDto>>($"customer-applications?pageSize=100&customerId={id}")).Items.Select(a => a.ApplicationId);
    }

    [Fact]
    public async Task BranchOnboarding_NeedsASecondPerson()
    {
        var body = CustomerBankFactory.Details("Walter", "Walkin");
        body["branchCode"] = "BR001";
        var manager = bank.Manager();
        var id = (await (await manager.PostAsync("customers", body)).ReadAsync<CustomerProfileDto>()).CustomerId;
        var documents = await manager.UploadBothAsync(id);
        (await manager.PostAsync("customer-applications", new { branchCode = "BR001" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await manager.PostAsync("customer-applications", new { customerId = id, branchCode = "BR002" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var application = await (await manager.PostAsync("customer-applications", new { customerId = id, branchCode = "BR001" })).ReadAsync<CustomerApplicationDto>();
        (application.Channel, application.SubmittedBy).ShouldBe(("Branch", "manager-1"));

        await (await manager.PostAsync($"customer-documents/{documents[0]}/verify")).ShouldFailAsync(HttpStatusCode.UnprocessableEntity, CustomerErrors.MakerChecker);
        await (await manager.PostAsync($"customer-applications/{application.ApplicationId}/start-review")).ShouldFailAsync(HttpStatusCode.UnprocessableEntity, CustomerErrors.MakerChecker);
        var admin = bank.As("admin", "BankAdmin");
        (await admin.PostAsync($"customer-applications/{application.ApplicationId}/start-review")).StatusCode.ShouldBe(HttpStatusCode.OK);
        var rejected = await (await admin.PostAsync($"customer-applications/{application.ApplicationId}/reject", new { reason = "Duplicate person" })).ReadAsync<CustomerApplicationDto>();
        (rejected.Status, rejected.Note).ShouldBe(("Rejected", "Duplicate person"));
        (await admin.GetAsync<CustomerProfileDto>($"customers/{id}")).Status.ShouldBe("Prospect");
    }

    [Fact]
    public async Task Documents_AreStoredEncrypted_AndOpenedOnlyByOwnerAndReviewers()
    {
        var (client, id) = await bank.SignUpAsync();
        var uploaded = await (await client.UploadAsync(id, fileName: "../my <passport>.exe")).ReadAsync<CustomerDocumentDto>();
        (uploaded.FileName, uploaded.ContentType, uploaded.NumberMasked, uploaded.Status).ShouldBe(("my passport.pdf", "application/pdf", "••••4567", "Pending"));
        var stored = (await bank.ScalarAsync<byte[]>($"SELECT [Ciphertext] FROM [customer].[CustomerDocumentContents] WHERE [DocumentId] = '{uploaded.DocumentId}'"))!;
        stored.Length.ShouldBe(CustomerBankFactory.Pdf.Length);
        stored.AsSpan().IndexOf("PDF"u8).ShouldBe(-1);

        var path = $"customer-documents/{uploaded.DocumentId}/content";
        var (stranger, _) = await bank.SignUpAsync();
        (await stranger.StatusOfAsync(path)).ShouldBe(HttpStatusCode.NotFound);
        (await bank.Manager("manager-2").StatusOfAsync(path)).ShouldBe(HttpStatusCode.OK); // nobody's branch yet
        await bank.ExecuteAsync($"UPDATE [customer].[Customers] SET [HomeBranchCode] = 'BR001' WHERE [Id] = '{id}'");
        (await bank.Manager("manager-2").StatusOfAsync(path)).ShouldBe(HttpStatusCode.NotFound);
        (await bank.Teller().StatusOfAsync(path)).ShouldBe(HttpStatusCode.Forbidden);
        (await bank.As("auditor", "Auditor").StatusOfAsync(path)).ShouldBe(HttpStatusCode.Forbidden);
        (await bank.Teller().GetAsync<List<CustomerDocumentDto>>($"customers/{id}/documents")).ShouldHaveSingleItem();

        foreach (var allowed in new[] { client, bank.Manager() })
        {
            var response = await allowed.GetAsync($"/api/v1/{path}", Ct);
            (await response.Content.ReadAsByteArrayAsync(Ct)).ShouldBe(CustomerBankFactory.Pdf);
            response.Content.Headers.ContentDisposition!.DispositionType.ShouldBe("attachment");
        }

        (await History(id)).Count(a => a.Action == "DocumentOpened").ShouldBe(2); // the two managers; not the owner

        // A file moved to another document does not open.
        var other = await (await client.UploadAsync(id)).ReadAsync<CustomerDocumentDto>();
        await bank.ExecuteAsync(
            $"UPDATE o SET [Nonce] = s.[Nonce], [Tag] = s.[Tag], [Ciphertext] = s.[Ciphertext] FROM [customer].[CustomerDocumentContents] o CROSS JOIN [customer].[CustomerDocumentContents] s WHERE o.[DocumentId] = '{other.DocumentId}' AND s.[DocumentId] = '{uploaded.DocumentId}'");
        (await client.StatusOfAsync($"customer-documents/{other.DocumentId}/content")).ShouldBe(HttpStatusCode.InternalServerError);
    }

    [Fact]
    public async Task Upload_RefusesWhatIsNotAValidDocument()
    {
        var (client, id) = await bank.SignUpAsync();
        await (await client.UploadAsync(id, content: "<html></html>"u8.ToArray())).ShouldFailAsync(HttpStatusCode.UnprocessableEntity, CustomerErrors.InvalidDocument);
        await (await client.UploadAsync(id, expiresOn: "2020-01-01")).ShouldFailAsync(HttpStatusCode.UnprocessableEntity, CustomerErrors.InvalidDocument);
        (await client.UploadAsync(id, expiresOn: null)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.UploadAsync(id, type: "Nonsense")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.UploadAsync(id, content: [.. CustomerBankFactory.Pdf, .. new byte[CustomerDocument.MaxFileBytes]])).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await bank.As("auditor", "Auditor").UploadAsync(id)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        for (var i = 0; i < 6; i++)
        {
            (await client.UploadAsync(id)).StatusCode.ShouldBe(HttpStatusCode.Created);
        }

        await (await client.UploadAsync(id)).ShouldFailAsync(HttpStatusCode.UnprocessableEntity, CustomerErrors.TooManyDocuments);
    }

    [Fact]
    public async Task ARejectedDocument_ExplainsItself_AndANewOneReopensKyc()
    {
        var (client, id) = await bank.SignUpAsync();
        var document = (await (await client.UploadAsync(id)).ReadAsync<CustomerDocumentDto>()).DocumentId;
        (await bank.Teller().PostAsync($"customer-documents/{document}/reject", new { reason = "x" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await bank.Manager().PostAsync($"customer-documents/{document}/reject", new { reason = "" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await bank.Manager().PostAsync($"customer-documents/{document}/reject", new { reason = "Photo is unreadable" })).StatusCode.ShouldBe(HttpStatusCode.OK);
        await (await bank.Manager().PostAsync($"customer-documents/{document}/verify")).ShouldFailAsync(HttpStatusCode.UnprocessableEntity, CustomerErrors.DocumentAlreadyReviewed);

        var kyc = await client.GetAsync<CustomerKycDto>($"customers/{id}/kyc");
        (kyc.Status, kyc.History.ShouldHaveSingleItem().Reason, kyc.History[0].DecidedBy).ShouldBe(("Rejected", "Photo is unreadable", null));
        kyc.Requirements.Select(r => (r.Category, r.Status)).ShouldBe([("Identity", "Rejected"), ("Address", "Missing")]);
        (await client.UploadAsync(id)).StatusCode.ShouldBe(HttpStatusCode.Created);
        kyc = await client.GetAsync<CustomerKycDto>($"customers/{id}/kyc");
        (kyc.Status, kyc.Requirements[0].Status, kyc.History.Count).ShouldBe(("Pending", "Pending", 2));
    }

    [Fact]
    public async Task JointHolders_ShareTheAccount_UntilTheyLeaveOrItCloses()
    {
        var (primary, primaryId) = await bank.OnboardAsync("Paula", "Primary");
        var (joint, jointId) = await bank.OnboardAsync("Jon", "Joint", "BR002");
        var (prospect, prospectId) = await bank.SignUpAsync();
        var account = await bank.OpenAccountAsync(primaryId, 10m);
        var manager = bank.Manager();
        var body = new { accountId = account };

        await (await manager.PostAsync($"customers/{prospectId}/relationships", body)).ShouldFailAsync(HttpStatusCode.UnprocessableEntity, CustomerErrors.InvalidHolder);
        await (await manager.PostAsync($"customers/{primaryId}/relationships", body)).ShouldFailAsync(HttpStatusCode.UnprocessableEntity, CustomerErrors.InvalidHolder);
        (await bank.Manager("manager-2").PostAsync($"customers/{jointId}/relationships", body)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await bank.Teller().PostAsync($"customers/{jointId}/relationships", body)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await manager.PostAsync($"customers/{jointId}/relationships", body)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await manager.PostAsync($"customers/{jointId}/relationships", body)).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        var seen = await joint.GetAsync<List<CustomerRelationshipDto>>($"customers/{jointId}/relationships");
        seen.Select(r => (r.HolderName, r.HolderRole, r.StartedBy)).ShouldBe([("Paula P.", "Primary", null), ("Jon Joint", "Secondary", null)]);
        (await joint.GetAsync<List<CustomerAccountDto>>($"customers/{jointId}/accounts")).ShouldHaveSingleItem().HolderRole.ShouldBe("Secondary");
        (await joint.GetAsync<List<CustomerTransactionDto>>($"customers/{jointId}/transactions")).ShouldBeEmpty();
        (await primary.GetAsync<List<CustomerRelationshipDto>>($"customers/{primaryId}/relationships")).Count.ShouldBe(2);
        await (await bank.As("admin", "BankAdmin").PostAsync($"customers/{jointId}/status", new { status = "Closed", reason = "x" })).ShouldFailAsync(HttpStatusCode.UnprocessableEntity, CustomerErrors.HasOpenAccounts);

        var relationship = seen[1].RelationshipId;
        (await bank.Manager("manager-2").PostAsync($"customer-relationships/{relationship}/end", new { reason = "x" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await manager.PostAsync($"customer-relationships/{relationship}/end", new { reason = "Asked to leave" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await (await manager.PostAsync($"customer-relationships/{relationship}/end", new { reason = "x" })).ShouldFailAsync(HttpStatusCode.UnprocessableEntity, CustomerErrors.RelationshipEnded);
        (await joint.GetAsync<List<CustomerAccountDto>>($"customers/{jointId}/accounts")).ShouldBeEmpty();
        var left = (await joint.GetAsync<List<CustomerRelationshipDto>>($"customers/{jointId}/relationships")).ShouldHaveSingleItem();
        (left.EndReason, left.EndedBy).ShouldBe(("Asked to leave", null));

        (await manager.PostAsync($"customers/{jointId}/relationships", body)).StatusCode.ShouldBe(HttpStatusCode.OK);
        await bank.PublishAsync(new AccountClosedIntegrationEvent(Guid.NewGuid(), DateTimeOffset.UtcNow, account, primaryId));
        (await joint.GetAsync<List<CustomerRelationshipDto>>($"customers/{jointId}/relationships")).ShouldAllBe(r => r.EndedAtUtc != null);
    }

    [Fact]
    public async Task ASharedAccountsOtherJointHolders_AreHiddenFromSomeoneWhoLeft()
    {
        var (_, primaryId) = await bank.OnboardAsync("Pia", "Primary");
        var (former, formerId) = await bank.OnboardAsync("Finn", "Former");
        var (_, currentId) = await bank.OnboardAsync("Cara", "Current");
        var account = await bank.OpenAccountAsync(primaryId);
        var added = await (await bank.Manager().PostAsync($"customers/{formerId}/relationships", new { accountId = account })).ReadAsync<List<CustomerRelationshipDto>>();
        (await bank.Manager().PostAsync($"customer-relationships/{added.Single(r => r.HolderRole == "Secondary").RelationshipId}/end", new { reason = "Left" })).EnsureSuccessStatusCode();
        (await bank.Manager().PostAsync($"customers/{currentId}/relationships", new { accountId = account })).EnsureSuccessStatusCode();

        (await former.GetAsync<List<CustomerRelationshipDto>>($"customers/{formerId}/relationships")).ShouldHaveSingleItem().HolderCustomerId.ShouldBe(formerId);
    }

    [Fact]
    public async Task AuditHistory_ShowsWhoDidWhat_WithoutPersonalData()
    {
        var (client, id) = await bank.OnboardAsync("Hidden", "Secretname");
        var details = CustomerBankFactory.Details("Hidden", "Secretname");
        details["nationalId"] = null;
        details["phone"] = "+1 555 9876";
        (await client.PutAsync("customers/me", details)).EnsureSuccessStatusCode();

        var history = await History(id);
        history.Select(a => a.Action).ShouldBe(
            ["ProfileUpdated", "ApplicationApproved", "StatusChanged", "ApplicationReviewStarted", "KycVerified", "DocumentVerified", "DocumentVerified", "ApplicationSubmitted", "DocumentUploaded", "DocumentUploaded", "Registered"],
            ignoreOrder: true);
        history[0].Action.ShouldBe("ProfileUpdated");
        history[0].Details.ShouldBe("Phone");
        history.Single(a => a.Action == "KycVerified").Actor.ShouldBe("manager-1");
        history.ShouldAllBe(a => a.CorrelationId != null);
        string.Join('|', history.Select(a => a.Details)).ShouldNotContain("Secretname");
        string.Join('|', history.Select(a => a.Details)).ShouldNotContain("9876");
        (await bank.Teller().StatusOfAsync($"customers/{id}/audit-history")).ShouldBe(HttpStatusCode.Forbidden);
        (await bank.Manager("manager-2").StatusOfAsync($"customers/{id}/audit-history")).ShouldBe(HttpStatusCode.NotFound);
    }

    private async Task<IReadOnlyList<CustomerAuditDto>> History(Guid id) =>
        (await bank.As("auditor", "Auditor").GetAsync<PagedResult<CustomerAuditDto>>($"customers/{id}/audit-history?pageSize=100")).Items;
}
