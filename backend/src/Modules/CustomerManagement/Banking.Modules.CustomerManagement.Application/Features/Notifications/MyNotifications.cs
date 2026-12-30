using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Security;
using Banking.Modules.CustomerManagement.Application.Abstractions;
using Banking.Modules.CustomerManagement.Application.Authorization;
using Banking.Modules.CustomerManagement.Application.DTOs;
using Banking.Modules.CustomerManagement.Application.Features.Customers;
using FluentValidation;
using MediatR;

namespace Banking.Modules.CustomerManagement.Application.Features.Notifications;

/// <summary>The signed-in customer's latest notifications, newest first.</summary>
[RequiresPermission(CustomerPermissions.Self)]
public sealed record GetMyNotificationsQuery : IQuery<CustomerNotificationsDto>;

/// <summary>Marks the notifications the customer has seen. Ids that are not theirs are ignored.</summary>
[RequiresPermission(CustomerPermissions.Self)]
public sealed record MarkNotificationsReadCommand(IReadOnlyCollection<Guid> Ids) : ICommand;

internal sealed class MyNotificationsHandler(ICurrentUser currentUser, ICustomerNotificationStore store, TimeProvider time)
    : IRequestHandler<GetMyNotificationsQuery, CustomerNotificationsDto>, IRequestHandler<MarkNotificationsReadCommand>
{
    public const int MaxItems = 30;

    public async Task<CustomerNotificationsDto> Handle(GetMyNotificationsQuery query, CancellationToken cancellationToken) =>
        await store.ListLatestAsync(await OwnCustomer.ResolveAsync(currentUser, cancellationToken), MaxItems, cancellationToken);

    public async Task Handle(MarkNotificationsReadCommand command, CancellationToken cancellationToken) =>
        await store.MarkReadAsync(await OwnCustomer.ResolveAsync(currentUser, cancellationToken), command.Ids, time.GetUtcNow(), cancellationToken);
}

internal sealed class MarkNotificationsReadValidator : AbstractValidator<MarkNotificationsReadCommand>
{
    public MarkNotificationsReadValidator() => RuleFor(c => c.Ids).Must(ids => ids is { Count: > 0 and <= MyNotificationsHandler.MaxItems })
        .WithMessage($"Name between 1 and {MyNotificationsHandler.MaxItems} notifications.");
}
