using Ardalis.GuardClauses;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Folders;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Loras;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Models;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Personas;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.ToolSets;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Traits;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning.Dtos;

namespace Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;

public sealed class Conversation : BaseEntity<Id<Conversation>>
{
    private const string DefaultName = "New Conversation";

    private Conversation(Id<Conversation> id)
        : base(id)
    {
        Name = string.Empty;
    }

    public string Name { get; private set; }

    public Id<Persona> PersonaId { get; private set; }

    public Id<ModelConfig> ModelConfigId { get; private set; }

    private Persona? _persona;

    public Persona Persona =>
        _persona ?? throw new NavigationPropertyNotLoadedException<Conversation>();

    private ModelConfig? _modelConfig;

    public ModelConfig ModelConfig =>
        _modelConfig ?? throw new NavigationPropertyNotLoadedException<Conversation>();

    /// <summary>
    /// Every message of the conversation, on any branch.
    /// </summary>
    public List<Message> Messages { get; private set; } = [];

    /// <summary>
    /// The message whose branch the conversation shows. It has no foreign key: messages already
    /// reference their conversation, and the two would depend on each other.
    /// </summary>
    public Id<Message>? ActiveMessageId { get; private set; }

    public bool IsPublic { get; private set; }

    public ReasoningEffort? ReasoningEffort { get; private set; }

    public int? InputTokenCount { get; private set; }

    public int? OutputTokenCount { get; private set; }

    public int? TotalTokenCount { get; private set; }

    public List<Trait> Traits { get; private set; } = [];

    public List<Lora> Loras { get; private set; } = [];

    public Id<ToolSet>? ToolSetId { get; private set; }

    public Id<Folder>? FolderId { get; private set; }

    private Folder? _folder;

    public Folder Folder =>
        _folder ?? throw new NavigationPropertyNotLoadedException<Conversation>();

    public static Conversation Create(
        Id<Conversation> id,
        Id<Persona> personaId,
        Id<ModelConfig> modelConfigId,
        IEnumerable<Message> messages,
        IEnumerable<Trait> traits,
        string? name = null,
        bool isPublic = true,
        Persona? persona = null,
        ModelConfig? modelConfig = null,
        Id<Folder>? folderId = null,
        Folder? folder = null,
        ReasoningEffort? reasoningEffort = null,
        IEnumerable<Lora>? loras = null,
        Id<ToolSet>? toolSetId = null,
        Id<Message>? activeMessageId = null
    )
    {
        Guard.Against.Null(personaId);
        Guard.Against.Null(modelConfigId);

        if (persona is not null)
        {
            Guard.Against.InvalidInput(persona, nameof(persona), p => p.Id == personaId);
        }

        if (modelConfig is not null)
        {
            Guard.Against.InvalidInput(modelConfig, nameof(modelConfig), c =>
                c.Id == modelConfigId
            );
        }

        if (folder is not null)
        {
            Guard.Against.InvalidInput(folder, nameof(folder), f => f.Id == folderId);
        }

        List<Message> messageList = [.. messages];

        var conversation = new Conversation(id)
        {
            Name = string.IsNullOrWhiteSpace(name) ? FallbackName(messageList) : name.Trim(),
            PersonaId = personaId,
            ModelConfigId = modelConfigId,
            Messages = messageList,
            Traits = [.. traits],
            IsPublic = isPublic,
            _persona = persona,
            _modelConfig = modelConfig,
            FolderId = folderId,
            _folder = folder,
            ReasoningEffort = reasoningEffort,
            Loras = [.. loras ?? []],
            ToolSetId = toolSetId,
        };

        if (activeMessageId is { } activeId)
        {
            conversation.ActiveMessageId = conversation.Existing(activeId);
        }

        return conversation;
    }

    public void Update(
        string? name,
        Id<Persona> personaId,
        Id<ModelConfig> modelConfigId,
        IEnumerable<Trait> traits,
        bool isPublic,
        Id<Folder>? folderId,
        ReasoningEffort? reasoningEffort = null,
        IEnumerable<Lora>? loras = null,
        Id<ToolSet>? toolSetId = null,
        Id<Message>? activeMessageId = null
    )
    {
        Guard.Against.Null(personaId);
        Guard.Against.Null(modelConfigId);

        if (name is not null)
        {
            Name = string.IsNullOrWhiteSpace(name) ? DefaultName : name.Trim();
        }

        PersonaId = personaId;
        ModelConfigId = modelConfigId;
        if (activeMessageId is { } activeId)
        {
            ActiveMessageId = Existing(activeId);
        }

        Traits = [.. traits];
        IsPublic = isPublic;
        FolderId = folderId;
        ReasoningEffort = reasoningEffort;
        Loras = [.. loras ?? []];
        ToolSetId = toolSetId;
        Update();
    }

    /// <summary>
    /// Adds a message and shows the branch it is on.
    /// </summary>
    public void AddMessage(Message message)
    {
        Guard.Against.Null(message);

        Messages.Add(message);
        ActiveMessageId = message.Id;
        Update();
    }

    public void UpdateMessage(
        Id<Message> messageId,
        string content,
        IEnumerable<MessagePart>? parts
    )
    {
        Find(messageId).Update(content, parts);
        Update();
    }

    /// <summary>
    /// Deletes a message and what follows it on any branch. A summary alone is lifted out, which
    /// brings back the messages it stood for.
    /// </summary>
    /// <param name="lastMessageId">
    /// The newest message the caller expects to be deleted. When it is another one, the
    /// conversation has changed since the caller loaded it, and nothing is deleted.
    /// </param>
    public void DeleteMessage(Id<Message> messageId, Id<Message> lastMessageId)
    {
        var message = Find(messageId);
        List<Message> ordered = [.. Messages.OrderBy(m => m.SortOrder)];
        List<Message> deleted = [message];
        if (message.Role != Role.Summary)
        {
            deleted.AddRange(FollowersOf(message, ordered));
        }

        if (deleted[^1].Id != lastMessageId)
        {
            throw new ConflictException(
                "The conversation has changed since it was loaded, so nothing was deleted."
            );
        }

        List<Message> kept = [.. ordered.Except(deleted)];
        for (var i = 0; i < kept.Count; i++)
        {
            var parentId = kept[i].ParentId == messageId ? message.ParentId : kept[i].ParentId;
            kept[i].Place(i, parentId);
        }

        Messages = kept;
        if (deleted.Any(m => m.Id == ActiveMessageId))
        {
            ActiveMessageId = message.ParentId;
        }

        Update();
    }

    public void ShowBranchOf(Id<Message> messageId)
    {
        ActiveMessageId = Existing(messageId);
        Update();
    }

    /// <summary>
    /// The shown branch, from the conversation's first message to its active one. A conversation
    /// saved before branches existed has no active message and shows up to its last.
    /// </summary>
    public List<Message> ActiveBranch()
    {
        var byId = Messages.ToDictionary(m => m.Id);
        var message = ActiveMessageId is { } activeId
            ? byId.GetValueOrDefault(activeId)
            : Messages.MaxBy(m => m.SortOrder);

        List<Message> branch = [];
        while (message is not null)
        {
            branch.Add(message);
            message = message.ParentId is { } parentId ? byId.GetValueOrDefault(parentId) : null;
        }

        branch.Reverse();
        return branch;
    }

    /// <param name="ordered">The conversation's messages, each after its parent.</param>
    private static IEnumerable<Message> FollowersOf(Message message, List<Message> ordered)
    {
        HashSet<Id<Message>> branch = [message.Id];
        foreach (var other in ordered)
        {
            if (other.ParentId is { } parentId && branch.Contains(parentId))
            {
                branch.Add(other.Id);
                yield return other;
            }
        }
    }

    private Message Find(Id<Message> messageId)
    {
        var message = Messages.Find(m => m.Id == messageId);
        return Guard.Against.NotFound(messageId, message);
    }

    private Id<Message> Existing(Id<Message> messageId)
    {
        return Guard.Against.InvalidInput(messageId, nameof(messageId), id =>
            Messages.Any(m => m.Id == id)
        );
    }

    /// <summary>
    /// Sets a generated name unless the conversation was renamed while it was being generated.
    /// </summary>
    /// <param name="replacedName">The name the conversation had when generation started.</param>
    public bool ApplyGeneratedName(string name, string replacedName)
    {
        if (Name != replacedName || string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        Name = name.Trim();
        Update();
        return true;
    }

    /// <summary>
    /// A conversation saved without a name is named after what the user first said, so it is
    /// recognisable before, or without, a generated name.
    /// </summary>
    private static string FallbackName(List<Message> messages)
    {
        var opening = messages
            .Where(m => m.Role == Role.User)
            .OrderBy(m => m.SortOrder)
            .Select(m => ConversationName.FromText(m.Content))
            .FirstOrDefault(n => n is not null);

        return opening ?? DefaultName;
    }

    public void RecordTokenUsage(int inputTokens, int outputTokens, int totalTokens)
    {
        InputTokenCount = inputTokens;
        OutputTokenCount = outputTokens;
        TotalTokenCount = totalTokens;
        Update();
    }
}
