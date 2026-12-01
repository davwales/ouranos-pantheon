using System.Collections.Concurrent;
using Ardalis.GuardClauses;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.GenerateCompletion.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Assistants;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Wolverine;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Conversations.Runs;

/// <summary>
/// The turns that are running right now, at most one per saved conversation. A run belongs to
/// its conversation rather than to a request, so closing the tab, a reload or a dropped
/// connection leaves it running, and any client can follow it. Runs live in this process's
/// memory: a gateway restart ends them.
/// </summary>
public sealed class ConversationRuns(
    ILogger<ConversationRuns> logger,
    IServiceScopeFactory scopeFactory
)
{
    public const string RunFailedMessage = "The assistant failed to generate a response.";

    private readonly ILogger<ConversationRuns> _logger = Guard.Against.Null(logger);
    private readonly IServiceScopeFactory _scopeFactory = Guard.Against.Null(scopeFactory);
    private readonly ConcurrentDictionary<Id<Conversation>, ConversationRun> _runs = new();

    public ConversationRun? Find(Id<Conversation> conversationId)
    {
        return _runs.GetValueOrDefault(conversationId);
    }

    /// <summary>
    /// Starts the turn in the background and returns its run.
    /// </summary>
    public ConversationRun Start(Id<Conversation> conversationId, GenerateCompletionInput input)
    {
        Guard.Against.Null(input);

        var run = new ConversationRun();
        if (!_runs.TryAdd(conversationId, run))
        {
            throw new ConflictException("This conversation is already generating a reply.");
        }

        _ = Task.Run(() => RunAsync(conversationId, run, input));
        return run;
    }

    private async Task RunAsync(
        Id<Conversation> conversationId,
        ConversationRun run,
        GenerateCompletionInput input
    )
    {
        try
        {
            // The request's services are gone once it ends, so the run resolves its own.
            await using var scope = _scopeFactory.CreateAsyncScope();
            var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
            var events = await bus.InvokeAsync<IAsyncEnumerable<AssistantEvent>>(
                input,
                run.Stopping
            );

            await foreach (var assistantEvent in events.WithCancellation(run.Stopping))
            {
                run.Append(assistantEvent);
            }
        }
        catch (OperationCanceledException) when (run.Stopping.IsCancellationRequested)
        {
            _logger.LogDebug("Run of conversation '{conversationId}' was stopped.", conversationId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Run of conversation '{conversationId}' failed.", conversationId);
            run.Append(new AssistantErrorEvent(RunFailedMessage));
        }
        finally
        {
            _runs.TryRemove(KeyValuePair.Create(conversationId, run));
            run.Complete();
        }
    }
}
