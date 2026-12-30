using MediatR;

namespace Banking.BuildingBlocks.Application.Messaging;

/// <summary>A use case that changes state. Exactly one handler; audited by the pipeline.</summary>
public interface ICommand<out TResponse> : IRequest<TResponse>, IBaseCommand;

/// <summary>A state-changing use case with no result payload.</summary>
public interface ICommand : IRequest, IBaseCommand;

/// <summary>Non-generic marker used by pipeline behaviours to recognise commands.</summary>
public interface IBaseCommand;

/// <summary>A read-only use case. Must not change state and is never wrapped in a write transaction.</summary>
public interface IQuery<out TResponse> : IRequest<TResponse>;
