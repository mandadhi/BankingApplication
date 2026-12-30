using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Security;
using Banking.BuildingBlocks.Domain;
using Banking.Modules.CustomerManagement.Application.Abstractions;
using Banking.Modules.CustomerManagement.Application.Authorization;
using Banking.Modules.CustomerManagement.Application.DTOs;
using Banking.Modules.CustomerManagement.Application.Services;
using Banking.Modules.CustomerManagement.Domain.Auditing;
using Banking.Modules.CustomerManagement.Domain.Customers;
using Banking.Modules.CustomerManagement.Domain.Notifications;
using FluentValidation;
using MediatR;

namespace Banking.Modules.CustomerManagement.Application.Features.Documents;

/// <summary>Uploads an identity or address document. Only the last four characters of the document number are kept.</summary>
[RequiresPermission(CustomerPermissions.Contribute)]
public sealed record UploadDocumentCommand(Guid CustomerId, DocumentType Type, string? DocumentNumber, DateOnly? ExpiresOn, string FileName, byte[] Content)
    : ICommand<CustomerDocumentDto>;

/// <summary>What was uploaded and decided, without the files.</summary>
[RequiresPermission(CustomerPermissions.View)]
public sealed record ListDocumentsQuery(Guid CustomerId) : IQuery<IReadOnlyList<CustomerDocumentDto>>;

/// <summary>The file itself, for its owner and for KYC reviewers. A command, because every opening by an employee is recorded.</summary>
[RequiresPermission(CustomerPermissions.View)]
public sealed record OpenDocumentCommand(Guid DocumentId) : ICommand<DocumentContentDto>, IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => DocumentId.ToString();
}

[RequiresPermission(CustomerPermissions.ReviewKyc)]
public sealed record VerifyDocumentCommand(Guid DocumentId) : ICommand<CustomerDocumentDto>;

[RequiresPermission(CustomerPermissions.ReviewKyc)]
public sealed record RejectDocumentCommand(Guid DocumentId, string Reason) : ICommand<CustomerDocumentDto>;

/// <summary>KYC status, what is still missing, and every decision so far.</summary>
[RequiresPermission(CustomerPermissions.View)]
public sealed record GetCustomerKycQuery(Guid CustomerId) : IQuery<CustomerKycDto>;

internal sealed class CustomerDocumentsHandler(
    ICurrentUser currentUser,
    CustomerAccess access,
    ICustomerDocumentRepository documents,
    IDocumentVault vault,
    ICustomerQueries queries,
    ICustomerManagementUnitOfWork unitOfWork,
    ICustomerNotificationStore notifications,
    CustomerAuditWriter audit,
    TimeProvider time)
    : IRequestHandler<UploadDocumentCommand, CustomerDocumentDto>,
      IRequestHandler<ListDocumentsQuery, IReadOnlyList<CustomerDocumentDto>>,
      IRequestHandler<OpenDocumentCommand, DocumentContentDto>,
      IRequestHandler<VerifyDocumentCommand, CustomerDocumentDto>,
      IRequestHandler<RejectDocumentCommand, CustomerDocumentDto>,
      IRequestHandler<GetCustomerKycQuery, CustomerKycDto>
{
    /// <summary>Keeps a script from filling the database.</summary>
    private const int MaxPending = 6;

    private DateOnly Today => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);

    public async Task<CustomerDocumentDto> Handle(UploadDocumentCommand command, CancellationToken cancellationToken)
    {
        var customer = await access.RequireServedAsync(command.CustomerId, cancellationToken);
        var existing = await documents.ListAsync(customer.Id, cancellationToken);
        if (existing.Count(d => d.Status == DocumentStatus.Pending) >= MaxPending)
        {
            throw new DomainException(CustomerErrors.TooManyDocuments, "Several documents are already waiting for review. Try again after they have been checked.");
        }

        var number = new string([.. (command.DocumentNumber ?? string.Empty).Where(char.IsLetterOrDigit)]);
        var document = CustomerDocument.Upload(
            customer.Id, command.Type, number.Length == 0 ? null : number[^4..].ToUpperInvariant(), command.ExpiresOn,
            DocumentFile.Inspect(command.FileName, command.Content), audit.Actor, time.GetUtcNow());
        documents.Add(document);
        vault.Store(document.Id, command.Content);
        customer.ApplySubmittedDocument(document.Id, audit.Actor, time.GetUtcNow());
        audit.Record(CustomerAuditAction.DocumentUploaded, customer.Id, document.Id, document.Type.ToString());
        return await SaveAsync(document, cancellationToken);
    }

    public async Task<IReadOnlyList<CustomerDocumentDto>> Handle(ListDocumentsQuery query, CancellationToken cancellationToken)
    {
        await access.RequireServedAsync(query.CustomerId, cancellationToken);
        var forStaff = await IsStaffViewAsync(cancellationToken);
        return [.. (await documents.ListAsync(query.CustomerId, cancellationToken)).Select(d => ToDto(d, forStaff))];
    }

    public async Task<DocumentContentDto> Handle(OpenDocumentCommand command, CancellationToken cancellationToken)
    {
        var document = await LoadAsync(command.DocumentId, cancellationToken);
        await access.RequireServedAsync(document.CustomerId, cancellationToken);
        var isOwner = (await currentUser.GetAccessScopeAsync(cancellationToken)).CustomerId == document.CustomerId;
        if (!isOwner)
        {
            if (!currentUser.HasPermission(CustomerPermissions.ReviewKyc))
            {
                throw new ForbiddenAccessException("Only employees who verify documents can open them.");
            }

            // Saved before the file is read: no file leaves the bank's storage without a record of it.
            audit.Record(CustomerAuditAction.DocumentOpened, document.CustomerId, document.Id, document.Type.ToString());
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return new DocumentContentDto(document.FileName, document.ContentType, await vault.ReadAsync(document.Id, cancellationToken));
    }

    public async Task<CustomerDocumentDto> Handle(VerifyDocumentCommand command, CancellationToken cancellationToken)
    {
        var document = await LoadAsync(command.DocumentId, cancellationToken);
        var customer = await access.RequireServedByStaffAsync(document.CustomerId, cancellationToken);
        customer.EnsureNotClosed();
        document.Verify(audit.Actor, time.GetUtcNow());
        audit.Record(CustomerAuditAction.DocumentVerified, customer.Id, document.Id, document.Type.ToString());

        // The list returns tracked entities, so it already contains the decision made above.
        if (customer.ApplyVerifiedDocuments(await documents.ListAsync(customer.Id, cancellationToken), document.Id, audit.Actor, time.GetUtcNow()))
        {
            audit.Record(CustomerAuditAction.KycVerified, customer.Id, document.Id, nameof(KycBasis.Documents));
        }

        return await SaveAsync(document, cancellationToken);
    }

    public async Task<CustomerDocumentDto> Handle(RejectDocumentCommand command, CancellationToken cancellationToken)
    {
        var document = await LoadAsync(command.DocumentId, cancellationToken);
        var customer = await access.RequireServedByStaffAsync(document.CustomerId, cancellationToken);
        document.Reject(command.Reason, audit.Actor, time.GetUtcNow());
        audit.Record(CustomerAuditAction.DocumentRejected, customer.Id, document.Id, document.Type.ToString());
        notifications.Add(new CustomerNotification(Guid.CreateVersion7(), customer.Id, NotificationKind.DocumentRejected, document.Id, null, time.GetUtcNow()));
        if (customer.ApplyRejectedDocument(document.Id, document.RejectionReason!, audit.Actor, time.GetUtcNow()))
        {
            audit.Record(CustomerAuditAction.KycRejected, customer.Id, document.Id, nameof(KycBasis.Documents));
        }

        return await SaveAsync(document, cancellationToken);
    }

    public async Task<CustomerKycDto> Handle(GetCustomerKycQuery query, CancellationToken cancellationToken)
    {
        var customer = await access.RequireServedAsync(query.CustomerId, cancellationToken);
        var forStaff = await IsStaffViewAsync(cancellationToken);
        var all = await documents.ListAsync(customer.Id, cancellationToken);
        var requirements = Enum.GetValues<DocumentCategory>().Select(category => new KycRequirementDto(category.ToString(), BestStatus(all.Where(d => d.Category == category))));
        var history = await queries.ListKycRecordsAsync(customer.Id, cancellationToken);
        return new CustomerKycDto(
            customer.EffectiveKycStatus(Today).ToString(),
            customer.KycExpiresOn,
            [.. requirements],
            [.. history.Select(r => new KycRecordDto(r.Status.ToString(), r.Basis.ToString(), r.Reason, r.ExpiresOn, forStaff ? r.DecidedBy : null, r.DecidedAtUtc))]);
    }

    private string BestStatus(IEnumerable<CustomerDocument> candidates)
    {
        var statuses = candidates.Select(d => d.EffectiveStatus(Today)).ToHashSet();
        DocumentStatus[] bestFirst = [DocumentStatus.Verified, DocumentStatus.Pending, DocumentStatus.Expired, DocumentStatus.Rejected];
        return bestFirst.Where(statuses.Contains).Select(s => s.ToString()).FirstOrDefault() ?? "Missing";
    }

    private async Task<CustomerDocument> LoadAsync(Guid documentId, CancellationToken cancellationToken) =>
        await documents.GetByIdAsync(documentId, cancellationToken) ?? throw new NotFoundException("Document", documentId);

    private async Task<bool> IsStaffViewAsync(CancellationToken cancellationToken) =>
        (await currentUser.GetAccessScopeAsync(cancellationToken)).CustomerId is null;

    private async Task<CustomerDocumentDto> SaveAsync(CustomerDocument document, CancellationToken cancellationToken)
    {
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(document, await IsStaffViewAsync(cancellationToken));
    }

    private CustomerDocumentDto ToDto(CustomerDocument d, bool forStaff) => new(
        d.Id, d.CustomerId, d.Category.ToString(), d.Type.ToString(), d.NumberLast4 is null ? null : "••••" + d.NumberLast4, d.ExpiresOn, d.FileName, d.ContentType,
        d.SizeBytes, d.EffectiveStatus(Today).ToString(), d.RejectionReason, forStaff ? d.UploadedBy : null, d.UploadedAtUtc, forStaff ? d.ReviewedBy : null, d.ReviewedAtUtc);
}

internal sealed class UploadDocumentValidator : AbstractValidator<UploadDocumentCommand>
{
    public UploadDocumentValidator()
    {
        RuleFor(c => c.Type).IsInEnum().WithMessage("Choose the type of document.");
        RuleFor(c => c.DocumentNumber).Matches("^(?=([ /-]*[A-Za-z0-9]){4})[A-Za-z0-9 /-]{6,30}$").When(c => !string.IsNullOrWhiteSpace(c.DocumentNumber))
            .WithMessage("Document number must be 6-30 letters, digits, spaces, slashes or dashes, with at least four letters or digits.");
        RuleFor(c => c.DocumentNumber).NotEmpty().When(c => CustomerDocument.CategoryOf(c.Type) == DocumentCategory.Identity);
        RuleFor(c => c.ExpiresOn).NotNull().When(c => CustomerDocument.CategoryOf(c.Type) == DocumentCategory.Identity)
            .WithMessage("An identity document needs its expiry date.");
        RuleFor(c => c.FileName).NotEmpty().MaximumLength(260);
        RuleFor(c => c.Content).Must(c => c.Length is > 0 and <= CustomerDocument.MaxFileBytes).OverridePropertyName("file")
            .WithMessage("The file must not be empty or larger than 5 MB.");
    }
}

internal sealed class RejectDocumentValidator : AbstractValidator<RejectDocumentCommand>
{
    public RejectDocumentValidator() => RuleFor(c => c.Reason).NotEmpty().MaximumLength(CustomerDocument.MaxReasonLength);
}
