using Engine.Core.Ui;

namespace Engine.Core.Dialogue;

/// <summary>
/// Plays a <see cref="DialogueScript"/> against a <see cref="GameVars"/> store: typewriter reveal,
/// gated choices, and node transitions. No rendering, no input, no timers of its own - the owner
/// ticks it and forwards confirm/up/down, which is what lets a headless test drive a whole
/// conversation.
/// <para>
/// A node's effects fire the first time that node is entered during a run, so a loop back to the
/// same line does not hand out the same apple twice. Starting a new run (a new conversation)
/// applies them again.
/// </para>
/// </summary>
public sealed class DialogueRunner
{
    private readonly GameVars _vars;
    private readonly string _fallbackSkin;
    private readonly List<DialogueChoice> _available = new();
    private readonly HashSet<string> _appliedNodes = new(StringComparer.Ordinal);
    private double _revealed;

    public DialogueRunner(DialogueScript script, GameVars vars, string fallbackSkin = "")
    {
        Script = script ?? throw new ArgumentNullException(nameof(script));
        _vars = vars ?? throw new ArgumentNullException(nameof(vars));
        _fallbackSkin = fallbackSkin ?? string.Empty;
    }

    public DialogueScript Script { get; }

    /// <summary>Node being shown, or null before the run starts and after it finishes.</summary>
    public DialogueNode? Node { get; private set; }

    public bool Finished { get; private set; }

    /// <summary>Choices that pass their flag/item gates, in authored order.</summary>
    public IReadOnlyList<DialogueChoice> Choices => _available;

    public bool HasChoices => _available.Count > 0;

    public int Selected { get; private set; }

    /// <summary>Characters of <see cref="DialogueNode.Text"/> revealed so far.</summary>
    public int VisibleChars { get; private set; }

    public bool Revealed => Node is null || VisibleChars >= Node.Text.Length;

    /// <summary>Characters per second for the current line.</summary>
    public int Speed => Node is { Speed: > 0 } node ? node.Speed : Script.Speed;

    public string SpeakerName => Script.Speaker(Node?.Speaker)?.Name ?? string.Empty;

    /// <summary>
    /// Portrait skin: the node's override, else the speaker's, else the actor that opened the
    /// conversation. Empty means no portrait can be resolved and the box shows text only.
    /// </summary>
    public string PortraitSkin
    {
        get
        {
            if (!string.IsNullOrEmpty(Node?.Portrait))
            {
                return Node!.Portrait!;
            }

            var speaker = Script.Speaker(Node?.Speaker);
            return !string.IsNullOrEmpty(speaker?.SkinId) ? speaker!.SkinId : _fallbackSkin;
        }
    }

    /// <summary>Opens the conversation at <paramref name="nodeId"/> (default: the script's start).</summary>
    public bool Begin(string? nodeId = null)
    {
        _appliedNodes.Clear();
        Finished = false;

        var target = string.IsNullOrEmpty(nodeId) ? Script.Start : nodeId;
        if (Script.Node(target) is null)
        {
            Node = null;
            Finished = true;
            return false;
        }

        Enter(target!);
        return true;
    }

    /// <summary>Advances the typewriter. Called once per fixed step with the step's delta.</summary>
    public void Tick(double seconds)
    {
        if (Node is null || Revealed || seconds <= 0d)
        {
            return;
        }

        _revealed += seconds * Speed;

        var shown = (int)_revealed;
        VisibleChars = shown >= Node.Text.Length ? Node.Text.Length : shown;
    }

    /// <summary>
    /// Confirm: finish revealing the line first, then take the only path forward - the chosen
    /// answer, the node's <c>next</c>, or the end of the conversation.
    /// </summary>
    public void Advance()
    {
        if (Node is null)
        {
            Finished = true;
            return;
        }

        if (!Revealed)
        {
            VisibleChars = Node.Text.Length;
            _revealed = VisibleChars;
            return;
        }

        if (HasChoices)
        {
            Choose();
            return;
        }

        if (!string.IsNullOrEmpty(Node.Next))
        {
            Enter(Node.Next!);
            return;
        }

        Finished = true;
    }

    /// <summary>Commits the highlighted answer. Does nothing while the line is still revealing.</summary>
    public void Choose()
    {
        if (Node is null || !Revealed)
        {
            return;
        }

        if (_available.Count == 0)
        {
            Advance();
            return;
        }

        var choice = _available[Math.Clamp(Selected, 0, _available.Count - 1)];
        if (string.IsNullOrEmpty(choice.Next))
        {
            Finished = true;
            return;
        }

        Enter(choice.Next!);
    }

    /// <summary>Moves the highlight through the listed answers, wrapping at both ends.</summary>
    public void Move(int delta)
    {
        if (_available.Count == 0 || delta == 0)
        {
            return;
        }

        Selected = ((Selected + delta) % _available.Count + _available.Count) % _available.Count;
    }

    public void Select(int index)
    {
        if (_available.Count > 0)
        {
            Selected = Math.Clamp(index, 0, _available.Count - 1);
        }
    }

    private void Enter(string nodeId)
    {
        var node = Script.Node(nodeId);
        if (node is null)
        {
            Node = null;
            Finished = true;
            return;
        }

        Node = node;
        VisibleChars = 0;
        _revealed = 0d;
        Selected = 0;

        RefreshChoices();

        if (_appliedNodes.Add(node.Id))
        {
            foreach (var effect in node.Effects)
            {
                effect.Apply(_vars);
            }

            // Effects can gate the very choices this node offers, so re-read them once they land.
            RefreshChoices();
        }
    }

    private void RefreshChoices()
    {
        _available.Clear();

        if (Node is null)
        {
            return;
        }

        foreach (var choice in Node.Choices)
        {
            if (choice.IsAvailable(_vars))
            {
                _available.Add(choice);
            }
        }

        if (Selected >= _available.Count)
        {
            Selected = 0;
        }
    }
}
