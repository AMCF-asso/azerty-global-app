using System.Reflection;
using AZERTYGlobal;
using Xunit;

namespace AZERTYGlobal.Tests;

/// <summary>
/// Audit du 25/11/2026 (idéateurs, synthèse n° 2), corrigé en 1.3.1 : « Désactiver » et
/// « Pause jusqu'à demain » vivaient en mémoire seulement (<c>_enabled</c>, <c>_pauseUntilUtc</c>) ;
/// après une fermeture de session, un redémarrage ou une relance après mise à jour du Store, le
/// remappage revenait sans que l'utilisateur l'ait demandé.
///
/// Le relancement est joué ainsi : le premier tray agit par ses vraies commandes de menu
/// (WM_COMMAND), la configuration est écrite (Flush, ce que fait la fermeture) puis relue
/// depuis le disque ; un second tray non initialisé reçoit l'état que lui donnent ses
/// initialiseurs (accord lu, actif), puis <c>RestorePersistedState</c>, que le constructeur
/// appelle après <c>LoadAndStart</c> depuis 1.3.1 (avant, rien : le test le joue tel quel).
/// </summary>
public sealed class Audit20261125PauseRelancementTests
{
    private const int IdmPauseMorning = 1048;   // TrayApplication.IDM_PAUSE_MORNING

    private static void Commande(Win32.WNDPROC wndProc, int id) =>
        wndProc(OutilsTray130.Fenetre, Win32.WM_COMMAND, (IntPtr)id, IntPtr.Zero);

    /// <summary>Écrit la configuration et la relit depuis le disque, comme un nouveau processus.</summary>
    private static void FermerEtRelire()
    {
        ConfigManager.Flush();
        string chemin = (string)typeof(ConfigManager)
            .GetField("_configPath", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
        ConfigManager.OverrideConfigPathForTests(chemin);
    }

    /// <summary>Tray relancé : initialiseurs (accord, actif), puis la restauration du constructeur.</summary>
    private static (TrayApplication Tray, FauxTrayShell Faux) Relancer(KeyboardHook hook)
    {
        var (tray, faux, _) = OutilsTray130.Tray();
        BancCapture.SetField(tray, "_hook", hook);
        BancCapture.SetField(tray, "_activationConsent", ConfigManager.ActivationConsent);
        BancCapture.SetField(tray, "_enabled", ConfigManager.ActivationConsent);
        // Avant 1.3.1 le constructeur ne restaurait rien : les initialiseurs faisaient tout l'état.
        if (typeof(TrayApplication).GetMethod("RestorePersistedState", BindingFlags.Instance | BindingFlags.NonPublic) != null)
            OutilsTray130.Appeler(tray, "RestorePersistedState");
        return (tray, faux);
    }

    [Fact]
    public void Desactiver_SurvitAuRelancement()
    {
        using var iso = new BancCapture.Isolation();
        using var banc = new BancFrappe(asyncLogique: false);
        ConfigManager.SetNotifications(false);
        ConfigManager.AcceptActivation();
        var (tray, _, wndProc) = OutilsTray130.Tray();
        OutilsTray130.ActiverAvecHook(tray, banc.Hook);

        Commande(wndProc, OutilsTray130.IdmToggle);                // « Désactiver »
        Assert.False(OutilsTray130.Actif(tray));                    // témoin : la commande agit

        FermerEtRelire();
        var (relance, _) = Relancer(banc.Hook);

        Assert.False(OutilsTray130.Actif(relance), "« Désactiver » oublié au relancement : le remappage est revenu seul");
    }

    [Fact]
    public void PauseJusquADemain_SurvitAuRelancement()
    {
        using var iso = new BancCapture.Isolation();
        using var banc = new BancFrappe(asyncLogique: false);
        ConfigManager.SetNotifications(false);
        ConfigManager.AcceptActivation();
        var (tray, _, wndProc) = OutilsTray130.Tray();
        OutilsTray130.ActiverAvecHook(tray, banc.Hook);

        Commande(wndProc, IdmPauseMorning);                          // « Pause jusqu'à demain »
        Assert.True(OutilsTray130.EnPause(tray));                    // témoin : la commande agit
        var echeance = BancCapture.Field<DateTimeOffset?>(tray, "_pauseUntilUtc")!.Value;

        FermerEtRelire();
        var (relance, faux) = Relancer(banc.Hook);

        Assert.True(OutilsTray130.EnPause(relance), "« Pause jusqu'à demain » oubliée au relancement : le remappage est revenu seul");
        var restauree = BancCapture.Field<DateTimeOffset?>(relance, "_pauseUntilUtc")!.Value;
        Assert.True((restauree - echeance).Duration() < TimeSpan.FromSeconds(1), $"échéance {echeance:o} devenue {restauree:o}");
        Assert.Contains(OutilsTray130.TimerPause, faux.Minuteries);  // la pause finira d'elle-même
        Assert.True(OutilsTray130.Actif(relance));                   // M3.1 I1 : pause ⇒ actif
    }

    // ── Gardes du correctif 1.3.1 ──

    [Fact]
    public void Reactiver_PuisRelancer_RedemarreActif()
    {
        using var iso = new BancCapture.Isolation();
        using var banc = new BancFrappe(asyncLogique: false);
        ConfigManager.SetNotifications(false);
        ConfigManager.AcceptActivation();
        var (tray, _, wndProc) = OutilsTray130.Tray();
        OutilsTray130.ActiverAvecHook(tray, banc.Hook);

        Commande(wndProc, OutilsTray130.IdmToggle);                  // désactiver
        Commande(wndProc, OutilsTray130.IdmToggle);                  // réactiver
        Assert.True(OutilsTray130.Actif(tray));

        FermerEtRelire();
        var (relance, _) = Relancer(banc.Hook);

        Assert.True(OutilsTray130.Actif(relance));
        Assert.False(OutilsTray130.EnPause(relance));
        Assert.DoesNotContain("userDisabled", File.ReadAllText(CheminConfig()));   // réactivé : la clé est retirée
    }

    [Fact]
    public void PauseArretee_PuisRelancer_PasDePause()
    {
        using var iso = new BancCapture.Isolation();
        using var banc = new BancFrappe(asyncLogique: false);
        ConfigManager.SetNotifications(false);
        ConfigManager.AcceptActivation();
        var (tray, _, wndProc) = OutilsTray130.Tray();
        OutilsTray130.ActiverAvecHook(tray, banc.Hook);

        Commande(wndProc, OutilsTray130.IdmPause15);
        Assert.True(OutilsTray130.EnPause(tray));
        OutilsTray130.Appeler(tray, "StopPause", false);             // « Reprendre maintenant »
        Assert.False(OutilsTray130.EnPause(tray));

        FermerEtRelire();
        var (relance, faux) = Relancer(banc.Hook);

        Assert.False(OutilsTray130.EnPause(relance));
        Assert.DoesNotContain(OutilsTray130.TimerPause, faux.Minuteries);
        Assert.True(OutilsTray130.Actif(relance));
    }

    [Fact]
    public void DesactiveAvecUnePauseRestee_RedemarreDesactiveSansPause()
    {
        using var iso = new BancCapture.Isolation();
        using var banc = new BancFrappe(asyncLogique: false);
        ConfigManager.SetNotifications(false);
        ConfigManager.AcceptActivation();
        ConfigManager.SetUserDisabled(true);
        ConfigManager.SetPauseUntilUtc(DateTimeOffset.UtcNow.AddHours(1));   // état incohérent (écrit à la main)

        FermerEtRelire();
        var (relance, _) = Relancer(banc.Hook);

        Assert.False(OutilsTray130.Actif(relance));
        Assert.False(OutilsTray130.EnPause(relance), "M3.1 I1 : en pause alors que désactivé");
        Assert.Null(ConfigManager.PauseUntilUtc);
    }

    [Fact]
    public void SansAccord_RienNEstRestaure()
    {
        using var iso = new BancCapture.Isolation();
        using var banc = new BancFrappe(asyncLogique: false);
        ConfigManager.SetUserDisabled(true);
        ConfigManager.SetPauseUntilUtc(DateTimeOffset.UtcNow.AddHours(1));

        FermerEtRelire();
        var (relance, faux) = Relancer(banc.Hook);

        Assert.False(OutilsTray130.EnPause(relance));
        Assert.DoesNotContain(OutilsTray130.TimerPause, faux.Minuteries);
    }

    [Theory]
    [InlineData(-1, false)]          // échue pendant que l'app était fermée
    [InlineData(0, false)]           // échéance = maintenant
    [InlineData(1, true)]
    [InlineData(24 * 60, true)]      // « jusqu'à demain » au plus long
    [InlineData(24 * 60 + 1, false)] // au-delà de la plus longue pause : heure remise, valeur forgée
    public void PauseToRestore_GardeSeulementUneEcheanceFutureEtPlausible(int minutes, bool gardee)
    {
        var now = new DateTimeOffset(2026, 11, 26, 20, 0, 0, TimeSpan.Zero);
        var stored = now.AddMinutes(minutes);
        Assert.Equal(gardee ? stored : null, TrayApplication.PauseToRestore(stored, now));
        Assert.Null(TrayApplication.PauseToRestore(null, now));
    }

    [Theory]
    [InlineData("\"pas une date\"")]
    [InlineData("42")]
    public void EcheanceIllisible_VautPasDePause(string valeur)
    {
        using var iso = new BancCapture.Isolation();
        File.WriteAllText(CheminConfig(), "{\"appLanguage\":\"fr\",\"pauseUntilUtc\":" + valeur + "}");
        ConfigManager.OverrideConfigPathForTests(CheminConfig());
        Assert.Null(ConfigManager.PauseUntilUtc);
    }

    private static string CheminConfig() => (string)typeof(ConfigManager)
        .GetField("_configPath", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
}
