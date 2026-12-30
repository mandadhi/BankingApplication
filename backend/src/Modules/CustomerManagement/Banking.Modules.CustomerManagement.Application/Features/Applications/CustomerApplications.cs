using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Pagination;
using Banking.BuildingBlocks.Application.Security;
using Banking.BuildingBlocks.Domain;
using Banking.Modules.CustomerManagement.Application.Abstractions;
using Banking.Modules.CustomerManagement.Application.Authorization;
using Banking.Modules.CustomerManagement.Application.DTOs;
using Banking.Modules.CustomerManagement.Application.Features.Customers;
using Banking.Modules.CustomerManagement.Application.Services;
using Banking.Modules.CustomerManagement.Domain.Auditing;
using Banking.Modules.CustomerManagement.Domain.Customers;
using Banking.Modules.CustomerManagement.Domain.Notifications;
using FluentValidation;
using MediatR;

namespace Banking.Modules.CustomerManagement.Application.Features.Applications;

/// <summary>
/// Asks the bank to accept a registered person as a customer. Customers apply for themselves; employees name the
/// customer. Needs an identity and an address document that have not been rejected.
/// </summary>
[RequiresPermission(CustomerPermissions.Contribute)]
public sealed record SubmitApplicationCommand(Guid? CustomerId, string BranchCode) : ICommand<CustomerApplicationDto>;

/// <summary>Applications in the caller's scope: customers their own, staff their branches, bank-wide roles all.</summary>
[RequiresPermission(CustomerPermissions.View)]
public sealed record ListApplicationsQuery(ApplicationStatus? Status, Guid? CustomerId, int Page = 1, int PageSize = Paging.DefaultPageSize)
    : IQuery<PagedResult<CustomerApplicationDto>>;

[RequiresPermission(CustomerPermissions.View)]
public sealed record GetApplicationQuery(Guid ApplicationId) : IQuery<CustomerApplicationDto>;

[RequiresPermission(CustomerPermissions.ReviewApplications)]
public sealed record StartApplicationReviewCommand(Guid ApplicationId) : ApplicationCommand(ApplicationId);

[RequiresPermission(CustomerPermissions.ReviewApplications)]
public sealed record RequestApplicationInformationCommand(Guid ApplicationId, string Note) : ApplicationCommand(ApplicationId);

[RequiresPermission(CustomerPermissions.ReviewApplications)]
public sealed record ApproveApplicationCommand(Guid ApplicationId) : ApplicationCommand(ApplicationId);

[RequiresPermission(CustomerPermissions.ReviewApplications)]
public sealed record RejectApplicationCommand(Guid ApplicationId, string Reason) : ApplicationCommand(ApplicationId);

/// <summary>Sends an application back for review after supplying what was asked for.</summary>
[RequiresPermission(CustomerPermissions.Contribute)]
public sealed record ResubmitApplicationCommand(Guid ApplicationId, string? Note) : ApplicationCommand(ApplicationId);

[RequiresPermission(CustomerPermissions.Contribute)]
public sealed record WithdrawApplicationCommand(Guid ApplicationId) : ApplicationCommand(ApplicationId);

public abstract record ApplicationCommand(Guid ApplicationId) : ICommand<CustomerApplicationDto>, IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => ApplicationId.ToString();
}

internal sealed class SubmitApplicationHandler(
    CustomerAccess access,
    ICustomerApplicationRepository applications,
    ICustomerDocumentRepository documents,
    ICustomerManagementUnitOfWork unitOfWork,
    CustomerAuditWriter audit,
    ApplicationPresenter presenter,
    TimeProvider time) : IRequestHandler<SubmitApplicationCommand, CustomerApplicationDto>
{
    public async Task<CustomerApplicationDto> Handle(SubmitApplicationCommand command, CancellationToken cancellationToken)
    {
        var scope = await access.GetScopeAsync(cancellationToken);
        var customerId = command.CustomerId ?? scope.CustomerId ?? throw new ValidationException([new("customerId", "Name the customer who is applying.")]);
        var customer = await access.RequireServedAsync(customerId, cancellationToken);
        var branch = command.BranchCode.ToUpperInvariant();
        var online = scope.CustomerId == customerId;
        if (!online && !scope.CanAccessBranch(branch))
        {
            throw new ForbiddenAccessException("You can only submit applications at branches you are assigned to.");
        }

        if (customer.Status != CustomerStatus.Prospect)
        {
            throw new DomainException(CustomerErrors.ApplicationNotNeeded, "Only people who are not yet customers can apply.");
        }

        if (await applications.HasOpenAsync(customerId, cancellationToken))
        {
            throw new ConflictException(CustomerErrors.HasOpenApplication, "There is already an open application for this customer.");
        }

        var now = time.GetUtcNow();
        var usable = (await documents.ListAsync(customerId, cancellationToken))
            .Where(d => d.EffectiveStatus(DateOnly.FromDateTime(now.UtcDateTime)) is DocumentStatus.Pending or DocumentStatus.Verified)
            .Select(d => d.Category)
            .ToHashSet();
        if (Enum.GetValues<DocumentCategory>().Any(c => !usable.Contains(c)))
        {
            throw new DomainException(CustomerErrors.DocumentsMissing, "Upload an identity document and an address document first.");
        }

        var application = CustomerApplication.Submit(
            customerId, branch, online ? ApplicationChannel.Online : ApplicationChannel.Branch, audit.Actor, now);
        applications.Add(application);
        customer.AssignHomeBranch(branch);
        audit.Record(CustomerAuditAction.ApplicationSubmitted, customerId, application.Id, $"{application.Channel}, branch {branch}");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await presenter.PresentAsync(application, cancellationToken);
    }
}

internal sealed class ApplicationWorkflowHandler(
    CustomerAccess access,
    ICustomerRepository customers,
    ICustomerApplicationRepository applications,
    ICustomerManagementUnitOfWork unitOfWork,
    CustomerAuditWriter audit,
    ICustomerNotificationStore notifications,
    ApplicationPresenter presenter,
    TimeProvider time)
    : IRequestHandler<StartApplicationReviewCommand, CustomerApplicationDto>,
      IRequestHandler<RequestApplicationInformationCommand, CustomerApplicationDto>,
      IRequestHandler<ApproveApplicationCommand, CustomerApplicationDto>,
      IRequestHandler<RejectApplicationCommand, CustomerApplicationDto>,
      IRequestHandler<ResubmitApplicationCommand, CustomerApplicationDto>,
      IRequestHandler<WithdrawApplicationCommand, CustomerApplicationDto>
{
    public Task<CustomerApplicationDto> Handle(StartApplicationReviewCommand c, CancellationToken cancellationToken) =>
        ReviewAsync(c, CustomerAuditAction.ApplicationReviewStarted, (a, now) => a.StartReview(audit.Actor, now), cancellationToken);

    public Task<CustomerApplicationDto> Handle(RequestApplicationInformationCommand c, CancellationToken cancellationToken) =>
        ReviewAsync(c, CustomerAuditAction.ApplicationInformationRequested, (a, now) => a.RequestInformation(c.Note, audit.Actor, now), cancellationToken);

    public Task<CustomerApplicationDto> Handle(RejectApplicationCommand c, CancellationToken cancellationToken) =>
        ReviewAsync(c, CustomerAuditAction.ApplicationRejected, (a, now) => a.Reject(c.Reason, audit.Actor, now), cancellationToken);

    public async Task<CustomerApplicationDto> Handle(ApproveApplicationCommand c, CancellationToken cancellationToken)
    {
        var application = await LoadAsync(c.ApplicationId, staffOnly: true, cancellationToken);
        var customer = await customers.GetByIdAsync(application.CustomerId, cancellationToken) ?? throw new NotFoundException("Customer", application.CustomerId);
        var now = time.GetUtcNow();
        application.Approve(audit.Actor, customer.EffectiveKycStatus(DateOnly.FromDateTime(now.UtcDateTime)), now);
        var before = customer.Status;
        customer.Activate(now);
        if (before != customer.Status)
        {
            audit.Record(CustomerAuditAction.StatusChanged, customer.Id, application.Id, $"{before} -> {customer.Status}: application approved");
        }

        return await SaveAsync(application, CustomerAuditAction.ApplicationApproved, cancellationToken);
    }

    public Task<CustomerApplicationDto> Handle(ResubmitApplicationCommand c, CancellationToken cancellationToken) =>
        ContributeAsync(c, CustomerAuditAction.ApplicationResubmitted, (a, now) => a.Resubmit(c.Note?.Trim(), audit.Actor, now), cancellationToken);

    public Task<CustomerApplicationDto> Handle(WithdrawApplicationCommand c, CancellationToken cancellationToken) =>
        ContributeAsync(c, CustomerAuditAction.ApplicationWithdrawn, (a, now) => a.Withdraw(audit.Actor, now), cancellationToken);

    private Task<CustomerApplicationDto> ReviewAsync(
        ApplicationCommand command, CustomerAuditAction action, Action<CustomerApplication, DateTimeOffset> change, CancellationToken cancellationToken) =>
        ChangeAsync(command, action, change, staffOnly: true, cancellationToken);

    private Task<CustomerApplicationDto> ContributeAsync(
        ApplicationCommand command, CustomerAuditAction action, Action<CustomerApplication, DateTimeOffset> change, CancellationToken cancellationToken) =>
        ChangeAsync(command, action, change, staffOnly: false, cancellationToken);

    private async Task<CustomerApplicationDto> ChangeAsync(
        ApplicationCommand command, CustomerAuditAction action, Action<CustomerApplication, DateTimeOffset> change, bool staffOnly, CancellationToken cancellationToken)
    {
        var application = await LoadAsync(command.ApplicationId, staffOnly, cancellationToken);
        change(application, time.GetUtcNow());
        return await SaveAsync(application, action, cancellationToken);
    }

    private async Task<CustomerApplication> LoadAsync(Guid applicationId, bool staffOnly, CancellationToken cancellationToken)
    {
        var scope = await access.GetScopeAsync(cancellationToken);
        var application = await applications.GetByIdAsync(applicationId, cancellationToken);
        if (application is null || !scope.MaySee(application))
        {
            throw new NotFoundException("Application", applicationId);
        }

        return staffOnly && scope.CustomerId == application.CustomerId
            ? throw new ForbiddenAccessException("You cannot make decisions about your own application.")
            : application;
    }

    private async Task<CustomerApplicationDto> SaveAsync(CustomerApplication application, CustomerAuditAction action, CancellationToken cancellationToken)
    {
        audit.Record(action, application.CustomerId, application.Id);
        NotificationKind? kind = action switch
        {
            CustomerAuditAction.ApplicationApproved => NotificationKind.ApplicationApproved,
            CustomerAuditAction.ApplicationRejected => NotificationKind.ApplicationDeclined,
            CustomerAuditAction.ApplicationInformationRequested => NotificationKind.InformationRequested,
            _ => null,
        };
        if (kind is { } decision)
        {
            notifications.Add(new CustomerNotification(Guid.CreateVersion7(), application.CustomerId, decision, application.Id, null, time.GetUtcNow()));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await presenter.PresentAsync(application, cancellationToken);
    }
}

internal sealed class ApplicationQueriesHandler(
    CustomerAccess access, ICustomerApplicationRepository applications, ICustomerQueries queries, ApplicationPresenter presenter)
    : IRequestHandler<ListApplicationsQuery, PagedResult<CustomerApplicationDto>>, IRequestHandler<GetApplicationQuery, CustomerApplicationDto>
{
    public async Task<PagedResult<CustomerApplicationDto>> Handle(ListApplicationsQuery q, CancellationToken cancellationToken)
    {
        var scope = await access.GetScopeAsync(cancellationToken);
        var page = await queries.ListApplicationsAsync(
            new ApplicationListCriteria(scope.IsGlobal, scope.CustomerId, [.. scope.BranchCodes], q.Status, q.CustomerId, q.Page, q.PageSize), cancellationToken);
        return new PagedResult<CustomerApplicationDto>(await presenter.PresentAsync(page.Items, cancellationToken), page.Page, page.PageSize, page.TotalCount);
    }

    public async Task<CustomerApplicationDto> Handle(GetApplicationQuery query, CancellationToken cancellationToken)
    {
        var application = await applications.GetByIdAsync(query.ApplicationId, cancellationToken);
        return application is not null && (await access.GetScopeAsync(cancellationToken)).MaySee(application)
            ? await presenter.PresentAsync(application, cancellationToken)
            : throw new NotFoundException("Application", query.ApplicationId);
    }
}

/// <summary>Builds responses; employees' ids are left out for customers.</summary>
internal sealed class ApplicationPresenter(ICurrentUser currentUser, ICustomerQueries queries)
{
    public async Task<CustomerApplicationDto> PresentAsync(CustomerApplication application, CancellationToken cancellationToken)
    {
        var forStaff = (await currentUser.GetAccessScopeAsync(cancellationToken)).CustomerId is null;
        return (await PresentAsync([application], cancellationToken))[0] with
        {
            History =
            [
                .. application.History.OrderBy(h => h.OccurredAtUtc).ThenBy(h => h.Id)
                    .Select(h => new ApplicationEventDto(h.FromStatus?.ToString(), h.ToStatus.ToString(), h.Note, forStaff ? h.Actor : null, h.OccurredAtUtc)),
            ],
        };
    }

    public async Task<IReadOnlyList<CustomerApplicationDto>> PresentAsync(IReadOnlyList<CustomerApplication> applications, CancellationToken cancellationToken)
    {
        var forStaff = (await currentUser.GetAccessScopeAsync(cancellationToken)).CustomerId is null;
        var names = await queries.GetNamesAsync([.. applications.Select(a => a.CustomerId).Distinct()], cancellationToken);
        return
        [
            .. applications.Select(a => new CustomerApplicationDto(
                a.Id, a.CustomerId, names[a.CustomerId].CustomerNumber, names[a.CustomerId].FullName, a.BranchCode, a.Channel.ToString(), a.Status.ToString(), a.Note,
                forStaff ? a.SubmittedBy : null, a.SubmittedAtUtc, forStaff ? a.ReviewedBy : null, a.DecidedAtUtc)),
        ];
    }
}

internal static class ApplicationScope
{
    public static bool MaySee(this UserAccessScope scope, CustomerApplication application) =>
        scope.CustomerId == application.CustomerId || scope.CanAccessBranch(application.BranchCode);
}

internal sealed class SubmitApplicationValidator : AbstractValidator<SubmitApplicationCommand>
{
    public SubmitApplicationValidator() => RuleFor(c => c.BranchCode).BranchCode();
}

internal sealed class RequestApplicationInformationValidator : AbstractValidator<RequestApplicationInformationCommand>
{
    public RequestApplicationInformationValidator() => RuleFor(c => c.Note).NotEmpty().MaximumLength(CustomerApplication.MaxNoteLength);
}

internal sealed class RejectApplicationValidator : AbstractValidator<RejectApplicationCommand>
{
    public RejectApplicationValidator() => RuleFor(c => c.Reason).NotEmpty().MaximumLength(CustomerApplication.MaxNoteLength);
}

internal sealed class ResubmitApplicationValidator : AbstractValidator<ResubmitApplicationCommand>
{
    public ResubmitApplicationValidator() => RuleFor(c => c.Note).MaximumLength(CustomerApplication.MaxNoteLength);
}

internal sealed class ListApplicationsValidator : AbstractValidator<ListApplicationsQuery>
{
    public ListApplicationsValidator()
    {
        RuleFor(q => q.Status).IsInEnum();
        RuleFor(q => q.Page).InclusiveBetween(1, 100_000);
        RuleFor(q => q.PageSize).InclusiveBetween(1, Paging.MaxPageSize);
    }
}
