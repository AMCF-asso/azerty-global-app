namespace AZERTYGlobal;

internal static partial class L
{
    // ── Erreurs de démarrage ─────────────────────────────────────────
    public static string Tray_WindowCreationError => T(
        $"Impossible de créer la fenêtre interne d’{Product}. L’application va se fermer.",
        $"{Product} couldn’t create its internal window. The app will close.");
    public static string Tray_StartupError => T(
        $"{Product} n’a pas pu démarrer correctement.\n\n" +
        "Le détail technique a été enregistré dans error.log. " +
        $"Si le problème persiste, écrivez à contact@{ProductIdentity.SiteDomain}.",
        $"{Product} couldn’t start properly.\n\n" +
        "Technical details were recorded in error.log. " +
        $"If the problem persists, email contact@{ProductIdentity.SiteDomain}.");

    // ── Balloons d'état ───────────────────────────────────────────────
    // ── Titres des notifications (audit du 2026-08-23) ────────────────
    // Le titre porte l'etat, le corps ne dit que l'action. Le nom du produit reste dans
    // le corps : l'attribution systeme n'est documentee qu'a partir de Windows 11, et
    // 569 des 1 604 installations du Store sont sous Windows 10.
    public static string Tray_ActiveTitle => T("Actif", "Active");
    public static string Tray_PausedTitle => T("En pause", "Paused");
    public static string Tray_DisabledTitle => T("Désactivé", "Off");
    public static string Tray_ActiveAgainTitle => T("De nouveau actif", "Active again");
    public static string Tray_PausedForDurationTitle(string durationText) =>
        T($"En pause pour {durationText}", $"Paused for {durationText}");
    public static string Tray_PausedUntilMorningTitle(bool tomorrow, string clock) => tomorrow
        ? T($"En pause jusqu’à demain {clock}", $"Paused until tomorrow {clock}")
        : T($"En pause jusqu’à {clock}", $"Paused until {clock}");
    public static string Tray_PauseEndedTitle => T("Pause terminée", "Pause ended");
    public static string Tray_PauseStoppedTitle => T("Pause arrêtée", "Pause stopped");
    // CE-T3 (CE-09) : Windows a refusé la minuterie qui termine la pause ; sans elle, la pause
    // ne finirait jamais. Le clavier reste donc actif.
    public static string Tray_PauseFailedTitle => T("Pause impossible", "Couldn’t pause");
    public static string Tray_PauseFailedBody => T(
        $"Windows n’a pas pu programmer la fin de la pause : {Product} reste actif. Réessayez dans un instant.",
        $"Windows couldn’t schedule the end of the pause, so {Product} stays on. Try again in a moment.");
    public static string Tray_PrecautionTitle => T("En pause par précaution", "Paused as a precaution");
    public static string Tray_ToggleRefusedTitle(string proc) =>
        T($"Activation refusée dans {proc}", $"Can’t turn on in {proc}");
    public static string Tray_SuspendedInTitle(string proc) =>
        T($"Suspendu dans {proc}", $"Suspended in {proc}");
    public static string Tray_SuspendedDuringTitle(string proc) =>
        T($"Suspendu pendant {proc}", $"Suspended during {proc}");
    public static string Tray_ForceRefusedTitle =>
        T("Compatibilité forcée refusée", "Can’t force compatibility");
    public static string Tray_ActiveBalloonBody => T(
        $"Ctrl + Maj + Verr. Maj. pour activer ou désactiver {Product}.",
        $"Ctrl + Shift + Caps Lock turns {Product} on and off.");
    public static string Tray_DisabledBalloonBody => T(
        $"Ctrl + Maj + Verr. Maj. pour réactiver {Product}.",
        $"Ctrl + Shift + Caps Lock turns {Product} back on.");
    public static string Tray_ActiveAgain => T(
        $"L’application qui suspendait {Product} n’est plus au premier plan.",
        $"The app that suspended {Product} is no longer in the foreground.");


    public static string Tray_ThisGameFallback => T("ce jeu", "this game");
    // Refus de bascule ET refus de compatibilite forcee : meme situation vue par
    // l'utilisateur, deux chemins de code. Le nom du process vit dans le titre.

    public static string Tray_PausedForDuration => T(
        $"{Product} reprendra tout seul, ou par le menu de l’icône.",
        $"{Product} will resume on its own, or from the icon menu.");
    // Un seul corps pour les deux fins de pause : seul le titre les distingue.
    public static string Tray_PauseOverBody => T(
        $"{Product} est de nouveau actif.",
        $"{Product} is active again.");


    // ── Tooltip ────────────────────────────────────────────────────────
    public static string Tray_TooltipSuspendedCompat => T($"Suspendu : cette application ne supporte pas la saisie d’{Product}", $"Suspended: this app does not support {Product} typing");
    public static string Tray_TooltipActive => T("Actif", "Active");
    public static string Tray_TooltipCapsLock => T("Verr. Maj.", "Caps Lock");
    public static string Tray_TooltipDeadKey(string symbol) => T($"Touche morte {symbol} : attend la lettre suivante", $"Dead key {symbol}: waiting for the next letter");

    // ── Sollicitation d'avis ────────────────────────────────────────────
    // Entrée tray de bascule directe de langue : libellée dans la langue CIBLE (même
    // logique que le drapeau de la fenêtre de bienvenue) — en interface française on
    // propose « Switch to English » et inversement, d'où l'inversion volontaire des variantes.
    public static string Tray_MenuSwitchLanguage => T("Switch to English", "Passer en français");

    // Sollicitation d'avis (v1.2.0) — deux essais au maximum sur toute la vie de
    // l'installation, paramétrés par le rang de l'essai. Le second ne répète pas le
    // premier : il ajoute le cadre associatif que le premier laisse de côté.
    // Aucune des deux n'annonce sa propre fin. La formule « c'est la dernière fois qu'on
    // vous le demande », décidée le 2026-08-16 pour lever la crainte du harcèlement, a été
    // retirée le 2026-08-18 au premier smoke test : annoncer un plafond fait peser la
    // demande au lieu de l'alléger. Aucune ne donne d'ordre non plus — la ligne de clic
    // est descriptive, elle dit ce que la notification ouvre au lieu de l'imposer.
    // Aucun chiffre d'usage n'y figure — décision du 2026-08-16 : les statistiques restent
    // affaire de la fenêtre « Mes statistiques », pas des notifications. Le texte reste
    // neutre : les règles du Store autorisent à solliciter un avis, pas à orienter vers
    // une note positive.
    public static string Tray_ReviewPromptTitle(int attempt) => attempt >= 2
        ? T($"Votre avis sur {Product} ?", $"Your feedback on {Product}?")
        : T($"{Product} vous plaît ?", $"Enjoying {Product}?");

    // Corps nommés par CIBLE du clic (Store ou page feedback) : depuis la v1.2.0 le
    // packagé vise toujours le Store, la page feedback ne sert plus qu'aux installations
    // hors Store, qui n'ont pas de fiche à noter.
    public static string Tray_ReviewPromptBodyStore(int attempt) => attempt >= 2
        ? T("Gratuit, libre, porté par une association. Un avis sur le Store est le plus simple pour le soutenir.\nCette notification ouvre la fenêtre de notation.",
            "Free, open source, run by a nonprofit. A review on the Store is the simplest way to support it.\nThis notification opens the rating window.")
        : T("Le projet est gratuit et libre. Un avis sur le Store est le plus simple pour le soutenir.\nCette notification ouvre la fenêtre de notation.",
            "The project is free and open source. A review on the Store is the simplest way to support it.\nThis notification opens the rating window.");

    public static string Tray_ReviewPromptBodyFeedback(int attempt) => attempt >= 2
        ? T("Gratuit, libre, porté par une association. Votre avis est le plus simple pour le soutenir.\nCette notification ouvre la page d’avis.",
            "Free, open source, run by a nonprofit. Your feedback is the simplest way to support it.\nThis notification opens the feedback page.")
        : T("Le projet est gratuit et libre. Votre avis est le plus simple pour le soutenir.\nCette notification ouvre la page d’avis.",
            "The project is free and open source. Your feedback is the simplest way to support it.\nThis notification opens the feedback page.");

    // Boutons des toasts (audit du 2026-08-23). Ils remplacent la ligne « Cette
    // notification ouvre… » que le corps portait faute d'element <actions>.
    public static string Tray_ToastBtnRate => T("Noter", "Rate");
    public static string Tray_ToastBtnEnable => T("Activer", "Turn on");

    // ── Menu tray ────────────────────────────────────────────────────
    public static string Tray_MenuDisable => T("Désactiver\tCtrl+Maj+Verr. Maj.", "Turn off\tCtrl+Shift+Caps Lock");
    public static string Tray_MenuEnable => T("Activer\tCtrl+Maj+Verr. Maj.", "Turn on\tCtrl+Shift+Caps Lock");
    // Pause (décisions d'Antoine du 2026-09-28) : un sous-menu de durées, et pendant la
    // pause l'heure de la reprise automatique à côté de « Reprendre maintenant ».
    public static string Tray_MenuResumeNow(string when) =>
        T($"Reprendre maintenant (reprise auto {when})", $"Resume now (auto-resume {when})");
    public static string Tray_MenuPause => T("Mettre en pause", "Pause");
    public static string Tray_MenuPause15 => T("15 minutes", "15 minutes");
    public static string Tray_MenuPause30 => T("30 minutes", "30 minutes");
    public static string Tray_MenuPause60 => T("1 heure", "1 hour");
    public static string Tray_MenuPause120 => T("2 heures", "2 hours");
    public static string Tray_MenuPauseUntilMorning(bool tomorrow, string clock) => tomorrow
        ? T($"Jusqu’à demain {clock}", $"Until tomorrow {clock}")
        : T($"Jusqu’à {clock}", $"Until {clock}");
    public static string Tray_MenuPauseCustom => T("Personnaliser…", "Custom…");
    public static string Tray_MenuHideVirtualKeyboard(TypingEngine.Windows.ShortcutModifiers mods, string key) =>
        T($"Masquer le clavier virtuel\t{SettingsClarity_ComboCompact(mods, key)}", $"Hide virtual keyboard\t{SettingsClarity_ComboCompact(mods, key)}");
    public static string Tray_MenuVirtualKeyboard(TypingEngine.Windows.ShortcutModifiers mods, string key) =>
        T($"Afficher le clavier virtuel\t{SettingsClarity_ComboCompact(mods, key)}", $"Show virtual keyboard\t{SettingsClarity_ComboCompact(mods, key)}");
    public static string Tray_MenuSearchCharacter(TypingEngine.Windows.ShortcutModifiers mods, string key) =>
        T($"Rechercher un caractère\t{SettingsClarity_ComboCompact(mods, key)}", $"Find a character\t{SettingsClarity_ComboCompact(mods, key)}");
    public static string Tray_MenuHideVirtualKeyboard(string key) =>
        Tray_MenuHideVirtualKeyboard(TypingEngine.Windows.ShortcutModifierRules.Default, key);
    public static string Tray_MenuVirtualKeyboard(string key) =>
        Tray_MenuVirtualKeyboard(TypingEngine.Windows.ShortcutModifierRules.Default, key);
    public static string Tray_MenuSearchCharacter(string key) =>
        Tray_MenuSearchCharacter(TypingEngine.Windows.ShortcutModifierRules.Default, key);
    public static string Tray_MenuLessons => T("Leçons", "Lessons");
    public static string Tray_MenuWelcomeWindow => T("Revoir l’accueil", "Reopen the welcome screen");

    /// <summary>Titre du sous-menu des couches maintenables (décision S2-3 du 2026-09-02).</summary>
    // Le nom de la fenêtre qu'il ouvre et de la fiche Store (audit UX du 09/11, W23).
    public static string Tray_MenuLayers => Layers_WindowTitleSuffix;

    /// <summary>Titre du sous-menu d'apprentissage (menu court du 2026-09-19).</summary>
    public static string Tray_MenuLearn => T("Apprendre", "Learn");

    /// <summary>Titre du sous-menu d'informations et de liens (menu court du 2026-09-19).</summary>
    public static string Tray_MenuAboutHelp => T("À propos et aide", "About and help");

    /// <summary>Dernière entrée du sous-menu Couches : ouvre la fenêtre complète.</summary>
    public static string Tray_MenuLayersConfigure => T("Configurer…", "Configure…");
    public static string Tray_MenuPrivacySecurity => T("Confidentialité et sécurité", "Privacy && security");
    public static string Tray_MenuPrintableGuide => T("Aide-mémoire imprimable", "Printable cheat sheet");
    public static string Tray_MenuFiveChanges => T("Les 5 changements", "The 5 changes");
    public static string Tray_MenuKeyboardCards => T("Cartes du clavier", "Keyboard cards");
    public static string Tray_MenuWhatsNew => T("Nouveautés de la version", "What’s new in this version");
    public static string Tray_MenuResources => T("Ressources", "Resources");
    public static string Tray_MenuRateStore => T("Noter sur le Microsoft Store", "Rate on the Microsoft Store");
    public static string Tray_MenuUpdateStore => T("Rechercher les mises à jour", "Check for updates");
    public static string Tray_MenuSupportProject => T("Soutenir le projet", "Support the project");
    public static string Tray_MenuGiveFeedback => T("Donner mon avis", "Give feedback");
    public static string Tray_MenuReportBug => T("Signaler un bug", "Report a bug");
    public static string Tray_MenuFeedbackSupport => T("Retours et soutien", "Feedback && support");
    public static string Tray_MenuSettings => T("Paramètres", "Settings");
    // Annonce unique du Défi du jour aux utilisateurs existants (v1.2.0, jamais réémise).
    public static string Tray_ChallengeAnnounceTitle =>
        T("Nouveau : le Défi du jour", "New: the daily challenge");
    public static string Tray_ChallengeAnnounceBody => T(
        $"Chaque jour, un extrait à taper dans {Product}, le même pour tout le monde. Cliquez pour ouvrir.",
        $"Every day, a passage to type in {Product}, the same one for everyone. Click to open.");
    // Relance unique du lancement automatique (v1.2.0, jamais réémise).
    public static string Tray_AutoStartNudgeTitle => T(
        $"Lancer {Product} au démarrage ?",
        $"Launch {Product} at startup?");
    public static string Tray_AutoStartNudgeBody => T(
        "L’application ne démarre pas encore avec Windows.\nCliquez pour activer le lancement au démarrage.",
        "The app doesn’t start with Windows yet.\nClick to turn on launch at startup.");
    public static string Tray_AutoStartEnabledTitle => T(
        "Lancement au démarrage activé",
        "Launch at startup enabled");
    public static string Tray_AutoStartEnabledBody => T(
        $"{Product} démarrera avec Windows. Vous pouvez changer ce choix dans les Paramètres.",
        $"{Product} will start with Windows. You can change this in Settings.");
    // Fichier illisible mis de côté (audit du 25/09) : une seule bulle, au démarrage pour
    // les réglages, à l'ouverture des Leçons pour la progression.
    public static string Tray_SettingsResetTitle => T("Paramètres réinitialisés", "Settings reset");
    public static string Tray_SettingsResetBody => T(
        $"Le fichier des paramètres d’{Product} était illisible. Une copie en est gardée. Refaites vos choix dans l’accueil.",
        $"{Product}’s settings file couldn’t be read. A copy of it is kept. Make your choices again on the welcome screen.");
    public static string Tray_ProgressResetTitle => T("Progression des leçons réinitialisée", "Lesson progress reset");
    public static string Tray_ProgressResetBody => T(
        $"Le fichier de progression d’{Product} était illisible. Une copie en est gardée, les leçons repartent du début.",
        $"{Product}’s lesson progress file couldn’t be read. A copy of it is kept, and lessons start over.");
    public static string Tray_MenuActiveApp(string procName) => T($"Application active : {procName}", $"Active app: {procName}");
    public static string Tray_MenuCompatAuto => T("Auto (détection automatique)", "Auto (automatic detection)");
    public static string Tray_MenuCompatForceOn => T("Mode jeu : saisie par combinaisons de touches", "Game mode: typing with key combinations");
    public static string Tray_MenuCompatForceOff => T("Forcer la désactivation", "Force off");
    public static string Tray_MenuCompatInfo => T($"Pourquoi {Product} se suspend…", $"Why {Product} pauses…");
    public static string Tray_MenuAppCompat => T("Compatibilité des applications", "App compatibility");
    public static string Tray_CompatInfoTitle => T("Compatibilité des applications", "App compatibility");
    public static string Tray_CompatInfoBody => T(
        $"{Product} adapte automatiquement son fonctionnement à l’application active.\n\n" +
        "Auto\nUtilise le mode normal, un mode spécial pour certains jeux, ou se suspend lorsque c’est nécessaire.\n\n" +
        "Mode jeu : saisie par combinaisons de touches\nTape les caractères avec les combinaisons de touches de Windows dans l’application sélectionnée, pour les jeux qui ignorent les caractères insérés directement.\n\n" +
        $"Forcer la désactivation\nSuspend {Product} uniquement dans l’application sélectionnée.\n\n" +
        $"Connexions à distance et machines virtuelles\n{Product} se suspend automatiquement lorsque Parsec, le Bureau à distance Microsoft, AnyDesk, TeamViewer, RustDesk, une console de machine virtuelle (Hyper-V, Windows Sandbox, VMware, VirtualBox) ou Citrix (un logiciel de bureau à distance d’entreprise) est au premier plan. Cela évite de transformer deux fois les frappes si {Product} fonctionne aussi sur l’ordinateur distant. Une machine virtuelle garde sa propre disposition de clavier.\n\n" +
        $"Fenêtres lancées en administrateur\nDans une fenêtre lancée en administrateur (terminal, installeur…), {Product} ne peut pas agir : la disposition de Windows s’applique.\n\n" +
        "La détection reste entièrement locale. Aucun nom d’application n’est transmis.",
        $"{Product} automatically adapts its behavior to the active app.\n\n" +
        "Auto\nUses normal mode, a special mode for some games, or suspends itself when necessary.\n\n" +
        "Game mode: typing with key combinations\nTypes characters with Windows key combinations in the selected app, for games that ignore directly inserted characters.\n\n" +
        $"Force off\nSuspends {Product} only in the selected app.\n\n" +
        $"Remote connections and virtual machines\n{Product} automatically suspends itself while Parsec, Microsoft Remote Desktop, AnyDesk, TeamViewer, RustDesk, a virtual machine console (Hyper-V, Windows Sandbox, VMware, VirtualBox), or Citrix (a company remote-desktop tool) is in the foreground. This prevents keystrokes from being transformed twice when {Product} also runs on the remote computer. A virtual machine keeps its own keyboard layout.\n\n" +
        $"Windows run as administrator\nIn a window run as administrator (terminal, installer…), {Product} cannot act: the Windows layout applies.\n\n" +
        "Detection stays entirely local. No app names are transmitted.");
    public static string Tray_MenuAbout => T("À propos", "About");
    public static string Tray_MenuResetOnboardingDebug => T("🛠 [DEBUG] Réinitialiser onboarding", "🛠 [DEBUG] Reset onboarding");
    public static string Tray_MenuQuit => T("Quitter", "Quit");
}
