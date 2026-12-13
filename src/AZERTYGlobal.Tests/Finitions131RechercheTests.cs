using System.Collections;
using System.Reflection;
using System.Text;
using AZERTYGlobal;
using TypingEngine.Windows;
using Xunit;

namespace AZERTYGlobal.Tests;

/// <summary>
/// Témoins du lot Recherche de caractères v1.3.1 :
/// 1. Surbrillance par défaut de la combinaison dès 1+ résultat (sans flèche) ;
/// 2. Ergonomie saisie : Ctrl+A, Ctrl+Retour arrière, molette 120 unités, WM_DPICHANGED 64 bits, Toggle() ;
/// 3. Copie directe en 1 geste (Ctrl+Entrée et clic droit) avec retour « Copié ! » ;
/// 4. 5 récents de session en RAM uniquement (affichés champ vide, zéro disque) ;
/// 5. Recherche tolérante : FormC collé, espaces typographiques collées, U+E9 court, synonymes sur langues.
/// </summary>
public sealed class Finitions131RechercheTests : IDisposable
{
    private const uint EM_GETSEL = 0x00B0;
    private const uint EM_SETSEL = 0x00B1;
    private const int VK_BACK = 0x08;
    private const int VK_RETURN = 0x0D;
    private const int VK_CTRL = 0x11;
    private const int VK_MENU = 0x12;

    private readonly Func<int, bool> _keyHeldOrigin = CharacterSearch.KeyHeld;
    private readonly string _languageOrigin = L.Language;

    public Finitions131RechercheTests() => L.Language = "fr";

    public void Dispose()
    {
        CharacterSearch.KeyHeld = _keyHeldOrigin;
        L.Language = _languageOrigin;
    }

    private static CharacterSearch Create(Func<string, TextEmissionResult>? emit = null) =>
        new(new TextInsertionService(
            emit ?? (_ => new TextEmissionResult(2, 2)),
            activateTarget: _ => true,
            canInsert: () => true,
            targetAboveUs: _ => false));

    private static string TextOf(IntPtr hwnd)
    {
        var sb = new StringBuilder(Math.Max(16, Win32.GetWindowTextLengthW(hwnd) + 1));
        Win32.GetWindowTextW(hwnd, sb, sb.Capacity);
        return sb.ToString();
    }

    private static string[] FilteredCharacters(CharacterSearch search)
    {
        var list = BancCapture.Field<IList>(search, "_filteredResults");
        var prop = list.Count > 0 ? list[0]!.GetType().GetProperty("Character") : null;
        var result = new List<string>(list.Count);
        foreach (var item in list)
            result.Add((string)prop!.GetValue(item)!);
        return result.ToArray();
    }

    // ── 1. Surbrillance par défaut dès 1 résultat ───────────────────────────

    [Fact]
    public void Recherche_UnSeulResultat_AfficheImmediatementLaCombinaisonSurLeClavierVirtuel()
    {
        using var iso = new BancCapture.Isolation();
        var search = Create();
        var clavier = new VirtualKeyboard(LayoutLoader.LoadFromResource());
        try
        {
            var notifications = new List<MethodData?>();
            search.SelectionChanged += m =>
            {
                notifications.Add(m);
                clavier.HighlightMethod(m);
            };
            clavier.Show();
            search.Show();

            IntPtr edit = BancCapture.Field<IntPtr>(search, "_hEdit");
            // « U+20AC » renvoie exactement 1 résultat (€) : avant v1.3.1, impossible d'utiliser
            // les flèches pour déclencher la surbrillance sur le clavier virtuel.
            Win32.SetWindowTextW(edit, "U+20AC");
            Assert.Equal(new[] { "€" }, FilteredCharacters(search));
            Assert.NotEmpty(notifications);
            Assert.NotNull(notifications[^1]);
            Assert.NotNull(BancCapture.Field<object?>(clavier, "_gesture"));

            // Requête sans résultat : la surbrillance est effacée.
            Win32.SetWindowTextW(edit, "qzxwvjkqzxwv");
            Assert.Null(notifications[^1]);
            Assert.Null(BancCapture.Field<object?>(clavier, "_gesture"));
        }
        finally
        {
            BancCapture.Teardown(search);
            BancCapture.Teardown(clavier);
        }
    }

    // ── 2. Saisie (Ctrl+A, Ctrl+Backspace), molette 120u, DPI 64-bit, Toggle ─

    [Theory]
    [InlineData("accent aigu", 11, 11, "accent ", 7)]
    [InlineData("accent   ", 9, 9, "", 0)]
    [InlineData("accent aigu", 6, 6, " aigu", 0)]
    [InlineData("accent aigu", 0, 0, "accent aigu", 0)]
    [InlineData("accent aigu", 2, 8, "acigu", 2)]
    [InlineData("accent aigu", 8, 2, "acigu", 2)]         // sélection inversée
    [InlineData("cafe\u0301", 5, 5, "", 0)]                // marque combinante NFD attachée au mot
    [InlineData("U+20AC", 6, 6, "U+", 2)]
    public void DeletePreviousWord_SupprimeLeMotOuLaSelection(
        string texte, int debut, int fin, string attenduTexte, int attenduCurseur)
    {
        Assert.Equal((attenduTexte, attenduCurseur), CharacterSearch.DeletePreviousWord(texte, debut, fin));
    }

    [Fact]
    public void ChampDeRecherche_GereCtrlA_CtrlRetourArriere_EtIgnoreAltGrA()
    {
        using var iso = new BancCapture.Isolation();
        var search = Create();
        try
        {
            IntPtr edit = BancCapture.Field<IntPtr>(search, "_hEdit");
            Win32.SetWindowTextW(edit, "accent aigu");
            Win32.SendMessageW(edit, EM_SETSEL, (IntPtr)11, (IntPtr)11);

            // Ctrl+Retour arrière supprime « aigu » sans insérer 0x7F.
            CharacterSearch.KeyHeld = vk => vk == VK_CTRL;
            Win32.SendMessageW(edit, Win32.WM_KEYDOWN, (IntPtr)VK_BACK, IntPtr.Zero);
            Win32.SendMessageW(edit, Win32.WM_CHAR, (IntPtr)0x7F, IntPtr.Zero);
            Assert.Equal("accent ", TextOf(edit));

            // Ctrl+A sélectionne tout le champ.
            Win32.SendMessageW(edit, Win32.WM_KEYDOWN, (IntPtr)'A', IntPtr.Zero);
            int sel = unchecked((int)Win32.SendMessageW(edit, EM_GETSEL, IntPtr.Zero, IntPtr.Zero).ToInt64());
            Assert.Equal(0, sel & 0xFFFF);
            Assert.Equal("accent ".Length, (sel >> 16) & 0xFFFF);

            // Alt Gr + A (Ctrl + Alt) ne doit pas déclencher Ctrl+A.
            Win32.SendMessageW(edit, EM_SETSEL, (IntPtr)2, (IntPtr)2);
            CharacterSearch.KeyHeld = vk => vk is VK_CTRL or VK_MENU;
            Win32.SendMessageW(edit, Win32.WM_KEYDOWN, (IntPtr)'A', IntPtr.Zero);
            int selAltGr = unchecked((int)Win32.SendMessageW(edit, EM_GETSEL, IntPtr.Zero, IntPtr.Zero).ToInt64());
            Assert.Equal(2, selAltGr & 0xFFFF);
            Assert.Equal(2, (selAltGr >> 16) & 0xFFFF);
        }
        finally { BancCapture.Teardown(search); }
    }

    [Fact]
    public void Molette_AccumuleLesPetitsCransDePaveTactilePar120Unites()
    {
        var (s1, r1) = CharacterSearch.AccumulateWheel(0, -40);
        Assert.Equal((0, -40), (s1, r1));
        var (s2, r2) = CharacterSearch.AccumulateWheel(r1, -40);
        Assert.Equal((0, -80), (s2, r2));
        var (s3, r3) = CharacterSearch.AccumulateWheel(r2, -40);
        Assert.Equal((-1, 0), (s3, r3));

        // Changement de sens : remet l'accumulateur à zéro avant d'ajouter.
        var (s4, r4) = CharacterSearch.AccumulateWheel(-80, 60);
        Assert.Equal((0, 60), (s4, r4));
    }

    [Fact]
    public void Toggle_RefocaliseSiVisibleHorsPremierPlan_EtMasqueSiDejaAuPremierPlan()
    {
        IntPtr self = (IntPtr)0x1111;
        IntPtr autre = (IntPtr)0x2222;
        Assert.True(CharacterSearch.ShouldHideOnToggle(isVisible: true, foregroundWindow: self, selfWindow: self));
        Assert.False(CharacterSearch.ShouldHideOnToggle(isVisible: true, foregroundWindow: autre, selfWindow: self));
        Assert.False(CharacterSearch.ShouldHideOnToggle(isVisible: false, foregroundWindow: self, selfWindow: self));
    }

    [Fact]
    public void WmDpiChanged_WParam64Bits_NeLevePasEtMetAJourLEchelle()
    {
        using var iso = new BancCapture.Isolation();
        var search = Create();
        try
        {
            IntPtr hwnd = BancCapture.Handle(search);
            // Bits hauts > 32 bits posés + DPI 144 (150 %) dans le mot haut des 32 bits bas.
            // Appel direct de WndProcCallback (Windows valide lParam != NULL dans SendMessageW).
            IntPtr wParam64 = unchecked((IntPtr)(0x0000_0001_0000_0000L | (144L << 16) | 144L));
            var err = Record.Exception(() => BancCapture.Call(search, "WndProcCallback",
                hwnd, Win32.WM_DPICHANGED, wParam64, IntPtr.Zero));
            Assert.Null(err);
            Assert.Equal(1.5f, BancCapture.Field<float>(search, "_dpiScale"), 3);
        }
        finally { BancCapture.Teardown(search); }
    }

    // ── 3. Copie directe en 1 geste (Ctrl+Entrée et clic droit) ─────────────

    [Fact]
    public void CopieDirecte_CtrlEntreeEtClicDroit_CopientSansInsererAvecRetourVisuel()
    {
        using var iso = new BancCapture.Isolation();
        int insertions = 0;
        var search = Create(_ => { insertions++; return new TextEmissionResult(2, 2); });
        try
        {
            var copies = new List<string>();
            int fallbackEvents = 0;
            search.ClipboardWriter = (_, txt) => { copies.Add(txt); return true; };
            search.FallbackCopied += _ => fallbackEvents++;
            search.Show();

            IntPtr hwnd = BancCapture.Handle(search);
            IntPtr edit = BancCapture.Field<IntPtr>(search, "_hEdit");
            Win32.SetWindowTextW(edit, "oe");
            Assert.Equal(new[] { "œ", "Œ" }, FilteredCharacters(search));

            // Ctrl+Entrée copie « œ » (rang 0) sans appeler l'insertion ni déclencher FallbackCopied.
            CharacterSearch.KeyHeld = vk => vk == VK_CTRL;
            Win32.SendMessageW(edit, Win32.WM_KEYDOWN, (IntPtr)VK_RETURN, IntPtr.Zero);
            Assert.Equal(new[] { "œ" }, copies);
            Assert.Equal(0, insertions);
            Assert.Equal(0, fallbackEvents);
            Assert.True(BancCapture.Field<bool>(search, "_showCopiedFeedback"));
            Assert.Equal("œ", BancCapture.Field<string>(search, "_copiedChar"));

            // Clic droit sur la 2e ligne (« Œ ») la sélectionne et la copie.
            CharacterSearch.KeyHeld = _ => false;
            float dpi = BancCapture.Field<float>(search, "_dpiScale");
            int yRow1 = (int)Math.Round(60 * dpi) + 1 + (int)Math.Round(52 * dpi) + 1 + 10;
            IntPtr lParam = (IntPtr)((yRow1 << 16) | 40);
            Win32.SendMessageW(hwnd, Win32.WM_RBUTTONDOWN, IntPtr.Zero, lParam);
            Assert.Equal(new[] { "œ", "Œ" }, copies);
            Assert.Equal(1, BancCapture.Field<int>(search, "_selectedIndex"));
            Assert.Equal("Œ", BancCapture.Field<string>(search, "_copiedChar"));
        }
        finally { BancCapture.Teardown(search); }
    }

    // ── 4. 5 récents de session en RAM uniquement ───────────────────────────

    [Fact]
    public void RecentsDeSession_PlafonnesA5_EnOrdreRecent_AffichablesChampVide_ZeroDisque()
    {
        using var iso = new BancCapture.Isolation();
        var search = Create();
        try
        {
            var copies = new List<string>();
            search.ClipboardWriter = (_, txt) => { copies.Add(txt); return true; };
            search.Show();
            IntPtr edit = BancCapture.Field<IntPtr>(search, "_hEdit");

            // Copier 6 caractères distincts via Ctrl+Entrée.
            CharacterSearch.KeyHeld = vk => vk == VK_CTRL;
            foreach (var q in new[] { "U+20AC", "œ", "é", "ç", "à", "ù" })
            {
                Win32.SetWindowTextW(edit, q);
                Win32.SendMessageW(edit, Win32.WM_KEYDOWN, (IntPtr)VK_RETURN, IntPtr.Zero);
            }
            // Répéter « é » : doit remonter en tête sans doublon.
            Win32.SetWindowTextW(edit, "é");
            Win32.SendMessageW(edit, Win32.WM_KEYDOWN, (IntPtr)VK_RETURN, IntPtr.Zero);

            // Champ vidé : les 5 plus récents s'affichent (€ a été évincé).
            Win32.SetWindowTextW(edit, "");
            Assert.Equal(new[] { "é", "ù", "à", "ç", "œ" }, FilteredCharacters(search));
            Assert.True(BancCapture.Field<bool>(search, "_showingRecents"));
            Assert.Equal("5 récents", string.Concat(CharacterSearch.FooterRecentRuns(5).Select(r => r.Text)));
            L.Language = "en";
            Assert.Equal("5 recent", string.Concat(CharacterSearch.FooterRecentRuns(5).Select(r => r.Text)));
        }
        finally { BancCapture.Teardown(search); }

        // Nouvelle instance (nouvelle session) : zéro récent persisté sur disque.
        var fresh = Create();
        try
        {
            fresh.Show();
            Assert.Empty(FilteredCharacters(fresh));
        }
        finally { BancCapture.Teardown(fresh); }
    }

    // ── 5. Recherche tolérante (FormC, espaces typographiques, U+E9, langues + synonymes) ──

    [Fact]
    public void RechercheTolerante_FormC_EspacesTypographiques_HexCourt_EtSynonymesLangues()
    {
        using var iso = new BancCapture.Isolation();
        var search = Create();
        try
        {
            IntPtr edit = BancCapture.Field<IntPtr>(search, "_hEdit");

            // FormD décomposé (« e » + U+0301 collé depuis un PDF/macOS) -> trouve « é » en tête.
            Win32.SetWindowTextW(edit, "e\u0301");
            Assert.Equal("é", FilteredCharacters(search)[0]);

            // Espaces typographiques non ASCII collées : plus rejetées par IsNullOrWhiteSpace.
            Assert.True(CharacterSearch.IsQueryBlank("   "));
            foreach (string space in new[] { "\u00A0", "\u202F", "\u2002", "\u2003", "\u2007", "\u2009", "\u200A" })
            {
                Assert.False(CharacterSearch.IsQueryBlank(space));
                Win32.SetWindowTextW(edit, space);
                var found = FilteredCharacters(search);
                Assert.NotEmpty(found);
                Assert.Equal(space, found[0]);
            }

            // Code hexadécimal court U+E9 / u+e9 -> é.
            Win32.SetWindowTextW(edit, "U+E9");
            Assert.Equal(new[] { "é" }, FilteredCharacters(search));
            Win32.SetWindowTextW(edit, "u+e9");
            Assert.Equal(new[] { "é" }, FilteredCharacters(search));

            // Synonyme « upper » / « uppercase » combiné à une langue.
            Win32.SetWindowTextW(edit, "pulaar upper");
            var pulaarUpper = FilteredCharacters(search);
            Assert.Contains("Ɓ", pulaarUpper);
            Assert.Contains("Ɗ", pulaarUpper);
            Assert.DoesNotContain("ɓ", pulaarUpper);

            // Audit v1.3.1 P1-11 : U+037E (« ; » grec) ne doit pas être écrasé en « ; » par FormC,
            // et un demi-surrogate UTF-16 orphelin ne doit pas lever ArgumentException.
            Win32.SetWindowTextW(edit, "\u037E");
            var greekQ = FilteredCharacters(search);
            Assert.NotEmpty(greekQ);
            Assert.Equal("\u037E", greekQ[0]);

            var surrogateErr = Record.Exception(() => Win32.SetWindowTextW(edit, "\uD800"));
            Assert.Null(surrogateErr);
        }
        finally { BancCapture.Teardown(search); }
    }

    [Fact]
    public void Audit131_Pause_Bloque_ReouvertureEtMarqueCombinante()
    {
        using var iso = new BancCapture.Isolation();
        bool allowInsert = false;
        var search = new CharacterSearch(new TextInsertionService(
            _ => new TextEmissionResult(2, 2),
            activateTarget: _ => true,
            canInsert: () => allowInsert,
            targetAboveUs: _ => false));
        try
        {
            var highlighted = new List<MethodData?>();
            search.SelectionChanged += m => highlighted.Add(m);
            search.ClipboardWriter = (_, _) => true;
            search.Show();
            IntPtr edit = BancCapture.Field<IntPtr>(search, "_hEdit");

            // P1-13 : une insertion Blocked (ex. champ sécurisé) ne doit PAS polluer les récents.
            Win32.SetWindowTextW(edit, "U+20AC");
            Assert.Equal(new[] { "€" }, FilteredCharacters(search));
            Win32.SendMessageW(edit, Win32.WM_KEYDOWN, (IntPtr)VK_RETURN, IntPtr.Zero);
            Win32.SetWindowTextW(edit, "");
            Assert.Empty(FilteredCharacters(search));

            // P1-12 : en pause, RefreshSelectionHighlight renvoie null (ne masque pas le bandeau de pause).
            Win32.SetWindowTextW(edit, "U+20AC");
            search.SetInputPaused(true);
            highlighted.Clear();
            search.RefreshSelectionHighlight();
            Assert.Single(highlighted);
            Assert.Null(highlighted[0]);
            search.SetInputPaused(false);

            // P2 : marque combinante copiée → retour avec support ◌ ; P1-15 : Show() rafraîchit le nom accessible.
            Win32.SetWindowTextW(edit, "U+0301");
            Assert.Equal(new[] { "\u0301" }, FilteredCharacters(search));
            CharacterSearch.KeyHeld = vk => vk == VK_CTRL;
            Win32.SendMessageW(edit, Win32.WM_KEYDOWN, (IntPtr)VK_RETURN, IntPtr.Zero);
            Assert.Equal("\u0301", BancCapture.Field<string>(search, "_copiedChar"));
            Assert.Equal("\u25CC\u0301", DisplayGlyph.ForStandaloneMark("\u0301"));

            // P2 : Ctrl+Retour arrière sur champ vide ne réinitialise pas la sélection dans les récents.
            Win32.SetWindowTextW(edit, "");
            int selBefore = BancCapture.Field<int>(search, "_selectedIndex");
            Win32.SendMessageW(edit, Win32.WM_KEYDOWN, (IntPtr)VK_BACK, IntPtr.Zero);
            Assert.Equal(selBefore, BancCapture.Field<int>(search, "_selectedIndex"));

            // P1-15 : fermeture puis réouverture rapide efface l'ancien état « Copié ! ».
            search.Hide();
            search.Show();
            Assert.False(BancCapture.Field<bool>(search, "_showCopiedFeedback"));
        }
        finally { BancCapture.Teardown(search); }
    }
}
