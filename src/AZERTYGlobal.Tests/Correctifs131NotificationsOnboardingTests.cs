using AZERTYGlobal;
using Xunit;

namespace AZERTYGlobal.Tests;

/// <summary>
/// Témoins des décisions v1.3.1 d'Antoine (2026-12-09) et de leurs micro-finitions :
/// - Flèches ← / → libres entre exercices du parcours d'accueil (fenêtre Leçons réelle).
/// - Assombrissement des touches non ciblées quand une touche est guidée (`PaperKeyboard`).
/// - Fin du tutoriel ramenant l'accueil à l'étape 2 (« Continuer l'accueil »).
/// - Accumulateur molette 120u (`SettingsScrollState`, logique pure), clic sur bulle
///   de suspension utilisateur, navigation `PageHaut`/`PageBas`/`Début`/`Fin` (`MoveListSelection`)
///   et séance ciblée « Retravailler ces caractères » après fautes.
/// </summary>
public class Correctifs131NotificationsOnboardingTests
{
    private static string Page(LessonsWindow w) => BancCapture.Field<object>(w, "_tutorialPage")!.ToString()!;
    private static int RoutePos(LessonsWindow w) => BancCapture.Field<int>(w, "_tutorialRoutePos");

    [Fact]
    public void Fleches_gauche_droite_naviguent_librement_dans_le_parcours()
    {
        using var isolation = new BancCapture.Isolation();
        var window = OutilsAccueilReglages130.OuvrirLecons();
        try
        {
            window.BeginTutorial();
            BancCapture.Call(window, "StartTutorialRoute");
            Assert.Equal("None", Page(window));
            Assert.Equal(0, RoutePos(window));

            // → avance même si l'exercice n'est pas fini
            BancCapture.Call(window, "OnKeyDown", 0x27);
            Assert.Equal(1, RoutePos(window));
            Assert.Equal("None", Page(window));

            // ← revient à l'exercice précédent
            BancCapture.Call(window, "OnKeyDown", 0x25);
            Assert.Equal(0, RoutePos(window));

            // Avancer jusqu'au bout atteint l'écran final
            for (int i = 0; i < 4; i++)
                BancCapture.Call(window, "OnKeyDown", 0x27);
            Assert.Equal("Final", Page(window));

            // ← sur l'écran final ramène au dernier exercice
            BancCapture.Call(window, "OnKeyDown", 0x25);
            Assert.Equal("None", Page(window));
            Assert.Equal(3, RoutePos(window));
        }
        finally
        {
            BancCapture.Teardown(window);
        }
    }

    [Fact]
    public void Clavier_guide_assombrit_les_touches_non_ciblees_uniquement()
    {
        var sansCible = new PaperKeyboardState { DimUntargetedKeys = true };
        Assert.False(PaperKeyboard.HasGuidedTargets(sansCible));
        Assert.False(PaperKeyboard.ShouldDimKey(sansCible, target: false, step: 0, held: false, armed: false, pressed: false, error: false));

        var avecCible = new PaperKeyboardState { DimUntargetedKeys = true };
        avecCible.TargetScancodes.Add(0x1E);
        Assert.True(PaperKeyboard.HasGuidedTargets(avecCible));
        Assert.True(PaperKeyboard.ShouldDimKey(avecCible, target: false, step: 0, held: false, armed: false, pressed: false, error: false));
        Assert.False(PaperKeyboard.ShouldDimKey(avecCible, target: true, step: 0, held: false, armed: false, pressed: false, error: false));
        Assert.False(PaperKeyboard.ShouldDimKey(avecCible, target: false, step: 1, held: false, armed: false, pressed: false, error: false));
        Assert.False(PaperKeyboard.ShouldDimKey(avecCible, target: false, step: 0, held: true, armed: false, pressed: false, error: false));
        Assert.False(PaperKeyboard.ShouldDimKey(avecCible, target: false, step: 0, held: false, armed: false, pressed: false, error: true));

        var desactive = new PaperKeyboardState { DimUntargetedKeys = false };
        desactive.TargetScancodes.Add(0x1E);
        Assert.False(PaperKeyboard.ShouldDimKey(desactive, target: false, step: 0, held: false, armed: false, pressed: false, error: false));
    }

    [Fact]
    public void Fin_du_tutoriel_passe_l_accueil_a_l_etape_2()
    {
        using var env = new OutilsAccueilReglages130.EnvAccueil();
        using var isolation = new BancCapture.Isolation();
        var window = OutilsAccueilReglages130.OuvrirAccueil();
        try
        {
            BancCapture.SetField(window, "_visible", true);
            BancCapture.SetField(window, "_currentStep", OnboardingStep.Changes);

            // Sortie anticipée (Passer pour l'instant) : reste sur l'étape 1
            window.OnTutorialClosed(completed: false);
            Assert.Equal(OnboardingStep.Changes, BancCapture.Field<int>(window, "_currentStep"));

            // Fin du tutoriel (« Continuer l'accueil ») : passe à l'étape 2
            window.OnTutorialClosed(completed: true);
            Assert.Equal(OnboardingStep.HowTo, BancCapture.Field<int>(window, "_currentStep"));
        }
        finally
        {
            window.Dispose();
        }
    }

    [Fact]
    public void Molette_dialogue_pause_accumule_les_petits_deltas_pave_tactile()
    {
        var wheel = new SettingsScrollState();
        int totalNotches = 0;
        for (int i = 0; i < 4; i++)
            totalNotches += wheel.ConsumeWheel(30);
        Assert.Equal(1, totalNotches);
        Assert.Equal(0, wheel.ConsumeWheel(0));
        Assert.Equal(2, wheel.ConsumeWheel(240));
    }

    [Fact]
    public void Bulle_suspension_utilisateur_arme_le_clic_vers_Parametres_pas_les_bulles_securite()
    {
        using var iso = new BancCapture.Isolation();
        var (tray, faux, _) = OutilsTray130.Tray();
        faux.IconePresente = true;
        BancCapture.SetField(tray, "_wasEnabledBeforeAutoDisable", true);

        BancCapture.Call(tray, "AnnounceSuspension", CompatibilitySuspendReason.UserOverride, "notepad.exe", "Notepad");
        Assert.Equal("Suspension", BancCapture.Field<object>(tray, "_pendingBalloon")!.ToString());
        Assert.Equal("notepad.exe", BancCapture.Field<string>(tray, "_suspensionBalloonProcess"));

        // Une bulle de sécurité (RemoteAccess / AntiCheat) ne doit PAS armer de clic vers les réglages.
        BancCapture.Call(tray, "AnnounceSuspension", CompatibilitySuspendReason.RemoteAccess, "parsecd.exe", "Parsec");
        Assert.Equal("None", BancCapture.Field<object>(tray, "_pendingBalloon")!.ToString());
    }

    [Fact]
    public void Recherche_de_caractere_gere_PageHaut_PageBas_Debut_Fin()
    {
        Assert.Equal(-1, CharacterSearch.MoveListSelection(0, 0, 8, 0x22));
        Assert.Equal(8, CharacterSearch.MoveListSelection(0, 20, 8, 0x22));   // PageDown
        Assert.Equal(19, CharacterSearch.MoveListSelection(15, 20, 8, 0x22)); // PageDown clamped
        Assert.Equal(7, CharacterSearch.MoveListSelection(15, 20, 8, 0x21));  // PageUp
        Assert.Equal(0, CharacterSearch.MoveListSelection(3, 20, 8, 0x21));   // PageUp clamped
        Assert.Equal(0, CharacterSearch.MoveListSelection(12, 20, 8, 0x24));  // Home
        Assert.Equal(19, CharacterSearch.MoveListSelection(2, 20, 8, 0x23));  // End
    }

    [Fact]
    public void Bilan_exercice_propose_Retravailler_ces_caracteres_en_cas_de_faute()
    {
        using var isolation = new BancCapture.Isolation();
        var window = OutilsAccueilReglages130.OuvrirLecons();
        try
        {
            Assert.True((bool)BancCapture.Call(window, "SelectExercise",
                LessonCatalogLoader.InitiationModuleId, LessonCatalogLoader.InitiationLessonId, 0, false)!);
            var session = BancCapture.Field<LessonTypingSession>(window, "_session")!;
            // Prolonger avec une faute volontaire sur le premier caractère attendu
            char first = session.GetNextExpectedCharacter()!.Value;
            char wrong = first == 'x' ? 'z' : 'x';
            session.TypeCharAndAdvanceLine(wrong);
            if (session.NeedsBackspaceCorrection) session.Backspace();
            while (!session.IsExerciseComplete)
            {
                char expected = session.GetNextExpectedCharacter()!.Value;
                session.TypeCharAndAdvanceLine(expected);
            }
            BancCapture.SetField(window, "_showSummary", true);

            var hard = session.Stats.GetHardestCharacters(3);
            Assert.NotEmpty(hard);
            Assert.True((bool)BancCapture.Call(window, "CanPracticeHardCharacters", hard)!);

            BancCapture.Call(window, "PracticeHardCharacters", hard);
            Assert.NotNull(BancCapture.Field<object?>(window, "_homeComposed"));
            Assert.False(BancCapture.Field<bool>(window, "_showSummary"));
        }
        finally
        {
            BancCapture.Teardown(window);
        }
    }
}
