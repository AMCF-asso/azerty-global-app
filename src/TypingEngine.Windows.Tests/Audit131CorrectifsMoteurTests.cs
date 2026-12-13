using System.Reflection;
using System.Runtime.InteropServices;
using TypingEngine.Core;
using Xunit;

namespace TypingEngine.Windows.Tests;

/// <summary>
/// Témoins des correctifs moteur de la v1.3.1 (UIPI, raccourcis sur champ sécurisé,
/// sonde mot de passe sans livelock, disposition non française, impulsion 0xE8, AltGr,
/// caches modules/élévation, Explorateur et scancodes Alt+code).
/// </summary>
public class Audit131CorrectifsMoteurTests
{
    private const uint WM_KEYDOWN = 0x100, WM_KEYUP = 0x101;
    private const uint VK_LSHIFT = 0xA0, VK_LCONTROL = 0xA2, VK_RCONTROL = 0xA3, VK_LMENU = 0xA4, VK_RMENU = 0xA5;
    private const uint SC_W = 0x2C, SC_Q = 0x1E;
    private const uint VK_W = 0x57, VK_Q = 0x51;

    private static Layout MiniLayout()
    {
        var layout = new Layout();
        layout.Keys[SC_W] = new KeyDefinition { Position = "B01", Scancode = SC_W, Base = "w", Shift = "W" };
        layout.Keys[SC_Q] = new KeyDefinition { Position = "C01", Scancode = SC_Q, Base = "q", Shift = "Q" };
        layout.Keys[0x1F] = new KeyDefinition { Position = "C02", Scancode = 0x1F, Base = "s", Shift = "S", AltGr = null };
        return layout;
    }

    // ── P0-1 : UIPI / fenêtre administrateur ───────────────────────────────

    [Fact]
    public void P0_1_FenetreElevee_SuspendProprementEtEviteLaSondeMotDePasse()
    {
        var api = new MockWin32Api
        {
            ScriptedProcessName = "regedit.exe",
            ScriptedElevatedWindow = true,
            ScriptedSecureInput = true,
        };
        using var monitor = new ForegroundMonitor(api, IntPtr.Zero);

        Assert.Equal(CompatibilityMode.DisabledAntiCheat, monitor.CurrentMode);
        Assert.Equal(CompatibilitySuspendReason.ElevatedForeground, monitor.CurrentSuspendReason);
        Assert.False(monitor.IsSecureInput);
        Assert.True(ForegroundMonitor.SkipsPasswordProbe(CompatibilitySuspendReason.ElevatedForeground));
    }

    [Fact]
    public void P0_1_AntiCheatEtAccesDistant_NeSondentPasLeNiveauDIntegrite()
    {
        var apiAc = new MockWin32Api { ScriptedProcessName = "VALORANT-Win64-Shipping.exe", ScriptedElevatedWindow = true };
        using var mAc = new ForegroundMonitor(apiAc, IntPtr.Zero);
        Assert.Equal(CompatibilitySuspendReason.AntiCheat, mAc.CurrentSuspendReason);
        Assert.Equal(0, apiAc.ElevatedProbeCount);

        var apiRemote = new MockWin32Api { ScriptedProcessName = "mstsc.exe", ScriptedElevatedWindow = true };
        using var mRemote = new ForegroundMonitor(apiRemote, IntPtr.Zero);
        Assert.Equal(CompatibilitySuspendReason.RemoteAccess, mRemote.CurrentSuspendReason);
        Assert.Equal(0, apiRemote.ElevatedProbeCount);
    }

    // ── P0-3 : Ctrl+Maj+W et Ctrl+Maj+Q absorbés sur champ mot de passe ────

    [Fact]
    public void P0_3_ClassifyShortcut_AbsorbeEnSaisieSecurisee()
    {
        Assert.Equal(KeyboardHook.ShortcutAction.OpenWindow, KeyboardHook.ClassifyShortcut(false, VK_W));
        Assert.Equal(KeyboardHook.ShortcutAction.AbsorbBlocked, KeyboardHook.ClassifyShortcut(true, VK_W));
        Assert.Equal(KeyboardHook.ShortcutAction.Ignore, KeyboardHook.ClassifyShortcut(true, 0));
    }

    [Fact]
    public void P0_3_ChampMotDePasse_CtrlMajWEtCtrlMajQAbsorbesSansOuvrirNiFuir()
    {
        var api = new MockWin32Api { ScriptedProcessName = "chrome.exe", ScriptedSecureInput = true };
        api.AsyncKeyStateScript[(int)VK_LSHIFT] = unchecked((short)0x8000);
        api.AsyncKeyStateScript[(int)VK_LCONTROL] = unchecked((short)0x8000);
        var host = new TestWindowsTypingHost { ShortcutCharacterSearchVk = VK_W, ShortcutVirtualKeyboardVk = VK_Q };
        using var monitor = new ForegroundMonitor(api, IntPtr.Zero, host);
        var mapper = new KeyMapper(MiniLayout(), api, host);
        mapper.SetForegroundMonitor(monitor);
        using var hook = new KeyboardHook(mapper, host);

        int searchOpened = 0, searchBlocked = 0, vkbdOpened = 0, vkbdBlocked = 0;
        hook.SearchRequested += () => searchOpened++;
        hook.SearchBlockedBySecureInput += () => searchBlocked++;
        hook.VirtualKeyboardRequested += () => vkbdOpened++;
        hook.VirtualKeyboardBlockedBySecureInput += () => vkbdBlocked++;

        var proc = (Win32.LowLevelKeyboardProc)typeof(KeyboardHook)
            .GetField("_proc", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(hook)!;
        IntPtr lParam = Marshal.AllocHGlobal(Marshal.SizeOf<Win32.KBDLLHOOKSTRUCT>());
        try
        {
            long Call(uint vk, uint scan, uint msg)
            {
                Marshal.StructureToPtr(new Win32.KBDLLHOOKSTRUCT { vkCode = vk, scanCode = scan }, lParam, false);
                return proc(0, (IntPtr)msg, lParam).ToInt64();
            }

            Call(VK_LCONTROL, 0x1D, WM_KEYDOWN);
            Call(VK_LSHIFT, 0x2A, WM_KEYDOWN);
            Assert.Equal(1, Call(VK_W, SC_W, WM_KEYDOWN)); // absorbé : ne ferme pas Chrome
            Assert.Equal(1, Call(VK_Q, SC_Q, WM_KEYDOWN)); // absorbé : ne ferme pas l'app
            Assert.Equal(0, searchOpened);
            Assert.Equal(0, vkbdOpened);
            Assert.Equal(1, searchBlocked);
            Assert.Equal(1, vkbdBlocked);
        }
        finally
        {
            Marshal.FreeHGlobal(lParam);
        }
    }

    // ── P0-1 / P0-4 : sonde mot de passe (réponse tardive false sans livelock, 0 ms hors worker) ──

    [Fact]
    public void P0_1_SecureInputProbe_ReponseTardiveFalseNotifieEtEstConsommeeSansLivelock()
    {
        long now = 100;
        int queryCount = 0;
        bool slowPhase = false;
        using var gate = new ManualResetEventSlim(false);
        using var enteredSlow = new ManualResetEventSlim(false);
        using var notified = new ManualResetEventSlim(false);
        using var probe = new SecureInputProbe(
            initialize: () => true,
            query: _ =>
            {
                Interlocked.Increment(ref queryCount);
                if (Volatile.Read(ref slowPhase))
                {
                    enteredSlow.Set();
                    gate.Wait(2000);
                }
                return false;
            },
            timeout: 25,
            abandonAfter: 5000,
            clock: () => Volatile.Read(ref now));

        var window = (IntPtr)0x1234;
        // 1. Amorcer un état précédent « non sécurisé » (previous.Secure == false) :
        //    sans la correction P0-4, une réponse tardive false suivante n'aurait pas notifié.
        Assert.False(probe.Query(window));
        Assert.Equal(1, Volatile.Read(ref queryCount));

        // 2. Appel lent sur la même fenêtre : expire → fail-closed true, puis renvoie false en retard.
        int notifications = 0;
        probe.ResultChangedLate += () =>
        {
            Interlocked.Increment(ref notifications);
            notified.Set();
        };
        Volatile.Write(ref slowPhase, true);
        Assert.True(probe.Query(window));
        Assert.True(enteredSlow.Wait(2000));
        Interlocked.Add(ref now, 60); // au-delà de la deadline
        gate.Set();

        Assert.True(notified.Wait(2000), "Une réponse tardive false doit réveiller le moniteur même après previous=false");
        Assert.Equal(1, Volatile.Read(ref notifications));

        // 3. Audit v1.3.1 P0-1 : le Recompute déclenché par ResultChangedLate rappelle Query(window).
        //    Il doit consommer le résultat tardif en 0 ms SANS relancer une nouvelle requête UIA.
        var sw = System.Diagnostics.Stopwatch.StartNew();
        bool recheck = probe.Query(window);
        sw.Stop();
        Assert.False(recheck);
        Assert.Equal(2, Volatile.Read(ref queryCount)); // pas de 3e requête UIA → fin du livelock
        Assert.Equal(1, Volatile.Read(ref notifications));
        Assert.True(sw.ElapsedMilliseconds < 20, $"Consommation tardive attendue en 0 ms, mesurée à {sw.ElapsedMilliseconds} ms");
    }

    [Fact]
    public void P2_SecureInputProbe_SansWorkerPendantRetryDelay_RetourneTrueSansAttendre()
    {
        long now = 1000;
        int initCalls = 0;
        using var probe = new SecureInputProbe(
            initialize: () => { Interlocked.Increment(ref initCalls); return false; },
            query: _ => false,
            timeout: 150,
            retryDelay: 5000,
            clock: () => Volatile.Read(ref now));

        // 1er appel : l'initialisation échoue, le worker sort et arme _retryAfter = now + 5000.
        Assert.True(probe.Query((IntPtr)1));
        Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref initCalls) == 1, 2000));
        // Laisser le finally poser _retryAfter.
        Thread.Sleep(25);

        // 2e appel avant _retryAfter : doit rendre true immédiatement sans attendre 150 ms.
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Assert.True(probe.Query((IntPtr)2));
        sw.Stop();
        Assert.Equal(1, Volatile.Read(ref initCalls));
        Assert.True(sw.ElapsedMilliseconds < 50, $"Attente inutile sans worker : {sw.ElapsedMilliseconds} ms");
    }

    // ── P0-5 : impulsion neutre 0xE8 et suspension non-française opt-in ────

    [Fact]
    public void P0_5_SuspensionNonFrancaiseOptIn_SuspendSurQwertyEtReprendEnFrancais()
    {
        var api = new MockWin32Api
        {
            ScriptedProcessName = "notepad.exe",
            CurrentHkl = (IntPtr)0x04090409,
            ScriptedSecureInput = true,
            ScriptedWindowThreadId = 42,
        };
        api.ThreadHkl[42] = (IntPtr)0x04090409;
        var host = new TestWindowsTypingHost { SuspendOnNonFrenchLayout = true };
        using var monitor = new ForegroundMonitor(api, IntPtr.Zero, host);

        Assert.Equal(CompatibilityMode.DisabledAntiCheat, monitor.CurrentMode);
        Assert.Equal(CompatibilitySuspendReason.NonFrenchLayout, monitor.CurrentSuspendReason);
        // P1-1 : la sonde mot de passe reste active sous NonFrenchLayout (R11).
        Assert.True(monitor.IsSecureInput);
        Assert.False(ForegroundMonitor.SkipsPasswordProbe(CompatibilitySuspendReason.NonFrenchLayout));
        // P2 : mot haut HKL vérifié (US-QWERTY sous langue française = non français).
        Assert.False(ForegroundMonitor.IsFrenchKeyboardLayout((IntPtr)0x04090409));
        Assert.False(ForegroundMonitor.IsFrenchKeyboardLayout((IntPtr)0x0409040C));
        Assert.True(ForegroundMonitor.IsFrenchKeyboardLayout((IntPtr)0x040C040C));
        Assert.True(ForegroundMonitor.IsFrenchKeyboardLayout((IntPtr)0x080C080C)); // fr-BE
        Assert.True(ForegroundMonitor.IsFrenchKeyboardLayout((IntPtr)unchecked((int)0xF015040C))); // disposition FR étendue

        // P1-2 : bascule vers fr-FR dans la même fenêtre (Alt+Maj / Win+Espace) détectée par IsSnapshotStale.
        api.ScriptedSecureInput = false;
        monitor.Recompute();
        Assert.False(monitor.IsSnapshotStale);
        api.ThreadHkl[42] = (IntPtr)0x040C040C;
        api.CurrentHkl = (IntPtr)0x040C040C;
        Assert.True(monitor.IsSnapshotStale);

        monitor.Recompute();
        Assert.Equal(CompatibilityMode.Default, monitor.CurrentMode);
        Assert.Equal(CompatibilitySuspendReason.None, monitor.CurrentSuspendReason);
        Assert.False(monitor.IsSnapshotStale);

        // Et dans l'autre sens (FR → EN dans la même fenêtre).
        api.ThreadHkl[42] = (IntPtr)0x04090409;
        Assert.True(monitor.IsSnapshotStale);
    }

    [Fact]
    public void P1_3_ImpulsionNeutre0xE8_ActiveEnPauseUserOverrideEtNonFrench_BloqueeEnSecurite()
    {
        // Pause volontaire → 0xE8 émis
        var apiPause = new MockWin32Api { ScriptedProcessName = "notepad.exe" };
        using var monPause = new ForegroundMonitor(apiPause, IntPtr.Zero);
        var mapPause = new KeyMapper(MiniLayout(), apiPause, new TestWindowsTypingHost()) { EmissionPaused = true };
        mapPause.SetForegroundMonitor(monPause);
        mapPause.EmitNeutralKeyToPreventLayoutSwitch();
        Assert.Single(apiPause.SendInputCalls);
        Assert.All(apiPause.SendInputCalls[0], ev => Assert.Equal((ushort)0xE8, ev.u.ki.wVk));

        // UserOverride (forceOff) → 0xE8 émis
        var hostOverride = new TestWindowsTypingHost();
        hostOverride.SetCompatibilityOverride("notepad.exe", "forceOff");
        var apiOverride = new MockWin32Api { ScriptedProcessName = "notepad.exe" };
        using var monOverride = new ForegroundMonitor(apiOverride, IntPtr.Zero, hostOverride);
        Assert.Equal(CompatibilitySuspendReason.UserOverride, monOverride.CurrentSuspendReason);
        var mapOverride = new KeyMapper(MiniLayout(), apiOverride, hostOverride);
        mapOverride.SetForegroundMonitor(monOverride);
        mapOverride.EmitNeutralKeyToPreventLayoutSwitch();
        Assert.Single(apiOverride.SendInputCalls);

        // NonFrenchLayout → 0xE8 émis
        var hostNonFr = new TestWindowsTypingHost { SuspendOnNonFrenchLayout = true };
        var apiNonFr = new MockWin32Api { ScriptedProcessName = "notepad.exe", CurrentHkl = (IntPtr)0x04090409 };
        using var monNonFr = new ForegroundMonitor(apiNonFr, IntPtr.Zero, hostNonFr);
        Assert.Equal(CompatibilitySuspendReason.NonFrenchLayout, monNonFr.CurrentSuspendReason);
        var mapNonFr = new KeyMapper(MiniLayout(), apiNonFr, hostNonFr);
        mapNonFr.SetForegroundMonitor(monNonFr);
        mapNonFr.EmitNeutralKeyToPreventLayoutSwitch();
        Assert.Single(apiNonFr.SendInputCalls);

        // AntiCheat → 0xE8 bloqué (zéro SendInput)
        var apiAc = new MockWin32Api { ScriptedProcessName = "VALORANT-Win64-Shipping.exe" };
        using var monAc = new ForegroundMonitor(apiAc, IntPtr.Zero);
        var mapAc = new KeyMapper(MiniLayout(), apiAc, new TestWindowsTypingHost());
        mapAc.SetForegroundMonitor(monAc);
        mapAc.EmitNeutralKeyToPreventLayoutSwitch();
        Assert.Empty(apiAc.SendInputCalls);

        // ElevatedForeground → 0xE8 bloqué
        var apiElev = new MockWin32Api { ScriptedProcessName = "regedit.exe", ScriptedElevatedWindow = true };
        using var monElev = new ForegroundMonitor(apiElev, IntPtr.Zero);
        var mapElev = new KeyMapper(MiniLayout(), apiElev, new TestWindowsTypingHost());
        mapElev.SetForegroundMonitor(monElev);
        mapElev.EmitNeutralKeyToPreventLayoutSwitch();
        Assert.Empty(apiElev.SendInputCalls);
    }

    [Fact]
    public void P1_1_TryEmitSearchText_EmetUnicodeSousUserOverrideEtNonFrench_BloqueEnPauseEtAntiCheat()
    {
        // UserOverride → émission Unicode directe autorisée pour un caractère choisi dans la recherche
        var hostOverride = new TestWindowsTypingHost();
        hostOverride.SetCompatibilityOverride("notepad.exe", "forceOff");
        var apiOverride = new MockWin32Api { ScriptedProcessName = "notepad.exe" };
        using var monOverride = new ForegroundMonitor(apiOverride, IntPtr.Zero, hostOverride);
        var mapOverride = new KeyMapper(MiniLayout(), apiOverride, hostOverride);
        mapOverride.SetForegroundMonitor(monOverride);
        var resOverride = mapOverride.TryEmitSearchText("œ");
        Assert.False(resOverride.Blocked);
        Assert.True(resOverride.IsComplete);
        Assert.Single(apiOverride.SendInputCalls);
        Assert.All(apiOverride.SendInputCalls[0], ev => Assert.True((ev.u.ki.dwFlags & 0x0004) != 0));

        // NonFrenchLayout → émission Unicode directe autorisée
        var hostNonFr = new TestWindowsTypingHost { SuspendOnNonFrenchLayout = true };
        var apiNonFr = new MockWin32Api { ScriptedProcessName = "notepad.exe", CurrentHkl = (IntPtr)0x04090409 };
        using var monNonFr = new ForegroundMonitor(apiNonFr, IntPtr.Zero, hostNonFr);
        var mapNonFr = new KeyMapper(MiniLayout(), apiNonFr, hostNonFr);
        mapNonFr.SetForegroundMonitor(monNonFr);
        var resNonFr = mapNonFr.TryEmitSearchText("→");
        Assert.False(resNonFr.Blocked);
        Assert.True(resNonFr.IsComplete);

        // Pause volontaire → toujours bloqué
        mapNonFr.EmissionPaused = true;
        Assert.True(mapNonFr.TryEmitSearchText("→").Blocked);

        // AntiCheat → toujours bloqué (zéro SendInput)
        var apiAc = new MockWin32Api { ScriptedProcessName = "VALORANT-Win64-Shipping.exe" };
        using var monAc = new ForegroundMonitor(apiAc, IntPtr.Zero);
        var mapAc = new KeyMapper(MiniLayout(), apiAc, new TestWindowsTypingHost());
        mapAc.SetForegroundMonitor(monAc);
        Assert.True(mapAc.TryEmitSearchText("é").Blocked);
        Assert.Empty(apiAc.SendInputCalls);
    }

    [Fact]
    public void P1_5_CacheNegatifModulesExpireEtDetecteDllJeuTardive_CachePositifResteDefinitif()
    {
        long now = 1_000;
        var api = new MockWin32Api
        {
            ScriptedProcessName = "minecraft-launcher.exe",
            ScriptedPid = 777,
            ScriptedProcessStartTime = 123456,
            ForegroundWindow = (IntPtr)0x100,
            ScriptedModules = new[] { "kernel32.dll", "user32.dll" },
        };
        using var monitor = new ForegroundMonitor(api, IntPtr.Zero, clock: () => now);
        Assert.Equal(CompatibilityMode.Default, monitor.CurrentMode);
        Assert.Equal(1, api.ModulesEnumCount);

        // Même fenêtre avant 5 s : cache négatif utilisé (0 ré-énumération).
        now += 2_000;
        monitor.Recompute();
        Assert.Equal(1, api.ModulesEnumCount);

        // DLL de jeu chargée tardivement après 5 s sur la même fenêtre : détectée !
        api.ScriptedModules = new[] { "kernel32.dll", "lwjgl.dll" };
        now += ForegroundMonitor.NegativeModulesCacheTtlMs;
        monitor.Recompute();
        Assert.Equal(2, api.ModulesEnumCount);
        Assert.Equal(CompatibilityMode.NativeCombo, monitor.CurrentMode);

        // Résultat positif : mis en cache définitivement même après 60 s ou changement de fenêtre.
        now += 60_000;
        api.ForegroundWindow = (IntPtr)0x200;
        monitor.Recompute();
        Assert.Equal(2, api.ModulesEnumCount);
        Assert.Equal(CompatibilityMode.NativeCombo, monitor.CurrentMode);
    }

    [Fact]
    public void P1_5_ChangementDeFenetreInvalideLeCacheNegatifDesModules()
    {
        long now = 1_000;
        var api = new MockWin32Api
        {
            ScriptedProcessName = "java.exe",
            ScriptedPid = 888,
            ScriptedProcessStartTime = 654321,
            ForegroundWindow = (IntPtr)0x100,
            ScriptedModules = new[] { "jvm.dll" },
        };
        using var monitor = new ForegroundMonitor(api, IntPtr.Zero, clock: () => now);
        Assert.Equal(CompatibilityMode.Default, monitor.CurrentMode);
        Assert.Equal(1, api.ModulesEnumCount);

        // La fenêtre de jeu s'ouvre dans le même processus 100 ms plus tard avec glfw3.dll.
        now += 100;
        api.ForegroundWindow = (IntPtr)0x200;
        api.ScriptedModules = new[] { "jvm.dll", "glfw3.dll" };
        monitor.Recompute();
        Assert.Equal(2, api.ModulesEnumCount);
        Assert.Equal(CompatibilityMode.NativeCombo, monitor.CurrentMode);
    }

    [Fact]
    public void P2_ElevationMiseEnCacheParIdentiteDeProcessus()
    {
        var api = new MockWin32Api
        {
            ScriptedProcessName = "notepad.exe",
            ScriptedPid = 500,
            ScriptedProcessStartTime = 111,
            ScriptedElevatedWindow = false,
        };
        using var monitor = new ForegroundMonitor(api, IntPtr.Zero);
        Assert.Equal(1, api.ElevatedProbeCount);

        // Focus répétés dans le même processus : pas de nouvel OpenProcessToken.
        monitor.Recompute();
        monitor.Recompute();
        Assert.Equal(1, api.ElevatedProbeCount);

        // Nouveau processus : re-sondé une seule fois.
        api.ScriptedPid = 501;
        api.ScriptedProcessStartTime = 222;
        api.ScriptedElevatedWindow = true;
        monitor.Recompute();
        Assert.Equal(2, api.ElevatedProbeCount);
        Assert.Equal(CompatibilitySuspendReason.ElevatedForeground, monitor.CurrentSuspendReason);
    }

    [Fact]
    public void A8_ExplorateurDeFichiersEstUneApplication_BarreDesTachesResteShellTransitoire()
    {
        var api = new MockWin32Api
        {
            ScriptedProcessName = "explorer.exe",
            ScriptedWindowClassName = "CabinetWClass",
        };
        using var monitor = new ForegroundMonitor(api, IntPtr.Zero);
        Assert.False(monitor.IsTransientShellForeground);
        Assert.True(monitor.ForegroundIsApplication);

        api.ScriptedWindowClassName = "Shell_TrayWnd";
        monitor.Recompute();
        Assert.True(monitor.IsTransientShellForeground);
        Assert.False(monitor.ForegroundIsApplication);
    }

    // ── P1-1 & P1-2 : Ctrl droit + Alt gauche, AltGr vide, CP1252, étendu ──

    [Fact]
    public void P1_1_MatchesShortcutModifiers_AccepteRCtrlPlusLAltQuandCtrlAltConfigure()
    {
        var api = new MockWin32Api();
        var mapper = new KeyMapper(MiniLayout(), api, new TestWindowsTypingHost());
        mapper.TrackModifiers(VK_RCONTROL, 0x1D, 1, true);
        mapper.TrackModifiers(VK_LMENU, 0x38, 0, true);

        Assert.True(mapper.MatchesShortcutModifiers(ShortcutModifiers.Ctrl | ShortcutModifiers.Alt));
        Assert.False(mapper.MatchesShortcutModifiers(ShortcutModifiers.Ctrl | ShortcutModifiers.Shift));
    }

    [Fact]
    public void P1_1_AltGrCaseVide_LaissePasserSiDispositionNativeNeProduitRien()
    {
        var api = new MockWin32Api { ScriptedProcessName = "code.exe", CurrentHkl = (IntPtr)0x040C040C };
        api.NativeEmptyAltGrKeys.Add(0x53); // 'S' ne produit rien sous AltGr natif
        api.AsyncKeyStateScript[(int)VK_RMENU] = unchecked((short)0x8000);
        using var monitor = new ForegroundMonitor(api, IntPtr.Zero);
        var mapper = new KeyMapper(MiniLayout(), api, new TestWindowsTypingHost());
        mapper.SetForegroundMonitor(monitor);
        mapper.TrackModifiers(VK_RMENU, 0x38, 1, true);

        // SC 0x1F a AltGr = null : laisse passer pour préserver Ctrl+Alt+S dans les IDE.
        bool handled = mapper.ProcessKey(0x53, 0x1F, 0, true);
        Assert.False(handled);
        mapper.ProcessKey(0x53, 0x1F, 0, false);

        // Réciproque : si la disposition native produirait un caractère, le blocage reste actif.
        api.NativeEmptyAltGrKeys.Remove(0x53);
        Assert.True(mapper.ProcessKey(0x53, 0x1F, 0, true));
    }

    [Fact]
    public void P1_2_BuildVkComboInputs_AltGrSimule_RelacheRCtrlEtLAlt()
    {
        var api = new MockWin32Api();
        var mapper = new KeyMapper(MiniLayout(), api, new TestWindowsTypingHost());
        mapper.TrackModifiers(VK_RCONTROL, 0x1D, 1, true);
        mapper.TrackModifiers(VK_LMENU, 0x38, 0, true);
        var inputs = new List<Win32.INPUT>();

        mapper.BuildVkComboInputs(0x41, 0x1E, false, needsAltGr: false, false, false, (IntPtr)0x040C040C, inputs);

        Assert.Contains(inputs, ev => ev.u.ki.wVk == VK_RCONTROL && (ev.u.ki.dwFlags & 0x0002) != 0);
        Assert.Contains(inputs, ev => ev.u.ki.wVk == VK_LMENU && (ev.u.ki.dwFlags & 0x0002) != 0);
        Assert.DoesNotContain(inputs, ev => ev.u.ki.wVk == VK_RMENU);
    }

    [Fact]
    public void P1_2_PageAnsiNon1252_EviteAltCodeEtPasseEnUnicode()
    {
        var api = new MockWin32Api
        {
            ScriptedProcessName = "game.exe",
            ScriptedModules = new[] { "UnityPlayer.dll" },
            CurrentHkl = (IntPtr)0x040C040C,
            ScriptedAcp = 1254, // Turc : Alt+0233 n'écrirait pas 'é'
        };
        using var monitor = new ForegroundMonitor(api, IntPtr.Zero);
        var mapper = new KeyMapper(MiniLayout(), api, new TestWindowsTypingHost());
        mapper.SetForegroundMonitor(monitor);

        mapper.EmitText("É");

        Assert.Single(api.SendInputCalls);
        // KEYEVENTF_UNICODE = 0x0004 (pas Alt+0201)
        Assert.All(api.SendInputCalls[0], ev => Assert.True((ev.u.ki.dwFlags & 0x0004) != 0));
    }

    // ── P1-5 : cs2.exe exact + nouveaux clients distants ───────────────────

    [Fact]
    public void P1_5_Cs2ExactEtNouveauxClientsDistants()
    {
        Assert.True(GameRegistry.IsAntiCheatProcess("cs2.exe", null));
        Assert.False(GameRegistry.IsAntiCheatProcess("docs2pdf.exe", null));
        Assert.False(GameRegistry.IsAntiCheatProcess("photoshop_cs2.exe", null));
        Assert.True(GameRegistry.IsRemoteAccessProcess("Moonlight.exe"));
        Assert.True(GameRegistry.IsRemoteAccessProcess("steamlink.exe"));
        Assert.True(GameRegistry.IsRemoteAccessProcess("vncviewer.exe"));
        Assert.True(GameRegistry.IsRemoteAccessProcess("mRemoteNG.exe"));
    }

    // ── P1-4 / P1-6 : Maj+AltGr ne déclenche pas LayoutMayHaveChanged (deux ordres de relâchement) ──

    [Theory]
    [InlineData(true)]  // RAlt relâché avant LCtrl (bug P1-4)
    [InlineData(false)] // LCtrl relâché avant RAlt
    public void P1_4_MajPlusAltGr_NeDeclenchePasLayoutMayHaveChanged_AvecEtatPhysiqueReel(bool rAltReleasedFirst)
    {
        var api = new MockWin32Api();
        var host = new TestWindowsTypingHost();
        var mapper = new KeyMapper(MiniLayout(), api, host);
        using var hook = new KeyboardHook(mapper, host);
        int layoutEvents = 0;
        hook.LayoutMayHaveChanged += () => layoutEvents++;

        var proc = (Win32.LowLevelKeyboardProc)typeof(KeyboardHook)
            .GetField("_proc", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(hook)!;
        IntPtr lParam = Marshal.AllocHGlobal(Marshal.SizeOf<Win32.KBDLLHOOKSTRUCT>());
        try
        {
            void Send(uint vk, uint scan, uint msg, uint flags = 0)
            {
                // Mettre à jour GetAsyncKeyState AVANT le rappel pour que ResyncModifiersWithPhysicalState
                // reflète réellement les touches tenues (contrairement à l'ancien faux positif).
                if (msg == WM_KEYDOWN)
                    api.AsyncKeyStateScript[(int)vk] = unchecked((short)0x8000);
                else if (msg == WM_KEYUP)
                    api.AsyncKeyStateScript[(int)vk] = 0;
                Marshal.StructureToPtr(new Win32.KBDLLHOOKSTRUCT { vkCode = vk, scanCode = scan, flags = flags }, lParam, false);
                proc(0, (IntPtr)msg, lParam);
            }

            // AltGr envoie phantom LCtrl + RAlt ; avec Maj, aucun ordre de relâchement ne doit déclencher.
            Send(VK_LSHIFT, 0x2A, WM_KEYDOWN);
            Send(VK_LCONTROL, 0x1D, WM_KEYDOWN);
            Send(VK_RMENU, 0x38, WM_KEYDOWN, 0x01);
            if (rAltReleasedFirst)
            {
                Send(VK_RMENU, 0x38, WM_KEYUP, 0x01);
                Send(VK_LCONTROL, 0x1D, WM_KEYUP);
            }
            else
            {
                Send(VK_LCONTROL, 0x1D, WM_KEYUP);
                Send(VK_RMENU, 0x38, WM_KEYUP, 0x01);
            }
            Send(VK_LSHIFT, 0x2A, WM_KEYUP);

            Assert.Equal(0, layoutEvents);

            // Réciproque : un vrai Ctrl+Maj juste après doit encore déclencher LayoutMayHaveChanged.
            Send(VK_LCONTROL, 0x1D, WM_KEYDOWN);
            Send(VK_LSHIFT, 0x2A, WM_KEYDOWN);
            Send(VK_LSHIFT, 0x2A, WM_KEYUP);
            Send(VK_LCONTROL, 0x1D, WM_KEYUP);

            Assert.Equal(1, layoutEvents);
        }
        finally
        {
            Marshal.FreeHGlobal(lParam);
        }
    }

    [Fact]
    public void P2_BuildAltCodeInputs_ModificateursDroitsPortentLeurVraiScancodeEtBitEtendu()
    {
        var api = new MockWin32Api();
        api.KeyStateScript[(int)Win32.VK_NUMLOCK] = 0x0001;
        var mapper = new KeyMapper(MiniLayout(), api, new TestWindowsTypingHost());
        mapper.TrackModifiers(VK_RMENU, 0x38, 1, true);
        mapper.TrackModifiers(VK_RCONTROL, 0x1D, 1, true);
        var inputs = new List<Win32.INPUT>();

        mapper.BuildAltCodeInputs(201, inputs);

        var rAltEvents = inputs.Where(ev => ev.u.ki.wVk == VK_RMENU).ToList();
        var rCtrlEvents = inputs.Where(ev => ev.u.ki.wVk == VK_RCONTROL).ToList();
        Assert.Equal(2, rAltEvents.Count);
        Assert.Equal(2, rCtrlEvents.Count);
        Assert.All(rAltEvents, ev =>
        {
            Assert.Equal((ushort)0x38, ev.u.ki.wScan);
            Assert.True((ev.u.ki.dwFlags & 0x0001) != 0); // KEYEVENTF_EXTENDEDKEY
        });
        Assert.All(rCtrlEvents, ev =>
        {
            Assert.Equal((ushort)0x1D, ev.u.ki.wScan);
            Assert.True((ev.u.ki.dwFlags & 0x0001) != 0); // KEYEVENTF_EXTENDEDKEY
        });
    }

    [Fact]
    public void A8_ExplorateurCabinetWClass_NEstPasTraiteCommeShellTransitoire()
    {
        var api = new MockWin32Api
        {
            ScriptedProcessName = "explorer.exe",
            ScriptedWindowClassName = "CabinetWClass",
        };
        using var monitor = new ForegroundMonitor(api, IntPtr.Zero);
        Assert.False(monitor.IsTransientShellForeground);

        api.ScriptedWindowClassName = "Shell_TrayWnd";
        monitor.Recompute();
        Assert.True(monitor.IsTransientShellForeground);
    }
}
