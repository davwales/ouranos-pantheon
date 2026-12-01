using Ardalis.GuardClauses;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;

/// <summary>
/// Marks where a reply ran out of tool rounds while the model still wanted to call tools.
/// </summary>
public sealed class ToolLimitMessagePart : MessagePart
{
    private ToolLimitMessagePart(Id<MessagePart> id)
        : base(id) { }

    public int Rounds { get; private set; }

    public static ToolLimitMessagePart Create(Id<MessagePart> id, int rounds)
    {
        Guard.Against.NegativeOrZero(rounds);

        return new ToolLimitMessagePart(id) { Rounds = rounds };
    }
}
