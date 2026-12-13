using System.Runtime.InteropServices;
using AZERTYGlobal;
using TypingEngine.Core;
using TypingEngine.Windows;
using Xunit;

namespace AZERTYGlobal.Tests;

/// <summary>
/// Témoins du lot Clavier virtuel v1.3.1 :
/// 1. Touches mortes enchaînées (alignées sur CompositionEngine, garde espace isolé comprise) ;
/// 2. Infobulles (touches contextuelles, apostrophe typographique, rafraîchissement sur changement
///    d'état, hit-test en L de l'Entrée ISO sans empiéter sur « * ») ;
/// 3. Bandeau distinct pour une couche verrouillée vs une touche morte en attente ;
/// 4. Consultation autorisée en pause, désactivation et suspension avec bandeau d'état ;
/// 5. Opacité réglable (100 % / 80 % / 60 %) via le menu système, persistée et compatible W22.
/// </summary>
public sealed class Finitions131ClavierVirtuelTests : IDisposable
{
    private const int GWL_EXSTYLE = -20;
    private const uint MF_BYCOMMAND = 0x00000000;
    private const uint MF_CHECKED = 0x00000008;

    private readonly string _languageOrigin = L.Language;

    public Finitions131ClavierVirtuelTests() => L.Language = "fr";

    public void Dispose() => L.Language = _languageOrigin;

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindowLongPtrW(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern uint GetMenuState(IntPtr hMenu, uint uId, uint uFlags);

    private static string BannerText(VirtualKeyboard clavier) =>
        string.Concat(clavier.BannerSentence().Select(r => r.Text));

    // ── 1. Touches mortes enchaînées ────────────────────────────────────────

    [Fact]
    public void TouchesMortesEnchainees_PaperKeyboardEtClavierVirtuelSuiventCompositionEngine()
    {
        var layout = LayoutLoader.LoadFromResource();
        // Cas concret : alphabet cyrillique puis accent aigu -> ћ (U+045B).
        Assert.Equal("ћ", PaperKeyboard.DeadKeyResult("dk_acute", layout, "dk_cyrillic"));

        // Vérification exhaustive des 900 paires de touches mortes contre CompositionEngine.
        int pairesComposees = 0;
        int pairesEspaceAutre = 0;
        foreach (var (dk1, def1) in layout.DeadKeys)
        {
            foreach (var (dk2, def2) in layout.DeadKeys)
            {
                string? affiche = PaperKeyboard.DeadKeyResult(dk2, layout, dk1);
                var engine = new CompositionEngine(layout);
                engine.Process(dk1);
                var res = engine.Process(dk2);

                if (dk1 == dk2)
                {
                    string? iso = def1.GetIsolated();
                    string? attenduDouble = iso == null ? null : def1.Apply(iso) ?? iso;
                    Assert.Equal(attenduDouble, affiche);
                    continue;
                }

                if (def2.GetIsolated() == " ")
                {
                    // Audit 03/12/2026 : la seconde touche morte reste armée, rien n'est composé.
                    pairesEspaceAutre++;
                    Assert.Null(affiche);
                    Assert.Equal(dk2, engine.ActiveDeadKey);
                    continue;
                }

                if (engine.ActiveDeadKey == null)
                {
                    // Paire effectivement composée : le clavier virtuel doit montrer ce caractère exact.
                    pairesComposees++;
                    Assert.Equal(res.Text, affiche);
                }
                else
                {
                    Assert.Null(affiche);
                }
            }
        }

        Assert.Equal(31, pairesComposees);
        Assert.Equal(87, pairesEspaceAutre);
    }

    [Fact]
    public void CoucheMaintenableVerrouillee_AligneeSurKeyMapper_PasDeChainageEtEspaceLibre()
    {
        using var iso = new BancCapture.Isolation();
        var layout = LayoutLoader.LoadFromResource();
        // Audit v1.3.1 P1-14 : en couche verrouillée, KeyMapper laisse Espace produire " " et
        // arme les touches mortes dk_* sans les chaîner dans la couche.
        Assert.Equal("dk_acute", PaperKeyboard.DeadKeyResult("dk_acute", layout, "dk_cyrillic", layerLocked: true));
        Assert.Equal(" ", PaperKeyboard.DeadKeyResult(" ", layout, "dk_cyrillic", layerLocked: true));
        Assert.Equal("а", PaperKeyboard.DeadKeyResult("a", layout, "dk_cyrillic", layerLocked: true));

        var clavier = new VirtualKeyboard(layout);
        try
        {
            clavier.UpdateState(false, false, false, false, false, "dk_cyrillic", layerLocked: true);
            Assert.Equal("dk_acute", clavier.GetDisplayChar(0x28)); // ù arme accent aigu, pas ћ
            Assert.Equal(" ", clavier.GetDisplayChar(0x39));        // Espace tape une espace

            int idxU = KeyboardRenderer.VisualKeys.ToList().FindIndex(k => k.Scancode == 0x28);
            string tip = clavier.GetTooltipTextForKeyIndex(idxU);
            Assert.Equal(VirtualKeyboard.GetDeadKeyDisplayName("dk_acute"), tip);
        }
        finally { BancCapture.Teardown(clavier); }
    }

    [Fact]
    public void TouchesMortesEnchainees_ClavierVirtuelEtInfobulleAffichentLeCaractereCompose()
    {
        using var iso = new BancCapture.Isolation();
        var layout = LayoutLoader.LoadFromResource();
        var clavier = new VirtualKeyboard(layout);
        try
        {
            // La touche « ù » (0x28) porte dk_acute en couche Base.
            clavier.UpdateState(false, false, false, false, false, "dk_cyrillic");
            Assert.Equal("ћ", clavier.GetDisplayChar(0x28));

            int idxU = KeyboardRenderer.VisualKeys.ToList().FindIndex(k => k.Scancode == 0x28);
            Assert.True(idxU >= 0);
            string tip = clavier.GetTooltipTextForKeyIndex(idxU);
            Assert.False(string.IsNullOrWhiteSpace(tip));
            Assert.DoesNotContain("ACCENT AIGU", tip, StringComparison.OrdinalIgnoreCase);

            // Infobulle KeyboardRenderer (Leçons) sur la même touche sous dk_cyrillic.
            string rendererTip = KeyboardRenderer.BuildTooltipText(
                layout, KeyboardRenderProfile.Full, new KeyboardRenderState { ActiveDeadKey = "dk_cyrillic" },
                0x28, "ù");
            Assert.Contains("ћ", rendererTip, StringComparison.Ordinal);
        }
        finally { BancCapture.Teardown(clavier); }
    }

    // ── 2. Infobulles et hit-test en L de l'Entrée ISO ──────────────────────

    [Fact]
    public void EntreeIso_HitTestEnL_NEmpietePasSurLaToucheEtoile()
    {
        using var iso = new BancCapture.Isolation();
        var layout = LayoutLoader.LoadFromResource();
        var clavier = new VirtualKeyboard(layout);
        try
        {
            const int cw = 854, ch = 368;
            var placement = PaperKeyboard.Place(new Win32.RECT { left = 24, top = 78, right = cw - 24, bottom = ch - 24 });
            var rects = KeyboardRenderer.BuildHitTestRects(placement).ToList();
            var keys = KeyboardRenderer.VisualKeys;

            int idxEnter = keys.ToList().FindIndex(k => k.Scancode == 0x1C);
            int idxStar = keys.ToList().FindIndex(k => k.Scancode == 0x2B);
            Assert.True(idxEnter >= 0 && idxStar >= 0);

            var rEnter = rects[idxEnter].Rect;
            var rStar = rects[idxStar].Rect;

            // Zone de chevauchement rectangulaire entre le bord droit de « * » et l'encoche basse d'Entrée ISO.
            Assert.True(rStar.right > rEnter.left, "témoin : les rectangles englobants de * et Entrée se chevauchent");
            int overlapX = (rEnter.left + rStar.right) / 2;
            int overlapY = (rStar.top + rStar.bottom) / 2;

            Assert.False(VirtualKeyboard.ContainsKeyPoint(keys[idxEnter], rEnter, overlapX, overlapY));
            Assert.Equal(idxStar, clavier.HitTestKeyIndex(overlapX, overlapY, cw, ch));

            // Audit v1.3.1 P2 : le hit-test mutualisé fonctionne aussi dans LessonsWindow.
            Assert.True(LessonsWindow.TryGetKeyboardTooltip(layout, placement, KeyboardRenderProfile.Full,
                new KeyboardRenderState(), overlapX, overlapY, out string starTip, out _));
            Assert.Contains("*", starTip, StringComparison.Ordinal);

            // Partie haute et branche droite basse appartiennent bien à Entrée ISO.
            Assert.Equal(idxEnter, clavier.HitTestKeyIndex(rEnter.left + 4, rEnter.top + 4, cw, ch));
            Assert.Equal(idxEnter, clavier.HitTestKeyIndex(rEnter.right - 4, rEnter.bottom - 4, cw, ch));
        }
        finally { BancCapture.Teardown(clavier); }
    }

    [Fact]
    public void Hide_ReinitialiseLeSurvolEtNeRafraichitPlusLInfobulleMasquee()
    {
        using var iso = new BancCapture.Isolation();
        var clavier = new VirtualKeyboard(LayoutLoader.LoadFromResource());
        try
        {
            clavier.Show();
            BancCapture.SetField(clavier, "_hoveredKeyIndex", 5);
            BancCapture.SetField(clavier, "_trackingMouse", true);
            clavier.Hide();

            Assert.Equal(-1, BancCapture.Field<int>(clavier, "_hoveredKeyIndex"));
            Assert.False(BancCapture.Field<bool>(clavier, "_trackingMouse"));
            // UpdateState fenêtre masquée reste sain et sans fuite.
            clavier.UpdateState(true, false, false, false, false, null);
            Assert.Equal(-1, BancCapture.Field<int>(clavier, "_hoveredKeyIndex"));
        }
        finally { BancCapture.Teardown(clavier); }
    }

    [Fact]
    public void Infobulles_TouchesContextuellesApostropheEtRafraichissementSurChangementDEtat()
    {
        using var iso = new BancCapture.Isolation();
        var layout = LayoutLoader.LoadFromResource();
        var clavier = new VirtualKeyboard(layout);
        try
        {
            var keys = KeyboardRenderer.VisualKeys;
            int idxShift = keys.ToList().FindIndex(k => k.Label == "Maj ⇧");
            int idxEnter = keys.ToList().FindIndex(k => k.Scancode == 0x1C);
            int idxKey2 = keys.ToList().FindIndex(k => k.Scancode == 0x03); // Base = é, Caps = É

            Assert.Equal(L.Keyboard_TooltipShift, clavier.GetTooltipTextForKeyIndex(idxShift));
            Assert.Equal(L.Keyboard_TooltipEnter, clavier.GetTooltipTextForKeyIndex(idxEnter));

            // Trouver la touche et la couche qui portent « ’ » (U+2019, surcharge CharNamesOverride).
            var slotApo = layout.Keys.Values
                .SelectMany(k => new (uint Sc, bool Shift, bool AltGr, string? Out)[]
                {
                    (k.Scancode, false, false, k.Base),
                    (k.Scancode, true, false, k.Shift),
                    (k.Scancode, false, true, k.AltGr),
                    (k.Scancode, true, true, k.ShiftAltGr),
                })
                .First(s => s.Out == "’");
            int idxApo = keys.ToList().FindIndex(k => k.Scancode == slotApo.Sc);
            Assert.True(idxApo >= 0);
            clavier.UpdateState(slotApo.Shift, slotApo.AltGr, false, false, false, null);
            Assert.Equal("APOSTROPHE TYPOGRAPHIQUE", clavier.GetTooltipTextForKeyIndex(idxApo));
            L.Language = "en";
            Assert.Equal("TYPOGRAPHIC APOSTROPHE", clavier.GetTooltipTextForKeyIndex(idxApo));
            L.Language = "fr";

            // Survol maintenu sur la touche « é » puis activation de Verr. Maj. : l'infobulle suit sans bouger la souris.
            clavier.UpdateState(false, false, false, false, false, null);
            BancCapture.SetField(clavier, "_hoveredKeyIndex", idxKey2);
            string avant = clavier.GetTooltipTextForKeyIndex(idxKey2);
            clavier.UpdateState(false, false, false, false, capsLock: true, deadKey: null);
            string apres = clavier.GetTooltipTextForKeyIndex(idxKey2);
            Assert.NotEqual(avant, apres);
            Assert.Contains("MAJUSCULE", apres, StringComparison.OrdinalIgnoreCase);
        }
        finally { BancCapture.Teardown(clavier); }
    }

    // ── 3. Bandeau couche verrouillée vs touche morte ───────────────────────

    [Theory]
    [InlineData("fr", "attend la touche suivante", "est verrouillée")]
    [InlineData("en", "waits for the next key", "is locked")]
    public void Bandeau_DistingueCoucheVerrouilleeDeToucheMorteEnAttente(
        string lang, string fragmentToucheMorte, string fragmentCoucheVerrouillee)
    {
        L.Language = lang;
        using var iso = new BancCapture.Isolation();
        var clavier = new VirtualKeyboard(LayoutLoader.LoadFromResource());
        try
        {
            clavier.UpdateState(false, false, false, false, false, "dk_greek", layerLocked: false);
            string attente = BannerText(clavier);
            Assert.Contains(fragmentToucheMorte, attente, StringComparison.Ordinal);
            Assert.DoesNotContain(fragmentCoucheVerrouillee, attente, StringComparison.Ordinal);

            clavier.UpdateState(false, false, false, false, false, "dk_greek", layerLocked: true);
            string verrou = BannerText(clavier);
            Assert.Contains(fragmentCoucheVerrouillee, verrou, StringComparison.Ordinal);
            Assert.DoesNotContain(fragmentToucheMorte, verrou, StringComparison.Ordinal);
        }
        finally { BancCapture.Teardown(clavier); }
    }

    // ── 4. Consultation en pause / désactivation / suspension ───────────────

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    public void ClavierVirtuel_ConsultableApresAccordHorsChampMotDePasse(bool accord, bool securise, bool attendu) =>
        Assert.Equal(attendu, TrayApplication.CanOpenVirtualKeyboard(accord, securise));

    [Fact]
    public void Bandeau_AfficheEtatPauseDesactiveEtSuspensionEnConsultationSeule()
    {
        using var iso = new BancCapture.Isolation();
        var clavier = new VirtualKeyboard(LayoutLoader.LoadFromResource());
        try
        {
            Assert.Equal(VirtualKeyboard.InactiveMode.None,
                VirtualKeyboard.InactiveModeFor(true, false, CompatibilitySuspendReason.None, false, true));
            Assert.Equal(VirtualKeyboard.InactiveMode.Paused,
                VirtualKeyboard.InactiveModeFor(false, false, CompatibilitySuspendReason.None, true, true));
            Assert.Equal(VirtualKeyboard.InactiveMode.Disabled,
                VirtualKeyboard.InactiveModeFor(false, false, CompatibilitySuspendReason.None, false, false));
            Assert.Equal(VirtualKeyboard.InactiveMode.SuspendedAntiCheat,
                VirtualKeyboard.InactiveModeFor(false, true, CompatibilitySuspendReason.AntiCheat, false, true));

            clavier.UpdateState(false, false, false, false, false, null, inactiveMode: VirtualKeyboard.InactiveMode.Paused);
            Assert.Contains("En pause", BannerText(clavier), StringComparison.Ordinal);
            Assert.Contains("consultation seule", BannerText(clavier), StringComparison.Ordinal);

            clavier.UpdateState(false, false, false, false, false, null, inactiveMode: VirtualKeyboard.InactiveMode.SuspendedAntiCheat);
            Assert.Contains(L.TrayClarity_ReasonAntiCheat, BannerText(clavier), StringComparison.Ordinal);

            L.Language = "en";
            Assert.Contains(L.TrayClarity_ReasonAntiCheat, BannerText(clavier), StringComparison.Ordinal);
            Assert.Contains("display only", BannerText(clavier), StringComparison.Ordinal);

            // Les lignes d'état du menu ne prétendent plus que le clavier virtuel est indisponible.
            L.Language = "fr";
            Assert.DoesNotContain("clavier virtuel", L.TrayClarity_MenuStatePaused, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("clavier virtuel", L.TrayClarity_MenuStateDisabled, StringComparison.OrdinalIgnoreCase);
            L.Language = "en";
            Assert.DoesNotContain("virtual keyboard", L.TrayClarity_MenuStatePaused, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("virtual keyboard", L.TrayClarity_MenuStateDisabled, StringComparison.OrdinalIgnoreCase);
        }
        finally { BancCapture.Teardown(clavier); }
    }

    // ── 5. Opacité réglable via menu système + persistance + W22 ────────────

    [Theory]
    [InlineData(100, 100, 255)]
    [InlineData(80, 80, 204)]
    [InlineData(60, 60, 153)]
    [InlineData(42, 100, 255)]
    [InlineData(0, 100, 255)]
    public void Opacite_NormalisationEtAlpha(int entree, int attenduPct, byte attenduAlpha)
    {
        Assert.Equal(attenduPct, ConfigManager.NormalizeVirtualKeyboardOpacity(entree));
        Assert.Equal(attenduAlpha, VirtualKeyboard.OpacityAlpha(entree));
    }

    [Fact]
    public void Opacite_MenuSystemePersisteEtPreserveW22()
    {
        using var iso = new BancCapture.Isolation();
        Assert.Equal(100, ConfigManager.VirtualKeyboardOpacity);

        var clavier = new VirtualKeyboard(LayoutLoader.LoadFromResource());
        try
        {
            IntPtr hwnd = BancCapture.Handle(clavier);
            long exStyle = GetWindowLongPtrW(hwnd, GWL_EXSTYLE).ToInt64();
            Assert.True((exStyle & Win32.WS_EX_LAYERED) != 0, "WS_EX_LAYERED attendu pour l'opacité");
            Assert.True((exStyle & Win32.WS_EX_NOACTIVATE) != 0, "W22 : WS_EX_NOACTIVATE doit rester posé");
            Assert.True(VirtualKeyboard.ShowsArrowCursor(1));

            Win32.SendMessageW(hwnd, Win32.WM_SYSCOMMAND, (IntPtr)VirtualKeyboard.SC_OPACITY_80, IntPtr.Zero);
            Assert.Equal(80, clavier.OpacityPercent);
            Assert.Equal(80, ConfigManager.VirtualKeyboardOpacity);

            IntPtr hSysMenu = Win32.GetSystemMenu(hwnd, false);
            Assert.NotEqual(IntPtr.Zero, hSysMenu);
            Assert.True((GetMenuState(hSysMenu, VirtualKeyboard.SC_OPACITY_80, MF_BYCOMMAND) & MF_CHECKED) != 0);
            Assert.Equal(0u, GetMenuState(hSysMenu, VirtualKeyboard.SC_OPACITY_100, MF_BYCOMMAND) & MF_CHECKED);

            Win32.SendMessageW(hwnd, Win32.WM_SYSCOMMAND, (IntPtr)VirtualKeyboard.SC_OPACITY_60, IntPtr.Zero);
            Assert.Equal(60, clavier.OpacityPercent);
            Assert.Equal(60, ConfigManager.VirtualKeyboardOpacity);
        }
        finally { BancCapture.Teardown(clavier); }

        // Audit v1.3.1 P1-21 : vraie persistance disque (Flush + relecture depuis le fichier JSON).
        ConfigManager.Flush();
        string configPath = (string)typeof(ConfigManager)
            .GetField("_configPath", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!
            .GetValue(null)!;
        ConfigManager.OverrideConfigPathForTests(configPath);
        Assert.Equal(60, ConfigManager.VirtualKeyboardOpacity);

        // Réouverture : l'opacité 60 % est relue depuis la configuration disque.
        var clavier2 = new VirtualKeyboard(LayoutLoader.LoadFromResource());
        try
        {
            Assert.Equal(60, clavier2.OpacityPercent);
        }
        finally { BancCapture.Teardown(clavier2); }
    }
}
