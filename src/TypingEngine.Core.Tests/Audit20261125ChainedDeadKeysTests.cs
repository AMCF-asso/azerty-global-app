using System.Text.Json;
using TypingEngine.Core;

namespace TypingEngine.Core.Tests;

/// <summary>
/// Audit du 25/11/2026 (idéateurs, synthèse n° 1 ; wildcard F1) : deux touches mortes enchaînées.
///
/// L'index des caractères (character-index.json) décrit la méthode « touche morte A, puis la
/// touche qui donne la touche morte B » et en attend le caractère de la table de A pour le signe
/// isolé de B. Jusqu'à la 1.3.0 (b18933f), CompositionEngine.ActivateDeadKey calculait l'inverse
/// (la table de B appliquée au signe isolé de A) : ces 4 cas étaient rouges, ils gardent le correctif.
///
/// Ils lisent la vraie disposition (src/AZERTY Global 2026.json, embarquée par l'app sous le nom
/// layout.json) et le vrai index, depuis le dossier source du dépôt.
/// </summary>
public sealed class Audit20261125ChainedDeadKeysTests
{
    private static readonly Lazy<string> SrcDir = new(() =>
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "AZERTY Global 2026.json"))
                && File.Exists(Path.Combine(dir.FullName, "character-index.json")))
                return dir.FullName;
        throw new FileNotFoundException("AZERTY Global 2026.json introuvable au-dessus de " + AppContext.BaseDirectory);
    });

    private static Layout RealLayout() =>
        LayoutJsonParser.Parse(File.ReadAllText(Path.Combine(SrcDir.Value, "AZERTY Global 2026.json")));

    /// <summary>Scancodes des touches nommées par l'index (codes W3C).</summary>
    private static uint ScancodeOf(string w3cKey) => w3cKey switch
    {
        "Quote" => 0x28,        // C11 : dk_acute / dk_grave / dk_tilde
        "BracketLeft" => 0x1A,  // D11 : dk_circumflex / dk_diaeresis / dk_caron
        _ => throw new ArgumentOutOfRangeException(nameof(w3cKey), w3cKey, null),
    };

    private static string? OutputOf(KeyDefinition key, string layer) => layer switch
    {
        "Base" => key.GetOutput(shift: false, altGr: false, capsLock: false),
        "Shift" => key.GetOutput(shift: true, altGr: false, capsLock: false),
        "AltGr" => key.GetOutput(shift: false, altGr: true, capsLock: false),
        _ => throw new ArgumentOutOfRangeException(nameof(layer), layer, null),
    };

    [Theory]
    // Paires imposées par le mandat.
    [InlineData("ћ", "dk_cyrillic", "Quote", "Base", "dk_acute")]
    [InlineData("∨", "dk_scientific", "BracketLeft", "Shift", "dk_diaeresis")]
    // Deux autres paires recommandées par l'index (sonde s2_chain_order.py).
    [InlineData("џ", "dk_cyrillic", "BracketLeft", "Base", "dk_circumflex")]
    [InlineData("̬", "dk_extended_latin", "BracketLeft", "AltGr", "dk_caron")]
    public void IndexMethod_DeadKeyThenDeadKey_GivesTheIndexedCharacter(
        string expected, string firstDeadKey, string w3cKey, string layer, string secondDeadKey)
    {
        // Montage 1 : l'index annonce bien cette méthode, recommandée.
        using var index = JsonDocument.Parse(File.ReadAllText(Path.Combine(SrcDir.Value, "character-index.json")));
        var methods = index.RootElement.GetProperty("characters").GetProperty(expected).GetProperty("methods");
        Assert.Contains(methods.EnumerateArray(), m =>
            m.GetProperty("type").GetString() == "deadkey" &&
            m.GetProperty("deadkey").GetString() == firstDeadKey &&
            m.GetProperty("key").GetString() == w3cKey &&
            m.GetProperty("layer").GetString() == layer &&
            m.TryGetProperty("recommended", out var r) && r.GetBoolean());

        // Montage 2 : dans la vraie disposition, cette touche à cette couche donne la seconde touche morte.
        var layout = RealLayout();
        Assert.Equal(secondDeadKey, OutputOf(layout.Keys[ScancodeOf(w3cKey)], layer));
        Assert.True(layout.DeadKeys.ContainsKey(firstDeadKey));

        // Le chemin cité : seconde touche morte pendant que la première est armée (ActivateDeadKey).
        var engine = new CompositionEngine(layout);
        var arm = engine.Process(firstDeadKey);
        Assert.Equal("", arm.Text);
        Assert.Equal(firstDeadKey, engine.ActiveDeadKey);

        var chained = engine.Process(secondDeadKey);

        Assert.Equal(expected, chained.Text);
        Assert.Null(engine.ActiveDeadKey);
    }

    /// <summary>Scancodes de toutes les touches alphanumériques (codes W3C, positions physiques).</summary>
    private static readonly Dictionary<string, uint> Scancodes = BuildScancodes();

    private static Dictionary<string, uint> BuildScancodes()
    {
        var map = new Dictionary<string, uint>
        {
            ["Backquote"] = 0x29, ["Minus"] = 0x0C, ["Equal"] = 0x0D, ["BracketLeft"] = 0x1A,
            ["BracketRight"] = 0x1B, ["Semicolon"] = 0x27, ["Quote"] = 0x28, ["Backslash"] = 0x2B,
            ["Comma"] = 0x33, ["Period"] = 0x34, ["Slash"] = 0x35, ["IntlBackslash"] = 0x56, ["Space"] = 0x39,
        };
        for (int i = 0; i < 10; i++) map["Digit" + "1234567890"[i]] = (uint)(0x02 + i);
        for (int i = 0; i < 10; i++) map["Key" + "QWERTYUIOP"[i]] = (uint)(0x10 + i);
        for (int i = 0; i < 9; i++) map["Key" + "ASDFGHJKL"[i]] = (uint)(0x1E + i);
        for (int i = 0; i < 7; i++) map["Key" + "ZXCVBNM"[i]] = (uint)(0x2C + i);
        return map;
    }

    /// <summary>
    /// Méthodes de l'index encore fausses au 25/11/2026, sur l'app comme sur le pilote Windows
    /// (mesuré par ToUnicodeEx) : le générateur de l'index, dans le dépôt du site, prend le
    /// symbole d'affichage de dk_dot_below (« . ») et de dk_comma (« , ») au lieu de leur signe
    /// isolé (U+0323, U+0326). Aucune n'est recommandée. Liste exacte : une méthode fausse de
    /// plus fait échouer le test, une de moins aussi (retirer alors la ligne d'ici).
    /// </summary>
    private static readonly HashSet<string> KnownWrongIndexMethods = new(StringComparer.Ordinal)
    {
        "·|dk_greek|Digit3|AltGr", "·|dk_greek|Digit3|Caps+AltGr",
        "ˌ|dk_phonetic|Digit9|Shift+AltGr", "ˌ|dk_phonetic|Digit9|Caps+Shift+AltGr",
        "ъ|dk_cyrillic|Digit3|AltGr", "ъ|dk_cyrillic|Digit3|Caps+AltGr",
        "ь|dk_cyrillic|Digit9|Shift+AltGr", "ь|dk_cyrillic|Digit9|Caps+Shift+AltGr",
        "…|dk_punctuation|Digit3|AltGr", "…|dk_punctuation|Digit3|Caps+AltGr",
        "∙|dk_scientific|Digit3|AltGr", "∙|dk_scientific|Digit3|Caps+AltGr",
        "ӊ|dk_cyrillic_ext|Digit9|Shift+AltGr", "ӊ|dk_cyrillic_ext|Digit9|Caps+Shift+AltGr",
    };

    /// <summary>
    /// Garde : chaque méthode de l'index « touche morte A, puis une touche qui donne une touche
    /// morte » doit sortir du moteur le caractère indexé, hors la liste connue ci-dessus.
    /// </summary>
    [Fact]
    public void EveryIndexMethod_DeadKeyThenDeadKey_GivesTheIndexedCharacter_ExceptKnownList()
    {
        var layout = RealLayout();
        using var index = JsonDocument.Parse(File.ReadAllText(Path.Combine(SrcDir.Value, "character-index.json")));
        var wrong = new SortedSet<string>(StringComparer.Ordinal);
        int checkedCount = 0;

        foreach (var entry in index.RootElement.GetProperty("characters").EnumerateObject())
        {
            if (entry.Name.StartsWith("dk:", StringComparison.Ordinal)) continue;
            foreach (var m in entry.Value.GetProperty("methods").EnumerateArray())
            {
                if (m.GetProperty("type").GetString() != "deadkey") continue;
                string first = m.GetProperty("deadkey").GetString()!;
                string w3cKey = m.GetProperty("key").GetString()!;
                string layer = m.GetProperty("layer").GetString()!;
                if (!Scancodes.TryGetValue(w3cKey, out uint scancode)) continue; // pavé numérique : pas de touche morte
                if (!layout.Keys.TryGetValue(scancode, out var key)) continue;

                var parts = layer.Split('+');
                string? second = key.GetOutput(
                    shift: parts.Contains("Shift"), altGr: parts.Contains("AltGr"), capsLock: parts.Contains("Caps"));
                if (second is null || !second.StartsWith("dk_", StringComparison.Ordinal)) continue;

                checkedCount++;
                var engine = new CompositionEngine(layout);
                engine.Process(first);
                var chained = engine.Process(second);
                if (chained.Text != entry.Name || engine.ActiveDeadKey is not null)
                    wrong.Add($"{entry.Name}|{first}|{w3cKey}|{layer}");
            }
        }

        Assert.True(checkedCount >= 90, $"seulement {checkedCount} méthodes à deux touches mortes lues dans l'index");
        Assert.Equal(new SortedSet<string>(KnownWrongIndexMethods, StringComparer.Ordinal), wrong);
    }
}
