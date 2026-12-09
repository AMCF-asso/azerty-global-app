namespace AZERTYGlobal;

internal static partial class L
{
    public static string LessonsWin_WindowTitle => T($"{Product} — Leçons", $"{Product} — Lessons");
    public static string LessonsWin_Title => Tray_MenuLessons; // "Leçons"/"Lessons" — réutilisé tel quel
    public static string LessonsWin_ExerciseCount(int done, int total) => T($"{done}/{total} exercices", $"{done}/{total} exercises");
    public static string LessonsWin_TabFree => T("Libre", "Free");
    public static string LessonsWin_SettingsTab => Tray_MenuSettings; // "Paramètres"/"Settings"

    // ── Panneau Paramètres ──────────────────────────────────────────
    public static string LessonsWin_SectionDisplay => T("Affichage", "Display");
    public static string LessonsWin_SectionActions => T("Actions", "Actions");
    public static string LessonsWin_ToggleAutoHints => T("Indices automatiques", "Automatic hints");
    public static string LessonsWin_ToggleSummary => T("Résumé après exercice", "Summary after exercise");
    public static string LessonsWin_ToggleFreeStats => T("Statistiques de l’écriture libre", "Free typing stats");
    // Le même réglage que Paramètres › Leçons : un seul libellé (audit UX du 09/11, L14).
    public static string LessonsWin_ToggleKeyboard => Notation_KeyboardUnderText;
    public static string LessonsWin_ToggleInvisibleMarkers => T("Marqueurs invisibles", "Invisible markers");
    public static string LessonsWin_ToggleOn => T("Activé", "On");
    public static string LessonsWin_ToggleOff => T("Désactivé", "Off");
    public static string LessonsWin_BtnResetFreeStats => T("Effacer les stats de l’écriture libre", "Clear free typing stats");
    public static string LessonsWin_BtnResetProgress => T("Réinitialiser la progression", "Reset progress");
    public static string LessonsWin_BtnResetStats => T("Effacer les statistiques", "Clear stats");

    // ── Exercice en cours ────────────────────────────────────────────
    public static string LessonsWin_ExerciseLabel(int current, int total) => T($"Exercice {current}/{total}", $"Exercise {current}/{total}");
    public static string LessonsWin_ExerciseDone => T("Exercice terminé", "Exercise done");
    public static string LessonsWin_LineLabel(int current, int total) => T($"Ligne {current}/{total}", $"Line {current}/{total}");
    public static string LessonsWin_ExerciseSuccess => T("Exercice réussi", "Exercise passed");
    public static string LessonsWin_Replay => T("Rejouer", "Play again");
    public static string LessonsWin_PracticeHardChars => T("Retravailler ces caractères", "Practice these characters");
    /// <summary>Bilan du parcours de l'accueil, sans chiffres (remontée n° 12, 07/11).</summary>
    public static string LessonsWin_TutorialEncouragement => T(
        "Bien joué. Prenez votre temps : la vitesse viendra d’elle-même.",
        "Well done. Take your time: speed will come on its own.");
    public static string LessonsWin_MetricSpeed => T("Vitesse", "Speed");
    public static string LessonsWin_MetricAccuracy => T("Précision", "Accuracy");
    public static string LessonsWin_MetricErrors => T("Erreurs", "Errors");
    public static string LessonsWin_MetricBest => T("Record", "Best");
    /// <summary>Vitesse affichée au récapitulatif (« 42 mots/min » / "42 WPM"),
    /// formatée par LessonsWindow.FormatWpm.</summary>
    public static string LessonsWin_SpeedValue(int wpm) => T($"{wpm} mots/min", $"{wpm} WPM");
    public static string LessonsWin_DetailNoHardChar(int seconds) => T(
        $"Temps : {seconds} s    Aucun caractère difficile sur cette tentative.",
        $"Time: {seconds}s    No difficult character on this attempt.");
    public static string LessonsWin_DetailHardChars(int seconds, string chars) => T(
        $"Temps : {seconds} s    À retravailler : {chars}",
        $"Time: {seconds}s    To practice: {chars}");

    // ── Boutons icônes (tooltips) ──────────────────────────────────────
    public static string LessonsWin_IconPrevious => Onboarding_Prev; // "Précédent"/"Previous"
    public static string LessonsWin_IconNext => Onboarding_Next; // "Suivant"/"Next"
    public static string LessonsWin_IconRestart => T("Recommencer", "Restart");
    public static string LessonsWin_IconHint => T("Indice", "Hint");
    /// <summary>Infobulle d'« Indice » sans indice affiché : dit aussi ce que fait le double-clic (audit 09/11, L11).</summary>
    public static string LessonsWin_HintTooltip => T(
        "Montre la touche à taper (double-clic : indices automatiques)",
        "Shows the key to press (double-click: automatic hints)");
    public static string LessonsWin_HintBackspace => T("Retour arrière → corriger", "Backspace → correct");

    // Nom de la surface de frappe pour l'UI Automation (loupe, Narrateur, NVDA).
    public static string LessonsWin_AutomationLineName => T("Texte à taper", "Text to type");
    // État lu par Narrateur sur le module ou la leçon affichés dans la barre latérale.
    public static string LessonsWin_AutomationSelected => T("sélectionné", "selected");

    // ── Mode libre ───────────────────────────────────────────────────
    // Un seul nom, celui du lien d'en-tête (QCM d'Antoine du 10/11, audit UX L14).
    public static string LessonsWin_FreeTitle => LessonsPaper_FreeTyping;
    public static string LessonsWin_FreeDescription => T(
        "Tapez librement pour mesurer le rythme. Le texte reste tant que l’application tourne, sans être enregistré.",
        "Type freely to measure your pace. Your text stays while the app runs and is never saved.");
    /// <summary>Champ du mode Libre plein (audit 09/11, E6 : la coupe à 220 caractères était muette).</summary>
    public static string LessonsWin_FreeFull(int max) => T(
        $"Champ plein : {max.ToString("#,0", System.Globalization.CultureInfo.GetCultureInfo("fr-FR"))} caractères au plus.",
        $"Field full: {max.ToString("#,0", System.Globalization.CultureInfo.GetCultureInfo("en-US"))} characters at most.");
    public static string LessonsWin_FreeStatsEmpty => T(
        "Mots/min : —    Caractères/min : —    Durée : 0 s    Corrections : 0",
        "WPM: —    Characters/min: —    Duration: 0s    Corrections: 0");
    public static string LessonsWin_FreeStatsFilled(string wpm, int cpm, int seconds, int backspaces) => T(
        $"Mots/min : {wpm}    Caractères/min : {cpm}    Durée : {seconds} s    Corrections : {backspaces}",
        $"WPM: {wpm}    Characters/min: {cpm}    Duration: {seconds}s    Corrections: {backspaces}");

    // ── Réinitialisation de la progression ──────────────────────────────
    public static string LessonsWin_ResetProgressConfirm => T(
        $"Réinitialiser toute la progression des leçons ?\n\nLes exercices réussis, les records et le suivi des caractères de « {LessonsHome_YourMap} » seront effacés. Les préférences, comme les indices automatiques, seront conservées.",
        $"Reset all lesson progress?\n\nCompleted exercises, best scores and the character tracking in “{LessonsHome_YourMap}” will be erased. Preferences, such as automatic hints, will be kept.");

    // ── Statut de frappe et indices ──────────────────────────────────
    public static string LessonsWin_StatusStrict => T(
        "Pas de retour arrière : retapez le bon caractère pour corriger.",
        "No Backspace: retype the correct character to fix a mistake.");
    public static string LessonsWin_StatusFlexible => T(
        "Retour arrière autorisé. Le collage est bloqué.",
        "Backspace is allowed. Pasting is blocked.");
    public static string LessonsWin_StatusTolerated => T(
        "Une espace ordinaire et l’apostrophe droite sont acceptées.",
        "A regular space and the straight apostrophe are accepted.");
    public static string LessonsWin_PausedNotice => T(
        $"{Product} est en pause : réactivez-le depuis la zone de notification pour taper.",
        $"{Product} is paused: resume it from the notification area to type.");

    /// <summary>Placeholders {ALTGR}/{SHIFT}/{CAPS} dans les instructions de lessons.json.</summary>
    public static string LessonsWin_PlaceholderShift => T("Maj", "Shift");
    public static string LessonsWin_PlaceholderCaps => T("Verr. Maj.", "Caps Lock");
}
