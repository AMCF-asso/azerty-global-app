namespace TypingEngine.Core;

/// <summary>Pure state machine for dead-key composition.</summary>
public sealed class CompositionEngine
{
    private readonly Layout _layout;

    public CompositionEngine(Layout layout) =>
        _layout = layout ?? throw new ArgumentNullException(nameof(layout));

    public string? ActiveDeadKey { get; private set; }

    public bool Cancel()
    {
        if (ActiveDeadKey is null) return false;
        ActiveDeadKey = null;
        return true;
    }

    public CompositionResult Process(string output)
    {
        ArgumentNullException.ThrowIfNull(output);
        if (output.StartsWith("dk_", StringComparison.Ordinal)) return ActivateDeadKey(output);
        if (ActiveDeadKey is null) return new CompositionResult(output, false);

        string activeName = ActiveDeadKey;
        ActiveDeadKey = null;
        if (!_layout.DeadKeys.TryGetValue(activeName, out var deadKey))
            return new CompositionResult(output, true);

        string text = deadKey.Apply(output) ?? string.Concat(deadKey.GetIsolated(), output);
        return new CompositionResult(text, true);
    }

    private CompositionResult ActivateDeadKey(string name)
    {
        if (ActiveDeadKey is null)
        {
            ActiveDeadKey = name;
            return new CompositionResult("", true);
        }

        // Deux touches mortes enchaînées : ordre annoncé par l'index des caractères
        // (character-index.json, Gesture) : la table de la PREMIÈRE s'applique au signe isolé de
        // la SECONDE (cyrillique puis aigu = « ћ »). L'ordre inverse, en place jusqu'à la 1.3.0,
        // rendait fausses 42 méthodes de l'index (audit du 25/11/2026, n° 1).
        string previousName = ActiveDeadKey;
        ActiveDeadKey = null;
        var previous = _layout.DeadKeys.GetValueOrDefault(previousName);
        string? secondIsolated = _layout.DeadKeys.GetValueOrDefault(name)?.GetIsolated();
        // Trois touches mortes (cyrillique, cyrillique étendu, latin étendu) ont l'espace pour signe
        // isolé. L'espace n'est pas un signe à transformer : la table de la première y répondait par
        // son propre signe isolé, et la seconde touche morte était perdue (87 paires sur 900, dont 67
        // marchaient avec l'ancien ordre ; audit du 03/12/2026). Seule exception, la même touche
        // frappée deux fois : le double appui garde son comportement.
        bool spaceOfAnotherDeadKey = secondIsolated == " " && !string.Equals(name, previousName, StringComparison.Ordinal);
        string? transformed = string.IsNullOrEmpty(secondIsolated) || spaceOfAnotherDeadKey
            ? null
            : previous?.Apply(secondIsolated);
        if (transformed is not null) return new CompositionResult(transformed, true);

        // Aucune entrée pour cette paire : le signe isolé de la première sort, la seconde s'arme.
        ActiveDeadKey = name;
        return new CompositionResult(previous?.GetIsolated() ?? "", true);
    }
}

public readonly record struct CompositionResult(string Text, bool StateChanged);
