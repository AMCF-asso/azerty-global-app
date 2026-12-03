using TypingEngine.Core;

namespace TypingEngine.Core.Tests;

/// <summary>
/// Audit du 03/12/2026 (gemini-4-neon AG-001, claude-fable-5-2 AG-01) : seconde touche morte perdue
/// quand son signe isolé est une espace.
///
/// Depuis le correctif du 25/11 (4ed7ef4), la table de la première touche morte s'applique au signe
/// isolé de la seconde. Trois touches mortes ont l'espace pour signe isolé : la table de la première
/// répondait alors par son propre signe, et la seconde n'était jamais armée. Mesuré sur la vraie
/// disposition : 87 paires sur 900, dont 67 marchaient avec l'ancien ordre.
///
/// Ces tests balaient toutes les paires de la vraie disposition (src/AZERTY Global 2026.json),
/// sans échantillon.
/// </summary>
public sealed class Audit20261203SpaceIsolatedDeadKeyTests
{
    private static readonly Lazy<Layout> RealLayout = new(() =>
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            string path = Path.Combine(dir.FullName, "AZERTY Global 2026.json");
            if (File.Exists(path)) return LayoutJsonParser.Parse(File.ReadAllText(path));
        }
        throw new FileNotFoundException("AZERTY Global 2026.json introuvable au-dessus de " + AppContext.BaseDirectory);
    });

    private static List<string> SpaceIsolatedDeadKeys(Layout layout) =>
        layout.DeadKeys.Where(kv => kv.Value.GetIsolated() == " ")
            .Select(kv => kv.Key).OrderBy(n => n, StringComparer.Ordinal).ToList();

    /// <summary>Garde contre un test vide : la disposition a bien des touches mortes à signe « espace ».</summary>
    [Fact]
    public void RealLayout_HasDeadKeysWhoseIsolatedSignIsASpace()
    {
        Assert.Equal(
            new[] { "dk_cyrillic", "dk_cyrillic_ext", "dk_extended_latin" },
            SpaceIsolatedDeadKeys(RealLayout.Value));
    }

    /// <summary>Le cas cité par l'audit : aigu puis cyrillique étendu.</summary>
    [Fact]
    public void AcuteThenCyrillicExt_EmitsTheAcuteAndArmsCyrillicExt()
    {
        var engine = new CompositionEngine(RealLayout.Value);
        engine.Process("dk_acute");

        var chained = engine.Process("dk_cyrillic_ext");

        Assert.Equal(RealLayout.Value.DeadKeys["dk_acute"].GetIsolated(), chained.Text);
        Assert.Equal("dk_cyrillic_ext", engine.ActiveDeadKey);
    }

    /// <summary>
    /// Toute touche morte suivie d'une AUTRE touche morte à signe « espace » : le signe isolé de la
    /// première sort, la seconde est armée. Aucune paire n'est exemptée.
    /// </summary>
    [Fact]
    public void AnyDeadKeyThenAnotherSpaceIsolatedDeadKey_ArmsTheSecond()
    {
        var layout = RealLayout.Value;
        var lost = new SortedSet<string>(StringComparer.Ordinal);
        int checkedCount = 0;

        foreach (string second in SpaceIsolatedDeadKeys(layout))
        foreach (string first in layout.DeadKeys.Keys)
        {
            if (first == second) continue;
            checkedCount++;

            var engine = new CompositionEngine(layout);
            engine.Process(first);
            var chained = engine.Process(second);

            string expectedText = layout.DeadKeys[first].GetIsolated() ?? "";
            if (engine.ActiveDeadKey != second || chained.Text != expectedText)
                lost.Add($"{first}+{second} => « {chained.Text} », armée : {engine.ActiveDeadKey ?? "aucune"}");
        }

        Assert.True(checkedCount >= 3, $"seulement {checkedCount} paires balayées");
        Assert.True(lost.Count == 0, $"{lost.Count}/{checkedCount} paires perdent la seconde touche morte : {string.Join(" ; ", lost.Take(5))}");
    }

    /// <summary>
    /// La même touche à signe « espace » frappée deux fois garde son comportement d'avant le
    /// correctif : elle sort ce que donne « touche morte puis espace » et rien ne reste armé.
    /// </summary>
    [Theory]
    [InlineData("dk_cyrillic")]
    [InlineData("dk_cyrillic_ext")]
    [InlineData("dk_extended_latin")]
    public void SameSpaceIsolatedDeadKeyTwice_KeepsItsDoublePressBehaviour(string deadKey)
    {
        var layout = RealLayout.Value;
        var engine = new CompositionEngine(layout);
        engine.Process(deadKey);

        var doubled = engine.Process(deadKey);

        Assert.Null(engine.ActiveDeadKey);
        Assert.Equal(layout.DeadKeys[deadKey].Apply(" "), doubled.Text);
    }
}
