using System.Reflection;
using System.Runtime.InteropServices;
using TypingEngine.Windows;
using Xunit;

namespace AZERTYGlobal.Tests;

/// <summary>
/// Témoins comportementaux des correctifs applicatifs v1.3.1 (P1-1, P1-6, P1-7, P1-8, P1-9,
/// P2 tray/notifications, persistance disque réelle et comportement Win32 réel).
/// </summary>
public class Audit131CorrectifsAppTests
{
    private const BindingFlags StaticPrivate = BindingFlags.Static | BindingFlags.NonPublic;
    private const BindingFlags InstancePrivate = BindingFlags.Instance | BindingFlags.NonPublic;
    private const int GWL_EXSTYLE = -20;

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtrW(IntPtr hWnd, int nIndex);

    // ── P1-1 : recherche servie et cohérente, gardée par accord/activation/pause ──

    [Theory]
    [InlineData(CompatibilitySuspendReason.ElevatedForeground, true)]
    [InlineData(CompatibilitySuspendReason.NonFrenchLayout, true)]
    public void P1_1_RechercheEtRaccourcisRestentCoherentsPourLesNouveauxMotifs(
        CompatibilitySuspendReason reason, bool expected)
    {
        var serve = typeof(TrayApplication).GetMethod("ShouldServeSearchWhileBlocked", StaticPrivate)!;
        var detect = typeof(TrayApplication).GetMethod("ShouldDetectShortcutsWhileBlocked", StaticPrivate)!;

        bool canServe = (bool)serve.Invoke(null, new object[] { true, reason })!;
        bool canDetect = (bool)detect.Invoke(null, new object[] { false, true, reason })!;

        Assert.Equal(expected, canServe);
        Assert.Equal(canDetect, canServe);
    }

    [Fact]
    public void P1_1_IsUserOverrideSuspension_ExigeAccordActivationEtHorsPause()
    {
        using var iso = new BancCapture.Isolation();
        var (tray, _, _) = OutilsTray130.Tray();
        var api = new TypingEngine.Windows.Testing.MockWin32Api { ScriptedProcessName = "notepad.exe" };
        var host = new TypingEngine.Windows.Testing.TestWindowsTypingHost();
        host.SetCompatibilityOverride("notepad.exe", "forceOff");
        using var monitor = new ForegroundMonitor(api, IntPtr.Zero, host);

        BancCapture.SetField(tray, "_foregroundMonitor", monitor);
        BancCapture.SetField(tray, "_suspendedForCompatibility", true);
        BancCapture.SetField(tray, "_activationConsent", true);
        BancCapture.SetField(tray, "_enabled", true);

        var prop = typeof(TrayApplication).GetProperty("IsUserOverrideSuspension", InstancePrivate)!;
        Assert.True((bool)prop.GetValue(tray)!);

        // Désactivé → faux
        BancCapture.SetField(tray, "_enabled", false);
        Assert.False((bool)prop.GetValue(tray)!);

        // En pause → faux
        BancCapture.SetField(tray, "_enabled", true);
        BancCapture.SetField(tray, "_pauseUntilUtc", (DateTimeOffset?)DateTimeOffset.UtcNow.AddMinutes(10));
        Assert.False((bool)prop.GetValue(tray)!);

        // Sans accord → faux
        BancCapture.SetField(tray, "_pauseUntilUtc", (DateTimeOffset?)null);
        BancCapture.SetField(tray, "_activationConsent", false);
        Assert.False((bool)prop.GetValue(tray)!);
    }

    // ── P1-6 : clic bulle suspension crée Paramètres + ShowBalloon n'arme pas si off ──

    [Fact]
    public void P1_6_ShowBalloon_NotificationsCoupees_NArmePasPendingBalloon()
    {
        using var iso = new BancCapture.Isolation();
        ConfigManager.SetNotifications(false);
        var (tray, faux, _) = OutilsTray130.Tray();
        BancCapture.SetField(tray, "_wasEnabledBeforeAutoDisable", true);

        BancCapture.Call(tray, "AnnounceSuspension", CompatibilitySuspendReason.UserOverride, "notepad.exe", "Notepad");

        Assert.Equal("None", OutilsTray130.Pendante(tray));
        Assert.Null(BancCapture.Field<string?>(tray, "_suspensionBalloonProcess"));
        Assert.Equal(0, OutilsTray130.Modifs(faux));
    }

    [Fact]
    public void P1_6_ClicBulleSuspension_CreeParametresEtOuvreOngletApplications()
    {
        using var iso = new BancCapture.Isolation();
        ConfigManager.SetNotifications(true);
        var (tray, faux, wndProc) = OutilsTray130.Tray();
        faux.IconePresente = true;
        BancCapture.SetField(tray, "_wasEnabledBeforeAutoDisable", true);

        BancCapture.Call(tray, "AnnounceSuspension", CompatibilitySuspendReason.UserOverride, "notepad.exe", "Notepad");
        Assert.Equal("Suspension", OutilsTray130.Pendante(tray));
        Assert.Null(BancCapture.Field<SettingsWindow?>(tray, "_settings"));

        SettingsWindow? created = null;
        try
        {
            wndProc(OutilsTray130.Fenetre, OutilsTray130.WmTrayIcon, IntPtr.Zero, (IntPtr)OutilsTray130.NinBalloonUserClick);
            created = BancCapture.Field<SettingsWindow?>(tray, "_settings");
            Assert.NotNull(created);
            Assert.Equal("Applications", BancCapture.Field<object>(created!, "_activeTab")!.ToString());
            Assert.Null(BancCapture.Field<string?>(tray, "_suspensionBalloonProcess"));
        }
        finally
        {
            if (created != null) BancCapture.Teardown(created);
        }
    }

    // ── P1-7 : repli %LocalAppData% unifié (config.json + error.log + stats + leçons) ──

    [Fact]
    public void P1_7_ConfigManager_RepliLocalAppDataUnifieQuandDossierExeLectureSeule()
    {
        const string baseDir = @"C:\Program Files\AZERTY Global";
        const string localAppData = @"C:\Users\Test\AppData\Local";
        string expectedLocal = Path.Combine(localAppData, ProductIdentity.ConfigFolderName);

        Assert.Equal(expectedLocal, ConfigManager.ResolveDataDirectoryFor(true, baseDir, localAppData, _ => true));
        Assert.Equal(expectedLocal, ConfigManager.ResolveDataDirectoryFor(false, baseDir, localAppData, _ => false));
        Assert.Equal(baseDir, ConfigManager.ResolveDataDirectoryFor(false, baseDir, localAppData, _ => true));
    }

    // ── P1-8 : pastille de couche réellement WS_EX_LAYERED | WS_EX_TRANSPARENT et bornée ──

    [Fact]
    public void P1_8_LayerIndicatorWindow_PossedeWsExLayeredEtTransparentEtFiltreRcCaretNul()
    {
        using var indicator = new LayerIndicatorWindow();
        IntPtr hwnd = BancCapture.Field<IntPtr>(indicator, "_hWnd");
        Assert.NotEqual(IntPtr.Zero, hwnd);

        long exStyle = GetWindowLongPtrW(hwnd, GWL_EXSTYLE).ToInt64();
        Assert.True((exStyle & Win32.WS_EX_LAYERED) != 0, "WS_EX_LAYERED manquant sur LayerIndicatorWindow");
        Assert.True((exStyle & Win32.WS_EX_TRANSPARENT) != 0, "WS_EX_TRANSPARENT manquant sur LayerIndicatorWindow");

        Assert.False(LayerIndicatorWindow.HasValidCaretRect(default));
        Assert.True(LayerIndicatorWindow.HasValidCaretRect(new TypingEngine.Windows.Win32.RECT { left = 10, top = 20, right = 11, bottom = 36 }));

        var work = new Win32.RECT { left = 0, top = 0, right = 1920, bottom = 1040 };
        var (cx, cy) = LayerIndicatorWindow.ClampToWorkArea(1900, 1025, 120, 32, work);
        Assert.Equal(1800, cx);
        Assert.Equal(1008, cy);
    }

    // ── P1-9 : pause restaurée diffère sa bulle vers TIMER_STARTUP_BALLOON ──

    [Fact]
    public void P1_9_PauseRestauree_DiffereSaBulleJusquaTimerStartupBalloon()
    {
        using var iso = new BancCapture.Isolation();
        using var banc = new BancFrappe(asyncLogique: false);
        ConfigManager.SetNotifications(true);
        ConfigManager.AcceptActivation();
        ConfigManager.SetPauseUntilUtc(DateTimeOffset.UtcNow.AddHours(2));

        var (tray, faux, wndProc) = OutilsTray130.Tray();
        faux.IconePresente = true;
        OutilsTray130.ActiverAvecHook(tray, banc.Hook);

        OutilsTray130.Appeler(tray, "RestorePersistedState");
        Assert.True(OutilsTray130.EnPause(tray));
        // Aucune bulle immédiate avant TIMER_STARTUP_BALLOON.
        Assert.Empty(faux.Bulles);

        // Au déclenchement de TIMER_STARTUP_BALLOON (9040), la bulle de pause restaurée part.
        wndProc(OutilsTray130.Fenetre, Win32.WM_TIMER, (IntPtr)9040, IntPtr.Zero);
        Assert.Single(faux.Bulles);
        Assert.Equal(L.Tray_PausedForDuration, faux.Bulles[0].Texte);
    }

    // ── P2 : QUNS_NOT_PRESENT / QUNS_QUIET_TIME, OnToggle garde VK ouvert ──

    [Theory]
    [InlineData(Win32.QUNS_NOT_PRESENT, false)]
    [InlineData(Win32.QUNS_BUSY, false)]
    [InlineData(Win32.QUNS_RUNNING_D3D_FULL_SCREEN, false)]
    [InlineData(Win32.QUNS_PRESENTATION_MODE, false)]
    [InlineData(Win32.QUNS_QUIET_TIME, false)]
    [InlineData(Win32.QUNS_ACCEPTS_NOTIFICATIONS, true)]
    [InlineData(Win32.QUNS_APP, true)]
    public void P2_IsNotificationStateAvailable_FiltreAbsencePleinEcranEtHeuresCalmes(int state, bool expected)
    {
        Assert.Equal(expected, Win32TrayShell.IsNotificationStateAvailable(state));
    }

    [Fact]
    public void P2_OnToggleDesactiver_GardeClavierVirtuelOuvertEnConsultationSeule()
    {
        using var iso = new BancCapture.Isolation();
        using var banc = new BancFrappe(asyncLogique: false);
        ConfigManager.SetNotifications(false);
        ConfigManager.AcceptActivation();
        var (tray, _, wndProc) = OutilsTray130.Tray();
        OutilsTray130.ActiverAvecHook(tray, banc.Hook);
        BancCapture.SetField(tray, "_mapper", banc.Mapper);
        var vk = new VirtualKeyboard(LayoutLoader.LoadFromResource());
        try
        {
            BancCapture.SetField(tray, "_virtualKeyboard", vk);
            vk.Show();
            Assert.True(vk.IsVisible);

            wndProc(OutilsTray130.Fenetre, Win32.WM_COMMAND, (IntPtr)OutilsTray130.IdmToggle, IntPtr.Zero);
            Assert.False(OutilsTray130.Actif(tray));
            Assert.True(vk.IsVisible, "Désactiver ne doit plus fermer le clavier virtuel consultable");
        }
        finally
        {
            BancCapture.Teardown(vk);
        }
    }

    // ── A2 : CharacterSearch reste ouverte pendant _inserting (vrai comportement Win32) ──

    [Fact]
    public void A2_CharacterSearch_ResteOuverteSurWmActivateInactifPendantInsertion()
    {
        using var iso = new BancCapture.Isolation();
        var service = new TextInsertionService(_ => new TextEmissionResult(2, 2));
        var search = new CharacterSearch(service);
        try
        {
            search.Show();
            Assert.True(search.IsVisible);
            IntPtr hwnd = BancCapture.Field<IntPtr>(search, "_hWnd");

            // Pendant _inserting = true, WM_ACTIVATE(WA_INACTIVE) ne masque PAS la fenêtre.
            BancCapture.SetField(search, "_inserting", true);
            Win32.SendMessageW(hwnd, Win32.WM_ACTIVATE, IntPtr.Zero, IntPtr.Zero);
            Assert.True(search.IsVisible);

            // Hors insertion, WM_ACTIVATE(WA_INACTIVE) la masque normalement.
            BancCapture.SetField(search, "_inserting", false);
            Win32.SendMessageW(hwnd, Win32.WM_ACTIVATE, IntPtr.Zero, IntPtr.Zero);
            Assert.False(search.IsVisible);
        }
        finally
        {
            BancCapture.Teardown(search);
        }
    }

    // ── A4 : LessonTypingSession.NeedsBackspaceCorrection en fin de ligne ──

    [Fact]
    public void A4_ModeSouple_FauteEnMilieuPuisFinDeLigne_SignaleRetourArriere()
    {
        var exercise = new LessonExercise("m", "l", 0, "practice", "Tape", "abc", LessonTypingMode.Flexible);
        var session = new LessonTypingSession(exercise);

        session.TypeChar('x'); // faute au début
        Assert.True(session.NeedsBackspaceCorrection);

        session.TypeChar('b'); // bonne lettre ensuite, ligne non finie
        Assert.False(session.NeedsBackspaceCorrection);

        session.TypeChar('c'); // fin de ligne atteinte avec faute antérieure
        Assert.False(session.IsLineComplete);
        Assert.True(session.NeedsBackspaceCorrection);
    }

    // ── P0-5 / P1-21 : persistance DISQUE réelle de SuspendOnNonFrenchLayout ──

    [Fact]
    public void P0_5_ConfigManager_PersisteSuspendOnNonFrenchLayoutSurDisque()
    {
        using var iso = new BancCapture.Isolation();
        string path = (string)typeof(ConfigManager).GetField("_configPath", StaticPrivate)!.GetValue(null)!;
        Assert.False(ConfigManager.SuspendOnNonFrenchLayout);

        ConfigManager.SetSuspendOnNonFrenchLayout(true);
        ConfigManager.Flush();
        ConfigManager.OverrideConfigPathForTests(path); // recharge réellement depuis le disque
        Assert.True(ConfigManager.SuspendOnNonFrenchLayout);

        ConfigManager.SetSuspendOnNonFrenchLayout(false);
        ConfigManager.Flush();
        ConfigManager.OverrideConfigPathForTests(path);
        Assert.False(ConfigManager.SuspendOnNonFrenchLayout);
    }
}
