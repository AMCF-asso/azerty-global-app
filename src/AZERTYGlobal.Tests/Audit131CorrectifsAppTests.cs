using System.Reflection;
using TypingEngine.Windows;
using Xunit;

namespace AZERTYGlobal.Tests;

/// <summary>
/// Témoins des correctifs applicatifs issus de l'audit critique v1.3.0 (P0-1, P0-2, P0-5,
/// P1-3, P1-7, A2, A4, A7).
/// </summary>
public class Audit131CorrectifsAppTests
{
    private const BindingFlags StaticPrivate = BindingFlags.Static | BindingFlags.NonPublic;

    // ── P0-1 & P0-5 : recherche servie et cohérente sous ElevatedForeground & NonFrenchLayout ──

    [Theory]
    [InlineData(CompatibilitySuspendReason.ElevatedForeground, true)]
    [InlineData(CompatibilitySuspendReason.NonFrenchLayout, true)]
    public void P0_1_P0_5_RechercheEtRaccourcisRestentCoherentsPourLesNouveauxMotifs(
        CompatibilitySuspendReason reason, bool expected)
    {
        var serve = typeof(TrayApplication).GetMethod("ShouldServeSearchWhileBlocked", StaticPrivate)!;
        var detect = typeof(TrayApplication).GetMethod("ShouldDetectShortcutsWhileBlocked", StaticPrivate)!;

        bool canServe = (bool)serve.Invoke(null, new object[] { true, reason })!;
        bool canDetect = (bool)detect.Invoke(null, new object[] { false, true, reason })!;

        Assert.Equal(expected, canServe);
        Assert.Equal(canDetect, canServe);
    }

    // ── P0-2 : aucun SetForegroundWindow dans ReinstallHook / LoadAndStart ─

    [Fact]
    public void P0_2_TrayApplication_NeVolePlusLeFocusAuDemarrageNiAReinstallation()
    {
        string code = SourcePur.Code("TrayApplication.cs");
        int start = code.IndexOf("private void ReinstallHook()", StringComparison.Ordinal);
        int end = code.IndexOf("internal void EmergencyUnhook()", start, StringComparison.Ordinal);
        Assert.True(start > 0 && end > start);
        Assert.DoesNotContain("SetForegroundWindow(_hWnd)", code[start..end]);

        int loadStart = code.IndexOf("private void LoadAndStart()", StringComparison.Ordinal);
        int loadEnd = code.IndexOf("private void ", loadStart + 25, StringComparison.Ordinal);
        Assert.True(loadStart > 0 && loadEnd > loadStart);
        Assert.DoesNotContain("SetForegroundWindow(_hWnd)", code[loadStart..loadEnd]);
    }

    // ── P1-8 : pastille de couche transparente aux clics ───────────────────

    [Fact]
    public void P1_8_LayerIndicatorWindow_DeclareWsExTransparent()
    {
        string code = SourcePur.Code("LayerIndicatorWindow.cs");
        Assert.Contains("WS_EX_TRANSPARENT", code);
    }

    // ── A2 : CharacterSearch ne se masque pas pendant _inserting ───────────

    [Fact]
    public void A2_CharacterSearch_ResteOuvertePendantLInsertion()
    {
        string code = SourcePur.Code("CharacterSearch.cs");
        Assert.Contains("activateState == 0 && !_inserting", code);
        Assert.Contains("case Win32.WM_SETFOCUS:", code);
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

    // ── P0-5 : persistance de SuspendOnNonFrenchLayout ─────────────────────

    [Fact]
    public void P0_5_ConfigManager_PersisteSuspendOnNonFrenchLayout()
    {
        using var iso = new BancCapture.Isolation();
        Assert.False(ConfigManager.SuspendOnNonFrenchLayout);

        ConfigManager.SetSuspendOnNonFrenchLayout(true);
        Assert.True(ConfigManager.SuspendOnNonFrenchLayout);

        ConfigManager.SetSuspendOnNonFrenchLayout(false);
        Assert.False(ConfigManager.SuspendOnNonFrenchLayout);
    }
}
