using System.Reflection;
using System.Runtime.InteropServices;
using TypingEngine.Core;
using Xunit;

namespace TypingEngine.Windows.Tests;

/// <summary>
/// Témoins des correctifs moteur issus de l'audit critique v1.3.0 (P0-1, P0-3, P0-4, P0-5,
/// P1-1, P1-2, P1-5, P1-6, A8).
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

        int searchOpened = 0, searchBlocked = 0, vkbdOpened = 0;
        hook.SearchRequested += () => searchOpened++;
        hook.SearchBlockedBySecureInput += () => searchBlocked++;
        hook.VirtualKeyboardRequested += () => vkbdOpened++;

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
        }
        finally
        {
            Marshal.FreeHGlobal(lParam);
        }
    }

    // ── P0-4 : sonde mot de passe (plafond 0 ms, réponse tardive false) ────

    [Fact]
    public void P0_4_SecureInputProbe_ReponseTardiveFalseNotifieLeMoniteur()
    {
        long now = 100;
        using var gate = new ManualResetEventSlim(false);
        using var notified = new ManualResetEventSlim(false);
        using var probe = new SecureInputProbe(
            initialize: () => true,
            query: _ => { gate.Wait(2000); return false; },
            timeout: 10,
            abandonAfter: 5000,
            clock: () => now);
        probe.ResultChangedLate += () => notified.Set();

        // Premier appel : timeout → fail-closed true.
        Assert.True(probe.Query((IntPtr)0x1234));
        now += 50; // au-delà de la deadline
        gate.Set();

        Assert.True(notified.Wait(2000), "Une réponse tardive false doit réveiller le moniteur");
    }

    // ── P0-5 : impulsion neutre 0xE8 et suspension non-française opt-in ────

    [Fact]
    public void P0_5_SuspensionNonFrancaiseOptIn_SuspendSurQwertyEtReprendEnFrancais()
    {
        var api = new MockWin32Api { ScriptedProcessName = "notepad.exe", CurrentHkl = (IntPtr)0x04090409 };
        var host = new TestWindowsTypingHost { SuspendOnNonFrenchLayout = true };
        using var monitor = new ForegroundMonitor(api, IntPtr.Zero, host);

        Assert.Equal(CompatibilityMode.DisabledAntiCheat, monitor.CurrentMode);
        Assert.Equal(CompatibilitySuspendReason.NonFrenchLayout, monitor.CurrentSuspendReason);
        Assert.False(ForegroundMonitor.IsFrenchKeyboardLayout((IntPtr)0x04090409));
        Assert.True(ForegroundMonitor.IsFrenchKeyboardLayout((IntPtr)0x040C040C));
        Assert.True(ForegroundMonitor.IsFrenchKeyboardLayout((IntPtr)0x080C080C)); // fr-BE

        // Bascule vers fr-FR : le remappage reprend.
        api.CurrentHkl = (IntPtr)0x040C040C;
        monitor.Recompute();
        Assert.Equal(CompatibilityMode.Default, monitor.CurrentMode);
        Assert.Equal(CompatibilitySuspendReason.None, monitor.CurrentSuspendReason);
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

    // ── P1-6 : Maj+AltGr ne déclenche pas LayoutMayHaveChanged ─────────────

    [Fact]
    public void P1_6_MajPlusAltGr_NeDeclenchePasLayoutMayHaveChanged()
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
                Marshal.StructureToPtr(new Win32.KBDLLHOOKSTRUCT { vkCode = vk, scanCode = scan, flags = flags }, lParam, false);
                proc(0, (IntPtr)msg, lParam);
            }

            // AltGr envoie phantom LCtrl + RAlt ; avec Maj, le relâchement ne doit pas déclencher.
            Send(VK_LSHIFT, 0x2A, WM_KEYDOWN);
            Send(VK_LCONTROL, 0x1D, WM_KEYDOWN);
            Send(VK_RMENU, 0x38, WM_KEYDOWN, 0x01);
            Send(VK_RMENU, 0x38, WM_KEYUP, 0x01);
            Send(VK_LCONTROL, 0x1D, WM_KEYUP);
            Send(VK_LSHIFT, 0x2A, WM_KEYUP);

            Assert.Equal(0, layoutEvents);
        }
        finally
        {
            Marshal.FreeHGlobal(lParam);
        }
    }
}
