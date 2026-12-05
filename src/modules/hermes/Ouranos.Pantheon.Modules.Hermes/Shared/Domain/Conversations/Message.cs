using Ardalis.GuardClauses;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;

public sealed class Message : BaseEntity<Id<Message>>
{
    private Message(Id<Message> id)
        : base(id)
    {
        Content = string.Empty;
    }

    public Id<Conversation> ConversationId { get; private set; }

    public string Content { get; private set; }

    public Role Role { get; private set; }

    /// <summary>
    /// The message's place among all of its conversation's messages, in the order they were
    /// written, so a message always sorts after its parent.
    /// </summary>
    public int SortOrder { get; private set; }

    /// <summary>
    /// The message this one follows. Messages that share a parent are alternative branches of
    /// the conversation; a first message has none.
    /// </summary>
    public Id<Message>? ParentId { get; private set; }

    public List<MessagePart> Parts { get; private set; } = [];

    public static Message Create(
        Id<Message> id,
        Id<Conversation> conversationId,
        string content,
        Role role,
        int sortOrder,
        IEnumerable<MessagePart>? parts = null,
        Id<Message>? parentId = null
    )
    {
        Guard.Against.Null(conversationId);

        var message = new Message(id) { ConversationId = conversationId, Role = role };
        message.Set(content, sortOrder, parts, parentId);
        return message;
    }

    public void Update(
        string content,
        int sortOrder,
        IEnumerable<MessagePart>? parts,
        Id<Message>? parentId
    )
    {
        Set(content, sortOrder, parts, parentId);
        Update();
    }

    private void Set(
        string content,
        int sortOrder,
        IEnumerable<MessagePart>? parts,
        Id<Message>? parentId
    )
    {
        Guard.Against.Null(content);
        Guard.Against.InvalidInput(parentId, nameof(parentId), p => p != Id);

        List<MessagePart> ordered = [.. parts ?? []];
        if (ordered.Count == 0)
        {
            Guard.Against.NullOrWhiteSpace(content);
        }

        for (var i = 0; i < ordered.Count; i++)
        {
            ordered[i].Order(i);
        }

        Content = content;
        SortOrder = sortOrder;
        ParentId = parentId;
        Parts = ordered;
    }
}
