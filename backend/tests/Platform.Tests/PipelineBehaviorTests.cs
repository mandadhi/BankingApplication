using Banking.BuildingBlocks.Application.Behaviors;
using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Security;
using FluentValidation;
using MediatR;
using NSubstitute;
using Shouldly;

namespace Platform.Tests;

public sealed class PipelineBehaviorTests
{
    [RequiresPermission("things.create")]
    public sealed record ProtectedCommand(string Name) : ICommand<string>;

    public sealed record UndeclaredQuery : IQuery<string>;

    private sealed class ProtectedCommandValidator : AbstractValidator<ProtectedCommand>
    {
        public ProtectedCommandValidator() => RuleFor(c => c.Name).NotEmpty();
    }

    private static RequestHandlerDelegate<string> Next(Action? onCall = null) => _ =>
    {
        onCall?.Invoke();
        return Task.FromResult("handled");
    };

    private static ICurrentUser User(bool authenticated, params string[] permissions)
    {
        var user = Substitute.For<ICurrentUser>();
        user.IsAuthenticated.Returns(authenticated);
        user.HasPermission(Arg.Any<string>()).Returns(ci => permissions.Contains(ci.Arg<string>()));
        return user;
    }

    [Fact]
    public async Task Authorization_RequestWithoutDeclaredPermission_FailsClosed()
    {
        var behavior = new AuthorizationBehavior<UndeclaredQuery, string>(User(true, "anything"));

        await Should.ThrowAsync<InvalidOperationException>(() => behavior.Handle(new UndeclaredQuery(), Next(), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Authorization_Anonymous_IsForbidden()
    {
        var called = false;
        var behavior = new AuthorizationBehavior<ProtectedCommand, string>(User(false));

        await Should.ThrowAsync<ForbiddenAccessException>(() => behavior.Handle(new ProtectedCommand("x"), Next(() => called = true), TestContext.Current.CancellationToken));
        called.ShouldBeFalse();
    }

    [Fact]
    public async Task Authorization_MissingPermission_IsForbidden()
    {
        var behavior = new AuthorizationBehavior<ProtectedCommand, string>(User(true, "things.read"));

        await Should.ThrowAsync<ForbiddenAccessException>(() => behavior.Handle(new ProtectedCommand("x"), Next(), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Authorization_WithPermission_CallsHandler()
    {
        var behavior = new AuthorizationBehavior<ProtectedCommand, string>(User(true, "things.create"));

        (await behavior.Handle(new ProtectedCommand("x"), Next(), TestContext.Current.CancellationToken)).ShouldBe("handled");
    }

    [Fact]
    public async Task Validation_InvalidRequest_ThrowsBeforeHandler()
    {
        var called = false;
        var behavior = new ValidationBehavior<ProtectedCommand, string>([new ProtectedCommandValidator()]);

        var ex = await Should.ThrowAsync<ValidationException>(() => behavior.Handle(new ProtectedCommand(""), Next(() => called = true), TestContext.Current.CancellationToken));

        ex.Errors.ShouldContain(e => e.PropertyName == nameof(ProtectedCommand.Name));
        called.ShouldBeFalse();
    }

    [Fact]
    public async Task Validation_NoValidators_CallsHandler()
    {
        var behavior = new ValidationBehavior<ProtectedCommand, string>([]);

        (await behavior.Handle(new ProtectedCommand(""), Next(), TestContext.Current.CancellationToken)).ShouldBe("handled");
    }
}
