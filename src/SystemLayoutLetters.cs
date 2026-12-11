namespace AZERTYGlobal;

/// <summary>
/// Audit 1.3.0 n° 3 (corrigé en 1.3.1) : les lettres de la disposition Windows sont-elles à la
/// même place que dans AZERTY Global ?
///
/// L'accueil promettait à tous « vos lettres restent à leur place ». C'est vrai sur un AZERTY
/// (français, belge) ; faux sur un QWERTY ou un QWERTZ, où l'app déplace A, Q, Z, W, M
/// (KeyMapperPassThroughLayoutTests : sous QWERTY, la touche Q physique tape « a »). Une bonne
/// part des installations vient de pays à clavier QWERTY.
///
/// Comparaison lettre par lettre : pour chaque touche dont la couche de base d'AZERTY Global est
/// une lettre a à z, la disposition Windows doit rendre la même lettre (code de touche virtuelle
/// VK_A à VK_Z, celui que Windows associe au scancode). Une seule lettre déplacée suffit à rendre
/// la phrase fausse. Sans lettre comparable (disposition illisible), on ne promet rien.
/// </summary>
internal static class SystemLayoutLetters
{
    private const uint MAPVK_VSC_TO_VK = 1;

    /// <param name="layout">La disposition d'AZERTY Global.</param>
    /// <param name="scanCodeToVirtualKey">Scancode → code de touche virtuelle de la disposition Windows.</param>
    internal static bool LettersStayInPlace(Layout layout, Func<uint, uint> scanCodeToVirtualKey)
    {
        int compared = 0;
        foreach (var key in layout.Keys.Values)
        {
            if (key.Base is not { Length: 1 } text) continue;
            char letter = char.ToUpperInvariant(text[0]);
            if (letter < 'A' || letter > 'Z') continue;
            compared++;
            if (scanCodeToVirtualKey(key.Scancode) != letter) return false;
        }
        return compared > 0;
    }

    /// <summary>Même question, posée à la disposition de ce fil (celle que lit le contrôle de démarrage).</summary>
    internal static bool LettersStayInPlaceOnSystemLayout(Layout layout)
    {
        IntPtr hkl = TypingEngine.Windows.Win32.GetKeyboardLayout(0);
        return hkl != IntPtr.Zero &&
            LettersStayInPlace(layout, sc => TypingEngine.Windows.Win32.MapVirtualKeyExW(sc, MAPVK_VSC_TO_VK, hkl));
    }
}
