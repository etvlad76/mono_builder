namespace Engine.Core.Dialogue;

/// <summary>A named speaker. The portrait is a skin id, cropped from the standard skin template.</summary>
public sealed record DialogueSpeaker(string Name, string SkinId);

/// <summary>What an effect does when its node is entered.</summary>
public enum DialogueEffectKind
{
    SetFlag,
    ClearFlag,
    GiveItem,
    TakeItem,
}

/// <summary>One state change a dialogue node performs. Keys are flag/item names, never game logic.</summary>
public sealed record DialogueEffect(DialogueEffectKind Kind, string Key, int Amount = 1)
{
    public void Apply(Ui.GameVars vars)
    {
        ArgumentNullException.ThrowIfNull(vars);

        switch (Kind)
        {
            case DialogueEffectKind.SetFlag:
                vars.SetFlag(Key, true);
                break;

            case DialogueEffectKind.ClearFlag:
                vars.SetFlag(Key, false);
                break;

            case DialogueEffectKind.GiveItem:
                vars.GiveItem(Key, Amount);
                break;

            case DialogueEffectKind.TakeItem:
                vars.TakeItem(Key, Amount);
                break;
        }
    }
}

/// <summary>
/// One answer the player can give. <see cref="NeedsFlag"/> and <see cref="NeedsItem"/> gate it:
/// a gated choice is simply not listed, so an author can hide options without scripting.
/// </summary>
public sealed record DialogueChoice(string Text, string? Next = null, string? NeedsFlag = null, string? NeedsItem = null)
{
    public bool IsAvailable(Ui.GameVars vars)
    {
        ArgumentNullException.ThrowIfNull(vars);

        if (!string.IsNullOrEmpty(NeedsFlag) && !vars.GetFlag(NeedsFlag!))
        {
            return false;
        }

        if (!string.IsNullOrEmpty(NeedsItem) && vars.GetItemCount(NeedsItem!) <= 0)
        {
            return false;
        }

        return true;
    }
}

/// <summary>
/// One beat of a conversation: who speaks, what they say, where it goes next.
/// <para>
/// <see cref="Next"/> empty means the conversation ends here. A node with choices is answered by
/// picking one of them; the choice's own <see cref="DialogueChoice.Next"/> decides where that goes.
/// </para>
/// </summary>
public sealed class DialogueNode
{
    public DialogueNode(
        string id,
        string speaker,
        string? portrait,
        string text,
        int speed,
        string? next,
        IReadOnlyList<DialogueChoice> choices,
        IReadOnlyList<DialogueEffect> effects)
    {
        Id = id;
        Speaker = speaker ?? string.Empty;
        Portrait = portrait;
        Text = text ?? string.Empty;
        Speed = speed;
        Next = next;
        Choices = choices ?? Array.Empty<DialogueChoice>();
        Effects = effects ?? Array.Empty<DialogueEffect>();
    }

    public string Id { get; }

    /// <summary>Key into <see cref="DialogueScript.Speakers"/>. Empty for narration.</summary>
    public string Speaker { get; }

    /// <summary>Skin id overriding the speaker's, when one line needs a different face.</summary>
    public string? Portrait { get; }

    public string Text { get; }

    /// <summary>Characters per second for this line. 0 inherits the script default.</summary>
    public int Speed { get; }

    public string? Next { get; }

    public IReadOnlyList<DialogueChoice> Choices { get; }

    public IReadOnlyList<DialogueEffect> Effects { get; }
}

/// <summary>
/// A whole conversation as authored in <c>dialogues/&lt;id&gt;.json</c>: a speaker table, nodes
/// addressed by id, and the id to start at.
/// </summary>
public sealed class DialogueScript
{
    public const int DefaultSpeed = 40;

    private static readonly IReadOnlyDictionary<string, DialogueSpeaker> NoSpeakers =
        new Dictionary<string, DialogueSpeaker>(StringComparer.OrdinalIgnoreCase);

    private static readonly IReadOnlyDictionary<string, DialogueNode> NoNodes =
        new Dictionary<string, DialogueNode>(StringComparer.Ordinal);

    public DialogueScript(
        string id,
        string start,
        int speed = DefaultSpeed,
        IReadOnlyDictionary<string, DialogueSpeaker>? speakers = null,
        IReadOnlyDictionary<string, DialogueNode>? nodes = null)
    {
        Id = id ?? string.Empty;
        Start = start ?? string.Empty;
        Speed = speed <= 0 ? DefaultSpeed : speed;
        Speakers = speakers ?? NoSpeakers;
        Nodes = nodes ?? NoNodes;
    }

    public string Id { get; }

    /// <summary>Node the conversation opens on.</summary>
    public string Start { get; }

    /// <summary>Default typewriter speed in characters per second.</summary>
    public int Speed { get; }

    public IReadOnlyDictionary<string, DialogueSpeaker> Speakers { get; }

    public IReadOnlyDictionary<string, DialogueNode> Nodes { get; }

    /// <summary>Node by id, or null when the id names nothing.</summary>
    public DialogueNode? Node(string? nodeId) =>
        !string.IsNullOrEmpty(nodeId) && Nodes.TryGetValue(nodeId!, out var node) ? node : null;

    public DialogueSpeaker? Speaker(string? key) =>
        !string.IsNullOrEmpty(key) && Speakers.TryGetValue(key!, out var speaker) ? speaker : null;
}
