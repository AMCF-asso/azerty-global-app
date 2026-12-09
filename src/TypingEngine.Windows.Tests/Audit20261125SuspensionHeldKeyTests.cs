namespace TypingEngine.Windows.Tests;

/// <summary>
/// Audit du 25/11/2026 (idéateurs, synthèse n° 5 ; inversion F1) : pendant une suspension imposée
/// (P2 : PassThroughAll sans raccourcis — anti-triche, accès distant, premier plan inconnu), le
/// rappel sort en KeyboardHook.cs:424-429, avant l'entretien de _keysDownSeen (:466) et de
/// _shortcutKeysHeld (:476). Une touche enfoncée avant la suspension et relâchée pendant reste
/// « tenue » pour le hook ; la reprise (ApplyHookState : PassThroughAll faux, puis SyncState du
/// moteur, TrayApplication.cs:663-688) ne vide pas ces tables.
///
/// Comportement attendu : après la reprise, le nouvel appui de la touche est un appui neuf.
/// Rouge = défaut confirmé. Banc : BancRegles130Hook (Regles130MoteurTests.cs), sans hook réel.
/// </summary>
public sealed class Audit20261125SuspensionHeldKeyTests
{
    private const short Enfoncee = unchecked((short)0x8000);

    private static void RelacherCtrlMaj(BancRegles130Hook banc)
    {
        banc.Api.AsyncKeyStateScript[(int)BancRegles130Hook.VK_LCONTROL] = 0;
        banc.Api.AsyncKeyStateScript[(int)BancRegles130Hook.VK_LSHIFT] = 0;
        banc.Rappel(BancRegles130Hook.VK_LSHIFT, BancRegles130Hook.SC_LSHIFT, BancRegles130Hook.WM_KEYUP);
        banc.Rappel(BancRegles130Hook.VK_LCONTROL, BancRegles130Hook.SC_LCONTROL, BancRegles130Hook.WM_KEYUP);
    }

    private static void Reprise(BancRegles130Hook banc)
    {
        // Ce que fait ApplyHookState(syncWhenActive: true) au retour d'une application ordinaire.
        banc.Hook.PassThroughAll = false;
        banc.Hook.ShortcutsWhilePassThrough = false;
        banc.Hook.Enabled = true;
        banc.Mapper.SyncState();
        banc.Evenements.Clear();
        banc.Api.SendInputCalls.Clear();
    }

    private static long AppuiW(BancRegles130Hook banc) =>
        banc.Rappel(BancRegles130Hook.VK_W, BancRegles130Hook.SC_W, BancRegles130Hook.WM_KEYDOWN);

    private static long RelacheW(BancRegles130Hook banc) =>
        banc.Rappel(BancRegles130Hook.VK_W, BancRegles130Hook.SC_W, BancRegles130Hook.WM_KEYUP);

    // ── Cas (a) : W servi en raccourci (Ctrl+Maj+W), relâché pendant la suspension ──

    /// <summary>Témoin (a) : sans suspension, l'appui suivant de W, seul, passe (rendu 0).</summary>
    [Fact]
    public void Temoin_a_RaccourciRelacheHorsSuspension_AppuiSuivantPasse()
    {
        using var banc = new BancRegles130Hook();
        banc.CtrlMaj();
        Assert.Equal(1, AppuiW(banc));
        Assert.Equal(new[] { "recherche" }, banc.Evenements);
        RelacheW(banc);
        RelacherCtrlMaj(banc);
        Reprise(banc);

        long rendu = AppuiW(banc);

        Assert.Equal(0, rendu);
        Assert.Contains("appui 2C", banc.Evenements);
    }

    /// <summary>
    /// (a) Raccourci servi, suspension, relâches de W, Ctrl et Maj pendant la suspension, reprise,
    /// puis W seul : il ne doit pas être avalé (passage natif rendu 0, ou caractère émis).
    /// </summary>
    [Fact]
    public void A_RaccourciRelachePendantSuspension_AppuiApresReprise_NEstPasAvale()
    {
        using var banc = new BancRegles130Hook();
        banc.CtrlMaj();
        Assert.Equal(1, AppuiW(banc));
        Assert.Equal(new[] { "recherche" }, banc.Evenements);

        banc.Hook.PassThroughAll = true;          // P2
        Assert.False(banc.Hook.ShortcutsWhilePassThrough);
        Assert.Equal(0, RelacheW(banc));          // sortie :424-429, la relâche passe sans toucher aux tables
        RelacherCtrlMaj(banc);
        Reprise(banc);

        long rendu = AppuiW(banc);

        bool avale = rendu != 0 && banc.Api.SendInputCalls.Count == 0;
        Assert.False(avale,
            $"W avalé après la reprise : rappel rendu {rendu}, {banc.Api.SendInputCalls.Count} envoi(s), " +
            $"événements [{string.Join(", ", banc.Evenements)}]");
    }

    // ── Cas (b) : W enfoncé avant la suspension, relâché pendant, puis Ctrl+Maj+W après ──

    /// <summary>Témoin (b) : sans suspension, Ctrl+Maj+W ouvre la recherche.</summary>
    [Fact]
    public void Temoin_b_SansSuspension_CtrlMajW_OuvreLaRecherche()
    {
        using var banc = new BancRegles130Hook();
        Assert.Equal(0, AppuiW(banc));
        RelacheW(banc);
        Reprise(banc);
        banc.Api.AsyncKeyStateScript[(int)BancRegles130Hook.VK_LCONTROL] = Enfoncee;
        banc.Api.AsyncKeyStateScript[(int)BancRegles130Hook.VK_LSHIFT] = Enfoncee;
        banc.CtrlMaj();

        Assert.Equal(1, AppuiW(banc));
        Assert.Equal(new[] { "recherche" }, banc.Evenements);
    }

    /// <summary>
    /// (b) W enfoncé en P0, relâché en P2, reprise, puis Ctrl+Maj+W : la recherche doit s'ouvrir
    /// et la touche être bloquée (sinon Ctrl+Maj+W part vers l'application).
    /// </summary>
    [Fact]
    public void B_ToucheRelacheePendantSuspension_CtrlMajWApresReprise_OuvreLaRecherche()
    {
        using var banc = new BancRegles130Hook();
        Assert.Equal(0, AppuiW(banc));            // W passe (même lettre qu'en AZERTY Windows)
        banc.Hook.PassThroughAll = true;          // P2
        Assert.Equal(0, RelacheW(banc));
        Reprise(banc);
        banc.Api.AsyncKeyStateScript[(int)BancRegles130Hook.VK_LCONTROL] = Enfoncee;
        banc.Api.AsyncKeyStateScript[(int)BancRegles130Hook.VK_LSHIFT] = Enfoncee;
        banc.CtrlMaj();

        long rendu = AppuiW(banc);

        Assert.True(banc.Evenements.SequenceEqual(new[] { "recherche" }) && rendu == 1,
            $"Ctrl+Maj+W après la reprise : rappel rendu {rendu}, événements [{string.Join(", ", banc.Evenements)}], " +
            $"{banc.Api.SendInputCalls.Count} envoi(s) vers l'application");
    }

    // ── Garde du correctif 1.3.1 : un appui pendant la suspension reste un appui en cours ──

    /// <summary>
    /// (c) W enfoncé pendant la suspension et encore tenu à la reprise ; Ctrl+Maj enfoncés, la
    /// répétition de W n'est pas un appui neuf : elle ne doit pas ouvrir la recherche (même règle
    /// que hors suspension, M1.4 I1).
    /// </summary>
    [Fact]
    public void C_ToucheEnfonceePendantSuspension_RepetitionApresReprise_NOuvrePasLaRecherche()
    {
        using var banc = new BancRegles130Hook();
        banc.Hook.PassThroughAll = true;          // P2
        Assert.Equal(0, AppuiW(banc));
        Reprise(banc);
        banc.Api.AsyncKeyStateScript[(int)BancRegles130Hook.VK_LCONTROL] = Enfoncee;
        banc.Api.AsyncKeyStateScript[(int)BancRegles130Hook.VK_LSHIFT] = Enfoncee;
        banc.CtrlMaj();

        AppuiW(banc);                             // répétition automatique de W

        Assert.DoesNotContain("recherche", banc.Evenements);
    }

    /// <summary>
    /// (d) Raccourci servi, suspension pendant que W reste tenu (répétitions en P2), reprise :
    /// la répétition suivante reste au raccourci (absorbée, AFH-3), sans le redéclencher.
    /// </summary>
    [Fact]
    public void D_RaccourciTenuPendantSuspension_RepetitionApresReprise_ResteAbsorbee()
    {
        using var banc = new BancRegles130Hook();
        banc.CtrlMaj();
        Assert.Equal(1, AppuiW(banc));
        banc.Hook.PassThroughAll = true;          // P2
        AppuiW(banc);                             // répétition pendant la suspension
        Reprise(banc);
        banc.CtrlMaj();

        Assert.Equal(1, AppuiW(banc));            // répétition après la reprise
        Assert.Empty(banc.Evenements);
    }
}
