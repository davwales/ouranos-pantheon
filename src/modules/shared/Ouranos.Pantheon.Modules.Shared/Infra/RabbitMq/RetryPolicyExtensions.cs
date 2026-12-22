using Ardalis.GuardClauses;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common.Filtering;
using Wolverine;
using Wolverine.ErrorHandling;

namespace Ouranos.Pantheon.Modules.Shared.Infra.RabbitMq;

internal static class RetryPolicyExtensions
{
    private static readonly TimeSpan RetryInterval = TimeSpan.FromMilliseconds(250);

    /// <summary>
    /// Retries failed handlers, except for errors that a second attempt cannot fix. Wolverine applies
    /// the policy to requests sent through <c>IMessageBus.InvokeAsync</c> as well as to queued
    /// messages, so without the exception every 404 would run its handler <paramref name="retryCount"/>
    /// more times before the user sees it.
    /// </summary>
    public static void AddRetryPolicy(this WolverineOptions options, int retryCount)
    {
        options
            .Policies.OnException<Exception>(ex => !IsPermanent(ex))
            .RetryWithCooldown([.. Enumerable.Repeat(RetryInterval, retryCount)]);

        options.Policies.OnException<Exception>(IsPermanent).MoveToErrorQueue();
    }

    private static bool IsPermanent(Exception exception)
    {
        return exception
            is NotFoundException
                or ConflictException
                or BadRequestException
                or InvalidFilterException
                or ArgumentException
                or InvalidOperationException
                or FormatException;
    }
}
