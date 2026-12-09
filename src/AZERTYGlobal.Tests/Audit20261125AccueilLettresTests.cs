using System.Reflection;
using AZERTYGlobal;
using Xunit;

namespace AZERTYGlobal.Tests;

/// <summary>
/// Audit du 25/11/2026 (idéateurs, synthèse n° 3), corrigé en 1.3.1 : l'étape 1 de l'accueil
/// promettait à tous « vos lettres restent à leur place » (texte fixe,
/// <c>L.Onboarding_Step1Subtitle</c>). Sous une disposition Windows QWERTY, l'app déplace pourtant
/// A, Q, Z, W et M (TypingEngine.Windows.Tests/KeyMapperPassThroughLayoutTests).
///
/// La disposition Windows est jouée par sa table scancode → touche virtuelle (MAPVK_VSC_TO_VK),
/// celle que rend MapVirtualKeyExW : US QWERTY, allemand QWERTZ, français et belge AZERTY.
/// L'accueil est lu par <c>OnboardingWindow.Step1SubtitleFor</c> depuis 1.3.1 ; avant, seul
/// le texte fixe existait et le test le lit tel quel.
/// </summary>
public sealed class Audit20261125AccueilLettresTests : IDisposable
{
    private readonly string _langue = L.Language;
    public void Dispose() => L.Language = _langue;

    // Lettres des trois rangées, scancodes de l'ensemble 1 (les mêmes sur tous ces claviers).
    private static readonly uint[] Rangee1 = { 0x10, 0x11, 0x12, 0x13, 0x14, 0x15, 0x16, 0x17, 0x18, 0x19 };
    private static readonly uint[] Rangee2 = { 0x1E, 0x1F, 0x20, 0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27 };
    private static readonly uint[] Rangee3 = { 0x2C, 0x2D, 0x2E, 0x2F, 0x30, 0x31, 0x32 };

    /// <summary>Table d'une disposition : lettres des trois rangées ('·' = pas une lettre).</summary>
    private static Func<uint, uint> Disposition(string r1, string r2, string r3)
    {
        var table = new Dictionary<uint, uint>();
        void Poser(uint[] sc, string lettres)
        {
            for (int i = 0; i < sc.Length; i++)
                if (lettres[i] != '·') table[sc[i]] = lettres[i];
        }
        Poser(Rangee1, r1);
        Poser(Rangee2, r2);
        Poser(Rangee3, r3);
        return sc => table.TryGetValue(sc, out uint vk) ? vk : 0;
    }

    private static readonly Func<uint, uint> UsQwerty = Disposition("QWERTYUIOP", "ASDFGHJKL·", "ZXCVBNM");
    private static readonly Func<uint, uint> DeQwertz = Disposition("QWERTZUIOP", "ASDFGHJKL·", "YXCVBNM");
    private static readonly Func<uint, uint> FrAzerty = Disposition("AZERTYUIOP", "QSDFGHJKLM", "WXCVBN·");

    /// <summary>Sous-titre de l'étape 1 que l'accueil montre sous cette disposition Windows.</summary>
    private static string SousTitre(Func<uint, uint> disposition)
    {
        var methode = typeof(OnboardingWindow).GetMethod("Step1SubtitleFor", BindingFlags.Static | BindingFlags.NonPublic);
        if (methode == null)   // avant 1.3.1 : le même texte pour tous
            return (string)typeof(L).GetProperty("Onboarding_Step1Subtitle", BindingFlags.Static | BindingFlags.Public)!.GetValue(null)!;
        return (string)methode.Invoke(null, new object?[] { LayoutLoader.LoadFromResource(), disposition })!;
    }

    [Theory]
    [InlineData("fr", "restent à leur place")]
    [InlineData("en", "stay where they are")]
    public void Qwerty_NePromettentPasQueLesLettresRestent(string langue, string promesse)
    {
        L.Language = langue;
        Assert.DoesNotContain(promesse, SousTitre(UsQwerty));
        Assert.DoesNotContain(promesse, SousTitre(DeQwertz));
    }

    [Theory]
    [InlineData("fr", "restent à leur place")]
    [InlineData("en", "stay where they are")]
    public void Temoin_Azerty_GardeLaPromesse(string langue, string promesse)
    {
        L.Language = langue;
        Assert.Contains(promesse, SousTitre(FrAzerty));
    }

    [Fact]
    public void Comparaison_LettreParLettre()
    {
        var layout = LayoutLoader.LoadFromResource();
        Assert.True(SystemLayoutLetters.LettersStayInPlace(layout, FrAzerty));
        Assert.False(SystemLayoutLetters.LettersStayInPlace(layout, UsQwerty));
        Assert.False(SystemLayoutLetters.LettersStayInPlace(layout, DeQwertz));
        Assert.False(SystemLayoutLetters.LettersStayInPlace(layout, _ => 0));   // illisible : aucune promesse
        // Une seule lettre déplacée suffit (AZERTY dont M serait ailleurs).
        Assert.False(SystemLayoutLetters.LettersStayInPlace(layout, Disposition("AZERTYUIOP", "QSDFGHJKL·", "WXCVBNM")));
    }
}
