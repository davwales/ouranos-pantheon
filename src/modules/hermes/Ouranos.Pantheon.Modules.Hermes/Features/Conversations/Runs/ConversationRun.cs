using System.Runtime.CompilerServices;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Assistants;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Conversations.Runs;

/// <summary>
/// One turn of a saved conversation, running apart from the request that started it. It keeps
/// every event of the turn, so any number of readers can follow it from the start.
/// </summary>
public sealed class ConversationRun
{
    private readonly Lock _lock = new();
    private readonly List<AssistantEvent> _events = [];
    private readonly CancellationTokenSource _stop = new();
    private TaskCompletionSource _changed = NewSignal();
    private bool _isCompleted;

    /// <summary>
    /// Cancelled when the user stops the turn.
    /// </summary>
    public CancellationToken Stopping => _stop.Token;

    public void Stop()
    {
        _stop.Cancel();
    }

    public void Append(AssistantEvent assistantEvent)
    {
        Change(() => _events.Add(assistantEvent));
    }

    public void Complete()
    {
        Change(() => _isCompleted = true);
    }

    /// <summary>
    /// The turn's events from its first, then each new one until the turn ends.
    /// </summary>
    public async IAsyncEnumerable<AssistantEvent> ReadAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken = default
    )
    {
        var read = 0;
        while (true)
        {
            List<AssistantEvent> unread;
            Task changed;
            bool isCompleted;
            lock (_lock)
            {
                unread = _events[read..];
                changed = _changed.Task;
                isCompleted = _isCompleted;
            }

            foreach (var assistantEvent in unread)
            {
                yield return assistantEvent;
            }

            read += unread.Count;
            if (isCompleted)
            {
                yield break;
            }

            await changed.WaitAsync(cancellationToken);
        }
    }

    private void Change(Action change)
    {
        TaskCompletionSource changed;
        lock (_lock)
        {
            change();
            changed = _changed;
            _changed = NewSignal();
        }

        changed.SetResult();
    }

    private static TaskCompletionSource NewSignal()
    {
        return new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
