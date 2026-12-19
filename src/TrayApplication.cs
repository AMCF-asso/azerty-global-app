// Application system tray — interface utilisateur via Win32 API natif (pas de WinForms)
using System.Runtime.InteropServices;

namespace AZERTYGlobal;

/// <summary>
/// Gère l'icône dans la zone de notification et le menu contextuel.
/// Utilise directement l'API Win32 (Shell_NotifyIcon, CreatePopupMenu, etc.)
/// pour éviter la dépendance à WinForms et permettre le trimming/AOT.
/// </summary>
sealed class TrayApplication : IDisposable
{
    // ── Window messages (spécifiques TrayApplication) ────────────
    private const uint WM_APP = 0x8000;
    private const uint WM_TRAYICON = WM_APP + 1;
    private const uint WM_APP_SEARCH = WM_APP + 2;
    private const uint WM_APP_VKBD = WM_APP + 3;
    private const uint WM_APP_STATE = WM_APP + 6;
    private const uint WM_APP_SECURE_RECHECK = WM_APP + 7;
    // M3.1 I5 (1.3.0) : Ctrl+Maj+Verr. Maj arrive dans le rappel du hook ; la bascule (icône,
    // bulle, fenêtre de bascule) s'exécute au retour dans la boucle de messages.
    private const uint WM_APP_TOGGLE = WM_APP + 5;
    // Activation de toast COM re-routée par la file de messages du fil UI (v1.2.0).
    // wParam = 1 : action=review, cible Store ; wParam = 2 : action=review, cible
    // page feedback (répartition tirée à l'affichage — un toast antérieur sans
    // segment target= vaut cible Store, comportement historique).
    // wParam = 3 : action=autostart, relance unique du lancement au démarrage.
    private const uint WM_APP_TOAST = WM_APP + 4;

    // ── Menu IDs ────────────────────────────────────────────────────
    private const int IDM_TOGGLE = 1001;
    private const int IDM_SITE = 1003;
    private const int IDM_KEYBOARD = 1006;
    private const int IDM_SEARCH = 1007;
    internal const int IDM_BUG = 1009;
    internal const int IDM_ONBOARDING = 1010;
    private const int IDM_SETTINGS = 1012;
    internal const int IDM_SUPPORT = 1013;
    internal const int IDM_FEEDBACK = 1014;
    private const int IDM_ABOUT = 1016;
    internal const int IDM_EXERCISES = 1023;
    private const int IDM_GUIDE_CHANGES = 1024;
    private const int IDM_GUIDE_PDF = 1025;
    private const int IDM_CARDS = 1026;
    // « Reprendre maintenant » pendant une pause, « Personnaliser… » sinon.
    private const int IDM_PAUSE = 1027;
    // Sous-menu Pause (décision du 2026-09-28) : durées toutes faites.
    private const int IDM_PAUSE_15 = 1044;
    private const int IDM_PAUSE_30 = 1045;
    private const int IDM_PAUSE_60 = 1046;
    private const int IDM_PAUSE_120 = 1047;
    private const int IDM_PAUSE_MORNING = 1048;
    private const int IDM_PRIVACY = 1028;
    internal const int IDM_DISCORD = 1029;
    private const int IDM_RELEASE_NOTES = 1030;
    private const int IDM_MAINTAINABLE_LAYERS = 1040;
    // Sous-menu Couches (décision S2-3 du 2026-09-02) : une entrée cochable par couche.
    private const int IDM_LAYER_GREEK = 1041;
    private const int IDM_LAYER_CYRILLIC = 1042;
    private const int IDM_LAYER_SCIENTIFIC = 1043;
    internal const int IDM_RATE_STORE = 1031;
    // « Rechercher les mises à jour » (1.3.2) : ouvre la page des mises à jour du Store, au clic
    // seulement. Aucune vérification automatique : la promesse « aucun envoi réseau
    // automatique » de la fiche Store, du guide entreprise et de la note RGPD reste vraie.
    internal const int IDM_UPDATE_STORE = 1049;
    private const int IDM_STATS = 1032;
    private const int IDM_SWITCH_LANGUAGE = 1033;
    private const int IDM_QUIT = 1005;
    // Sous-menu compatibilité jeu (v0.9.7)
    private const int IDM_COMPAT_AUTO = 1020;
    private const int IDM_COMPAT_FORCE_ON = 1021;
    private const int IDM_COMPAT_FORCE_OFF = 1022;
    private const int IDM_COMPAT_INFO = 1034;
    internal const int IDM_CHALLENGE = 1035;
#if DEBUG
    private const int IDM_RESET_ONBOARDING = 1015;
#endif

    // ── Shell_NotifyIcon ────────────────────────────────────────────
    private const uint NIM_ADD = 0;
    private const uint NIM_MODIFY = 1;
    private const uint NIM_DELETE = 2;
    private const uint NIF_MESSAGE = 0x01;
    private const uint NIF_ICON = 0x02;
    private const uint NIF_TIP = 0x04;
    private const uint NIF_INFO = 0x10;
    private const uint NIIF_WARNING = 0x02;
    // Icone fournie par l'application plutot que glyphe systeme (NIIF_ICON_MASK).
    private const uint NIIF_USER = 0x04;
    // Sans ce drapeau, Windows prend la taille SM_CXSMICON et reduit l'icone 32x32.
    private const uint NIIF_LARGE_ICON = 0x20;

    // GetSystemMetrics : taille d'icône système « large », suit l'échelle d'affichage.
    private const int SM_CXICON = 11;
    // Événements balloon reçus via uCallbackMessage (Shell32 ≥ 6.0, donc toujours sur Win10/11)
    private const uint NIN_BALLOONTIMEOUT = 0x0404;
    private const uint NIN_BALLOONUSERCLICK = 0x0405;

    // Deep link vers le volet « Donner un avis » de la fiche Microsoft Store de l'app
    private const string StoreReviewUrl = ProductIdentity.StoreReviewUrl;

    // ── Sollicitation d'avis ────────────────────────────────────────
    // Plafond, seuils et décision : ReviewPromptGate (audit du 25/09, A-02). Même valeur
    // que ReviewPromptGate.ErrorCooldownHours, gardée ici pour les témoins qui la lisent.
    internal const int ReviewPromptErrorCooldownHours = ReviewPromptGate.ErrorCooldownHours;

    // ── Menu flags ──────────────────────────────────────────────────
    private const uint MF_STRING = 0x0000;
    private const uint MF_SEPARATOR = 0x0800;
    private const uint MF_GRAYED = 0x0001;
    private const uint MF_POPUP = 0x0010;
    private const uint MF_CHECKED = 0x0008;
    private const uint TPM_RIGHTBUTTON = 0x0002;
    private const uint TPM_BOTTOMALIGN = 0x0020;

    // ── MessageBox ──────────────────────────────────────────────────
    private const uint MB_OK = 0x00;
    private const uint MB_ICONERROR = 0x10;
    private const uint MB_ICONINFORMATION = 0x40;

    // ═══════════════════════════════════════════════════════════════
    // Champs d'instance
    // ═══════════════════════════════════════════════════════════════
    private IntPtr _hWnd;
    private IntPtr _hIcon;
    // Handle distinct de _hIcon : UpdateIcon detruit celui du tray a chaque
    // changement d'etat, ce qui invaliderait un hBalloonIcon pointant dessus.
    private IntPtr _hBalloonIcon;
    private Win32.NOTIFYICONDATAW _nid;
    private ITrayShell? _shell;

    /// <summary>
    /// Appels Win32 à effet (minuteries, icône, messages postés, boîtes, liens, menu, horloge
    /// des messages) : <see cref="Win32TrayShell"/> en production, un faux dans les tests.
    /// Repli sur le réel si rien n'est posé, y compris pour un objet créé sans constructeur
    /// (<c>RuntimeHelpers.GetUninitializedObject</c>, tests existants).
    /// </summary>
    internal ITrayShell Shell
    {
        get => _shell ?? Win32TrayShell.Instance;
        set => _shell = value;
    }

    /// <summary>
    /// Heure murale de la pause (audit temps et horloge du 17/11, TH-04, couture décidée par le
    /// QCM du 17/11) : l'horloge système en production, une horloge réglable dans les tests.
    /// Même repli que <see cref="Shell"/> pour un objet créé sans constructeur.
    /// </summary>
    internal Func<DateTimeOffset> UtcClock
    {
        get => _utcClock ?? DefaultUtcClock;
        set => _utcClock = value;
    }
    private Func<DateTimeOffset>? _utcClock;
    private static readonly Func<DateTimeOffset> DefaultUtcClock = () => DateTimeOffset.UtcNow;
    private readonly Win32.WNDPROC _wndProcDelegate; // prevent GC
    private KeyboardHook? _hook;
    private KeyMapper? _mapper;
    private bool _sessionLocked;
    private Layout? _layout;
    private VirtualKeyboard? _virtualKeyboard;
    private CharacterSearch? _characterSearch;
    private OnboardingWindow? _onboarding;
    private SettingsWindow? _settings;
    private MaintainableLayersWindow? _maintainableLayersWindow;
    private LayerIndicatorWindow? _layerIndicator;
    private AboutWindow? _about;
    private UsageStatsWindow? _usageStats;
    private ToggleNotification? _toggleNotification;
    private LessonsWindow? _lessons;
    private IntPtr _lastForegroundBeforeTrayMenu;
    /// <summary>État affiché par le dernier menu contextuel (M3.1 I4), lu par sa commande.</summary>
    private MenuShownState? _menuShownState;

    // Si conflit layout systeme detecte au demarrage, l'onboarding est differe et n'est
    // affiche qu'apres que l'utilisateur a clique « Garder l'app » dans LayoutConflictWindow.
    // Sinon, ce flag reste a false et l'onboarding s'affiche normalement.
    private bool _pendingOnboardingShow;
    // La sollicitation d'avis était due au démarrage mais la fenêtre d'accueil occupait
    // l'écran : elle est reprise à la fermeture de celle-ci. Jusqu'en v1.1 elle vivait
    // dans le `else` du test d'accueil et se trouvait donc perdue, définitivement, pour
    // tout utilisateur qui revoyait l'accueil à chaque démarrage.
    private bool _reviewPromptDeferred;
    // Premier lancement de la version installée et présence de statistiques d'usage à ce
    // moment (audit 24/09) : l'essai 1 d'une installation migrée attend le lendemain.
    // Null si l'écriture a échoué : l'essai 1 est alors refusé pour cette session.
    private ConfigManager.VersionFirstRun? _versionFirstRun;
    private bool _activationConsent = ConfigManager.ActivationConsent;
    private bool _startupFailed;
    private bool _enabled = ConfigManager.ActivationConsent;
    private DateTimeOffset? _pauseUntilUtc;
    private DateTimeOffset _pauseLastTickUtc; // heure murale du dernier tic de pause (TH-04)

    // Nature de la dernière balloon cliquable affichée : le clic sur une balloon est
    // routé selon cette valeur (avis → page d'avis, défi → séance). Invalidé dès qu'une
    // autre balloon la remplace ou qu'elle expire. L'avis ne concerne plus que le canal
    // balloon (hors package, ou repli si le toast COM échoue — ToastActivation, v1.2.0).
    private enum PendingBalloonKind { None, Review, Training, Announcement, AutoStart, Suspension }
    private PendingBalloonKind _pendingBalloon;
    private string? _suspensionBalloonProcess;

    // Cible de la sollicitation d'avis en cours (canal balloon uniquement : le canal
    // toast transporte sa cible dans ses propres args, survivant au redémarrage).
    private bool _reviewTargetIsStore;

    // Serveur COM d'activation de toast enregistré (packagé uniquement). Si false,
    // la sollicitation d'avis reste une balloon classique (comportement v1.1.0).
    private bool _toastActivatorRegistered;

    // Compatibilité jeux (v0.9.7) : couche de détection foreground + désactivation auto anti-cheat
    private readonly IWin32Api _win32Api = new RealWin32Api();
    private readonly IWindowsTypingHost _typingHost = new AzertyGlobalWindowsTypingHost();
    private ForegroundMonitor? _foregroundMonitor;
    private bool _wasEnabledBeforeAutoDisable;
    private bool _suspendedForCompatibility;
    // Raison pour laquelle le hook a ete configure la derniere fois. Les quatre raisons
    // rendent toutes CompatibilityMode.DisabledAntiCheat, donc passer d'une application
    // suspendue a une autre ne change ni le mode ni _suspendedForCompatibility : sans
    // cette memoire, OnForegroundChanged ne voit aucune transition et laisse le hook
    // configure pour l'application precedente (ecart 8 de la recette VM du 2026-09-19,
    // trou de transition mesure par l'audit du 2026-09-20).
    private CompatibilitySuspendReason _appliedSuspendReason = CompatibilitySuspendReason.None;

    public TrayApplication()
    {
        // Garder une référence au delegate pour empêcher le GC de le collecter
        _wndProcDelegate = WndProcCallback;

        // Créer une fenêtre cachée pour recevoir les messages tray
        var hInstance = Win32.GetModuleHandleW(null);
        var className = ProductIdentity.WindowClass("Wnd");

        // Audit du 25/09, X-01 : une classe refusée ne crée pas de fenêtre, et l'erreur
        // ci-dessous s'affiche.
        _hWnd = NativeWindow.RegisterClass(className, _wndProcDelegate, arrowCursor: false)
            ? Win32.CreateWindowExW(0, className, ProductIdentity.DisplayName,
                0, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, hInstance, IntPtr.Zero)
            : IntPtr.Zero;
        if (_hWnd == IntPtr.Zero)
        {
            _startupFailed = true;
            // Sans fenêtre de messages, rien ne peut fonctionner (tray, timers, hook events).
            Shell.MessageBoxW(IntPtr.Zero,
                L.Tray_WindowCreationError,
                L.Common_ErrorTitle, MB_OK | MB_ICONERROR);
            Win32.PostQuitMessage(1);
            return;
        }

        // Notifications de session (verrouillage/déverrouillage, RDP) → réinstallation du hook.
        // Best-effort : un échec n'empêche pas le fonctionnement nominal.
        Win32.WTSRegisterSessionNotification(_hWnd, Win32.NOTIFY_FOR_THIS_SESSION);

        // Icône tray
        // Couleur de l'état réel dès la première image : grise tant que l'accord d'activation
        // manque ou que l'application est désactivée (UpdateIcon suit ensuite).
        // Audit 1.3.0, A11 : le logo du produit, à la taille de la zone de notification.
        _hIcon = TrayIcon.Create(ShouldProcessHook, capsLock: false, suspended: false);
        // L'icône balloon (logo produit) se crée à chaque émission, jamais ici :
        // NIIF_LARGE_ICON exige la taille SM_CXICON du moment, qui suit l'échelle
        // d'affichage (F6 du smoke v1.2.0 — 32 px codé en dur = bulle rejetée à 125 %).

        _nid = new Win32.NOTIFYICONDATAW
        {
            cbSize = (uint)Marshal.SizeOf<Win32.NOTIFYICONDATAW>(),
            hWnd = _hWnd,
            uID = 1,
            uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP,
            uCallbackMessage = WM_TRAYICON,
            hIcon = _hIcon,
            szTip = ProductIdentity.DisplayName + " v" + Program.Version,
            szInfo = "",
            szInfoTitle = ""
        };
        AddTrayIcon(firstAttempt: true);

        // Le tooltip du tray garde son texte tant que l'état ne change pas : le rafraîchir
        // explicitement quand la langue change (Paramètres ou onboarding).
        ConfigManager.AppLanguageChanged += _ => UpdateTooltip();

        // Activateur de toast COM (v1.2.0) : Windows livre le clic sur un toast à CE
        // processus au lieu de relancer l'exécutable. Packagé uniquement — hors package,
        // les balloons Shell_NotifyIcon restent le canal (aucun AUMID enregistré).
        // Le callback arrive sur ce fil (STA), éventuellement imbriqué dans une attente
        // qui pompe → re-routage PostMessage avant toute action.
        if (ConfigManager.IsPackaged)
        {
            _toastActivatorRegistered = ToastActivation.Register();
            if (_toastActivatorRegistered)
            {
                ToastActivation.Activated += args =>
                {
                    if (args.Contains("action=review", StringComparison.Ordinal))
                        Shell.PostMessageW(_hWnd, WM_APP_TOAST,
                            args.Contains("target=feedback", StringComparison.Ordinal) ? (IntPtr)2 : (IntPtr)1,
                            IntPtr.Zero);
                    else if (args.Contains("action=autostart", StringComparison.Ordinal))
                        Shell.PostMessageW(_hWnd, WM_APP_TOAST, (IntPtr)3, IntPtr.Zero);
                };
            }
        }

        // Charger le layout et démarrer le hook
        try
        {
            // Audit 24/09 : lu AVANT LoadAndStart, donc avant toute frappe de ce lancement
            // (le hook ne reçoit rien tant que la boucle de messages ne tourne pas). Des
            // statistiques déjà présentes au premier lancement de cette version font de
            // l'installation une mise à jour d'une version qui a servi.
            try
            {
                _versionFirstRun = ConfigManager.EnsureCurrentVersionFirstRun(Program.Version,
                    DateOnly.FromDateTime(DateTime.Now), hadUsageBefore: UsageStats.FirstRemapDate != null);
            }
            catch (Exception ex)
            {
                ConfigManager.Log("EnsureCurrentVersionFirstRun", ex);
            }

            LoadAndStart();
            // Audit 1.3.0 n° 2 + v1.3.1 P1-9 : restaurer « Désactiver » et la pause AVANT
            // d'appliquer le premier plan initial, afin de ne jamais émettre de bulle de
            // suspension indue au démarrage en état désactivé ou en pause.
            RestorePersistedState();
            OnForegroundChanged();
            // Refléter l'état réel dans le tooltip dès le démarrage : le szTip posé au
            // NIM_ADD ne portait que « AZERTY Global vX.Y.Z » (sans « — Actif »), et
            // UpdateTooltip n'était sinon appelé qu'au premier changement d'état/langue
            // (constat smoke test 2026-07-17). Même chose pour l'icône, créée avant
            // LoadAndStart : elle suit l'état réel (grise sans accord, constat v1.3.0).
            UpdateIcon();
            UpdateTooltip();
            CheckSystemLayout(); // peut declencher LayoutConflictWindow et set _layoutPopupOpen

            // Date du premier lancement (clé firstRunTimestamp), écrite une fois. La
            // sollicitation d'avis ne la lit plus depuis la v1.2.0 (usage réel, pas
            // calendrier) : elle reste écrite pour les configs existantes et le diagnostic.
            ConfigManager.EnsureFirstRunTimestamp();

            // Stratégie AutoStartEnabled (1.3.0) : appliquée à chaque démarrage, sans boîte.
            AutoStart.ApplyPolicy(PolicyManager.Current.AutoStart);

            // Premier lancement : onboarding. Lancements suivants : notification balloon.
#if DEBUG
            // En debug, toujours afficher l'onboarding pour faciliter les tests
            bool shouldShowOnboarding = true;
#else
            // Afficher le wizard tant que ex1+ex2+ex3 ne sont pas tous complétés,
            // SAUF si l'utilisateur a explicitement désactivé l'option dans les Settings
            // (priorité au choix manuel — cf. Q2 du plan UX 2026-05-02).
            bool shouldShowOnboarding = ConfigManager.ActivationPromptAtStartup || (ConfigManager.ShowOnboardingAtStartup
                                     && ConfigManager.LearningMaxStepCompleted < TutorialSteps.DoneThreshold);
#endif
            if (shouldShowOnboarding)
            {
                // La sollicitation d'avis n'est plus subordonnée à l'absence d'accueil :
                // elle est différée, pas annulée (cf. _reviewPromptDeferred). Depuis l'audit
                // 24/09, ce relais ne sert plus qu'à l'essai 2 : l'essai 1 attend la frappe.
                _reviewPromptDeferred = true;
                if (_layoutPopupOpen)
                {
                    // Conflit layout systeme detecte : la mini-fenetre LayoutConflictWindow
                    // doit prendre le dessus. On differe l'affichage de l'onboarding au callback
                    // « Garder l'app ». Si l'utilisateur choisit « Quitter », l'onboarding ne
                    // s'affiche jamais (pas de flash visuel inutile).
                    _pendingOnboardingShow = true;
                }
                else
                {
                    ShowOnboardingNow();
                }
            }
            // Audit v1.3.0 A8 : différer aussi les annonces uniques (avis, défi, auto-start) dans
            // TIMER_STARTUP_BALLOON (1500 ms après NIM_ADD) afin qu'Explorer ne les jette pas en
            // silence tout en consommant leur drapeau. Et ne plus spammer la bulle « Actif » à
            // chaque démarrage ordinaire (P1-4) ; seule la reprise « Désactivé » reste annoncée.
            else
            {
                Shell.SetTimer(_hWnd, (UIntPtr)TIMER_STARTUP_BALLOON, STARTUP_BALLOON_DELAY_MS, IntPtr.Zero);
            }

            // config.json corrompu, mis de côté au chargement : le dire une fois. L'accord
            // manque désormais, donc l'accueil s'ouvre et la bulle « Actif » ne part pas.
            _settingsResetNoticePending = ConfigManager.TakeQuarantineNotice();
            if (_settingsResetNoticePending)
                Shell.SetTimer(_hWnd, (UIntPtr)TIMER_SETTINGS_RESET_NOTICE, STARTUP_BALLOON_DELAY_MS, IntPtr.Zero);
        }
        catch (Exception ex)
        {
            // v1.1 (reliquat v1.0) : ne plus afficher ex.Message brut à l'utilisateur —
            // le détail technique va dans error.log, l'utilisateur reçoit un message
            // clair avec un chemin d'action (support).
            ConfigManager.Log("TrayApplication ctor", ex);
            _startupFailed = true; // A22 : Run() ne pose pas le hook, WM_QUIT est en file
            Shell.MessageBoxW(IntPtr.Zero,
                L.Tray_StartupError,
                L.Common_ErrorTitle, MB_OK | MB_ICONERROR);
            Win32.PostQuitMessage(1);
        }
    }

    private void LoadAndStart()
    {
        var layout = LayoutLoader.LoadFromResource();
        _layout = layout;
        _mapper = new KeyMapper(layout, _win32Api, _typingHost);
        _mapper.StateChanged += OnStateChanged;
        _mapper.ToggleRequested += OnToggleShortcut;
        _hook = new KeyboardHook(_mapper, _typingHost);
        _hook.RawKeyDown += OnKeyPressed;
        _hook.SearchRequested += () => Shell.PostMessageW(_hWnd, WM_APP_SEARCH, IntPtr.Zero, IntPtr.Zero);
        _hook.SearchBlockedBySecureInput += () => Shell.PostMessageW(_hWnd, WM_APP_SEARCH, IntPtr.Zero, IntPtr.Zero);
        _hook.VirtualKeyboardRequested += () => Shell.PostMessageW(_hWnd, WM_APP_VKBD, IntPtr.Zero, IntPtr.Zero);
        _hook.VirtualKeyboardBlockedBySecureInput += () => Shell.PostMessageW(_hWnd, WM_APP_VKBD, IntPtr.Zero, IntPtr.Zero);
        _hook.LayoutMayHaveChanged += OnLayoutMayHaveChanged;
        ApplyHookState();
        // A22 (audit 1.3.0, PERF-1) : le hook n'est plus posé ici mais dans Run(), juste
        // avant la boucle de messages. Posé ici, chaque frappe du système attendait la fin
        // de la construction (fenêtres, premier plan, accueil) faute de pompe.

        // Synchroniser l'etat interne (CapsLock + modificateurs Shift/Ctrl/Alt) avec l'etat
        // reel du systeme. Cas critique : si l'utilisateur lance l'app pendant qu'un jeu
        // tient des touches (ex. Maj pour sprinter), le keydown initial a ete manque par
        // le hook. Sans ce sync, les frappes suivantes utilisent un etat modifs faux.
        _mapper.SyncState();

        // Le moteur ne lit aucune configuration : lui pousser les réglages des
        // couches maintenables au démarrage, puis à chaque enregistrement.
        PushMaintainableLayerSettings();

        try
        {
            _characterSearch = new CharacterSearch(new TextInsertionService(_mapper.TryEmitSearchText,
                canInsert: () => (!ShouldBlockHookCompletely || IsUserOverrideSuspension)
                    && _foregroundMonitor?.IsSecureInput != true,
                refreshTarget: () => _foregroundMonitor?.Recompute(),
                imposedSuspension: () => _foregroundMonitor?.CurrentSuspendReason
                    is CompatibilitySuspendReason.AntiCheat or CompatibilitySuspendReason.RemoteAccess));
            _characterSearch.InsertionIncomplete += () =>
                ShowBalloon(L.Layers_InsertIncompleteTitle, L.Layers_InsertIncompleteBody);
            _characterSearch.SelectionChanged += OnSearchSelectionChanged;
            _characterSearch.FallbackCopied += character =>
                ShowBalloon(L.Layers_InsertFallbackTitle, L.Layers_InsertFallbackBody(character));
            _characterSearch.ElevatedTargetCopied += character =>
                ShowBalloon(L.Layers_InsertElevatedTitle, L.Layers_InsertElevatedBody(character));
            _characterSearch.FallbackCopyFailed += character =>
                ShowBalloon(L.Layers_InsertFallbackFailedTitle, L.Layers_InsertFallbackFailedBody(character));
        }
        catch (Exception ex)
        {
            ConfigManager.Log("Init CharacterSearch", ex);
            _characterSearch = null;
        }

        try
        {
            _virtualKeyboard = new VirtualKeyboard(layout);
        }
        catch (Exception ex)
        {
            ConfigManager.Log("Init VirtualKeyboard", ex);
            _virtualKeyboard = null;
        }

        try
        {
            _layerIndicator = new LayerIndicatorWindow();
        }
        catch (Exception ex)
        {
            ConfigManager.Log("Init LayerIndicator", ex);
            _layerIndicator = null;
        }

        // Audit v1.3.0 P0-2 : ne plus appeler SetForegroundWindow(_hWnd) sur la fenêtre cachée
        // du tray au démarrage (volait le focus des autres applications au lancement).

        // Compatibilité jeux : instancier le ForegroundMonitor APRÈS création de la
        // fenêtre tray (HWND requis pour le SetTimer debounce). Mode dégradé si échec.
        try
        {
            _foregroundMonitor = new ForegroundMonitor(_win32Api, _hWnd, _typingHost);
            _foregroundMonitor.ForegroundChanged += OnForegroundChanged;
            _foregroundMonitor.InputDesktopSwitched += heure => ForgetHeldKeys(heure);   // Ctrl+Alt+Suppr, UAC (AFH-4)
            // Résultat UIA arrivé après le budget d'attente : le snapshot sécurisé
            // est périmé, replanifier un Recompute sur la boucle de messages.
            SecureInputDetector.ResultChangedLate += OnSecureInputLateResult;
            _mapper.SetForegroundMonitor(_foregroundMonitor);
            // Le ctor de ForegroundMonitor a déjà calculé le snapshot initial ; le constructeur
            // appelle RestorePersistedState() puis OnForegroundChanged() juste après LoadAndStart().
        }
        catch (Exception ex)
        {
            ConfigManager.Log("ForegroundMonitor init", ex);
            _foregroundMonitor = null;
        }

        // Audit overrides invalides : un override forceOn sur un process désormais
        // anti-cheat (liste mise à jour par release) doit être supprimé pour la sécurité utilisateur.
        AuditCompatibilityOverridesAtStartup();
    }

    /// <summary>
    /// Au démarrage, scanner les overrides utilisateur : si un override forceOn pointe
    /// sur un process désormais listé anti-cheat (mise à jour de la liste hardcodée),
    /// supprimer l'override + bulle d'avertissement (bypass NotificationsEnabled car
    /// c'est une notification de sécurité, pas de confort).
    /// </summary>
    private void AuditCompatibilityOverridesAtStartup()
    {
        try
        {
            var overrides = ConfigManager.GetAllCompatibilityOverrides();
            var conflicting = new List<string>();
            foreach (var (proc, mode) in overrides)
            {
                if (mode == "forceOn" && GameRegistry.IsAntiCheatProcess(proc, null))
                {
                    ConfigManager.SetCompatibilityOverride(proc, null);
                    conflicting.Add(proc);
                    // Audit sécu 2026-05 SEV-A1-02 : anonymisation du process name dans le log.
                    ConfigManager.LogCompatCriticalEvent("OverrideInvalidCleanup",
                        $"removed forceOn for '{ConfigManager.AnonymizeProcessName(proc)}' (now anti-cheat-listed)");
                }
            }
            if (conflicting.Count > 0)
            {
                var list = string.Join(", ", conflicting);
                // Bypass NotificationsEnabled : on utilise Shell_NotifyIconW directement
                ShowSecurityBalloon(L.TrayClarity_GameCompatRemovedTitle, L.TrayClarity_GameCompatRemovedBody(list));
            }
        }
        catch (Exception ex)
        {
            ConfigManager.Log("AuditCompatibilityOverridesAtStartup", ex);
        }
    }

    // Timer IDs pour la réinstallation du hook après démarrage
    private const uint TIMER_REHOOK = 9001;
    private const uint TIMER_REHOOK_2 = 9002;
    private const uint TIMER_REHOOK_3 = 9003;
    // Watchdog : Windows peut décrocher silencieusement un hook LL trop lent
    // (LowLevelHooksTimeout sous charge, reprise de veille). Réinstallation périodique
    // à identité constante — coût négligeable, récupération garantie ≤ 60 s.
    private const uint TIMER_HOOK_WATCHDOG = 9004;
    private const uint HOOK_WATCHDOG_INTERVAL_MS = 60_000;
    // Statistiques locales d'usage (v1.1) : sauvegarde différée, jamais sur le chemin
    // de la frappe. Cf. UsageStats.Flush.
    // AG130-10 : sonde de silence. Le watchdog ci-dessus repare, mais a l'aveugle et
    // en 60 s au pire — pendant lesquelles l'utilisateur tape en AZERTY natif sans
    // qu'un mot soit dit. La sonde compare le dernier rappel recu du hook a une
    // fenetre pendant laquelle une frappe a ete vue PAR AILLEURS (GetAsyncKeyState) :
    // une frappe sans rappel, c'est un hook decroche. Detection en ~4 s au lieu de 60,
    // et une trace dans le journal de compatibilite.
    private const uint TIMER_HOOK_PROBE = 9007;
    private const uint HOOK_PROBE_INTERVAL_MS = 2_000;
    private readonly HookSilenceWatchdog _hookSilence = new();
    private long _hookProbeWindowStartTicks = Environment.TickCount64;

    private const uint TIMER_STATS_FLUSH = 9005;
    private const uint STATS_FLUSH_INTERVAL_MS = 5 * 60_000;
    // Chien de garde du snapshot foreground (Écart 7, recette VM du 2026-09-19).
    // Un Alt+Tab peut laisser ForegroundMonitor figé sur la fenêtre du sélecteur :
    // GetEmitContext refuse alors toute émission, et rien ne le répare tant qu'aucun
    // événement de focus n'arrive — dans le Bloc-notes, qui n'en émet plus une fois
    // au premier plan, le remappage restait mort jusqu'à un aller-retour manuel.
    // Un tick ne coûte qu'un GetForegroundWindow ; le Recompute complet n'a lieu que
    // si le snapshot est réellement périmé. 250 ms est sous le seuil de perception
    // d'une frappe interrompue, sans peser sur la boucle de messages.
    private const uint TIMER_FOREGROUND_WATCHDOG = 9006;
    private const uint FOREGROUND_WATCHDOG_INTERVAL_MS = 250;
    // C5 (décision d'Antoine du 2026-09-24) : présence d'un hôte de prise en main à
    // distance (Parsec, AnyDesk…). L'énumération des processus part sur le pool de
    // threads : le rappel du hook tourne sur ce thread UI et ne doit jamais attendre
    // (LowLevelHooksTimeout). Il ne lit que le booléen du hook. 5 s suffisent : une
    // session distante s'ouvre après le lancement du logiciel, pas dans la même seconde.
    private const uint TIMER_REMOTE_HOST_PROBE = 9060;
    private const uint REMOTE_HOST_PROBE_INTERVAL_MS = 15_000;
    private int _remoteHostProbeRunning;
    private const uint TIMER_SINGLECLICK = 9010;

    // Un double clic sur l'icône envoie UP, DBLCLK, UP : le second relâchement appartient au
    // double clic et ne doit pas réarmer le simple clic (M3.7 I1, constat C3.1, sinon le menu
    // s'ouvrait en plus de l'action du double clic). Seul le fil de la fenêtre y touche.
    private bool _lButtonUpEndsDoubleClick;
    private const uint TIMER_LAYOUT_CHECK = 9020;
    private const uint TIMER_PAUSE = 9030;
    // Balloon « Actif » du démarrage : émis par timer one-shot, jamais dans la foulée
    // du NIM_ADD — le shell jette en silence une bulle demandée pendant que l'entrée
    // tray s'enregistre encore (constaté au smoke v1.2.0 du 2026-08-24 : cette bulle
    // n'apparaissait jamais, quand les mêmes bulles émises plus tard s'affichent).
    private const uint TIMER_STARTUP_BALLOON = 9040;
    private const uint STARTUP_BALLOON_DELAY_MS = 1500;
    // Réglages remis à zéro après un config.json corrompu (audit du 25/09) : même délai
    // que la bulle du démarrage, pour la même raison.
    private const uint TIMER_SETTINGS_RESET_NOTICE = 9041;
    private bool _settingsResetNoticePending;
    // Sollicitation d'avis au fil de la frappe (v1.3.0). Le chemin de démarrage ne voit
    // l'utilisateur qu'au lancement, c'est-à-dire au pire moment : il n'a encore rien
    // tapé. Ce timer attend qu'il vienne de franchir le seuil de caractères enrichis,
    // puis qu'il ait cessé de taper — on ne coupe pas une phrase en cours.
    //
    // ⛔ Le hook clavier ne pose PAS ce timer : il est sur le chemin critique de la
    // frappe et UsageStats.RecordEmittedText s'y interdit toute I/O. Le hook ne fait
    // qu'armer un drapeau en mémoire ; c'est ce tick, sur la boucle de messages, qui
    // lit le drapeau et décide. Le coût d'un tick est deux lectures d'entier sous lock.
    //
    // Le timer ne tourne que tant qu'une sollicitation reste possible, et se tue dès
    // qu'elle ne l'est plus. Résolution : l'affichage tombe entre 15 et 20 s après la
    // dernière frappe, ce qui est sans importance à cette échelle.
    private const uint TIMER_REVIEW_QUIET = 9050;
    private const uint REVIEW_QUIET_POLL_MS = 5_000;
    private const long REVIEW_QUIET_SILENCE_MS = 15_000;

    // C3.6 (audit par frappe au hasard, décision d'Antoine du 16 novembre 2026) : un
    // Explorer qui redémarre peut refuser le NIM_ADD envoyé sur TaskbarCreated, sa zone de
    // notification n'étant pas encore prête. Sans réessai, l'icône restait absente jusqu'au
    // redémarrage suivant d'Explorer. Réessai à intervalle fixe, borné : 15 × 2 s couvrent
    // un démarrage lent sans tourner indéfiniment si le shell n'a pas de zone de notification.
    private const uint TIMER_TRAY_ADD_RETRY = 9070;
    private const uint TRAY_ADD_RETRY_INTERVAL_MS = 2_000;
    private const int TRAY_ADD_MAX_RETRIES = 15;
    private int _trayAddRetries;

    // Message TaskbarCreated (Explorer restart / chargement tardif au boot)
    private readonly uint _wmTaskbarCreated = Win32.RegisterWindowMessageW("TaskbarCreated");
    // Relance depuis Démarrer signalée par une seconde instance packagée (audit 24/09,
    // RelaunchSignal) : même nom enregistré dans les deux processus.
    private readonly uint _wmRelaunchRequested = RelaunchSignal.RegisterMessage();

    private bool IsPaused => _pauseUntilUtc.HasValue;
    private bool ShouldBlockHookCompletely => !_activationConsent || IsPaused || _suspendedForCompatibility;
    private bool ShouldProcessHook => _activationConsent && _enabled && !IsPaused && !_suspendedForCompatibility;

    // R3 + audit v1.3.1 P1-1 : suspension de confort (override utilisateur, élévation ou
    // disposition non française) tandis que l'app est consentie, active et hors pause.
    private bool IsUserOverrideSuspension =>
        _activationConsent && _enabled && !IsPaused &&
        ShouldServeSearchWhileBlocked(
            _suspendedForCompatibility,
            _foregroundMonitor?.CurrentSuspendReason ?? CompatibilitySuspendReason.None);

    /// <summary>
    /// R3 : la recherche de caractères suit exactement la détection des raccourcis sous
    /// suspension — seule la suspension choisie par l'utilisateur la sert. Une suspension
    /// imposée (anti-cheat, accès distant, premier plan inconnu) protège quelque chose ;
    /// un choix de confort n'a rien à protéger.
    ///
    /// ⚠️ Fonction pure et non la propriété : la propriété dépend de _foregroundMonitor,
    /// que la suite ne sait pas construire. C'est le trou du § 3 de la revue du 21/09.
    /// </summary>
    private static bool ShouldServeSearchWhileBlocked(
        bool suspendedForCompatibility, CompatibilitySuspendReason reason) =>
        suspendedForCompatibility &&
        reason is CompatibilitySuspendReason.UserOverride
            or CompatibilitySuspendReason.ElevatedForeground
            or CompatibilitySuspendReason.NonFrenchLayout;

    /// <summary>
    /// Un champ de mot de passe bloque-t-il la recherche ? Pas quand le premier plan n'est pas
    /// une application (barre des tâches d'où s'ouvre le menu, bureau, aucune fenêtre, nos
    /// fenêtres) : la sonde y répond « sécurisé » faute de contrôle qui a le focus, et
    /// l'entrée « Rechercher un caractère » restait grisée après une première recherche
    /// fermée (signalé par Antoine le 2026-11-12). L'insertion revérifie la cible réelle.
    /// </summary>
    private bool SecureInputBlocksSearch =>
        _mapper?.AdvancedFeaturesSuppressed == true && _foregroundMonitor?.ForegroundIsApplication != false;

    /// <summary>
    /// La recherche de caractères peut-elle s'ouvrir maintenant ? Une seule décision pour le
    /// raccourci, l'entrée du menu et son clic : le menu l'ignorait (R3 n'avait corrigé que le
    /// raccourci), si bien que « Rechercher un caractère » restait grisé dans une application
    /// que l'utilisateur a marquée « désactivée », alors que Ctrl+Maj+W y ouvrait la fenêtre.
    /// Fonction pure, pour la même raison que <see cref="ShouldServeSearchWhileBlocked"/>.
    /// </summary>
    private static bool CanOpenCharacterSearch(
        bool shouldProcessHook, bool userOverrideSuspension, bool secureInput) =>
        (shouldProcessHook || userOverrideSuspension) && !secureInput;

    /// <summary>Le clavier virtuel est un affichage consultable même en pause, désactivé ou
    /// suspendu ; seul l'écran d'accueil préalable (avant accord) ou un champ mot de passe le retient.</summary>
    internal static bool CanOpenVirtualKeyboard(bool activationConsent, bool secureInput) =>
        activationConsent && !secureInput;

    private void ApplyHookState(bool syncWhenActive = false, bool preservePendingDeadKey = false)
    {
        if (_mapper != null) _mapper.EmissionPaused = IsPaused;
        if (_hook == null) return;
        _hook.PassThroughAll = ShouldBlockHookCompletely;
        // Pause volontaire : garder la détection des raccourcis pour permettre la reprise
        // au clavier. Jamais pendant une désactivation anti-cheat (inertie totale voulue).
        //
        // Écart 8 de la recette VM du 2026-09-19 : une application que l'utilisateur a
        // lui-même marquée « désactivée » tombait dans cette même inertie totale, si bien
        // que Ctrl+Maj+W n'ouvrait pas la recherche de caractères et atteignait
        // l'application, qui y lisait Ctrl+W et fermait sa fenêtre — le geste attendu
        // ouvre une fenêtre, le geste réel détruisait le travail en cours. L'inertie
        // totale protège l'anti-cheat, l'accès distant et le premier plan inconnu ; un
        // choix de confort de l'utilisateur n'a rien à protéger. Le remappage, lui, reste
        // éteint : Enabled vaut toujours ShouldProcessHook, donc seule la détection des
        // raccourcis revient.
        _hook.ShortcutsWhilePassThrough = _activationConsent && ShouldDetectShortcutsWhileBlocked(
            IsPaused,
            _suspendedForCompatibility,
            _foregroundMonitor?.CurrentSuspendReason ?? CompatibilitySuspendReason.None);
        _hook.Enabled = ShouldProcessHook;
        ApplyWindowInputState();
        if (syncWhenActive && ShouldProcessHook)
            _mapper?.SyncState(preservePendingDeadKey);
    }

    private void ApplyWindowInputState()
    {
        bool paused = ShouldBlockHookCompletely;
        // R3 : sous « forcer la désactivation », le raccourci de recherche est toujours
        // détecté ; geler la saisie de la fenêtre ouvrirait une fenêtre inerte.
        _characterSearch?.SetInputPaused(paused && !IsUserOverrideSuspension);
        _lessons?.SetInputPaused(paused);
        RefreshVirtualKeyboard();
        // Audit 09/11, W3 : les Paramètres ne sont pas une surface de frappe, ils restent utilisables
        // en pause (ils étaient figés, sans un mot : seule la croix répondait). L'accueil aussi :
        // il n'a plus de champ de frappe depuis le retrait de l'étape des langues (11/11).
    }

    /// <summary>
    /// A22 : pose du hook à l'entrée de la boucle. Seulement avec l'accord, et une seule
    /// fois : Install ne décroche pas un hook déjà posé, chaque frappe serait traitée deux fois.
    /// </summary>
    internal static bool ShouldInstallHookAtLoopStart(bool activationConsent, bool hookCreated, bool hookInstalled,
        bool startupFailed) =>
        activationConsent && hookCreated && !hookInstalled && !startupFailed;

#if DEBUG
    /// <summary>
    /// Aperçu de dev : AG_DEV_PREVIEW=vkbd,lessons,settings,about ouvre ces fenêtres au
    /// lancement. Compilé en Debug seulement : le binaire du Store n'en porte aucune trace.
    /// L'export des rectangles (deplacer.py) écoute dans tout build Debug, aussi sans
    /// AG_DEV_PREVIEW : la boucle live (décision du 07/11) garde le hook clavier actif.
    /// </summary>
    private void OpenDevPreviewWindows()
    {
        DevRects.StartWatching();
        var spec = Environment.GetEnvironmentVariable("AG_DEV_PREVIEW");
        if (string.IsNullOrWhiteSpace(spec)) return;
        foreach (var name in spec.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            switch (name)
            {
                case "vkbd": _virtualKeyboard?.Toggle(); break;
                case "lessons": if (EnsureLessonsWindow()) _lessons!.Show(); break;
                case "settings": ShowSettingsWindow(); break;
                case "about": _about ??= new AboutWindow(); _about.Show(); break;
            }
        }
    }
#endif

    /// <summary>Boucle de messages principale.</summary>
    public void Run()
    {
        // Audit v1.3.0 A8 + v1.3.1 P2 : si le constructeur a échoué (ou _hWnd == 0), sortir sans poser de minuteries.
        if (_startupFailed || _hWnd == IntPtr.Zero) return;

        // Le hook LL peut ne pas recevoir de callbacks tant que la boucle de messages
        // n'est pas active, ou au démarrage de Windows quand le système n'est pas encore
        // prêt. On planifie plusieurs réinstallations progressives pour couvrir les deux cas.
        Shell.SetTimer(_hWnd, (UIntPtr)TIMER_REHOOK, 500, IntPtr.Zero);
        Shell.SetTimer(_hWnd, (UIntPtr)TIMER_REHOOK_2, 3000, IntPtr.Zero);
        Shell.SetTimer(_hWnd, (UIntPtr)TIMER_REHOOK_3, 8000, IntPtr.Zero);
        // Watchdog périodique (non tué : se répète tant que l'app vit)
        Shell.SetTimer(_hWnd, (UIntPtr)TIMER_HOOK_WATCHDOG, HOOK_WATCHDOG_INTERVAL_MS, IntPtr.Zero);
        // Sonde de silence du hook (non tué : périodique) — AG130-10
        Shell.SetTimer(_hWnd, (UIntPtr)TIMER_HOOK_PROBE, HOOK_PROBE_INTERVAL_MS, IntPtr.Zero);
        // Sauvegarde différée des statistiques locales d'usage (non tué : périodique)
        Shell.SetTimer(_hWnd, (UIntPtr)TIMER_STATS_FLUSH, STATS_FLUSH_INTERVAL_MS, IntPtr.Zero);
        // Sollicitation d'avis au fil de la frappe : seulement s'il en reste une à faire.
        EnsureReviewTimer();
        // Chien de garde du snapshot foreground (non tué : périodique)
        Shell.SetTimer(_hWnd, (UIntPtr)TIMER_FOREGROUND_WATCHDOG, FOREGROUND_WATCHDOG_INTERVAL_MS, IntPtr.Zero);
        // Sonde des hôtes de prise en main à distance (non tuée : périodique), plus une
        // mesure immédiate pour qu'une session déjà ouverte soit servie dès le lancement (C5).
        Shell.SetTimer(_hWnd, (UIntPtr)TIMER_REMOTE_HOST_PROBE, REMOTE_HOST_PROBE_INTERVAL_MS, IntPtr.Zero);
        ProbeRemoteHost();
        // Chargement anticipé de usage-stats.json sur le thread UI : la première frappe
        // remappée ne doit déclencher aucune I/O dans le callback du hook.
        UsageStats.Preload();
        // Audit 24/09 : l'essai 1 ne part plus du démarrage. Une installation déjà
        // au-dessus du seuil n'aura jamais de transition : armer le signal pour que la
        // prochaine frappe suivie du silence décide. Le timer ci-dessus tourne déjà.
        ArmReviewSignalIfAlreadyAboveThreshold();

        // A22 : hook posé en dernier, la pompe démarre aussitôt. Sans accord, il attend
        // ActivateWithConsent ; un échec garde le message et la sortie du constructeur.
        if (ShouldInstallHookAtLoopStart(_activationConsent, _hook != null, _hook?.IsInstalled == true, _startupFailed))
        {
            try
            {
                _hook!.Install();
                // Relâchements manqués pendant la construction : resynchroniser après la pose.
                _mapper?.SyncState();
            }
            catch (Exception ex)
            {
                ConfigManager.Log("TrayApplication Run hook", ex);
                // La boîte pompe les messages : sans cela, une minuterie de reprise
                // poserait le hook pendant qu'elle annonce l'échec.
                foreach (var timer in new[] { TIMER_REHOOK, TIMER_REHOOK_2, TIMER_REHOOK_3,
                             TIMER_HOOK_WATCHDOG, TIMER_HOOK_PROBE })
                    Shell.KillTimer(_hWnd, (UIntPtr)timer);
                Shell.MessageBoxW(IntPtr.Zero, L.Tray_StartupError, L.Common_ErrorTitle, MB_OK | MB_ICONERROR);
                return;
            }
        }

#if DEBUG
        OpenDevPreviewWindows();
#endif

        int ret;
        while ((ret = Win32.GetMessageW(out var msg, IntPtr.Zero, 0, 0)) != 0)
        {
            if (ret == -1) break; // Erreur fatale — sortir de la boucle
            // AG130-40 : la fenetre inscrite prend la navigation de dialogue. Consomme,
            // le message ne doit surtout pas repartir en dispatch — il serait livre deux fois.
            if (DialogNavigation.TryRoute(ref msg)) continue;
            Win32.TranslateMessage(ref msg);
            Win32.DispatchMessageW(ref msg);
        }
    }

    // ═══════════════════════════════════════════════════════════════
    // Gestion des messages Windows
    // ═══════════════════════════════════════════════════════════════
    /// <summary>
    /// Réponse à WM_QUERYENDSESSION : une écriture immédiate de ce qui attend (audit du 25/09, A-05),
    /// rapide et sans attente. Le message est une demande : une autre application peut l'annuler,
    /// et il peut arriver plusieurs fois ; l'app ne quitte pas, son fil d'interface ne doit pas
    /// dormir (ME-09 suite : <c>FlushFinal</c> y dormait jusqu'à 750 ms par appel). Un échec
    /// d'écriture est repris par la minuterie de reprise tant que l'app vit ; les nouveaux essais
    /// avec attente de <c>FlushFinal</c> n'ont leur place qu'à WM_ENDSESSION confirmé (wParam non
    /// nul, via <c>Cleanup</c>) et à la sortie normale.
    /// </summary>
    internal static void OnQueryEndSession()
    {
        ConfigManager.Flush();
        UsageStats.Flush();
    }

    private IntPtr WndProcCallback(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            switch (msg)
            {
                case WM_TRAYICON:
                    var mouseMsg = (uint)(lParam.ToInt64() & 0xFFFF);
                    if (mouseMsg == Win32.WM_RBUTTONUP)
                        ShowContextMenu();
                    else if (mouseMsg == Win32.WM_LBUTTONDOWN)
                        _lButtonUpEndsDoubleClick = false;   // nouveau clic : un relâchement manquant ne le mange pas
                    else if (mouseMsg == Win32.WM_LBUTTONUP)
                    {
                        if (_lButtonUpEndsDoubleClick)
                            _lButtonUpEndsDoubleClick = false;   // fin du double clic : rien à armer
                        else
                            Shell.SetTimer(_hWnd, (UIntPtr)TIMER_SINGLECLICK, Win32.GetDoubleClickTime(), IntPtr.Zero);
                    }
                    else if (mouseMsg == Win32.WM_LBUTTONDBLCLK)
                    {
                        Shell.KillTimer(_hWnd, (UIntPtr)TIMER_SINGLECLICK);
                        _lButtonUpEndsDoubleClick = true;
                        // Avant l'accord : ouvrir l'accueil. Après : le clavier virtuel reste consultable
                        // même en pause, désactivé ou suspendu (bandeau « consultation seule »), hors champ sécurisé.
                        if (!_activationConsent) ShowOnboardingNow();
                        else if (CanOpenVirtualKeyboard(_activationConsent, SecureInputBlocksSearch) ||
                            _virtualKeyboard?.IsVisible == true)
                        {
                            RefreshVirtualKeyboard();
                            _virtualKeyboard?.Toggle();
                            if (_virtualKeyboard?.IsVisible == true)
                                _characterSearch?.RefreshSelectionHighlight();
                        }
                        else if (SecureInputBlocksSearch)
                            ShowBalloon(L.Layers_SearchSecureTitle, L.TrayClarity_SearchSecureBody);
                    }
                    else if (mouseMsg == NIN_BALLOONUSERCLICK)
                    {
                        var kind = _pendingBalloon;
                        _pendingBalloon = PendingBalloonKind.None;
                        var suspensionProc = _suspensionBalloonProcess;
                        _suspensionBalloonProcess = null;
                        if (kind == PendingBalloonKind.Review)
                            OpenReviewTarget(_reviewTargetIsStore);
                        else if (kind == PendingBalloonKind.Training)
                        {
                            TrainingReminders.MarkReminderClicked();
                            ShowChallengeWindow();
                        }
                        else if (kind == PendingBalloonKind.Announcement)
                            ShowChallengeWindow(); // le défi s'ouvre sans opt-in depuis le 2026-08-16 :
                                                   // l'annonce mène à la séance, plus aux Paramètres
                        else if (kind == PendingBalloonKind.AutoStart)
                            EnableAutoStartFromPrompt();
                        else if (kind == PendingBalloonKind.Suspension)
                            EnsureSettingsWindow().ShowApplicationsTab(suspensionProc);
                    }
                    else if (mouseMsg == NIN_BALLOONTIMEOUT)
                    {
                        if (_pendingBalloon == PendingBalloonKind.Training)
                            TrainingReminders.MarkReminderIgnored(); // 3 ignorés → arrêt définitif
                        _pendingBalloon = PendingBalloonKind.None;
                        _suspensionBalloonProcess = null;
                    }
                    return IntPtr.Zero;

                case WM_APP_TOAST:
                    // Clic sur un toast (activation COM re-routée par PostMessage).
                    if (wParam == (IntPtr)1)
                        OpenReviewTarget(toStore: true);
                    else if (wParam == (IntPtr)2)
                        OpenReviewTarget(toStore: false);
                    else if (wParam == (IntPtr)3)
                        EnableAutoStartFromPrompt();
                    return IntPtr.Zero;

                case WM_APP_SEARCH:
                    // R3, écart 8 : le raccourci arrive jusqu'ici sous suspension choisie
                    // (ShortcutsWhilePassThrough) ; annoncer « Désactivé » contredisait le
                    // Changelog. Le remappage, lui, reste éteint.
                    if (CanOpenCharacterSearch(ShouldProcessHook, IsUserOverrideSuspension,
                            SecureInputBlocksSearch))
                        _characterSearch?.Toggle();
                    else if (SecureInputBlocksSearch)
                        ShowBalloon(L.Layers_SearchSecureTitle, L.TrayClarity_SearchSecureBody);
                    else if (IsPaused)
                        ShowBalloon(L.Tray_PausedTitle, L.TrayClarity_PausedByYouBody);
                    else
                        ShowBalloon(L.Tray_DisabledTitle, L.Tray_DisabledBalloonBody);
                    return IntPtr.Zero;

                case WM_APP_VKBD:
                    if (CanOpenVirtualKeyboard(_activationConsent, SecureInputBlocksSearch) ||
                        _virtualKeyboard?.IsVisible == true)
                    {
                        RefreshVirtualKeyboard();
                        _virtualKeyboard?.Toggle();
                        if (_virtualKeyboard?.IsVisible == true)
                            _characterSearch?.RefreshSelectionHighlight();
                    }
                    else if (SecureInputBlocksSearch)
                        ShowBalloon(L.Layers_SearchSecureTitle, L.TrayClarity_SearchSecureBody);
                    else
                        ShowToolUnavailableBalloon();
                    return IntPtr.Zero;

                case WM_APP_STATE:
                    Interlocked.Exchange(ref _stateRefreshQueued, 0);
                    ApplyStateChange();
                    return IntPtr.Zero;

                case WM_APP_TOGGLE:
                    ApplyToggleShortcut();
                    return IntPtr.Zero;

                case WM_APP_SECURE_RECHECK:
                    // Recompute relit IsForegroundPasswordField (valeur UIA désormais
                    // fraîche) et ne notifie que si l'état effectif change.
                    _foregroundMonitor?.Recompute();
                    return IntPtr.Zero;

                case Win32.WM_COMMAND:
                    switch (wParam.ToInt32() & 0xFFFF)
                    {
                        case IDM_TOGGLE:
                            if (MenuCommandStillApplies(IDM_TOGGLE, TakeMenuShownState(), _enabled, IsPaused))
                                OnToggle();
                            break;
                        case IDM_PAUSE:
                            if (!MenuCommandStillApplies(IDM_PAUSE, TakeMenuShownState(), _enabled, IsPaused))
                                break;
                            if (IsPaused)
                                StopPause(expired: false);
                            else
                                ShowPauseDialogAndStart();
                            break;
                        case IDM_PAUSE_15: StartPresetPause(15); break;
                        case IDM_PAUSE_30: StartPresetPause(30); break;
                        case IDM_PAUSE_60: StartPresetPause(60); break;
                        case IDM_PAUSE_120: StartPresetPause(120); break;
                        case IDM_PAUSE_MORNING: StartPauseUntilMorning(); break;
                        case IDM_KEYBOARD:
                            if (CanOpenVirtualKeyboard(_activationConsent, SecureInputBlocksSearch) ||
                                _virtualKeyboard?.IsVisible == true)
                            {
                                RefreshVirtualKeyboard();
                                _virtualKeyboard?.UsePreferredMonitorWindow(_lastForegroundBeforeTrayMenu);
                                _virtualKeyboard?.Toggle();
                                if (_virtualKeyboard?.IsVisible == true)
                                    _characterSearch?.RefreshSelectionHighlight();
                            }
                            break;
                        case IDM_SEARCH:
                            if (_characterSearch?.IsVisible == true)
                                _characterSearch.Hide();
                            else if (CanOpenCharacterSearch(ShouldProcessHook, IsUserOverrideSuspension,
                                         SecureInputBlocksSearch))
                                _characterSearch?.Show(_lastForegroundBeforeTrayMenu);
                            else if (SecureInputBlocksSearch)
                                ShowBalloon(L.Layers_SearchSecureTitle, L.TrayClarity_SearchSecureBody);
                            break;
                        case IDM_SETTINGS:
                            ShowSettingsWindow();
                            break;
                        case IDM_LAYER_GREEK:
                        case IDM_LAYER_CYRILLIC:
                        case IDM_LAYER_SCIENTIFIC:
                            ToggleMaintainableLayer(wParam.ToInt32() & 0xFFFF);
                            break;
                        case IDM_MAINTAINABLE_LAYERS:
                            if (_maintainableLayersWindow == null)
                            {
                                _maintainableLayersWindow = new MaintainableLayersWindow();
                                _maintainableLayersWindow.SettingsChanged += OnMaintainableLayerSettingsChanged;
                            }
                            // W2 : déjà ouverte, elle revient au premier plan sans se relire.
                            _maintainableLayersWindow.ShowOrBringToFront();
                            break;
                        case IDM_GUIDE_CHANGES: OpenUrl(ProductIdentity.Url("/guide")); break;
                        case IDM_RELEASE_NOTES: OpenUrl(ProductIdentity.Url("/nouveautes")); break;
                        case IDM_GUIDE_PDF: OpenUrl(ProductIdentity.Url(ProductIdentity.CheatSheetPdfPath)); break;
                        case IDM_CARDS: OpenUrl(ProductIdentity.Url(ProductIdentity.KeyboardCardsPath)); break;
                        case IDM_PRIVACY: OpenUrl(ProductIdentity.Url("/confidentialite#application")); break;
                        case IDM_DISCORD: OpenUrl(ProductIdentity.DiscordInviteUrl); break;
                        case IDM_SITE: OpenUrl(ProductIdentity.SiteBaseUrl); break;
                        case IDM_FEEDBACK: OpenFeedback("tray-menu"); break;
                        case IDM_RATE_STORE: OnRateStoreFromMenu(); break;
                        case IDM_UPDATE_STORE: OpenUrl(ProductIdentity.StoreUpdatesUrl); break;
                        case IDM_BUG: OnReportBug(); break;
                        case IDM_SUPPORT: OpenUrl(ProductIdentity.Url("/soutien")); break;
                        case IDM_ONBOARDING:
                            // W2 : l'accueil déjà ouvert revient au premier plan, à l'étape où il est.
                            if (_onboarding?.IsVisible == true)
                            {
                                _onboarding.BringToFront();
                                break;
                            }
                            if (_onboarding == null)
                            {
                                _onboarding = CreateOnboardingWindow();
                            }
                            else
                            {
                                ConfigureOnboardingWindow(_onboarding);
                            }
                            ApplyWindowInputState();
                            _onboarding.Show();
                            break;
                        case IDM_SWITCH_LANGUAGE:
                        {
                            // Bascule directe FR↔EN. L.Language d'abord : les abonnés à
                            // AppLanguageChanged (tooltip tray, fenêtres Paramètres/bienvenue
                            // ouvertes) lisent L.* au moment de l'événement.
                            string lang = L.IsEnglish ? "fr" : "en";
                            L.Language = lang;
                            ConfigManager.SetAppLanguage(lang);
                            break;
                        }
                        case IDM_ABOUT:
                            // Titre, liens et bouton sont créés au constructeur : recréer la
                            // fenêtre si la langue a changé depuis (fenêtre masquée uniquement,
                            // même pattern que ShowLessonsWindow).
                            if (_about != null && !_about.IsVisible && _about.UiLanguage != L.Language)
                            {
                                _about.Dispose();
                                _about = null;
                            }
                            _about ??= new AboutWindow();
                            _about.Show();
                            break;
                        case IDM_STATS:
                            if (_usageStats != null && !_usageStats.IsVisible && _usageStats.UiLanguage != L.Language)
                            {
                                _usageStats.Dispose();
                                _usageStats = null;
                            }
                            _usageStats ??= new UsageStatsWindow();
                            _usageStats.RateRequested = OnRateStoreFromStats;
                            _usageStats.Show();
                            break;
                        case IDM_EXERCISES:
                            ShowLessonsWindow();
                            break;
                        case IDM_CHALLENGE:
                            ShowChallengeWindow();
                            break;
                        case IDM_COMPAT_AUTO:
                            ApplyCompatibilityOverride(null);
                            break;
                        case IDM_COMPAT_FORCE_ON:
                            ApplyCompatibilityOverride("forceOn");
                            break;
                        case IDM_COMPAT_FORCE_OFF:
                            ApplyCompatibilityOverride("forceOff");
                            break;
                        case IDM_COMPAT_INFO:
                            Shell.MessageBoxW(_hWnd, L.Tray_CompatInfoBody,
                                L.Tray_CompatInfoTitle, MB_OK | MB_ICONINFORMATION);
                            break;
#if DEBUG
                        case IDM_RESET_ONBOARDING:
                            ConfigManager.LogCrashTraceDebug("IDM_RESET_ONBOARDING: enter");
                            if (_onboarding == null)
                            {
                                ConfigManager.LogCrashTraceDebug("IDM_RESET_ONBOARDING: creating new OnboardingWindow");
                                _onboarding = CreateOnboardingWindow();
                            }
                            else
                            {
                                ConfigureOnboardingWindow(_onboarding);
                            }
                            _onboarding.ResetState();
                            ApplyWindowInputState();
                            ConfigManager.LogCrashTraceDebug("IDM_RESET_ONBOARDING: ResetState done, calling Show");
                            _onboarding.Show();
                            ConfigManager.LogCrashTraceDebug("IDM_RESET_ONBOARDING: Show returned");
                            break;
#endif
                        case IDM_QUIT: OnExit(); break;
                    }
                    return IntPtr.Zero;

                case Win32.WM_TIMER:
                    var timerId = (uint)wParam.ToInt64();
                    if (timerId == TIMER_REHOOK || timerId == TIMER_REHOOK_2 || timerId == TIMER_REHOOK_3)
                    {
                        Shell.KillTimer(_hWnd, (UIntPtr)timerId);
                        ReinstallHook();
                    }
                    else if (timerId == TIMER_SINGLECLICK)
                    {
                        Shell.KillTimer(_hWnd, (UIntPtr)TIMER_SINGLECLICK);
                        ShowContextMenu();
                    }
                    else if (timerId == TIMER_LAYOUT_CHECK)
                    {
                        Shell.KillTimer(_hWnd, (UIntPtr)TIMER_LAYOUT_CHECK);
                        CheckForegroundLayout();
                    }
                    else if (timerId == TIMER_PAUSE)
                    {
                        // Audit temps et horloge du 17/11, TH-04 : l'échéance est une heure murale.
                        // Une heure qui recule depuis le tic précédent (horloge avancée au moment
                        // de la pause puis remise, resynchronisation) prolongeait la pause d'autant,
                        // jusqu'à des semaines. Le recul est retiré de l'échéance : la durée réelle
                        // restante ne change pas. Une heure qui avance (veille, réglage) compte
                        // comme du temps écoulé : la pause finit au plus tôt, jamais plus tard.
                        var now = UtcClock();
                        if (_pauseUntilUtc is { } until && now < _pauseLastTickUtc)
                        {
                            _pauseUntilUtc = until - (_pauseLastTickUtc - now);
                            ConfigManager.SetPauseUntilUtc(_pauseUntilUtc);   // audit 1.3.0 n° 2
                        }
                        _pauseLastTickUtc = now;
                        if (_pauseUntilUtc.HasValue && now >= _pauseUntilUtc.Value)
                        {
                            // Audit v1.3.0 P1-7 : éviter de réactiver le remappage en plein mot.
                            // Différer au plus 15 s tant qu'une frappe date de moins de 1,5 s.
                            bool typingNow = _hook != null &&
                                Environment.TickCount64 - _hook.LastCallbackTicks < 1_500;
                            bool withinGrace = (now - _pauseUntilUtc.Value).TotalSeconds < 15;
                            if (!typingNow || !withinGrace)
                                StopPause(expired: true);
                        }
                        else
                        {
                            UpdateTooltip();
                        }
                    }
                    else if (timerId == TIMER_STARTUP_BALLOON)
                    {
                        Shell.KillTimer(_hWnd, (UIntPtr)TIMER_STARTUP_BALLOON);
                        // Audit v1.3.0 A8 + P1-4 + v1.3.1 P1-9 & P2 : si l'utilisateur démarre
                        // désactivé ou en pause restaurée, le lui rappeler en priorité (sans
                        // annonce unique parasite). Sinon, annonces uniques gardées contre le
                        // plein écran et les suspensions.
                        if (_activationConsent && !_enabled)
                        {
                            ShowBalloon(L.Tray_DisabledTitle, L.Tray_DisabledBalloonBody);
                        }
                        else if (_activationConsent && _pauseUntilUtc is { } restoredUntil)
                        {
                            DateTime local = restoredUntil.LocalDateTime;
                            ShowBalloon(
                                L.Tray_PausedUntilMorningTitle(local.Date > UtcClock().LocalDateTime.Date, PauseSchedule.FormatClock(local)),
                                L.Tray_PausedForDuration);
                        }
                        else if (!_suspendedForCompatibility && IsUserAvailableForNotifications())
                        {
                            if (!MaybeShowReviewPrompt(ReviewPromptTrigger.Startup) &&
                                !MaybeShowChallengeAnnouncement())
                                MaybeShowAutoStartNudge();
                        }
                    }
                    else if (timerId == TIMER_SETTINGS_RESET_NOTICE)
                    {
                        Shell.KillTimer(_hWnd, (UIntPtr)TIMER_SETTINGS_RESET_NOTICE);
                        if (_settingsResetNoticePending)
                        {
                            _settingsResetNoticePending = false;
                            ShowBalloon(L.Tray_SettingsResetTitle, L.Tray_SettingsResetBody);
                        }
                    }
                    else if (timerId == TIMER_HOOK_WATCHDOG)
                    {
                        // Audit v1.3.0 P1-3 : inutile de réinstaller périodiquement le hook tant
                        // que le remappage est en pause, désactivé ou suspendu.
                        if (ShouldProcessHook)
                            ReinstallHook();
                    }
                    else if (timerId == TIMER_HOOK_PROBE)
                    {
                        // Timer récurrent : sonde de silence du hook (AG130-10).
                        ProbeHookSilence();
                    }
                    else if (timerId == TIMER_STATS_FLUSH)
                    {
                        // Timer récurrent : sauvegarde différée des statistiques locales, sur
                        // le pool de threads (audit du 25/09) : ce fil sert aussi le hook.
                        UsageStats.FlushInBackground();
                        // Rappel Défi du jour (v1.2.0) : décision pure à chaque tick, tous
                        // les gardes (opt-in, un par jour, fenêtre horaire) sont dedans.
                        MaybeShowTrainingReminder();
                        // CE-T3 (CE-10) : nouvel essai d'une minuterie d'avis refusée par Windows.
                        EnsureReviewTimer();
                    }
                    else if (timerId == TIMER_REVIEW_QUIET)
                    {
                        // Timer récurrent tant qu'une sollicitation reste possible.
                        MaybeShowReviewAfterQuietTyping();
                    }
                    else if (timerId == TIMER_FOREGROUND_WATCHDOG)
                    {
                        // Timer récurrent (pas de KillTimer). Le test est une seule
                        // lecture GetForegroundWindow ; le recalcul complet n'a lieu
                        // que sur un snapshot réellement périmé (Écart 7).
                        if (_foregroundMonitor?.IsSnapshotStale == true)
                            _foregroundMonitor.Recompute();
                    }
                    else if (timerId == TIMER_REMOTE_HOST_PROBE)
                    {
                        // Timer récurrent : présence d'un hôte de prise en main à distance (C5).
                        ProbeRemoteHost();
                    }
                    else if (timerId == TIMER_TRAY_ADD_RETRY)
                    {
                        Shell.KillTimer(_hWnd, (UIntPtr)TIMER_TRAY_ADD_RETRY);
                        AddTrayIcon(firstAttempt: false);
                    }
                    return IntPtr.Zero;

                case Win32.WM_INPUTLANGCHANGE:
                    // Le layout système a changé (ex: Win+Espace) → invalider le cache HKL
                    _foregroundMonitor?.Recompute();
                    break; // laisser DefWindowProc traiter aussi

                case Win32.WM_POWERBROADCAST:
                    // Reprise de veille : le hook LL a pu être décroché silencieusement
                    // pendant la transition (correctif audit 2026-07 M2).
                    {
                        int powerEvent = wParam.ToInt32();
                        if (powerEvent == Win32.PBT_APMRESUMEAUTOMATIC || powerEvent == Win32.PBT_APMRESUMESUSPEND)
                        {
                            // Relâches faites pendant la veille (AFH-4). WM_POWERBROADCAST est
                            // envoyé : GetMessageTime n'y donne pas l'heure de la reprise. Tout
                            // oublier ; seule une touche tapée entre le réveil et cet avis
                            // (quelques ms, hook souvent décroché) redevient un appui neuf.
                            ForgetHeldKeys(null);
                            ReinstallHook();
                        }
                    }
                    break; // laisser DefWindowProc répondre TRUE

                case Win32.WM_WTSSESSION_CHANGE:
                    // Déverrouillage / (re)connexion console ou RDP → réinstaller le hook
                    // (correctif audit 2026-07 M2 ; item TO-DO « RDP » v1.0).
                    {
                        int sessionEvent = wParam.ToInt32();
                        // Tout changement de session (verrouillage, déconnexion, fermeture) :
                        // écrire ce qui attend, sur le pool de threads (audit du 25/09, A-05).
                        ConfigManager.FlushInBackground();
                        UsageStats.FlushInBackground();
                        // Les relâchements faits sur l'écran de verrouillage ou dans l'autre session
                        // n'atteignent pas le hook. Deux effets complémentaires :
                        // - AFH-4 : le hook oublie les appuis qu'il croyait tenus (sinon l'appui
                        //   suivant passerait pour une répétition), à l'heure de l'avis ;
                        // - EW-1, EW-3, EW-24 : au départ comme au retour, le moteur relit l'état
                        //   physique des touches et abandonne touche morte et couche à un coup.
                        ForgetHeldKeys(SessionTransitionTime(
                            Shell.InSendMessage(), Shell.GetMessageTime(), Shell.GetTickCount()));
                        bool depart = sessionEvent == Win32.WTS_SESSION_LOCK ||
                            sessionEvent == Win32.WTS_CONSOLE_DISCONNECT ||
                            sessionEvent == Win32.WTS_REMOTE_DISCONNECT;
                        bool retour = sessionEvent == Win32.WTS_SESSION_UNLOCK ||
                            sessionEvent == Win32.WTS_CONSOLE_CONNECT ||
                            sessionEvent == Win32.WTS_REMOTE_CONNECT;
                        if (depart || retour)
                        {
                            _sessionLocked = depart; // EW-4 : rappel et demande d'avis attendent le retour
                            _mapper?.SyncState();
                        }
                        if (retour)
                            ReinstallHook();
                    }
                    return IntPtr.Zero;

                case Win32.WM_QUERYENDSESSION:
                    OnQueryEndSession();
                    return (IntPtr)1; // ne jamais bloquer l'arrêt/déconnexion

                case Win32.WM_ENDSESSION:
                    // Arrêt/déconnexion confirmé : nettoyage coopératif (hook, tray, keyup
                    // synthétiques) — permet aussi aux mises à jour MSIX de se dérouler
                    // proprement (correctif audit 2026-07 m7).
                    if (wParam != IntPtr.Zero)
                        Cleanup();
                    return IntPtr.Zero;

                case Win32.WM_DESTROY:
                    Win32.PostQuitMessage(0);
                    return IntPtr.Zero;

                default:
                    // TaskbarCreated : Explorer a (re)démarré — réenregistrer l'icône et le hook
                    if (_wmTaskbarCreated != 0 && msg == _wmTaskbarCreated)
                    {
                        AddTrayIcon(firstAttempt: true);
                        ReinstallHook();
                        return IntPtr.Zero;
                    }
                    if (_wmRelaunchRequested != 0 && msg == _wmRelaunchRequested)
                    {
                        OnRelaunchRequested();
                        return IntPtr.Zero;
                    }
                    break;
            }
        }
        catch (Exception ex)
        {
            ConfigManager.Log("WndProc", ex);
        }

        return Win32.DefWindowProcW(hWnd, msg, wParam, lParam);
    }

    /// <summary>
    /// AG130-10 — une frappe vue sans rappel du hook vaut hook décroché.
    ///
    /// La sonde ne parle que quand le hook est censé travailler : en pause, suspendu
    /// pour compatibilité ou désactivé, le silence est voulu et ne prouve rien. Le
    /// compteur de série est alors remis à zéro pour qu'une série entamée avant la
    /// pause ne se poursuive pas au travers.
    /// </summary>
    private void ProbeHookSilence()
    {
        if (!_activationConsent) return;
        long windowStart = _hookProbeWindowStartTicks;
        _hookProbeWindowStartTicks = Environment.TickCount64;

        if (_hook == null || !ShouldProcessHook)
        {
            // Consommer quand même les bits de GetAsyncKeyState : sans cela, les
            // touches pressées pendant la pause seraient rendues à la première sonde
            // d'après et feraient croire à une frappe dans une fenêtre vide.
            KeyboardHook.AnyKeyPressedSinceLastPoll();
            _hookSilence.Suspend();
            return;
        }

        bool keyPressObserved = KeyboardHook.AnyKeyPressedSinceLastPoll();
        if (!_hookSilence.Observe(keyPressObserved, _hook.LastCallbackTicks, windowStart))
            return;

        ConfigManager.LogCompatCriticalEvent("HookSilentlyDetached",
            $"action=reinstall ; probes={HookSilenceWatchdog.DefaultConsecutiveProbes}" +
            $" ; windowMs={HOOK_PROBE_INTERVAL_MS} ; reinstalls={_hookSilence.ReinstallCount}");

        // Sans nudge foreground : la sonde tire en pleine frappe de l'utilisateur,
        // lui voler le focus serait pire que le mal (même motif que l'audit 2026-07 M2).
        // Le hook était décroché : les relâches de cette période sont perdues (AFH-4).
        ForgetHeldKeys(null);
        ReinstallHook();
    }

    /// <summary>
    /// Oublie les appuis en cours (hook et moteur) après une période où des relâches ont pu
    /// échapper au hook : écran sécurisé, verrouillage, changement de session, veille, hook
    /// décroché. L'appui suivant de chaque touche est neuf (AFH-4, décision d'Antoine du
    /// 16 novembre 2026). Pas aux réinstallations de routine (TIMER_REHOOK, chien de garde
    /// périodique) : une répétition de raccourci tenu redeviendrait un appui neuf (AFH-3).
    /// </summary>
    /// <param name="transitionTime">
    /// Heure du passage (base <c>KBDLLHOOKSTRUCT.time</c>) : une touche tapée juste après, dont le
    /// rappel du hook passe avant cet avis, reste un appui en cours. Null : tout oublier.
    /// </param>
    private void ForgetHeldKeys(uint? transitionTime) => _hook?.ForgetHeldKeys(transitionTime);

    /// <summary>
    /// Heure de passage d'un avis WM_WTSSESSION_CHANGE (AFH-4). La documentation ne dit pas
    /// s'il est posté ou envoyé, d'où le test à l'exécution (InSendMessageEx). Posté :
    /// <c>GetMessageTime</c> donne l'heure où il a été posté. Envoyé : <c>GetMessageTime</c>
    /// date du message posté précédent, parfois bien plus ancien, et les touches tenues
    /// pendant le verrouillage ne seraient pas oubliées ; on prend alors l'heure de traitement.
    /// Les messages envoyés et les rappels du hook (envoyés eux aussi) sont traités dans leur
    /// ordre d'envoi : un appui déjà vu a été envoyé avant cet avis.
    /// </summary>
    internal static uint SessionTransitionTime(bool messageEnvoye, int heureMessage, uint maintenant)
        => messageEnvoye ? maintenant : unchecked((uint)heureMessage);

    /// <summary>
    /// Audit v1.3.0 P0-2 : réinstalle le hook à identité constante SANS jamais appeler
    /// SetForegroundWindow(_hWnd) (volait le focus des autres applis à 0,5 s / 3 s / 8 s
    /// et au redémarrage d'Explorer).
    /// </summary>
    private void ReinstallHook()
    {
        if (_hook == null || !_activationConsent) return;
        _hook.Reinstall();
    }

    /// <summary>Décroche immédiatement le hook en cas d'exception fatale avant la boîte d'erreur (A8).</summary>
    internal void EmergencyUnhook()
    {
        try { _hook?.Dispose(); } catch { }
    }

    // ═══════════════════════════════════════════════════════════════
    // Détection double remapping
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Vérifie si un layout donné est AZERTY Global en testant le Smart Caps Lock.
    /// Sur AZERTY Global, Verr.Maj + é → É, + ç → Ç, + à → À.
    /// Sur AZERTY standard, Verr.Maj + é → 2, + ç → 9, + à → 0.
    /// Utilise ToUnicodeEx avec le HKL spécifié — aucun accès registre.
    /// </summary>
    private static bool IsLayoutAZERTYGlobal(IntPtr hkl)
    {
        var capsState = new byte[256];
        capsState[0x14] = 0x01; // VK_CAPITAL toggled ON
        var baseState = new byte[256];
        var buf = new System.Text.StringBuilder(8);

        // Audit v1.3.0 P1-6 : flags=0x04 pour ne jamais perturber le tampon de touches mortes
        // noyau, et vérification de deux signatures propres à AZERTY Global (@ sur E00 / 0x29 et
        // point direct sur B08 / 0x33) en plus du Smart Caps Lock (É/Ç/À) afin d'éliminer les
        // faux positifs sur AFNOR NF Z71-300 et fr-oss.
        (uint scancode, char expected, byte[] state)[] tests =
        {
            (0x03, 'É', capsState), // Verr.Maj + é/2 → É
            (0x0A, 'Ç', capsState), // Verr.Maj + ç/9 → Ç
            (0x0B, 'À', capsState), // Verr.Maj + à/0 → À
            (0x29, '@', baseState), // E00 sans Maj → @ (distingue de fr-oss / AZERTY trad)
            (0x33, '.', baseState), // B08 sans Maj → . (distingue d'AFNOR NF Z71-300 et fr-oss)
        };

        foreach (var (scancode, expected, state) in tests)
        {
            uint vk = TypingEngine.Windows.Win32.MapVirtualKeyExW(scancode, 1, hkl); // MAPVK_VSC_TO_VK
            if (vk == 0) return false;

            buf.Clear();
            int result = TypingEngine.Windows.Win32.ToUnicodeEx(vk, scancode, state, buf, buf.Capacity, 0x04, hkl);
            if (result != 1 || buf[0] != expected)
                return false;
        }

        return true;
    }

    /// <summary>
    /// Avertit l'utilisateur si le layout système actif est déjà AZERTY Global.
    /// Audit v1.3.0 P1-6 : lit la disposition de la fenêtre au premier plan si elle existe
    /// (avec repli sur le fil courant).
    /// </summary>
    private readonly SystemLayoutConflictGuard _layoutConflictGuard = new();

    private void CheckSystemLayout()
    {
        IntPtr hwndFg = Win32.GetForegroundWindow();
        uint threadId = hwndFg != IntPtr.Zero ? Win32.GetWindowThreadProcessId(hwndFg, IntPtr.Zero) : 0;
        IntPtr hkl = TypingEngine.Windows.Win32.GetKeyboardLayout(threadId);
        if (hkl == IntPtr.Zero && threadId != 0)
            hkl = TypingEngine.Windows.Win32.GetKeyboardLayout(0);
        if (!_layoutConflictGuard.EvaluateStartup(IsLayoutAZERTYGlobal(hkl), ConfigManager.WarnSystemLayout))
            return;
        ShowLayoutConflictPopup(isAtStartup: true);
    }

    /// <summary>
    /// Appelé quand Ctrl+Shift est relâché sans 3e touche.
    /// Planifie une vérification après 100ms (laisser Windows finir le switch).
    /// </summary>
    private void OnLayoutMayHaveChanged()
    {
        Shell.SetTimer(_hWnd, (UIntPtr)TIMER_LAYOUT_CHECK, 100, IntPtr.Zero);
    }

    /// <summary>
    /// Vérifie le layout du thread au premier plan après un potentiel Ctrl+Shift switch.
    /// N'avertit que lors d'une vraie bascule vers la disposition système (pas si elle était déjà active).
    /// </summary>
    private void CheckForegroundLayout()
    {
        IntPtr hwndFg = Win32.GetForegroundWindow();
        uint threadId = Win32.GetWindowThreadProcessId(hwndFg, IntPtr.Zero);
        IntPtr hkl = TypingEngine.Windows.Win32.GetKeyboardLayout(threadId);

        if (ConfigManager.SuspendOnNonFrenchLayout)
            _foregroundMonitor?.Recompute();

        if (!_layoutConflictGuard.EvaluateAfterSwitch(IsLayoutAZERTYGlobal(hkl), ConfigManager.WarnSystemLayout))
            return;
        ShowLayoutConflictPopup(isAtStartup: false);
    }

    private bool _layoutPopupOpen;
    private LayoutConflictWindow? _layoutConflictWindow;

    /// <summary>
    /// Affiche la fenetre custom de conflit avec le layout systeme. Garde-fou pour
    /// eviter l'empilement de popups si l'utilisateur fait Ctrl+Shift plusieurs fois.
    /// La fenetre est topmost (WS_EX_TOPMOST) et propose un choix eclaire :
    /// quitter l'app (cas mot de passe Windows) ou la garder (cas confort post-login).
    /// </summary>
    private void ShowLayoutConflictPopup(bool isAtStartup)
    {
        if (_layoutPopupOpen) return; // popup deja affichee — pas de spam
        _layoutPopupOpen = true;
        Win32.SetForegroundWindow(_hWnd);
        _layoutConflictWindow?.Dispose();
        _layoutConflictWindow = new LayoutConflictWindow(
            isAtStartup,
            onQuit: () =>
            {
                _layoutPopupOpen = false;
                OnExit();
            },
            onKeep: () =>
            {
                _layoutPopupOpen = false;
                _layoutConflictWindow?.Dispose();
                _layoutConflictWindow = null;
                // Si l'onboarding etait differe (conflit detecte au demarrage), l'afficher
                // maintenant que l'utilisateur a confirme vouloir garder l'app.
                if (_pendingOnboardingShow)
                {
                    _pendingOnboardingShow = false;
                    ShowOnboardingNow();
                }
            },
            onDontShowChanged: dontShow =>
            {
                if (dontShow)
                    ConfigManager.SetWarnSystemLayout(false);
            });
        _layoutConflictWindow.Show();
    }

    /// <summary>
    /// Cree et affiche l'OnboardingWindow avec les references injectees. Factorise pour
    /// permettre l'affichage immediat (cas standard) ou differe (apres LayoutConflictWindow).
    /// </summary>
    private void ShowOnboardingNow()
    {
        _onboarding ??= CreateOnboardingWindow();
        if (_onboarding.IsVisible)
        {
            _onboarding.BringToFront(); // W2 : Show() le remettrait à l'étape 1
            return;
        }
        ApplyWindowInputState();
        _onboarding.Show();
    }

    private OnboardingWindow CreateOnboardingWindow()
    {
        var onboarding = new OnboardingWindow();
        ConfigureOnboardingWindow(onboarding);
        // Qui voit l'onboarding voit l'opt-in Défi du jour (étape 3) : l'annonce
        // post-mise à jour destinée aux utilisateurs existants n'a plus lieu d'être.
        try { ConfigManager.SetChallengeAnnounceDone(); } catch { }
        return onboarding;
    }

    /// <summary>
    /// Texte journalisé pour une transition de session distante : l'état, jamais le nom de
    /// l'outil. La note RGPD des établissements promet qu'aucun nom de logiciel n'est lisible
    /// dans error.log (audit de régression du 10/11, RA4).
    /// </summary>
    internal static string RemoteSessionLogDetails(string? tool) => tool != null ? "active" : "inactive";

    /// <summary>
    /// C5 revu le 30/10 (audit M1) : met à jour KeyboardHook.RemoteSessionActive depuis le
    /// pool de threads, selon qu'une session distante est ouverte dans notre session Windows.
    /// Une seule sonde à la fois ; une transition est journalisée (état seul, aucune frappe).
    /// </summary>
    private void ProbeRemoteHost()
    {
        if (!_activationConsent || IsPaused || !_enabled) return;
        if (Interlocked.Exchange(ref _remoteHostProbeRunning, 1) == 1) return;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                string? tool = GameRegistry.FindActiveRemoteSession();
                bool active = tool != null;
                var hook = _hook;
                if (hook != null && hook.RemoteSessionActive != active)
                {
                    hook.RemoteSessionActive = active;
                    ConfigManager.LogCompatEvent("RemoteSession", RemoteSessionLogDetails(tool));
                }
            }
            catch (Exception ex)
            {
                ConfigManager.Log("ProbeRemoteHost", ex);
            }
            finally
            {
                Interlocked.Exchange(ref _remoteHostProbeRunning, 0);
            }
        });
    }

    private bool ActivateWithConsent()
    {
        if (_activationConsent) return true;
        if (_hook == null) return false;
        try
        {
            // Installer en mode transparent, puis activer après le choix explicite.
            _hook.Install();
            ConfigManager.AcceptActivation();
            _activationConsent = true;
            _enabled = true;
            ConfigManager.SetUserDisabled(false);
            // Audit 24/09 : avant l'accord, OnForegroundChanged suit la suspension sans
            // l'annoncer (_suspendedForCompatibility, _appliedSuspendReason à jour). Ce
            // ApplyHookState l'applique donc au hook dès l'activation : dans une application
            // suspendue, le hook reste transparent. L'annonce suivra au prochain premier plan.
            ApplyHookState(syncWhenActive: true);
            if (ShouldProcessHook) ProbeRemoteHost();
            UpdateIcon();
            UpdateTooltip();
            return true;
        }
        catch (Exception ex)
        {
            if (!_activationConsent) _hook.Dispose();
            ConfigManager.Log("Activation", ex);
            Shell.MessageBoxW(_hWnd, L.Tray_StartupError, L.Common_ErrorTitle, MB_OK | MB_ICONERROR);
            return false;
        }
    }

    private void ConfigureOnboardingWindow(OnboardingWindow onboarding)
    {
        onboarding.AppLayout = _layout;
        onboarding.OpenLessonsRequested = ShowLessonsWindow;
        onboarding.TutorialRequested = ShowTutorialFromOnboarding;
        onboarding.OnClosed = OnOnboardingClosed;
        onboarding.ActivationRequested = ActivateWithConsent;
    }

    /// <summary>
    /// Reprend la sollicitation d'avis différée au démarrage parce que la fenêtre
    /// d'accueil occupait l'écran. Sans ce relais, tout utilisateur qui revoit l'accueil à
    /// chaque démarrage ne serait jamais sollicité.
    /// </summary>
    private void OnOnboardingClosed()
    {
        if (!_activationConsent || !_reviewPromptDeferred) return;
        _reviewPromptDeferred = false;
        // Audit v1.3.1 P2 : ne pas consommer d'essai d'avis en plein écran ou sous suspension.
        if (_suspendedForCompatibility || !IsUserAvailableForNotifications()) return;
        // Relais du démarrage : même règle que lui, seul l'essai 2 peut partir d'ici
        // (audit 24/09). Lever le report rend la main au signal de frappe pour l'essai 1.
        MaybeShowReviewPrompt(ReviewPromptTrigger.Startup);
    }

    /// <summary>
    /// Relance depuis Démarrer alors que l'application tourne déjà (audit 24/09) : la
    /// seconde instance est morte, elle nous a seulement signalé le geste. Le minimum sûr :
    /// accueil déjà ouvert, le ramener devant ; sans accord, rouvrir l'accueil, seule issue
    /// de l'utilisateur ; activée, la même bulle d'état qu'au démarrage, qui dit que
    /// l'application tourne déjà, l'icône étant souvent cachée dans le débordement.
    /// </summary>
    private void OnRelaunchRequested()
    {
        try
        {
            if (_onboarding?.IsVisible == true)
            {
                _onboarding.BringToFront();
                return;
            }
            // Conflit de disposition au démarrage : sa fenêtre passe avant l'accueil, qui
            // suivra « Garder l'app » (_pendingOnboardingShow). Ne pas la court-circuiter.
            if (_layoutPopupOpen) return;
            if (!_activationConsent)
            {
                ShowOnboardingNow();
                return;
            }
            // Audit v1.3.0 A5 : quand l'icône est cachée sous ^ ou les notifications coupées,
            // relancer depuis Démarrer doit offrir une issue visible (Paramètres) plutôt que le silence.
            if (ShouldProcessHook && ConfigManager.NotificationsEnabled)
                ShowBalloon(L.Tray_ActiveTitle, L.Tray_ActiveBalloonBody);
            else if (IsPaused && ConfigManager.NotificationsEnabled)
                ShowBalloon(L.Tray_PausedTitle, L.TrayClarity_PausedByYouBody);
            else if (!_enabled && ConfigManager.NotificationsEnabled)
                ShowBalloon(L.Tray_DisabledTitle, L.Tray_DisabledBalloonBody);
            else
                ShowSettingsWindow();
        }
        catch (Exception ex)
        {
            ConfigManager.Log("OnRelaunchRequested", ex);
        }
    }

    private void ShowLessonsWindow()
    {
        // Stratégie LessonsEnabled à 0 : plus aucune porte n'y mène ; ce garde ferme celles
        // qu'un toast resté affiché ou un appel oublié laisseraient ouvertes.
        if (!PolicyManager.LessonsEnabledNow) return;
        if (!_activationConsent) { ShowOnboardingNow(); return; }
        if (!EnsureLessonsWindow()) return;
        ApplyWindowInputState();
        _lessons!.Show();
    }

    /// <summary>
    /// « Activer et essayer » de l'accueil : le parcours d'exercices s'ouvre dans Leçons ›
    /// Initiation, déjà en papier (audit 1.3.0, B2 voie (b), décision d'Antoine du 20/10). Sa
    /// fin est relayée à l'accueil, qui reprend la main.
    /// </summary>
    private void ShowTutorialFromOnboarding()
    {
        if (!_activationConsent || !EnsureLessonsWindow())
        {
            _onboarding?.OnTutorialClosed(completed: false);
            return;
        }
        _lessons!.TutorialClosed = completed => _onboarding?.OnTutorialClosed(completed);
        ApplyWindowInputState();
        _lessons.ShowTutorial();
    }

    /// <summary>
    /// Crée la fenêtre Leçons si besoin et lui rattache ses rappels. Retourne false si
    /// l'application n'est pas encore en état de l'ouvrir.
    ///
    /// Le catalogue de leçons est résolu dans la langue courante au parse : si la langue a
    /// changé depuis la création de la fenêtre, on la recrée (fenêtre masquée uniquement).
    /// </summary>
    private bool EnsureLessonsWindow()
    {
        if (_mapper == null || _hook == null || _layout == null) return false;
        if (_lessons != null && !_lessons.IsVisible && _lessons.CatalogLanguage != L.Language)
        {
            _lessons.Dispose();
            _lessons = null;
        }
        if (_lessons == null)
        {
            _lessons = new LessonsWindow(_layout, _mapper, _hook);
            // La fenêtre vient de charger la progression. Fichier corrompu mis de côté
            // (audit du 25/09, L-14) : le dire une fois.
            if (LessonProgressStore.TakeQuarantineNotice())
                ShowBalloon(L.Tray_ProgressResetTitle, L.Tray_ProgressResetBody);
        }
        return true;
    }

    private SettingsWindow EnsureSettingsWindow()
    {
        if (_settings == null)
        {
            _settings = new SettingsWindow();
            ConfigureSettingsWindow(_settings);
        }
        ApplyWindowInputState();
        return _settings;
    }

    private void ShowSettingsWindow()
    {
        EnsureSettingsWindow().ShowOrBringToFront(); // W2 : déjà ouverte, elle n'est pas remise à zéro
    }

    private void ConfigureSettingsWindow(SettingsWindow settings)
    {
        settings.ShortcutChanged = () => _hook?.ReloadShortcuts();
        // Un override modifié depuis la section Apps suspendues doit
        // s'appliquer immédiatement au process foreground courant.
        settings.CompatibilityOverridesChanged = () => _foregroundMonitor?.Recompute();
        // Notation des touches changée dans l'onglet Leçons : la fenêtre ouverte suit.
        settings.LessonDisplayChanged = () => _lessons?.RefreshDisplay();
        // Notifications rallumées : la demande d'avis peut de nouveau partir dans cette session (C7.4).
        settings.NotificationsChanged = EnsureReviewTimer;
    }

    /// <summary>
    /// Annonce unique du Défi du jour aux utilisateurs existants (décision 2026-07-30) :
    /// une seule balloon post-mise à jour 1.2.0, cliquable vers les Paramètres, jamais
    /// réémise — exception ponctuelle assumée à la doctrine zéro harcèlement. Les nouveaux
    /// utilisateurs découvrent l'opt-in à l'étape 3 de l'onboarding, pas ici.
    /// Retourne true si l'annonce a été émise (l'appelant saute alors la balloon « Actif »).
    /// </summary>
    private bool MaybeShowChallengeAnnouncement()
    {
        try
        {
            if (!ShouldShowChallengeAnnouncement(PolicyManager.ChallengeEnabledNow,
                    ConfigManager.ChallengeAnnounceDone, ConfigManager.TrainingEnabled,
                    ConfigManager.NotificationsEnabled))
                return false;

            ConfigManager.SetChallengeAnnounceDone(); // avant l'affichage : jamais deux fois,
                                                      // même si la balloon échoue ensuite
            bool shown = ShowBalloon(L.Tray_ChallengeAnnounceTitle, L.Tray_ChallengeAnnounceBody);
            if (shown) _pendingBalloon = PendingBalloonKind.Announcement;
            return shown;
        }
        catch (Exception ex)
        {
            ConfigManager.Log("MaybeShowChallengeAnnouncement", ex);
            return false;
        }
    }

    /// <summary>
    /// L'annonce unique du Défi du jour doit-elle partir ? Décision pure. Défi masqué
    /// (interrupteur coupé) : jamais, et rien n'est marqué — le drapeau
    /// <c>challengeAnnounceDone</c> reste tel quel, pour que l'annonce parte à sa réactivation
    /// (1.3.0, décision d'Antoine du 2026-10-07).
    /// </summary>
    internal static bool ShouldShowChallengeAnnouncement(bool challengeEnabled, bool announceDone,
        bool trainingEnabled, bool notificationsEnabled)
        => challengeEnabled
           && !announceDone
           && !trainingEnabled      // déjà inscrit, rien à annoncer
           && notificationsEnabled;

    /// <summary>
    /// Relance unique du lancement automatique (décision 2026-08-17). Le manifeste déclare
    /// le StartupTask à Enabled="false" et l'accueil ne persiste sa case qu'à l'étape 3 :
    /// qui referme le wizard avant n'a jamais l'autostart et relance l'application à la
    /// main. On lui propose une fois, jamais deux. La règle de décision vit dans
    /// <see cref="AutoStartNudge"/>, testable sans fenêtre.
    /// Retourne true si la proposition a été émise (l'appelant saute la balloon « Actif »).
    /// </summary>
    private bool MaybeShowAutoStartNudge()
    {
        try
        {
            if (!AutoStartNudge.ShouldPrompt(AutoStartNudge.Snapshot())) return false;

            // Marqué avant l'affichage : jamais deux fois, même si la balloon échoue
            // ensuite — même doctrine que l'annonce du Défi du jour.
            AutoStartNudge.MarkPromptShown();

            if (ConfigManager.IsPackaged && _toastActivatorRegistered &&
                ToastActivation.TryShowToast(L.Tray_AutoStartNudgeTitle,
                    L.Tray_AutoStartNudgeBody, L.Tray_ToastBtnEnable, "action=autostart"))
                return true;

            bool shown = ShowBalloon(L.Tray_AutoStartNudgeTitle, L.Tray_AutoStartNudgeBody);
            if (shown) _pendingBalloon = PendingBalloonKind.AutoStart;
            return shown;
        }
        catch (Exception ex)
        {
            ConfigManager.Log("MaybeShowAutoStartNudge", ex);
            return false;
        }
    }

    /// <summary>Clic sur la proposition : on active et on confirme. Un échec est dit,
    /// pas avalé — l'utilisateur vient de demander quelque chose.</summary>
    private void EnableAutoStartFromPrompt()
    {
        try
        {
            if (AutoStart.Set(true))
                ShowBalloon(L.Tray_AutoStartEnabledTitle, L.Tray_AutoStartEnabledBody);
            else
                ShowBalloon(L.Common_ErrorTitle, AutoStart.GetFailureMessage());
        }
        catch (Exception ex)
        {
            ConfigManager.Log("EnableAutoStartFromPrompt", ex);
        }
    }

    /// <summary>Ouvre la fenêtre Leçons directement sur la séance Défi du jour
    /// (clic sur le rappel ou entrée du menu tray).</summary>
    private void ShowChallengeWindow()
    {
        // 1.3.0 : Défi masqué. Plus aucune porte n'y mène (menu, annonce, rappel) ; ce
        // garde ferme le dernier appel resté possible, vers les Leçons ordinaires.
        if (!PolicyManager.ChallengeEnabledNow) { ShowLessonsWindow(); return; }
        if (!EnsureLessonsWindow()) return;
        ApplyWindowInputState();
        if (!_lessons!.ShowChallenge())
            _lessons.Show(); // banque indisponible : fenêtre Leçons normale plutôt que rien
    }

    /// <summary>
    /// Émet la balloon « Défi du jour » si la décision de cadence l'autorise (opt-in,
    /// fenêtre horaire, un rappel par jour, priorité à l'avis du jour, signaux locaux).
    /// Appelé toutes les 5 min par TIMER_STATS_FLUSH — la décision est pure et bon marché.
    /// </summary>
    /// <summary>Audit v1.3.0 P1-4 : faux en jeu plein écran, vidéo plein écran ou présentation.</summary>
    private bool IsUserAvailableForNotifications() =>
        (_hWnd == IntPtr.Zero && _shell == null) || Shell.IsUserAvailableForNotifications();

    private void MaybeShowTrainingReminder()
    {
        try
        {
            var now = DateTime.Now;
            TrainingReminders.RepairFutureDates(DateOnly.FromDateTime(now));
            if (!ConfigManager.NotificationsEnabled || _suspendedForCompatibility || !IsUserAvailableForNotifications())
                return;
            if (!TrainingReminders.ShouldRemind(now, TrainingReminders.Snapshot() with { SessionLocked = _sessionLocked }))
                return;

            TrainingReminders.MarkReminderShown(DateOnly.FromDateTime(now));
            bool shown = ShowBalloon(L.Challenge_ReminderTitle, L.Challenge_ReminderBody);
            if (shown) _pendingBalloon = PendingBalloonKind.Training;
        }
        catch (Exception ex)
        {
            ConfigManager.Log("MaybeShowTrainingReminder", ex);
        }
    }

    // ═══════════════════════════════════════════════════════════════
    // Actions utilisateur
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Entrées du sous-menu « Retours et soutien », dans l'ordre d'affichage. Le canal sobre
    /// perd « Soutenir le projet » et Discord (D3) et garde « Donner mon avis » et
    /// « Signaler un bug » (D4) : deux entrées sur quatre, jamais un sous-menu vide.
    ///
    /// La liste existe pour que le menu soit asservi à une donnée qu'un test peut lire. Trois
    /// AppendMenuW gardés par un if auraient donné un test qui vérifie que Store est Store.
    /// </summary>
    internal static int[] FeedbackMenuEntries(DistributionChannel channel,
        bool? externalLinksPolicy = null, bool? outboundLinksPolicy = null) =>
        // Stratégie OutboundLinksEnabled à 0 (1.3.0) : avis et bug ouvrent le navigateur, le
        // sous-menu disparaît entier (décision 2 du 2026-11-17, qui amende D4).
        !PolicyManager.OutboundLinksEnabled(outboundLinksPolicy) ? Array.Empty<int>()
        : PolicyManager.ExternalLinksEnabled(externalLinksPolicy, channel)
            ? new[] { IDM_SUPPORT, IDM_FEEDBACK, IDM_DISCORD, IDM_BUG }
            : new[] { IDM_FEEDBACK, IDM_BUG };

    /// <summary>Entrées de premier niveau du bloc de retours : « Noter sur le Microsoft
    /// Store », absente du canal sobre (D3). Rendue comme liste pour la même raison que
    /// <see cref="FeedbackMenuEntries"/>.</summary>
    internal static int[] FeedbackTopLevelEntries(DistributionChannel channel,
        bool? externalLinksPolicy = null, bool? outboundLinksPolicy = null) =>
        PolicyManager.ExternalLinksEnabled(externalLinksPolicy, channel, outboundLinksPolicy)
            ? new[] { IDM_RATE_STORE }
            : Array.Empty<int>();

    /// <summary>Entrée « Rechercher les mises à jour » (1.3.2, décision d'Antoine du 2026-12-19).
    /// Seul le canal Store a une page de mises à jour à ouvrir : le paquet AMCF se met à jour par
    /// son fichier .appinstaller, et une installation hors paquet n'a pas de Store. Elle tombe avec
    /// la stratégie OutboundLinksEnabled, comme tout ce qui ouvre le Store. Liste pure pour la
    /// même raison que <see cref="FeedbackMenuEntries"/>.</summary>
    internal static int[] UpdateMenuEntries(DistributionChannel channel,
        bool? outboundLinksPolicy = null) =>
        channel == DistributionChannel.Store && PolicyManager.OutboundLinksEnabled(outboundLinksPolicy)
            ? new[] { IDM_UPDATE_STORE }
            : Array.Empty<int>();

    /// <summary>Libellé d'une entrée du bloc de retours. Séparé de la liste d'entrées : la
    /// liste est pure et se teste, les libellés dépendent de la langue chargée.</summary>
    private static string FeedbackMenuLabel(int id) => id switch
    {
        IDM_SUPPORT => L.Tray_MenuSupportProject,
        IDM_FEEDBACK => L.Tray_MenuGiveFeedback,
        IDM_DISCORD => L.Stats_LinkDiscord,
        IDM_BUG => L.Tray_MenuReportBug,
        IDM_RATE_STORE => L.Tray_MenuRateStore,
        IDM_UPDATE_STORE => L.Tray_MenuUpdateStore,
        _ => throw new ArgumentOutOfRangeException(nameof(id), id, null),
    };

    /// <summary>
    /// Entrées du sous-menu « Apprendre ▸ », dans l'ordre d'affichage : Leçons, Défi du
    /// jour, Revoir l'accueil. Le Défi n'y figure que si l'interrupteur
    /// <see cref="DailyChallenge.Enabled"/> est levé ; en 1.3.0 le sous-menu garde Leçons
    /// et l'accueil. Liste pure pour la même raison que <see cref="FeedbackMenuEntries"/>.
    /// </summary>
    internal static int[] LearnMenuEntries(bool challengeEnabled, bool? lessonsPolicy = null) =>
        // Stratégie LessonsEnabled à 0 (1.3.0) : Leçons et Défi partent, l'accueil reste.
        !PolicyManager.LessonsEnabled(lessonsPolicy) ? new[] { IDM_ONBOARDING }
        : challengeEnabled
            ? new[] { IDM_EXERCISES, IDM_CHALLENGE, IDM_ONBOARDING }
            : new[] { IDM_EXERCISES, IDM_ONBOARDING };

    /// <summary>Entrées « Ressources » d'« À propos et aide », toutes des liens vers le site :
    /// aucune quand la stratégie OutboundLinksEnabled est à 0, et le sous-menu disparaît.</summary>
    internal static int[] ResourcesMenuEntries(bool? outboundLinksPolicy = null) =>
        PolicyManager.OutboundLinksEnabled(outboundLinksPolicy)
            ? new[] { IDM_GUIDE_PDF, IDM_SITE, IDM_GUIDE_CHANGES, IDM_CARDS, IDM_RELEASE_NOTES }
            : Array.Empty<int>();

    private static string ResourcesMenuLabel(int id) => id switch
    {
        IDM_GUIDE_PDF => L.Tray_MenuPrintableGuide,
        IDM_SITE => L.About_LinkSite,
        IDM_GUIDE_CHANGES => L.Tray_MenuFiveChanges,
        IDM_CARDS => L.Tray_MenuKeyboardCards,
        IDM_RELEASE_NOTES => L.Tray_MenuWhatsNew,
        _ => throw new ArgumentOutOfRangeException(nameof(id), id, null),
    };

    private static string LearnMenuLabel(int id) => id switch
    {
        IDM_EXERCISES => L.Tray_MenuLessons,
        IDM_CHALLENGE => L.Tray_MenuChallenge,
        IDM_ONBOARDING => L.Tray_MenuWelcomeWindow,
        _ => throw new ArgumentOutOfRangeException(nameof(id), id, null),
    };

    /// <summary>État que le menu contextuel montrait à son ouverture (M3.1 I4).</summary>
    internal readonly record struct MenuShownState(bool Enabled, bool Paused);

    /// <summary>
    /// M3.1 I4 (1.3.0) : une commande du menu s'applique à l'état que le menu affichait. Le menu
    /// est modal et l'état peut changer pendant qu'il est ouvert (raccourci global, fin de pause) ;
    /// la commande suit alors l'intention affichée. « Désactiver » ou « Activer » ne fait rien si
    /// l'activation a déjà changé (l'intention est atteinte) ; « Reprendre maintenant » ou
    /// « Pause personnalisée… » ne fait rien si l'état de pause a changé. Sans état affiché
    /// (commande hors menu), la commande s'applique à l'état courant, comme avant.
    /// </summary>
    internal static bool MenuCommandStillApplies(int command, MenuShownState? shown, bool enabled, bool paused) =>
        shown is not { } s || command switch
        {
            IDM_TOGGLE => s.Enabled == enabled,
            IDM_PAUSE => s.Paused == paused,
            _ => true,
        };

    /// <summary>Rend l'état affiché par le dernier menu et l'oublie : une commande, une lecture.</summary>
    private MenuShownState? TakeMenuShownState()
    {
        var shown = _menuShownState;
        _menuShownState = null;
        return shown;
    }

    /// <summary>Libellé de l'entrée d'activation : en pause, « Désactiver » met fin à la pause.</summary>
    internal static string ToggleMenuLabel(bool enabled, bool paused) =>
        !enabled ? L.Tray_MenuEnable : paused ? L.TrayClarity_MenuDisableEndsPause : L.Tray_MenuDisable;

    private void ShowContextMenu()
    {
        var hMenu = Win32.CreatePopupMenu();
        var kbdKey = ConfigManager.GetShortcutDisplayName(ConfigManager.ShortcutVirtualKeyboardVk);
        var kbdMods = ConfigManager.ShortcutVirtualKeyboardModifiers;
        var searchKey = ConfigManager.GetShortcutDisplayName(ConfigManager.ShortcutCharacterSearchVk);
        var searchMods = ConfigManager.ShortcutCharacterSearchModifiers;
        // Menu en quatre blocs d'intention (décision S2 du 2026-09-02, portée en v1.2.0 le
        // 2026-09-19) : État · Outils · Apprendre · Réglages et infos, puis Langue et Quitter.
        // Les IDM_* ne changent pas ; seuls l'ordre, les regroupements et trois libellés bougent.

        // ── État ────────────────────────────────────────────────────
        // Suspension de compatibilité : une ligne grisée dit pourquoi avant les commandes,
        // sans quoi « Désactiver » s'affiche alors que rien n'est actif (lot clarté du
        // 2026-10-07). Même texte que l'infobulle.
        if (ShouldShowCompatibilitySuspension(_suspendedForCompatibility, _activationConsent))
        {
            Win32.AppendMenuW(hMenu, MF_STRING | MF_GRAYED, 0, SuspensionReasonText(_appliedSuspendReason));
            Win32.AppendMenuW(hMenu, MF_SEPARATOR, 0, null);
        }
        // Audit 09/11, W14 et W15 : en pause ou désactivé, une ligne grisée dit ce que le menu grise ;
        // « Désactiver » dit qu'il met fin à la pause (le raccourci, lui, la reprend).
        if (_activationConsent && !_suspendedForCompatibility && (IsPaused || !_enabled))
        {
            Win32.AppendMenuW(hMenu, MF_STRING | MF_GRAYED, 0,
                IsPaused ? L.TrayClarity_MenuStatePaused : L.TrayClarity_MenuStateDisabled);
            Win32.AppendMenuW(hMenu, MF_SEPARATOR, 0, null);
        }
        Win32.AppendMenuW(hMenu, MF_STRING, IDM_TOGGLE, ToggleMenuLabel(_enabled, IsPaused));
        if (IsPaused)
        {
            Win32.AppendMenuW(hMenu, MF_STRING, IDM_PAUSE,
                L.Tray_MenuResumeNow(PauseSchedule.DescribeResume(UtcClock().LocalDateTime, _pauseUntilUtc!.Value.LocalDateTime)));
        }
        else
        {
            DateTime now = UtcClock().LocalDateTime;
            DateTime morning = PauseSchedule.NextMorning(now);
            var hPauseMenu = Win32.CreatePopupMenu();
            Win32.AppendMenuW(hPauseMenu, MF_STRING, IDM_PAUSE_15, L.Tray_MenuPause15);
            Win32.AppendMenuW(hPauseMenu, MF_STRING, IDM_PAUSE_30, L.Tray_MenuPause30);
            Win32.AppendMenuW(hPauseMenu, MF_STRING, IDM_PAUSE_60, L.Tray_MenuPause60);
            Win32.AppendMenuW(hPauseMenu, MF_STRING, IDM_PAUSE_120, L.Tray_MenuPause120);
            Win32.AppendMenuW(hPauseMenu, MF_STRING, IDM_PAUSE_MORNING,
                L.Tray_MenuPauseUntilMorning(morning.Date > now.Date, PauseSchedule.FormatClock(morning)));
            Win32.AppendMenuW(hPauseMenu, MF_SEPARATOR, 0, null);
            Win32.AppendMenuW(hPauseMenu, MF_STRING, IDM_PAUSE, L.Tray_MenuPauseCustom);
            Win32.AppendMenuW(hMenu, MF_STRING | MF_POPUP | (CanStartPause(_enabled, _pauseDialogOpen) ? 0u : MF_GRAYED),
                (nuint)hPauseMenu, L.Tray_MenuPause);
        }
        Win32.AppendMenuW(hMenu, MF_SEPARATOR, 0, null);

        // ── Outils ──────────────────────────────────────────────────
        uint kbdFlags = CanOpenVirtualKeyboard(_activationConsent, SecureInputBlocksSearch) ||
            _virtualKeyboard?.IsVisible == true ? MF_STRING : MF_STRING | MF_GRAYED;
        Win32.AppendMenuW(hMenu, kbdFlags, IDM_KEYBOARD,
            _virtualKeyboard?.IsVisible == true ? L.Tray_MenuHideVirtualKeyboard(kbdMods, kbdKey) : L.Tray_MenuVirtualKeyboard(kbdMods, kbdKey));
        uint searchFlags = CanOpenCharacterSearch(ShouldProcessHook, IsUserOverrideSuspension,
                SecureInputBlocksSearch) ||
            _characterSearch?.IsVisible == true ? MF_STRING : MF_STRING | MF_GRAYED;
        Win32.AppendMenuW(hMenu, searchFlags, IDM_SEARCH, L.Tray_MenuSearchCharacter(searchMods, searchKey));

        // Couches ▸ (S2-3) : l'entrée unique à suffixe ✓/… devient un sous-menu de trois
        // couches cochables. Les libellés sont repris tels quels de la fenêtre des couches,
        // aucun texte neuf hors le titre du sous-menu et « Configurer… ».
        bool layersOn = ConfigManager.MaintainableLayersEnabled;
        var hLayersMenu = Win32.CreatePopupMenu();
        Win32.AppendMenuW(hLayersMenu,
            MF_STRING | (layersOn && ConfigManager.MaintainableGreekEnabled ? MF_CHECKED : 0u),
            IDM_LAYER_GREEK, L.Layers_LabelGreek);
        Win32.AppendMenuW(hLayersMenu,
            MF_STRING | (layersOn && ConfigManager.MaintainableCyrillicEnabled ? MF_CHECKED : 0u),
            IDM_LAYER_CYRILLIC, L.Layers_LabelCyrillic);
        Win32.AppendMenuW(hLayersMenu,
            MF_STRING | (layersOn && ConfigManager.MaintainableScientificEnabled ? MF_CHECKED : 0u),
            IDM_LAYER_SCIENTIFIC, L.Layers_LabelScientific);
        Win32.AppendMenuW(hLayersMenu, MF_SEPARATOR, 0, null);
        Win32.AppendMenuW(hLayersMenu, MF_STRING, IDM_MAINTAINABLE_LAYERS, L.Tray_MenuLayersConfigure);
        Win32.AppendMenuW(hMenu, MF_STRING | MF_POPUP, (nuint)hLayersMenu, L.Tray_MenuLayers);
        Win32.AppendMenuW(hMenu, MF_SEPARATOR, 0, null);

        // ── Apprendre ───────────────────────────────────────────────
        // Replié en sous-menu le 2026-09-19 : le menu à 18 lignes restait trop long à lire.
        // ⚠️ Le défi du jour perd la visibilité immédiate que lui donnait la décision du
        // 2026-08-16 — arbitrage assumé par Antoine au profit de la lisibilité du menu.
        var hLearnMenu = Win32.CreatePopupMenu();
        // Défi du jour : toujours visible depuis la décision du 2026-08-16, sans condition
        // d'opt-in — sauf interrupteur coupé (masqué le 2026-09-24, réactivé en 1.3.0 le
        // 2026-10-07). Voir LearnMenuEntries.
        foreach (int id in LearnMenuEntries(DailyChallenge.Enabled, PolicyManager.Current.Lessons))
            Win32.AppendMenuW(hLearnMenu, MF_STRING, (nuint)id, LearnMenuLabel(id));
        Win32.AppendMenuW(hMenu, MF_STRING | MF_POPUP, (nuint)hLearnMenu, L.Tray_MenuLearn);
        Win32.AppendMenuW(hMenu, MF_SEPARATOR, 0, null);

        // ── Réglages et infos ───────────────────────────────────────
        // « Lancer au démarrage de Windows » ne figure plus ici (S2-8) : le réglage vit dans
        // Paramètres › Préférences, qui porte déjà la case (`SettingsWindow.cs`).
        Win32.AppendMenuW(hMenu, MF_STRING, IDM_SETTINGS, L.Tray_MenuSettings);

        // Compatibilité des applications ▸ (S2-5) : toujours visible. Sans application
        // détectée au premier plan, les trois choix sont grisés et « Comprendre la
        // compatibilité… » reste actif — auparavant le sous-menu entier disparaîssait, ce
        // qui se lisait comme une fonctionnalité absente plutôt qu'inapplicable.
        // On filtre notre propre process : « Compatibilité — AZERTY Global.exe » n'a pas de sens.
        _compatibilityMenuProcessName = _foregroundMonitor?.LastApplicationProcessName;
        _compatibilityMenuFullPath = _foregroundMonitor?.LastApplicationFullPath;
        var fgProc = _compatibilityMenuProcessName;
        bool fgIsOwnApp = !string.IsNullOrEmpty(fgProc) &&
            string.Equals(fgProc, ProductIdentity.ExecutableName, StringComparison.OrdinalIgnoreCase);
        // target : le nom du process visé, nul sans cible, que le compilateur sait suivre.
        string? target = !string.IsNullOrEmpty(fgProc) && !fgIsOwnApp ? fgProc : null;
        bool hasTarget = target != null;
        var hSubMenu = Win32.CreatePopupMenu();
        if (target != null)
        {
            Win32.AppendMenuW(hSubMenu, MF_STRING | MF_GRAYED, 0, L.Tray_MenuActiveApp(target));
            Win32.AppendMenuW(hSubMenu, MF_SEPARATOR, 0, null);
        }
        bool fgIsRemoteAccess = hasTarget && GameRegistry.IsRemoteAccessProcess(target);
        uint targetFlags = hasTarget ? MF_STRING : MF_STRING | MF_GRAYED;
        Win32.AppendMenuW(hSubMenu, targetFlags, IDM_COMPAT_AUTO, L.Tray_MenuCompatAuto);
        Win32.AppendMenuW(hSubMenu,
            hasTarget && !fgIsRemoteAccess ? MF_STRING : MF_STRING | MF_GRAYED,
            IDM_COMPAT_FORCE_ON, L.Tray_MenuCompatForceOn);
        Win32.AppendMenuW(hSubMenu, targetFlags, IDM_COMPAT_FORCE_OFF, L.Tray_MenuCompatForceOff);
        if (target != null)
        {
            // Marquer la radio active
            var ovr = fgIsRemoteAccess ? null : ConfigManager.GetCompatibilityOverride(target);
            uint activeId = ovr switch
            {
                "forceOn" => IDM_COMPAT_FORCE_ON,
                "forceOff" => IDM_COMPAT_FORCE_OFF,
                _ => IDM_COMPAT_AUTO
            };
            Win32.CheckMenuRadioItem(hSubMenu, IDM_COMPAT_AUTO, IDM_COMPAT_FORCE_OFF, activeId, Win32.MF_BYCOMMAND);
        }
        Win32.AppendMenuW(hSubMenu, MF_SEPARATOR, 0, null);
        Win32.AppendMenuW(hSubMenu, MF_STRING, IDM_COMPAT_INFO, L.Tray_MenuCompatInfo);
        Win32.AppendMenuW(hMenu, MF_STRING | MF_POPUP, (nuint)hSubMenu, L.Tray_MenuAppCompat);

        Win32.AppendMenuW(hMenu, MF_STRING, IDM_STATS, L.Stats_Title);

        // À propos et aide ▸ (2026-09-19) : confidentialité, ressources, retours, notation
        // et « À propos », soit cinq lignes de premier niveau, tiennent désormais sous une
        // seule. Rien n'est retiré : tout reste atteignable en un clic de plus.
        // Stratégie OutboundLinksEnabled à 0 (1.3.0) : confidentialité, ressources et retours
        // sont des liens ; il ne reste qu'« À propos ».
        var hAboutHelpMenu = Win32.CreatePopupMenu();
        var outboundLinksPolicy = PolicyManager.Current.OutboundLinks;
        if (PolicyManager.OutboundLinksEnabled(outboundLinksPolicy))
            Win32.AppendMenuW(hAboutHelpMenu, MF_STRING, IDM_PRIVACY, L.Tray_MenuPrivacySecurity);

        // Ressources et liens externes
        int[] resources = ResourcesMenuEntries(outboundLinksPolicy);
        if (resources.Length > 0)
        {
            var hResourcesMenu = Win32.CreatePopupMenu();
            foreach (int id in resources)
                Win32.AppendMenuW(hResourcesMenu, MF_STRING, (nuint)id, ResourcesMenuLabel(id));
            Win32.AppendMenuW(hAboutHelpMenu, MF_STRING | MF_POPUP, (nuint)hResourcesMenu, L.Tray_MenuResources);
        }

        var channel = AppChannel.Current;
        var externalLinksPolicy = PolicyManager.Current.ExternalLinks;
        int[] feedback = FeedbackMenuEntries(channel, externalLinksPolicy, outboundLinksPolicy);
        if (feedback.Length > 0)
        {
            var hFeedbackMenu = Win32.CreatePopupMenu();
            foreach (int id in feedback)
                Win32.AppendMenuW(hFeedbackMenu, MF_STRING, (nuint)id, FeedbackMenuLabel(id));
            Win32.AppendMenuW(hAboutHelpMenu, MF_STRING | MF_POPUP, (nuint)hFeedbackMenu, L.Tray_MenuFeedbackSupport);
        }
        // « Noter sur le Microsoft Store » au premier niveau, sous « Retours et soutien »
        // (S2-6, confirmé le 2026-09-02) : l'action la plus utile au projet, en un clic.
        // Absente du canal sobre : rien n'y renvoie vers le Store (D3).
        foreach (int id in FeedbackTopLevelEntries(channel, externalLinksPolicy, outboundLinksPolicy))
            Win32.AppendMenuW(hAboutHelpMenu, MF_STRING, (nuint)id, FeedbackMenuLabel(id));
        // Mises à jour : Store seulement, au clic (1.3.2).
        foreach (int id in UpdateMenuEntries(channel, outboundLinksPolicy))
            Win32.AppendMenuW(hAboutHelpMenu, MF_STRING, (nuint)id, FeedbackMenuLabel(id));

        Win32.AppendMenuW(hAboutHelpMenu, MF_STRING, IDM_ABOUT, L.Tray_MenuAbout);
        Win32.AppendMenuW(hMenu, MF_STRING | MF_POPUP, (nuint)hAboutHelpMenu, L.Tray_MenuAboutHelp);
        Win32.AppendMenuW(hMenu, MF_SEPARATOR, 0, null);

#if DEBUG
        Win32.AppendMenuW(hMenu, MF_STRING, IDM_RESET_ONBOARDING, L.Tray_MenuResetOnboardingDebug);
#endif
        // Bascule de langue directe juste avant Quitter : libellé dans la langue cible,
        // cf. L.Tray_MenuSwitchLanguage. Langue imposée par une politique : l'entrée reste
        // visible mais grisée, comme les autres entrées que l'état courant interdit. La
        // retirer ferait croire à une fonctionnalité disparue plutôt qu'à une décision de
        // la structure. S2-2 : le même réglage existe aussi dans Paramètres › Préférences.
        uint languageFlags = PolicyManager.LanguageIsManagedNow ? MF_STRING | MF_GRAYED : MF_STRING;
        Win32.AppendMenuW(hMenu, languageFlags, IDM_SWITCH_LANGUAGE, L.Tray_MenuSwitchLanguage);
        Win32.AppendMenuW(hMenu, MF_STRING, IDM_QUIT, L.Tray_MenuQuit);

        CursorSource.TryGet(out var pt);
        _lastForegroundBeforeTrayMenu = Win32.GetForegroundWindow();
        if (_lastForegroundBeforeTrayMenu == _hWnd)
            _lastForegroundBeforeTrayMenu = IntPtr.Zero;
        Win32.SetForegroundWindow(_hWnd);
        // M3.1 I4 : l'état affiché, que la commande choisie comparera à l'état courant.
        _menuShownState = new MenuShownState(_enabled, IsPaused);
        Shell.TrackPopupMenuEx(hMenu, TPM_RIGHTBUTTON | TPM_BOTTOMALIGN, pt.x, pt.y, _hWnd, IntPtr.Zero);
        Shell.PostMessageW(_hWnd, 0, IntPtr.Zero, IntPtr.Zero); // WM_NULL — fermeture propre du menu
        Win32.DestroyMenu(hMenu);
    }

    /// <summary>
    /// Handler du raccourci clavier Ctrl+Maj+Verr.Maj (via KeyMapper.ToggleRequested), appelé
    /// dans le rappel du hook. M3.1 I5 (1.3.0) : il ne fait que poster WM_APP_TOGGLE ; la
    /// bascule (Shell_NotifyIcon, GDI+, fenêtre de bascule) tourne dans la boucle de messages,
    /// hors du délai que Windows accorde au hook. Comme les autres raccourcis (recherche,
    /// clavier virtuel). Un message refusé (file pleine) est journalisé : la frappe est perdue,
    /// jamais le hook.
    /// </summary>
    private void OnToggleShortcut()
    {
        if (!Shell.PostMessageW(_hWnd, WM_APP_TOGGLE, IntPtr.Zero, IntPtr.Zero))
            ConfigManager.LogCompatEventDeferred("BasculeRaccourciPerdue",
                "WM_APP_TOGGLE refuse par la file de messages ; raccourci ignore");
    }

    /// <summary>
    /// Bascule du raccourci, sur le fil de la boucle de messages (WM_APP_TOGGLE).
    /// Pendant une pause volontaire, le raccourci REPREND (équivalent « Reprendre
    /// maintenant ») au lieu de basculer _enabled — sinon il terminerait la pause ET
    /// désactiverait, ce qui contredirait l'intention « réactiver » de l'utilisateur.
    /// Le menu tray (IDM_TOGGLE) appelle OnToggle directement et garde sa sémantique.
    /// </summary>
    private void ApplyToggleShortcut()
    {
        if (IsPaused)
        {
            StopPause(expired: false);
            return;
        }
        OnToggle();
    }

    /// <summary>La mini-fenêtre de bascule (haut droite) suit la case « Notifications » ; l'anti-cheat la
    /// supprime toujours (pas d'overlay tiers devant un jeu protégé).</summary>
    internal static bool ShouldShowToggleOverlay(bool notificationsEnabled, bool securitySuspension) =>
        notificationsEnabled && !securitySuspension;

    /// <summary>Pourquoi un outil (clavier virtuel, recherche) ne répond pas : choix de l'utilisateur pour une
    /// application, pause, ou désactivation. Décision pure, la bulle la lit.</summary>
    internal enum ToolUnavailableReason { UserOverrideSuspension, Paused, Disabled }

    internal static ToolUnavailableReason WhyToolUnavailable(bool userOverrideSuspension, bool paused) =>
        userOverrideSuspension ? ToolUnavailableReason.UserOverrideSuspension
        : paused ? ToolUnavailableReason.Paused
        : ToolUnavailableReason.Disabled;

    private void ShowToolUnavailableBalloon()
    {
        switch (WhyToolUnavailable(IsUserOverrideSuspension, IsPaused))
        {
            case ToolUnavailableReason.UserOverrideSuspension:
                ShowBalloon(L.Tray_SuspendedInTitle(FormatProcessName(
                        _foregroundMonitor?.CurrentProcessName ?? L.Tray_ThisGameFallback)),
                    L.TrayClarity_UserOverrideSuspendedBody);
                break;
            case ToolUnavailableReason.Paused:
                ShowBalloon(L.Tray_PausedTitle, L.TrayClarity_PausedByYouBody);
                break;
            default:
                ShowBalloon(L.Tray_DisabledTitle, L.Tray_DisabledBalloonBody);
                break;
        }
    }

    private void OnToggle()
    {
        if (_hook == null) return;
        if (!_activationConsent) { ShowOnboardingNow(); return; }

        // Une suspension de compatibilité surclasse l'état global : l'utilisateur doit
        // quitter l'application concernée ou remettre son override sur Auto.
        if (!_enabled && _suspendedForCompatibility)
        {
            var procName = _foregroundMonitor?.CurrentProcessName ?? L.Tray_ThisGameFallback;
            var procDisplay = FormatProcessName(procName);
            var reason = _foregroundMonitor?.CurrentSuspendReason ?? CompatibilitySuspendReason.UnknownForeground;
            // Corps propres à ce chemin : _enabled est faux, rien ne se réactive seul en
            // quittant l'application. Le titre dit un refus d'activation, pas de
            // compatibilité forcée, que l'utilisateur n'a pas demandée ici.
            if (_foregroundMonitor?.IsTrackingAvailable == false)
            {
                // Toute fenêtre est « non reconnue » : en changer ne réactive rien.
                ShowSecurityBalloon(L.Tray_PrecautionTitle, L.TrayClarity_TrackingUnavailableBody);
            }
            else if (reason == CompatibilitySuspendReason.RemoteAccess)
            {
                ShowSecurityBalloon(L.Tray_ToggleRefusedTitle(procDisplay), L.TrayClarity_RemoteToggleRefusedBody);
                ConfigManager.LogCompatCriticalEvent("RemoteAccessToggleRefused",
                    $"process={ConfigManager.AnonymizeProcessName(procName)}, attempted=enable");
            }
            else if (reason == CompatibilitySuspendReason.AntiCheat)
            {
                ShowSecurityBalloon(L.Tray_ToggleRefusedTitle(procDisplay), L.TrayClarity_AntiCheatToggleRefusedBody);
                // Audit sécu 2026-05 SEV-A1-02 : anonymisation du process name dans le log.
                ConfigManager.LogCompatCriticalEvent("AntiCheatToggleRefused",
                    $"process={ConfigManager.AnonymizeProcessName(procName)}, attempted=enable");
            }
            else if (reason == CompatibilitySuspendReason.UserOverride)
            {
                ShowBalloon(L.Tray_SuspendedInTitle(procDisplay), L.TrayClarity_UserOverrideToggleRefusedBody);
            }
            else if (reason == CompatibilitySuspendReason.ElevatedForeground)
            {
                ShowBalloon(L.Tray_SuspendedInTitle(procDisplay), L.TrayClarity_ElevatedToggleRefusedBody);
            }
            else if (reason == CompatibilitySuspendReason.NonFrenchLayout)
            {
                ShowBalloon(L.Tray_SuspendedInTitle(procDisplay), L.TrayClarity_NonFrenchLayoutToggleRefusedBody);
            }
            else
            {
                ShowSecurityBalloon(L.Tray_PrecautionTitle, L.TrayClarity_UnknownToggleRefusedBody);
            }
            return;
        }

        if (_enabled)
            _mapper?.ClearPassedThroughKeys();

        if (IsPaused)
        {
            _pauseUntilUtc = null;
            ConfigManager.SetPauseUntilUtc(null);
            Shell.KillTimer(_hWnd, (UIntPtr)TIMER_PAUSE);
        }

        _enabled = !_enabled;
        ConfigManager.SetUserDisabled(!_enabled);   // audit 1.3.0 n° 2 : gardé au relancement

        ApplyHookState(syncWhenActive: _enabled);

        // Si l'utilisateur désactive manuellement pendant qu'on est en désactivation auto,
        // annuler le « rétablir auto à la sortie du jeu » : il a explicitement choisi off.
        if (!_enabled && _suspendedForCompatibility)
            _wasEnabledBeforeAutoDisable = false;

        // Resynchroniser l'état quand on réactive (CapsLock a pu changer pendant la désactivation)
        if (_enabled && !_suspendedForCompatibility)
        {
            _mapper?.SyncState();
            ProbeRemoteHost();
        }

        // Fermer la recherche quand on désactive (audit v1.3.1 P2 : le clavier virtuel reste
        // consultable en lecture seule avec son bandeau « Désactivé »).
        if (!_enabled)
        {
            if (_characterSearch?.IsVisible == true) _characterSearch.Hide();
        }

        UpdateIcon();
        UpdateTooltip();

        // La balloon Windows au toggle a ete supprimee en v0.9.7.1 : elle faisait doublon
        // avec ToggleNotification (haut-droite). La balloon de demarrage de l'app, qui
        // rappelle le raccourci, est conservee dans le constructeur.

        // Mini-fenetre TOPMOST en haut a droite (visible en borderless windowed quand
        // l'icone tray est cachee par le jeu — angle mort accepte en exclusive fullscreen).
        // Garde anti-cheat : pas d'overlay tiers quand un jeu anti-cheat kernel-level est
        // au foreground — risque de detection comme cheat / trainer (fausse alerte).
        // Audit 09/11, W13 : « Notifications » décochée coupe aussi cette mini-fenêtre (elle restait).
        var suspendReason = _foregroundMonitor?.CurrentSuspendReason ?? CompatibilitySuspendReason.None;
        if (ShouldShowToggleOverlay(ConfigManager.NotificationsEnabled, IsSecuritySuspension(suspendReason)))
        {
            if (_toggleNotification == null) _toggleNotification = new ToggleNotification();
            _toggleNotification.Show(_enabled);
        }
    }

    // Audit 09/11, W12 : le dialogue de durée a sa propre boucle de messages ; le menu de la zone de
    // notification reste servi pendant qu'il est ouvert. Une pause lancée entre-temps (durée
    // prédéfinie, jusqu'à demain) était écrasée à sa fermeture, et le dialogue pouvait s'ouvrir deux fois.
    private bool _pauseDialogOpen;
    private int _pauseSerial;

    /// <summary>Une pause peut démarrer : le programme est actif et aucun dialogue de durée n'attend de réponse.</summary>
    internal static bool CanStartPause(bool enabled, bool pauseDialogOpen) => enabled && !pauseDialogOpen;

    /// <summary>Le résultat du dialogue s'applique seulement si aucune autre pause n'a démarré depuis son ouverture.</summary>
    internal static bool ShouldApplyDialogPause(int serialAtOpen, int serialNow, bool enabled) =>
        enabled && serialAtOpen == serialNow;

    private void ShowPauseDialogAndStart()
    {
        if (!CanStartPause(_enabled, _pauseDialogOpen))
            return;

        int serialAtOpen = _pauseSerial;
        _pauseDialogOpen = true;
        TimeSpan? duration;
        try { duration = PauseDurationDialog.Show(_hWnd); }
        finally { _pauseDialogOpen = false; }
        if (duration.HasValue && ShouldApplyDialogPause(serialAtOpen, _pauseSerial, _enabled))
            StartPause(duration.Value);
    }

    private void StartPresetPause(int minutes)
    {
        if (CanStartPause(_enabled, _pauseDialogOpen))
            StartPause(TimeSpan.FromMinutes(minutes));
    }

    private void StartPause(TimeSpan duration)
    {
        int totalMinutes = Math.Clamp((int)Math.Round(duration.TotalMinutes), 1, 1439);
        StartPauseUntil(UtcClock().AddMinutes(totalMinutes),
            L.Tray_PausedForDurationTitle(FormatDuration(totalMinutes)));
    }

    /// <summary>« Jusqu'à demain » : jusqu'au prochain 8 h, qui peut tomber à 24 h près.
    /// L'échéance est une heure et non une durée, d'où ce chemin hors du plafond de 23 h 59
    /// de <see cref="StartPause"/>.</summary>
    private void StartPauseUntilMorning()
    {
        if (!CanStartPause(_enabled, _pauseDialogOpen))
            return;
        DateTime now = UtcClock().LocalDateTime;
        DateTime morning = PauseSchedule.NextMorning(now);
        StartPauseUntil(new DateTimeOffset(morning).ToUniversalTime(),
            L.Tray_PausedUntilMorningTitle(morning.Date > now.Date, PauseSchedule.FormatClock(morning)));
    }

    /// <summary>Plus longue pause possible : « jusqu'à demain » vise le prochain 8 h, à 24 h au
    /// plus ; une durée choisie plafonne à 23 h 59 (<see cref="StartPause"/>).</summary>
    internal static readonly TimeSpan LongestPause = TimeSpan.FromHours(24);

    /// <summary>
    /// Échéance gardée qui vaut encore au relancement : future, et pas plus loin que la plus
    /// longue pause possible (une heure avancée puis remise, ou une valeur écrite à la main, ne
    /// doit pas geler le clavier des jours durant). Sinon null.
    /// </summary>
    internal static DateTimeOffset? PauseToRestore(DateTimeOffset? storedUntilUtc, DateTimeOffset nowUtc) =>
        storedUntilUtc is { } until && until > nowUtc && until - nowUtc <= LongestPause ? until : null;

    /// <summary>
    /// Audit 1.3.0 n° 2 (corrigé en 1.3.1) : rend au démarrage l'état choisi avant la fermeture
    /// (session fermée, redémarrage, relance après mise à jour du Store). Sans accord d'activation,
    /// rien : l'accueil décide. Désactivé : le reste, et une bulle le dit au lieu de « Actif ».
    /// En pause encore valable : la pause reprend avec la même échéance ; échue ou invalide, la
    /// clé est effacée.
    /// </summary>
    private void RestorePersistedState()
    {
        if (!_activationConsent) return;
        if (ConfigManager.UserDisabled)
        {
            _enabled = false;
            ConfigManager.SetPauseUntilUtc(null);   // M3.1 I1 : pas de pause sur un programme désactivé
            ApplyHookState();
            return;
        }
        if (!_enabled) return;
        var stored = ConfigManager.PauseUntilUtc;
        var now = UtcClock();
        if (PauseToRestore(stored, now) is { } until)
        {
            DateTime local = until.LocalDateTime;
            StartPauseUntilCore(until,
                L.Tray_PausedUntilMorningTitle(local.Date > now.LocalDateTime.Date, PauseSchedule.FormatClock(local)),
                showBalloon: false);
        }
        else if (stored.HasValue)
        {
            ConfigManager.SetPauseUntilUtc(null);
        }
    }

    private void StartPauseUntil(DateTimeOffset untilUtc, string balloonTitle) =>
        StartPauseUntilCore(untilUtc, balloonTitle, showBalloon: true);

    private void StartPauseUntilCore(DateTimeOffset untilUtc, string balloonTitle, bool showBalloon)
    {
        // CE-T3 (CE-09) : seul le tick de TIMER_PAUSE lève la pause. Minuterie refusée (quota
        // d'objets USER épuisé, fenêtre en cours de destruction) : pas de pause sans échéance, le
        // clavier reste actif et une bulle le dit (décision d'Antoine du 17 novembre 2026). La
        // minuterie est posée avant tout état : rien à défaire, pas même les relâchements
        // synthétiques de ClearPassedThroughKeys.
        if (Shell.SetTimer(_hWnd, (UIntPtr)TIMER_PAUSE, 1000, IntPtr.Zero) == UIntPtr.Zero)
        {
            ConfigManager.LogCompatEvent("PauseTimerRefused", $"error={Marshal.GetLastWin32Error()}");
            ShowBalloon(L.Tray_PauseFailedTitle, L.Tray_PauseFailedBody);
            return;
        }
        _pauseSerial++;
        _pauseUntilUtc = untilUtc;
        ConfigManager.SetPauseUntilUtc(untilUtc);   // audit 1.3.0 n° 2 : gardée au relancement
        _pauseLastTickUtc = UtcClock();
        _mapper?.ClearPassedThroughKeys();
        ApplyHookState();
        UpdateIcon();
        UpdateTooltip();
        if (showBalloon)
            ShowBalloon(balloonTitle, L.Tray_PausedForDuration);
    }

    private void StopPause(bool expired)
    {
        bool wasPaused = IsPaused;
        _pauseUntilUtc = null;
        ConfigManager.SetPauseUntilUtc(null);
        Shell.KillTimer(_hWnd, (UIntPtr)TIMER_PAUSE);
        // R4 : doctrine d'ArbitratePendingDeadKeyWhileSuspended — une pause volontaire
        // conserve la touche morte, seule une suspension imposée l'abandonne. SyncState
        // l'annulait à la reprise, ce que le produit ne tenait donc pas.
        ApplyHookState(syncWhenActive: true, preservePendingDeadKey: true);
        if (ShouldProcessHook) ProbeRemoteHost();
        UpdateIcon();
        UpdateTooltip();

        // Audit v1.3.0 P1-7 : ne pas annoncer « de nouveau actif » si le premier plan impose
        // encore une suspension (jeu anti-triche, accès distant, fenêtre administrateur).
        if (wasPaused && !_suspendedForCompatibility)
            ShowBalloon(expired ? L.Tray_PauseEndedTitle : L.Tray_PauseStoppedTitle, L.Tray_PauseOverBody);
    }

    /// <summary>
    /// Nom de process destiné à l'affichage : l'extension exécutable est retirée.
    /// <c>ForegroundMonitor.CurrentProcessName</c> rend « Minecraft.Windows.exe » quand les
    /// titres de notification doivent montrer « Minecraft.Windows ». La valeur brute reste
    /// seule utilisée pour GameRegistry, les overrides de compatibilité et les journaux
    /// anonymisés — la couper là fausserait une comparaison ou une empreinte.
    /// </summary>
    private static string FormatProcessName(string proc) =>
        proc.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? proc[..^4] : proc;

    private static string FormatDuration(int totalMinutes)
    {
        int hours = totalMinutes / 60;
        int minutes = totalMinutes % 60;
        if (hours == 0) return $"{minutes} min";
        return L.IsEnglish ? $"{hours} hr {minutes:00} min" : $"{hours} h {minutes:00}";
    }

    private string FormatPauseRemaining()
    {
        if (!_pauseUntilUtc.HasValue)
            return "00:00";

        var remaining = _pauseUntilUtc.Value - UtcClock();
        if (remaining < TimeSpan.Zero)
            remaining = TimeSpan.Zero;

        // Audit v1.3.0 P1-3 : au-delà d'une minute, arrondir à la minute pour que TooltipPublisher
        // n'envoie pas Shell_NotifyIconW à Explorer chaque seconde pendant jusqu'à 24 heures.
        if (remaining.TotalSeconds >= 60)
        {
            int totalMinutes = (int)Math.Ceiling(remaining.TotalMinutes);
            return FormatDuration(totalMinutes);
        }
        return $"00:{remaining.Seconds:00}";
    }

    private bool _lastCapsState;

    /// <summary>
    /// 1 tant qu'un WM_APP_STATE attend dans la file : coalesce les transitions d'une rafale.
    /// Écrit et lu sur le seul fil d'interface (hook, boucle de messages), y compris quand le
    /// hook s'exécute imbriqué dans une attente qui pompe : aucune course aujourd'hui
    /// (docs/audit-acces-concurrents.md, T6). <c>Interlocked</c> est gardé à dessein, pour
    /// un coût nul : si un autre fil levait un jour <c>StateChanged</c>, un simple booléen
    /// pourrait faire perdre un rafraîchissement.
    /// </summary>
    private int _stateRefreshQueued;

    /// <summary>
    /// Déclenché depuis le callback WH_KEYBOARD_LL à chaque transition d'état
    /// (touche morte, couche, CapsLock, et chaque appui de Maj, Ctrl ou AltGr). Ne rien
    /// faire de coûteux ici : Shell_NotifyIcon (tooltip) et SetWindowPos (indicateur)
    /// sont des appels bloquants — tout part en différé, coalescé, sur la boucle de
    /// messages. Le report les sort du rappel, pas du fil : la boucle et le hook
    /// partagent le même, et la frappe suivante attend leur fin. D'où la garde de
    /// l'infobulle, renvoyée seulement quand son texte change (audit du 25/09, A-08).
    /// </summary>
    private void OnStateChanged()
    {
        if (_hWnd == IntPtr.Zero) return;
        // CE-T3 (CE-07) : le drapeau dit « un message est en file ». S'il n'a pas pu partir (file
        // pleine, fenêtre en cours de destruction), il retombe : le changement d'état suivant
        // reposte. Sans cela, l'icône ne suivait plus l'état de toute la session. Aucun journal
        // ici : on est dans le rappel du hook.
        if (Interlocked.Exchange(ref _stateRefreshQueued, 1) == 0 &&
            !Shell.PostMessageW(_hWnd, WM_APP_STATE, IntPtr.Zero, IntPtr.Zero))
            Interlocked.Exchange(ref _stateRefreshQueued, 0);
    }

    /// <summary>Travail UI réel de OnStateChanged, exécuté hors du hook.</summary>
    private void ApplyStateChange()
    {
        bool caps = _mapper?.CapsLockActive == true;
        if (caps != _lastCapsState)
        {
            _lastCapsState = caps;
            UpdateIcon();
        }
        UpdateTooltip();
        if (_mapper != null)
        {
            // Indicateur masqué dans les champs sécurisés ET quand le hook est
            // suspendu (pause, anti-cheat) : la couche ne produirait rien.
            _layerIndicator?.Update(_mapper.MaintainableLayerState,
                _mapper.AdvancedFeaturesSuppressed || !ShouldProcessHook);
        }
        RefreshVirtualKeyboard();
    }

    private void OnKeyPressed(uint scancode)
    {
        _virtualKeyboard?.NotifyKeyPress(scancode);
        // Repositionnement de l'indicateur (le caret a bougé) : différé hors du
        // hook via le même message coalescé que les changements d'état.
        if (_mapper?.MaintainableLayerState.IsActive == true)
            OnStateChanged();
    }

    private void OnSearchSelectionChanged(MethodData? method)
    {
        _virtualKeyboard?.HighlightMethod(method);
    }

    /// <summary>Lit les réglages des couches et les pousse au moteur.</summary>
    private void PushMaintainableLayerSettings()
    {
        if (_mapper == null) return;
        var enabledLayers = new List<string>(3);
        if (ConfigManager.MaintainableGreekEnabled) enabledLayers.Add("dk_greek");
        if (ConfigManager.MaintainableCyrillicEnabled) enabledLayers.Add("dk_cyrillic");
        if (ConfigManager.MaintainableScientificEnabled) enabledLayers.Add("dk_scientific");
        _mapper.ApplyMaintainableLayerSettings(
            ConfigManager.MaintainableLayersEnabled,
            enabledLayers,
            ConfigManager.MaintainableDoubleTapMilliseconds);
    }

    /// <summary>
    /// Bascule une couche depuis le sous-menu Couches (S2-3). Les trois couches sont
    /// gardées par l'interrupteur principal `maintainableLayersEnabled`, qui vaut false
    /// par défaut : cocher une couche alors qu'il est éteint l'allume, et décocher la
    /// dernière couche active l'éteint. Sans cela, un clic sur une couche ne produirait
    /// rien de visible sur une installation neuve.
    /// </summary>
    private void ToggleMaintainableLayer(int id)
    {
        bool master = ConfigManager.MaintainableLayersEnabled;
        bool greek = master && ConfigManager.MaintainableGreekEnabled;
        bool cyrillic = master && ConfigManager.MaintainableCyrillicEnabled;
        bool scientific = master && ConfigManager.MaintainableScientificEnabled;

        switch (id)
        {
            case IDM_LAYER_GREEK: greek = !greek; break;
            case IDM_LAYER_CYRILLIC: cyrillic = !cyrillic; break;
            case IDM_LAYER_SCIENTIFIC: scientific = !scientific; break;
            default: return;
        }

        ConfigManager.SetMaintainableGreekEnabled(greek);
        ConfigManager.SetMaintainableCyrillicEnabled(cyrillic);
        ConfigManager.SetMaintainableScientificEnabled(scientific);
        ConfigManager.SetMaintainableLayersEnabled(greek || cyrillic || scientific);
        // Audit 09/11, W4 : la fenêtre Couches ouverte relit la configuration. Elle gardait ses
        // anciennes cases et les réécrivait à sa fermeture, défaisant le geste du menu.
        _maintainableLayersWindow?.RefreshFromConfig();
        OnMaintainableLayerSettingsChanged();
    }

    private void OnMaintainableLayerSettingsChanged()
    {
        PushMaintainableLayerSettings();
        ApplyStateChange();
    }

    /// <summary>Appelé depuis le thread de travail UIA — se limite à un PostMessage.</summary>
    private void OnSecureInputLateResult()
    {
        if (_hWnd != IntPtr.Zero)
            Shell.PostMessageW(_hWnd, WM_APP_SECURE_RECHECK, IntPtr.Zero, IntPtr.Zero);
    }

    private void RefreshVirtualKeyboard()
    {
        if (_mapper == null || _virtualKeyboard == null) return;
        // A20 : en saisie sécurisée, ni modificateur tenu ni touche morte en attente à
        // l'écran (couche et accent d'un mot de passe). Verr. Maj, visible sur le clavier
        // physique, reste affiché.
        bool masque = _mapper.KeyDisplaySuppressed;
        string? deadKey = masque ? null : _mapper.DisplayDeadKey;
        bool layerLocked = !masque && deadKey != null && _mapper.ActiveDeadKey == null &&
            _mapper.MaintainableLayerState.Mode == MaintainableLayerMode.Locked;
        var inactiveMode = VirtualKeyboard.InactiveModeFor(
            ShouldProcessHook,
            _suspendedForCompatibility,
            _appliedSuspendReason,
            IsPaused,
            _enabled);
        _virtualKeyboard.UpdateState(
            !masque && _mapper.ShiftDown,
            !masque && _mapper.AltGrDown,
            !masque && _mapper.CtrlDown,
            !masque && _mapper.AltDown,
            _mapper.CapsLockActive,
            deadKey,
            layerLocked,
            inactiveMode);
    }

    private void OnReportBug() => OpenDiagnosticPage(ProductIdentity.BugReportPath, "app");

    /// <summary>
    /// Ouvre la page de retour, version et OS compris (R16). Le paramètre <c>source</c>
    /// déjà présent dans l'URL de la sollicitation d'avis est conservé tel quel : le site
    /// le lit depuis la 1.2.0, et le renommer casserait sa mesure.
    /// </summary>
    private void OpenFeedback(string source, string path = ProductIdentity.FeedbackPath) =>
        OpenDiagnosticPage(path, source);

    private void OpenDiagnosticPage(string path, string source) =>
        OpenUrl(ProductIdentity.DiagnosticUrl(path, Program.Version, ProductIdentity.OsDescription(), source));

    /// <summary>Tout lien de la barre des tâches passe par la porte unique des liens sortants,
    /// avec le shell injectable que ses tests observent.</summary>
    private void OpenUrl(string url) => OutboundLinks.Open(url, Shell.ShellExecuteW);

    private void OnExit()
    {
        Cleanup();
        Win32.DestroyWindow(_hWnd);
    }

    private bool _cleaned;

    /// <summary>Nettoyage unique du hook, de l'icône tray et des handles GDI.</summary>
    private void Cleanup()
    {
        if (_cleaned) return;
        _cleaned = true;

        if (_hWnd != IntPtr.Zero)
        {
            // Audit v1.3.1 P2 : tuer toutes les minuteries (WM_ENDSESSION nettoie sans détruire _hWnd).
            foreach (var timer in new[]
            {
                TIMER_REHOOK, TIMER_REHOOK_2, TIMER_REHOOK_3, TIMER_HOOK_WATCHDOG, TIMER_HOOK_PROBE,
                TIMER_STATS_FLUSH, TIMER_FOREGROUND_WATCHDOG, TIMER_REMOTE_HOST_PROBE, TIMER_SINGLECLICK,
                TIMER_LAYOUT_CHECK, TIMER_PAUSE, TIMER_STARTUP_BALLOON, TIMER_SETTINGS_RESET_NOTICE,
                TIMER_REVIEW_QUIET, TIMER_TRAY_ADD_RETRY
            })
                Shell.KillTimer(_hWnd, (UIntPtr)timer);
            _reviewTimerArmed = false;
            Win32.WTSUnRegisterSessionNotification(_hWnd);
        }
        _mapper?.ClearPassedThroughKeys();
        SecureInputDetector.ResultChangedLate -= OnSecureInputLateResult;
        _foregroundMonitor?.Dispose(); _foregroundMonitor = null;
        _hook?.Dispose(); _hook = null;
        _virtualKeyboard?.Dispose(); _virtualKeyboard = null;
        _characterSearch?.Dispose(); _characterSearch = null;
        _onboarding?.Dispose(); _onboarding = null;
        _settings?.Dispose(); _settings = null;
        _maintainableLayersWindow?.Dispose(); _maintainableLayersWindow = null;
        _layerIndicator?.Dispose(); _layerIndicator = null;
        _about?.Dispose(); _about = null;
        _usageStats?.Dispose(); _usageStats = null;
        _toggleNotification?.Dispose(); _toggleNotification = null;
        _lessons?.Dispose(); _lessons = null;
        _layoutConflictWindow?.Dispose(); _layoutConflictWindow = null;
        // Dernières écritures, après les fenêtres : leur Dispose peut encore poser des
        // réglages (bornes des fenêtres). Le hook est déjà décroché (audit du 25/09, A-05).
        // Chacune dans son try : un échec ne doit couper ni l'autre ni le reste du nettoyage.
        // Les deux réessaient sur un verrou passager (CE-T4, CE-12 : un seul essai perdait les
        // compteurs de la session) ; pire cas 2 × 750 ms. OnQueryEndSession, lui, ne dort pas.
        try { UsageStats.FlushFinal(); } catch (Exception ex) { ConfigManager.Log("Cleanup UsageStats.FlushFinal", ex); }
        try { ConfigManager.FlushFinal(); } catch (Exception ex) { ConfigManager.Log("Cleanup ConfigManager.FlushFinal", ex); }
        // Les lignes d'error.log encore en file mourraient avec le processus (T5).
        ConfigManager.FlushLog();
        ToastActivation.Unregister();
        Shell.Shell_NotifyIconW(NIM_DELETE, ref _nid);
        if (_hIcon != IntPtr.Zero)
        {
            Win32.DestroyIcon(_hIcon);
            _hIcon = IntPtr.Zero;
        }
        if (_hBalloonIcon != IntPtr.Zero)
        {
            Win32.DestroyIcon(_hBalloonIcon);
            _hBalloonIcon = IntPtr.Zero;
        }
    }

    // ═══════════════════════════════════════════════════════════════
    // Icône et notifications
    // ═══════════════════════════════════════════════════════════════
    private static void PrepareTrayIconForAdd(ref Win32.NOTIFYICONDATAW data)
    {
        // Les appels NIM_MODIFY remplacent uFlags par le seul champ mis à jour.
        // Après un redémarrage d'Explorer, NIM_ADD doit donc réannoncer explicitement
        // le callback, l'icône et le tooltip pour reconstruire une entrée tray complète.
        data.uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP;
    }

    /// <summary>
    /// Ajoute l'icône de la zone de notification, et la réessaie si Explorer la refuse (C3.6).
    /// <paramref name="firstAttempt"/> (démarrage, TaskbarCreated) remet le compte d'essais à
    /// zéro : un nouvel Explorer mérite une nouvelle série. Un NIM_ADD refusé alors que l'entrée
    /// existe déjà (TaskbarCreated répété) est reconnu par un NIM_MODIFY accepté : rien à refaire.
    /// </summary>
    private void AddTrayIcon(bool firstAttempt)
    {
        if (_cleaned) return;
        if (firstAttempt)
        {
            _trayAddRetries = 0;
            Shell.KillTimer(_hWnd, (UIntPtr)TIMER_TRAY_ADD_RETRY);
        }

        PrepareTrayIconForAdd(ref _nid);
        if (Shell.Shell_NotifyIconW(NIM_ADD, ref _nid)) return;
        PrepareTrayIconForAdd(ref _nid);
        if (Shell.Shell_NotifyIconW(NIM_MODIFY, ref _nid)) return;

        if (_trayAddRetries >= TRAY_ADD_MAX_RETRIES)
        {
            ConfigManager.LogCompatEvent("TrayIconAddFailed",
                $"NIM_ADD refused {TRAY_ADD_MAX_RETRIES + 1} times, icon absent until the next TaskbarCreated");
            return;
        }
        _trayAddRetries++;
        Shell.SetTimer(_hWnd, (UIntPtr)TIMER_TRAY_ADD_RETRY, TRAY_ADD_RETRY_INTERVAL_MS, IntPtr.Zero);
    }

    /// <summary>
    /// Bulle et journal décrivant la suspension en cours. Partagée par l'entrée en
    /// suspension et par le changement de raison : les deux doivent dire la même chose,
    /// puisque l'utilisateur voit la même protection s'appliquer.
    /// </summary>
    private void AnnounceSuspension(CompatibilitySuspendReason reason, string procName, string procDisplay)
    {
        // Le journal suit chaque suspension ; la bulle seulement celles qui arrêtent quelque chose.
        string? body = SuspensionBalloonBody(reason, _wasEnabledBeforeAutoDisable,
            _foregroundMonitor?.IsTrackingAvailable ?? true);
        switch (reason)
        {
            case CompatibilitySuspendReason.UnknownForeground:
                if (body != null) ShowSecurityBalloon(L.Tray_PrecautionTitle, body);
                ConfigManager.LogCompatCriticalEvent("UnknownForegroundSuspended", "action=disable");
                break;
            case CompatibilitySuspendReason.RemoteAccess:
                if (body != null) ShowSecurityBalloon(L.Tray_SuspendedDuringTitle(procDisplay), body);
                ConfigManager.LogCompatCriticalEvent("RemoteAccessDetected",
                    $"process={ConfigManager.AnonymizeProcessName(procName)}, action=disable");
                break;
            case CompatibilitySuspendReason.UserOverride:
                if (body != null)
                {
                    bool shown = ShowBalloon(L.Tray_SuspendedInTitle(procDisplay), body);
                    if (shown)
                    {
                        _pendingBalloon = PendingBalloonKind.Suspension;
                        _suspensionBalloonProcess = procName;
                    }
                }
                ConfigManager.LogCompatEvent("UserOverrideApplied",
                    $"process={ConfigManager.AnonymizeProcessName(procName)}, action=disable");
                break;
            case CompatibilitySuspendReason.ElevatedForeground:
                if (body != null) ShowBalloon(L.Tray_SuspendedInTitle(procDisplay), body);
                ConfigManager.LogCompatEvent("ElevatedForegroundSuspended",
                    $"process={ConfigManager.AnonymizeProcessName(procName)}, action=disable");
                break;
            case CompatibilitySuspendReason.NonFrenchLayout:
                if (body != null) ShowBalloon(L.Tray_SuspendedInTitle(procDisplay), body);
                ConfigManager.LogCompatEvent("NonFrenchLayoutSuspended",
                    $"process={ConfigManager.AnonymizeProcessName(procName)}, action=disable");
                break;
            default:
                if (body != null) ShowSecurityBalloon(L.Tray_SuspendedInTitle(procDisplay), body);
                ConfigManager.LogCompatCriticalEvent("AntiCheatDetected",
                    $"process={ConfigManager.AnonymizeProcessName(procName)}, action=disable");
                break;
        }
    }

    /// <summary>
    /// Corps de la bulle de suspension, ou null s'il n'y a rien à annoncer. Fonction pure,
    /// éprouvée par TrayClarityTests.
    ///
    /// Pas de bulle quand l'application était déjà désactivée ou en pause : la suspension
    /// n'arrête rien, et « tout redevient comme avant » n'apprend rien. Le journal, lui,
    /// garde la trace. Sans suivi des fenêtres, chaque fenêtre est « non reconnue » :
    /// « changez de fenêtre » serait faux, seul un redémarrage réessaie.
    /// </summary>
    internal static string? SuspensionBalloonBody(CompatibilitySuspendReason reason, bool wasActive,
        bool trackingAvailable)
    {
        if (!wasActive) return null;
        if (!trackingAvailable) return L.TrayClarity_TrackingUnavailableBody;
        return reason switch
        {
            CompatibilitySuspendReason.UnknownForeground => L.TrayClarity_UnknownSuspendedBody,
            CompatibilitySuspendReason.RemoteAccess => L.TrayClarity_RemoteSuspendedBody,
            CompatibilitySuspendReason.UserOverride => L.TrayClarity_UserOverrideSuspendedBody,
            CompatibilitySuspendReason.ElevatedForeground => L.TrayClarity_ElevatedSuspendedBody,
            CompatibilitySuspendReason.NonFrenchLayout => L.TrayClarity_NonFrenchLayoutSuspendedBody,
            _ => L.TrayClarity_AntiCheatSuspendedBody
        };
    }

    /// <summary>
    /// Le hook doit-il continuer a detecter les raccourcis alors qu'il laisse tout passer ?
    /// Fonction pure : c'est la propriete de securite de l'ecart 8, et le seul point ou
    /// elle se decide.
    ///
    /// Vrai dans deux cas seulement — une pause volontaire (pour permettre la reprise au
    /// clavier) et une suspension que l'utilisateur a lui-meme configuree. Toute suspension
    /// de securite (anti-triche, acces distant, premier plan inconnu) exige l'inertie
    /// totale : y detecter un raccourci, c'est lire les frappes dans un jeu qui bannit
    /// pour cela. Une pause qui tombe pendant une suspension de securite ne la leve pas.
    /// </summary>
    private static bool ShouldDetectShortcutsWhileBlocked(
        bool isPaused,
        bool suspendedForCompatibility,
        CompatibilitySuspendReason reason)
    {
        if (suspendedForCompatibility)
            return reason is CompatibilitySuspendReason.UserOverride
                or CompatibilitySuspendReason.ElevatedForeground
                or CompatibilitySuspendReason.NonFrenchLayout;
        return isPaused;
    }

    private static bool IsSecuritySuspension(CompatibilitySuspendReason reason) =>
        reason is CompatibilitySuspendReason.AntiCheat
            or CompatibilitySuspendReason.RemoteAccess
            or CompatibilitySuspendReason.UnknownForeground;

    /// <summary>Transition de suspension a appliquer au hook.</summary>
    private enum SuspensionTransition
    {
        /// <summary>Rien a faire : l'etat du hook correspond deja au premier plan.</summary>
        None,
        /// <summary>Entree en suspension depuis un premier plan ordinaire.</summary>
        Enter,
        /// <summary>Toujours suspendu, mais pour une autre raison qu'a la configuration precedente.</summary>
        ReasonChanged,
        /// <summary>Sortie de suspension.</summary>
        Leave
    }

    /// <summary>
    /// Classe la transition a appliquer. Fonction pure, sans etat : c'est le seul endroit
    /// ou la decision se prend, et le seul qui soit testable sans instancier TrayApplication.
    ///
    /// Le troisieme cas est celui que la version a deux branches ratait. AntiCheat,
    /// RemoteAccess, UnknownForeground et UserOverride rendent tous DisabledAntiCheat :
    /// entre deux applications suspendues, ni « mode == DisabledAntiCheat &amp;&amp; !suspendu »
    /// ni « mode != DisabledAntiCheat &amp;&amp; suspendu » n'est vrai, donc ApplyHookState()
    /// n'etait jamais rappele et ShortcutsWhilePassThrough gardait la valeur calculee pour
    /// l'application precedente — dans les deux sens : shortcuts encore detectes dans un jeu
    /// anti-triche apres un override utilisateur, et Ctrl+Maj+W fuyant vers l'application
    /// apres un jeu anti-triche.
    /// </summary>
    private static SuspensionTransition ClassifySuspensionTransition(
        CompatibilityMode mode,
        bool suspendedForCompatibility,
        CompatibilitySuspendReason appliedReason,
        CompatibilitySuspendReason currentReason)
    {
        bool suspendNow = mode == CompatibilityMode.DisabledAntiCheat;
        if (suspendNow && !suspendedForCompatibility) return SuspensionTransition.Enter;
        if (!suspendNow && suspendedForCompatibility) return SuspensionTransition.Leave;
        if (suspendNow && currentReason != appliedReason) return SuspensionTransition.ReasonChanged;
        return SuspensionTransition.None;
    }

    /// <summary>
    /// La suspension de compatibilité se montre-t-elle (icône, infobulle, bulle, journal) ?
    /// Pas avant l'accord d'activation (audit 24/09) : l'application est alors inerte
    /// partout, et annoncer « suspendu dans tel jeu » à qui n'a encore rien activé
    /// contredisait l'accueil. Le suivi, lui, continue : c'est lui qu'ActivateWithConsent
    /// applique au hook. Fonction pure pour être éprouvée sans fenêtre.
    /// </summary>
    internal static bool ShouldShowCompatibilitySuspension(bool suspendedForCompatibility, bool activationConsent)
        => suspendedForCompatibility && activationConsent;

    private void UpdateIcon()
    {
        var oldIcon = _hIcon;

        // Déterminer le style de l'icône selon l'état
        bool active = ShouldProcessHook;
        bool capsLock = _mapper?.CapsLockActive == true && active;
        _hIcon = TrayIcon.Create(active, capsLock,
            ShouldShowCompatibilitySuspension(_suspendedForCompatibility, _activationConsent));

        _nid.hIcon = _hIcon;
        _nid.uFlags = NIF_ICON;
        Shell.Shell_NotifyIconW(NIM_MODIFY, ref _nid);

        if (oldIcon != IntPtr.Zero) Win32.DestroyIcon(oldIcon);
    }

    /// <summary>
    /// Audit du 25/09 (A-08) : dernier texte d'infobulle accepté par Explorer. Le texte ne
    /// dépend ni de Maj, ni de Ctrl, ni d'Alt, mais chaque appui renvoyait un NIM_MODIFY,
    /// appel inter-processus. Il n'est renvoyé que s'il a changé ; un envoi refusé n'est
    /// pas retenu, et le suivant réessaie comme avant. Après un redémarrage d'Explorer,
    /// NIM_ADD réannonce szTip, qui vaut toujours le dernier texte retenu.
    /// </summary>
    internal sealed class TooltipPublisher
    {
        private string? _shown;

        /// <summary>Envoie <paramref name="tip"/> sauf si Explorer l'affiche déjà ; vrai
        /// si un envoi a eu lieu.</summary>
        internal bool Publish(string tip, Func<string, bool> send)
        {
            if (string.Equals(tip, _shown, StringComparison.Ordinal)) return false;
            _shown = send(tip) ? tip : null;
            return true;
        }
    }

    private readonly TooltipPublisher _tooltip = new();

    private bool SendTooltip(string tip)
    {
        _nid.szTip = tip;
        _nid.uFlags = NIF_TIP;
        return Shell.Shell_NotifyIconW(NIM_MODIFY, ref _nid);
    }

    /// <summary>
    /// Le pourquoi d'une suspension en quelques mots, pour l'infobulle et la ligne d'état
    /// du menu (lot clarté du 2026-10-07). « Suspendu pour compatibilité » ne disait ni
    /// la cause ni s'il fallait agir. Fonction pure, éprouvée par TrayClarityTests.
    /// </summary>
    internal static string SuspensionReasonText(CompatibilitySuspendReason reason) => reason switch
    {
        CompatibilitySuspendReason.RemoteAccess => L.TrayClarity_ReasonRemote,
        CompatibilitySuspendReason.UserOverride => L.TrayClarity_ReasonUserOverride,
        CompatibilitySuspendReason.UnknownForeground => L.TrayClarity_ReasonUnknown,
        CompatibilitySuspendReason.ElevatedForeground => L.TrayClarity_ReasonElevated,
        CompatibilitySuspendReason.NonFrenchLayout => L.TrayClarity_ReasonNonFrenchLayout,
        // AntiCheat, et None par prudence : une suspension sans motif connu est traitée
        // comme la plus stricte, à l'image d'AnnounceSuspension.
        _ => L.TrayClarity_ReasonAntiCheat
    };

    private void UpdateTooltip()
    {
        var parts = new List<string> { ProductIdentity.DisplayName + " v" + Program.Version };
        if (ShouldShowCompatibilitySuspension(_suspendedForCompatibility, _activationConsent))
            parts.Add(SuspensionReasonText(_appliedSuspendReason));
        else if (IsPaused)
            parts.Add(L.TrayClarity_TooltipPausedByYou(FormatPauseRemaining()));
        else if (!_enabled)
            parts.Add(L.TrayClarity_TooltipDisabled);
        else
        {
            parts.Add(L.Tray_TooltipActive);
            if (_mapper?.CapsLockActive == true)
                parts.Add(L.Tray_TooltipCapsLock);
            // A20 : pas d'accent en attente dans l'infobulle pendant un mot de passe.
            if (_mapper?.ActiveDeadKey != null && !_mapper.KeyDisplaySuppressed)
                parts.Add(L.Tray_TooltipDeadKey(GetDeadKeySymbol(_mapper.ActiveDeadKey)));
            var layerState = _mapper?.MaintainableLayerState ?? MaintainableLayerState.Inactive;
            if (layerState.Mode is MaintainableLayerMode.Locked)
                parts.Add(L.Layers_TooltipLayer(GetMaintainableLayerLabel(layerState.LayerId)));
        }
        _tooltip.Publish(string.Join(" — ", parts), SendTooltip);
    }

    /// <summary>Retourne le symbole d'affichage d'une touche morte (partagé avec LearningModule).</summary>
    internal static string GetDeadKeySymbol(string deadKeyName)
    {
        return DisplayGlyph.ForStandaloneMark(deadKeyName switch
        {
            "dk_circumflex"       => "^",
            "dk_diaeresis"        => "¨",
            "dk_acute"            => "´",
            "dk_grave"            => "`",
            "dk_tilde"            => "~",
            "dk_dot_above"        => "˙",
            "dk_dot_below"        => ".",
            "dk_double_acute"     => "˝",
            "dk_double_grave"     => "̏",
            "dk_horn"             => "̛",
            "dk_hook"             => "̉",
            "dk_caron"            => "ˇ",
            "dk_ogonek"           => "˛",
            "dk_breve"            => "˘",
            "dk_inverted_breve"   => "̑",
            "dk_stroke"           => "/",
            "dk_horizontal_stroke"=> "−",
            "dk_macron"           => "¯",
            "dk_extended_latin"   => "ə",
            "dk_cedilla"          => "¸",
            "dk_comma"            => ",",
            "dk_phonetic"         => "ʁ",
            "dk_ring_above"       => "˚",
            "dk_greek"            => "µ",   // U+00B5 MICRO SIGN (cohérent layout AZ Global)
            "dk_cyrillic"         => "я",   // minuscule (cohérent web)
            "dk_cyrillic_ext"     => "ө",   // minuscule (cohérent web, tester/deadkeys.js)
            "dk_misc_symbols"     => "→",
            "dk_scientific"       => "±",
            "dk_currencies"       => "¤",
            "dk_punctuation"      => "§",
            _ => "◌"  // DOTTED CIRCLE — fallback identique au web
        });
    }

    /// <summary>
    /// Reste-t-il une sollicitation d'avis à faire sur cette installation ? Ne lit que des
    /// réglages persistés, jamais l'usage : sert à décider si le timer de quiétude a une
    /// raison de tourner, pas si la sollicitation doit partir
    /// (<see cref="ReviewPromptGate.StillPossible"/>).
    /// </summary>
    private static bool ReviewPromptStillPossible()
    {
        try
        {
            return ReviewPromptGate.StillPossible(PolicyManager.ExternalLinksEnabledNow,
                ConfigManager.NotificationsEnabled, ReviewState.Load());
        }
        catch (Exception ex)
        {
            ConfigManager.Log("ReviewPromptStillPossible", ex);
            return false;
        }
    }

    /// <summary>Pose ou retire la minuterie de quiétude. Couture des tests : SetTimer/KillTimer
    /// sur une fenêtre réelle ne s'observent pas. Rend vrai si la minuterie tourne après l'appel
    /// (CE-T3, CE-10 : un SetTimer refusé n'est plus déclaré posé).</summary>
    internal static Func<IntPtr, bool, bool> ReviewTimerSwitch = static (hWnd, on) =>
    {
        if (on) return Win32.SetTimer(hWnd, (UIntPtr)TIMER_REVIEW_QUIET, REVIEW_QUIET_POLL_MS, IntPtr.Zero) != UIntPtr.Zero;
        Win32.KillTimer(hWnd, (UIntPtr)TIMER_REVIEW_QUIET);
        return false;
    };

    private bool _reviewTimerArmed;

    /// <summary>La minuterie de quiétude est-elle posée ?</summary>
    internal bool ReviewTimerArmed => _reviewTimerArmed;

    /// <summary>
    /// Met la minuterie de quiétude d'accord avec <see cref="ReviewPromptStillPossible"/> :
    /// posée quand une sollicitation redevient possible (notifications rallumées dans les
    /// Paramètres), retirée quand plus aucune ne l'est. Idempotente ; appelée au démarrage,
    /// par le tick et par le changement du réglage des notifications.
    /// </summary>
    internal void EnsureReviewTimer()
    {
        bool possible = ReviewPromptStillPossible();
        if (possible == _reviewTimerArmed) return;
        // CE-T3 (CE-10) : posée seulement si SetTimer l'a acceptée. Un refus laisse le drapeau
        // faux, et le tick de TIMER_STATS_FLUSH (5 min) retente : la demande d'avis n'est plus
        // perdue pour la session.
        _reviewTimerArmed = ReviewTimerSwitch(_hWnd, possible);
    }

    /// <summary>
    /// Le franchissement du seuil enrichi doit-il être consommé après une tentative de
    /// sollicitation ? Décision pure, sans état ni I/O, pour rester éprouvable.
    ///
    /// Oui dans deux cas seulement : la sollicitation est partie — elle ne se rejoue pas —
    /// ou plus aucune sollicitation n'est possible, auquel cas le signal ne sert plus à
    /// rien. Tout autre refus est provisoire : un plancher encore atteignable dans cette
    /// session de processus (minutes actives, caractères enrichis, fenêtre après erreur,
    /// jours actifs). Le signal reste alors armé et le prochain silence retentera.
    ///
    /// Avant le 2026-09-22, le drapeau était consommé avant même la tentative : franchir
    /// le seuil à 9 minutes actives brûlait la sollicitation pour toute la session de
    /// processus, le plancher des 10 minutes n'étant jamais rattrapé avant un
    /// redémarrage (R8 de la revue du 2026-09-21).
    /// </summary>
    internal static bool ShouldConsumeEnrichedSignal(bool promptShown, bool stillPossible)
        => promptShown || !stillPossible;

    /// <summary>
    /// Sollicitation d'avis déclenchée par la frappe (v1.3.0, décision du 2026-09-21).
    ///
    /// Part quand l'utilisateur vient de franchir le seuil de caractères enrichis — ceux
    /// que l'AZERTY traditionnel de Windows ne donne pas — et qu'il a cessé de taper
    /// depuis <see cref="REVIEW_QUIET_SILENCE_MS"/> millisecondes. C'est le seul moment où
    /// la valeur du produit vient d'être ressentie et où l'interruption ne coupe rien.
    ///
    /// Le drapeau marque une TRANSITION observée dans cette session de processus, jamais
    /// un état. Quelqu'un qui démarre déjà au-dessus du seuil ne le lève pas : depuis
    /// l'audit 24/09, <see cref="ArmReviewSignalIfAlreadyAboveThreshold"/> l'arme au
    /// chargement tant que l'essai 1 reste dû, et il faut alors une frappe remappée de
    /// cette session avant le silence (<see cref="ReviewPromptGate.ShouldTryAfterQuietTyping"/>).
    /// Il n'est désarmé que si la sollicitation est partie, ou si plus aucune n'est
    /// possible : voir <see cref="ShouldConsumeEnrichedSignal"/>.
    /// </summary>
    private void MaybeShowReviewAfterQuietTyping()
    {
        try
        {
            // Plus rien à solliciter : le timer n'a plus de raison de tourner.
            if (!ReviewPromptStillPossible())
            {
                EnsureReviewTimer();
                return;
            }

            // Signal armé, frappe dans cette session puis silence, accueil du démarrage
            // refermé. Encore en train de taper : on repasse dans cinq secondes. Accueil
            // ouvert : l'avis est différé, pas annulé — même règle qu'au démarrage.
            if (!ReviewPromptGate.ShouldTryAfterQuietTyping(UsageStats.EnrichedThresholdCrossed,
                    UsageStats.MillisecondsSinceLastRemap, REVIEW_QUIET_SILENCE_MS,
                    _reviewPromptDeferred || _sessionLocked || _suspendedForCompatibility ||
                    _onboarding is { IsVisible: true } || !IsUserAvailableForNotifications()))
                return;

            bool shown = MaybeShowReviewPrompt(ReviewPromptTrigger.QuietTyping);
            if (ShouldConsumeEnrichedSignal(shown, ReviewPromptStillPossible()))
                UsageStats.ClearEnrichedThresholdSignal();
        }
        catch (Exception ex)
        {
            ConfigManager.Log("MaybeShowReviewAfterQuietTyping", ex);
        }
    }

    /// <summary>
    /// Arme le signal de frappe au chargement quand le total dépasse déjà le seuil et que
    /// l'essai 1 reste dû (audit 24/09, <see cref="ReviewPromptGate.ShouldArmSignalAtLoad"/>).
    /// </summary>
    private static void ArmReviewSignalIfAlreadyAboveThreshold()
    {
        try
        {
            if (ReviewPromptGate.ShouldArmSignalAtLoad(ReviewState.Load().Attempts,
                    ReviewPromptStillPossible(), UsageStats.TotalSpecialCharsCount,
                    UsageStats.EnrichedCharsReviewThreshold))
                UsageStats.ArmEnrichedThresholdSignal();
        }
        catch (Exception ex)
        {
            ConfigManager.Log("ArmReviewSignalIfAlreadyAboveThreshold", ex);
        }
    }

    /// <summary>
    /// Sollicitation d'avis par notification : photographie des signaux, décision pure
    /// (<see cref="ReviewPromptGate.ShouldShowNotification"/>, qui porte les règles des deux
    /// essais), puis affichage. Deux chemins y mènent : le démarrage, relayé par la fermeture
    /// de l'accueil, et <see cref="MaybeShowReviewAfterQuietTyping"/>.
    ///
    /// Sur le canal Store la cible est toujours la fiche Store — le tirage 50/50 de la v1.1
    /// envoyait une sollicitation sur deux vers un canal privé, alors que la note publique
    /// est le seul levier qui manque. Ailleurs, toujours la page feedback, faute de fiche à
    /// noter : le paquet AMCF est packagé, mais sans fiche (F6, <see cref="StoreReview.RatesOnStore"/>).
    ///
    /// Marquée comme faite dès l'affichage : une notification manquée consomme l'essai,
    /// mais il en reste un second, ce que la v1.1 n'offrait pas.
    /// Retourne true si la notification a été affichée.
    /// </summary>
    private bool MaybeShowReviewPrompt(ReviewPromptTrigger trigger)
    {
        try
        {
            // Audit temps et horloge du 17/11, TH-02 : heure remise depuis le démarrage, les dates
            // d'avis écrites horloge en avance valent aujourd'hui et se réécrivent.
            var today = DateOnly.FromDateTime(DateTime.Now);
            ConfigManager.RepairFutureReviewDates(today);
            if (_versionFirstRun is { } firstRun && firstRun.Date > today)
                _versionFirstRun = firstRun with { Date = today };
            var signals = ReviewPromptGate.Snapshot(_versionFirstRun);
            if (!ReviewPromptGate.ShouldShowNotification(trigger, signals, out int attempt))
                return false;

            // La date persistée ici est aussi ce qui fait primer l'avis sur le rappel
            // Défi du jour : TrainingReminders la relit dans ses signaux.
            ConfigManager.RecordReviewPromptShown(signals.Today);
            bool toStore = StoreReview.RatesOnStore(AppChannel.Current);
            string title = L.Tray_ReviewPromptTitle(attempt);
            string body = toStore ? L.Tray_ReviewPromptBodyStore(attempt) : L.Tray_ReviewPromptBodyFeedback(attempt);

            // v1.2.0 : en packagé avec activateur COM enregistré, passer par un vrai toast
            // (clic livré au processus vivant, plus aucune seconde instance). Repli balloon
            // si l'enregistrement ou l'affichage échoue.
            if (ConfigManager.IsPackaged && _toastActivatorRegistered &&
                ToastActivation.TryShowToast(title, body, L.Tray_ToastBtnRate,
                    toStore ? "action=review&target=store" : "action=review&target=feedback"))
                return true;

            bool shown = ShowBalloon(title, body);
            if (shown)
            {
                _pendingBalloon = PendingBalloonKind.Review;
                _reviewTargetIsStore = toStore;
            }
            return shown;
        }
        catch (Exception ex)
        {
            ConfigManager.Log("MaybeShowReviewPrompt", ex);
            return false;
        }
    }

    /// <summary>
    /// Cible du clic sur la sollicitation d'avis. Le volet d'avis Store n'est ouvert
    /// que pour une install packagée (les autres ne peuvent en général pas noter) ;
    /// le paramètre source=app-notification permet d'attribuer les retours côté site.
    /// </summary>
    private void OpenReviewTarget(bool toStore)
    {
        // L'utilisateur a répondu à la sollicitation : plus aucune relance, quoi qu'il
        // fasse ensuite sur le Store — nous n'avons aucun moyen de le savoir, et lui
        // redemander après qu'il a joué le jeu serait le pire des cas.
        try { ConfigManager.SetReviewPromptClicked(); } catch (Exception ex) { ConfigManager.Log("SetReviewPromptClicked", ex); }

        if (toStore && ConfigManager.IsPackaged)
            OpenStoreReview();
        else
            OpenFeedback("app-notification", ProductIdentity.ReviewPromptPath);
    }

    /// <summary>
    /// Ouvre la notation. La boîte intégrée du Store est tentée d'abord : elle recueille
    /// la note sans quitter AZERTY Global, là où <see cref="StoreReviewUrl"/> impose une
    /// bascule vers l'application Store et l'attente de son chargement. Repli sur le lien
    /// profond dès que l'API n'est pas disponible — installation hors Store, Store absent
    /// du système, ou refus de l'API.
    /// </summary>
    private void OpenStoreReview() => OpenStoreReview(ReviewOwnerWindow());

    private void OpenStoreReview(IntPtr owner)
    {
        // La boîte du Store ouvre le Store : coupée avec les liens sortants (1.3.0).
        if (!PolicyManager.OutboundLinksEnabledNow) return;
        if (StoreReview.TryShow(owner, StoreReviewUrl)) return;
        OpenUrl(StoreReviewUrl);
    }

    /// <summary>
    /// « Noter sur le Microsoft Store » depuis le menu de la zone de notification. Aller
    /// chercher l'entrée soi-même est le signal d'intention le plus net dont dispose
    /// l'application : plus aucune sollicitation ensuite, et relancer quelqu'un qui vient
    /// de jouer le jeu serait le pire des cas (arbitrage du 2026-08-17). Le compteur
    /// d'essais n'est pas touché : cette ouverture n'est pas un essai que l'application
    /// s'est accordé, c'est une action de l'utilisateur.
    /// </summary>
    private void OnRateStoreFromMenu()
    {
        try { ConfigManager.SetReviewPromptClicked(); }
        catch (Exception ex) { ConfigManager.Log("OnRateStoreFromMenu", ex); }
        OpenStoreReview();
    }

    /// <summary>
    /// Fenêtre propriétaire de la boîte de notation. L'API exige un HWND du processus ;
    /// une fenêtre visible est préférée quand l'utilisateur en a une sous les yeux, sinon
    /// la fenêtre de la zone de notification, masquée mais bien réelle.
    /// </summary>
    private IntPtr ReviewOwnerWindow()
    {
        if (_lessons?.IsVisible == true && _lessons.Handle != IntPtr.Zero)
            return _lessons.Handle;
        return _hWnd;
    }

    /// <summary>
    /// C1 (1.3.0) : « Noter l'application » dans Mes statistiques. Remplace la demande d'avis
    /// qui partait toute seule après « Copier » ou le partage d'un Défi : la boîte de notation
    /// du Store s'ouvre seulement sur ce clic, comme pour l'entrée du menu (même geste explicite :
    /// plus aucune sollicitation ensuite). Le bouton n'existe que sur le canal Store, liens
    /// externes permis (<c>UsageStatsWindow.RateButtonVisible</c>).
    /// </summary>
    private void OnRateStoreFromStats(IntPtr owner)
    {
        try { ConfigManager.SetReviewPromptClicked(); }
        catch (Exception ex) { ConfigManager.Log("OnRateStoreFromStats", ex); }
        OpenStoreReview(owner != IntPtr.Zero ? owner : ReviewOwnerWindow());
    }

    /// <summary>Libellé localisé d'une couche maintenable (indicateur, infobulle).</summary>
    internal static string GetMaintainableLayerLabel(string? layerId) => layerId switch
    {
        "dk_greek" => L.Layers_LabelGreek,
        "dk_cyrillic" => L.Layers_LabelCyrillic,
        "dk_scientific" => L.Layers_LabelScientific,
        _ => ""
    };

    private bool ShowBalloon(string title, string text)
    {
        if (!ConfigManager.NotificationsEnabled) return false;
        _pendingBalloon = PendingBalloonKind.None; // toute nouvelle balloon remplace la précédente
        _suspensionBalloonProcess = null;
        RefreshBalloonIcon();
        _nid.uFlags = NIF_INFO;
        _nid.szInfoTitle = title;
        _nid.szInfo = text;
        _nid.hBalloonIcon = _hBalloonIcon;
        _nid.dwInfoFlags = NIIF_USER | NIIF_LARGE_ICON;
        Shell.Shell_NotifyIconW(NIM_MODIFY, ref _nid);
        return true;
    }

    /// <summary>
    /// (Re)crée l'icône balloon à la taille SM_CXICON du moment. NIIF_LARGE_ICON fait
    /// rejeter Shell_NotifyIconW en silence quand l'icône n'a pas exactement cette
    /// taille, qui suit l'échelle d'affichage — 40 px à 125 % (F6, smoke v1.2.0).
    /// Recréation à chaque bulle : l'échelle peut changer en cours de session.
    /// </summary>
    private void RefreshBalloonIcon()
    {
        int size = Win32.GetSystemMetrics(SM_CXICON);
        var fresh = CreateLogoIcon(size);
        if (fresh == IntPtr.Zero)
            fresh = CreateTextIcon("AG", true, size: size);
        if (_hBalloonIcon != IntPtr.Zero)
            Win32.DestroyIcon(_hBalloonIcon);
        _hBalloonIcon = fresh;
    }

    /// <summary>Logo du produit (favicon embarqué) en HICON à la taille demandée, fond
    /// transparent — même recette GDI+ que l'icône de fenêtre d'AboutWindow. Zéro si un
    /// maillon échoue : l'appelant retombe sur l'icône texte.</summary>
    private static IntPtr CreateLogoIcon(int size)
    {
        if (!GdiPlus.EnsureStarted())
            return IntPtr.Zero;
        IntPtr logo = IntPtr.Zero;
        try
        {
            logo = GdiImageLoader.LoadFromEmbeddedResource(typeof(TrayApplication), ProductIdentity.LogoResourceName);
            return GdiHelpers.CreateLogoIcon(logo, size);
        }
        finally
        {
            if (logo != IntPtr.Zero) Win32.GdipDisposeImage(logo);
        }
    }

    /// <summary>
    /// Bulle de notification de sécurité. Bypass <see cref="ConfigManager.NotificationsEnabled"/>
    /// car cette information ne doit pas être manquée par l'utilisateur (anti-cheat,
    /// override invalide cleanup, etc.).
    /// </summary>
    private void ShowSecurityBalloon(string title, string text)
    {
        _pendingBalloon = PendingBalloonKind.None; // toute nouvelle balloon remplace la précédente
        _suspensionBalloonProcess = null;
        _nid.uFlags = NIF_INFO;
        _nid.szInfoTitle = title;
        _nid.szInfo = text;
        _nid.dwInfoFlags = NIIF_WARNING;
        Shell.Shell_NotifyIconW(NIM_MODIFY, ref _nid);
    }

    /// <summary>
    /// Handler du changement de mode foreground. Désactive auto si entrée dans un process
    /// anti-cheat (avec bulle explicative), réactive auto à la sortie (avec bulle de retour).
    /// Ne touche PAS <see cref="_enabled"/> qui reflète la volonté manuelle utilisateur :
    /// on n'agit que sur <see cref="KeyboardHook.Enabled"/>.
    /// </summary>
    private void OnForegroundChanged()
    {
        if (_foregroundMonitor == null || _hook == null || _mapper == null) return;
        _mapper.RefreshForegroundContext();
        var mode = _foregroundMonitor.CurrentMode;
        var procName = _foregroundMonitor.CurrentProcessName ?? "";
        var procDisplay = FormatProcessName(procName);
        var reason = _foregroundMonitor.CurrentSuspendReason;

        switch (ClassifySuspensionTransition(mode, _suspendedForCompatibility, _appliedSuspendReason, reason))
        {
            case SuspensionTransition.Enter:
            {
                // Entrée dans une application qui impose une suspension de compatibilité.
                if (_enabled && ShouldProcessHook)
                {
                    _wasEnabledBeforeAutoDisable = true;
                    // La cible est déjà active : aucun relâchement ici, ils attendent la reprise sûre.
                }
                _suspendedForCompatibility = true;
                _appliedSuspendReason = reason;
                ApplyHookState();
                UpdateIcon();
                UpdateTooltip();
                break;
            }

            case SuspensionTransition.ReasonChanged:
            {
                // Toujours suspendu, mais plus pour la même raison : le hook est encore
                // configuré pour l'application précédente. Sans ce cas, un override
                // utilisateur suivi d'un jeu anti-triche laissait ShortcutsWhilePassThrough
                // à true dans le jeu, et l'ordre inverse le laissait à false, où Ctrl+Maj+W
                // atteignait l'application au lieu d'ouvrir la recherche de caractères.
                _appliedSuspendReason = reason;
                ApplyHookState();
                UpdateIcon();
                UpdateTooltip();
                break;
            }

            case SuspensionTransition.Leave:
            {
                // Sortie de l'application suspendue : réactivation si on était actif avant.
                _suspendedForCompatibility = false;
                _appliedSuspendReason = CompatibilitySuspendReason.None;
                if (_wasEnabledBeforeAutoDisable && _enabled)
                {
                    ApplyHookState(syncWhenActive: true);
                    _announcementState.ResumeOwed = true;
                }
                else
                {
                    // syncWhenActive aussi ici : si _enabled est true (ex. pause expirée
                    // pendant la partie), le hook redevient actif et l'état CapsLock/modifs/DK
                    // doit être resynchronisé (correctif audit 2026-07 m1). No-op si inactif.
                    ApplyHookState(syncWhenActive: true);
                }
                _wasEnabledBeforeAutoDisable = false;
                UpdateIcon();
                UpdateTooltip();
                break;
            }
        }

        AnnounceCompatibilityStateIfChanged(procName, procDisplay);

        // L'indicateur de couche dépend du process foreground, de l'état sécurisé
        // et de ShouldProcessHook (modifié ci-dessus) : rafraîchir en dernier.
        ApplyStateChange();
    }

    /// <summary>Délai minimal entre deux bulles de suspension pour la même application (5 min,
    /// décision d'Antoine du 2026-12-09 : évite le spam lors des allers-retours Parsec/RDP/jeux).</summary>
    internal const long SuspensionAnnouncementCooldownMs = 5 * 60 * 1000L;

    /// <summary>Ce que l'utilisateur a déjà appris, et quand chaque application a été annoncée.</summary>
    internal struct CompatibilityAnnouncementState
    {
        public CompatibilitySuspendReason AnnouncedReason;
        public ForegroundProcessIdentity AnnouncedApplication;

        /// <summary>Conservé pour compatibilité des tests : la bulle « À nouveau actif » n'est
        /// plus émise (décision d'Antoine du 2026-12-09).</summary>
        public bool ResumeOwed;

        /// <summary>Horodatage (ms monotoniques) de la dernière bulle par couple (motif, application).</summary>
        internal Dictionary<(CompatibilitySuspendReason Reason, ForegroundProcessIdentity Application), long>? LastAnnouncedAtMs;
    }

    internal enum CompatibilityAnnouncement { None, Suspension, Resumed }

    private CompatibilityAnnouncementState _announcementState;

    /// <summary>
    /// Décide si l'état de compatibilité doit être annoncé à l'utilisateur (R15 de la revue
    /// du 2026-09-21, complété le 2026-12-09 pour l'anti-spam Parsec / multi-écran).
    ///
    /// Règles :
    /// 1. Tant que le premier plan est une surface éphémère du shell, rien ne s'annonce.
    /// 2. Rester sur le même motif et la même application n'annonce rien de neuf.
    /// 3. La bulle « À nouveau actif » en sortie de suspension est supprimée : l'icône de la
    ///    zone de notification suffit, ce qui évite un déluge de bulles à chaque clic hors
    ///    d'une fenêtre Parsec/RDP/VM/jeu.
    /// 4. Une suspension sur le même couple (motif, application) n'est pas ré-annoncée avant
    ///    <see cref="SuspensionAnnouncementCooldownMs"/> (5 minutes).
    ///
    /// ⛔ Seules les bulles passent par ici. Le hook, l'icône, l'infobulle et les raccourcis
    /// suivent le premier plan réel sans délai, y compris sur le shell.
    /// </summary>
    internal static CompatibilityAnnouncement NextAnnouncement(
        ref CompatibilityAnnouncementState state,
        bool transientShellForeground,
        CompatibilitySuspendReason current,
        ForegroundProcessIdentity currentApplication,
        long nowMs = 0,
        bool willEmitBalloon = true)
    {
        if (transientShellForeground) return CompatibilityAnnouncement.None;

        if (current == state.AnnouncedReason && currentApplication == state.AnnouncedApplication)
            return CompatibilityAnnouncement.None;

        state.AnnouncedReason = current;
        state.AnnouncedApplication = currentApplication;
        state.ResumeOwed = false;

        if (current == CompatibilitySuspendReason.None)
            return CompatibilityAnnouncement.None;

        // Audit v1.3.1 P2 : une suspension silencieuse (app désactivée, en pause ou notifications
        // coupées) journalise quand même la transition mais ne consomme pas le cooldown de 5 min.
        if (!willEmitBalloon)
            return CompatibilityAnnouncement.Suspension;

        var key = (current, currentApplication);
        state.LastAnnouncedAtMs ??= new();
        if (state.LastAnnouncedAtMs.TryGetValue(key, out long lastAt) &&
            nowMs >= lastAt && nowMs - lastAt < SuspensionAnnouncementCooldownMs)
        {
            return CompatibilityAnnouncement.None;
        }

        // Purge légère des entrées expirées pour borner la mémoire sur une session longue.
        if (state.LastAnnouncedAtMs.Count >= 16)
        {
            List<(CompatibilitySuspendReason, ForegroundProcessIdentity)>? expired = null;
            foreach (var kv in state.LastAnnouncedAtMs)
            {
                if (nowMs < kv.Value || nowMs - kv.Value >= SuspensionAnnouncementCooldownMs)
                    (expired ??= new()).Add(kv.Key);
            }
            if (expired != null)
                foreach (var k in expired) state.LastAnnouncedAtMs.Remove(k);
        }

        state.LastAnnouncedAtMs[key] = nowMs;
        return CompatibilityAnnouncement.Suspension;
    }

    private void AnnounceCompatibilityStateIfChanged(string procName, string procDisplay)
    {
        // Audit 24/09 : avant l'accord, ni bulle ni ligne AntiCheatDetected/RemoteAccess
        // dans error.log. L'état d'annonce n'avance pas non plus : après l'activation, la
        // première annonce dira la suspension en cours comme une nouveauté.
        if (!_activationConsent) return;
        var reason = _suspendedForCompatibility
            ? _appliedSuspendReason : CompatibilitySuspendReason.None;
        // Sans suivi des fenêtres, la même suspension couvre toutes les applications : une
        // seule bulle, pas une à chaque changement de fenêtre.
        var application = _suspendedForCompatibility && _foregroundMonitor?.IsTrackingAvailable != false
            ? (_foregroundMonitor?.LastApplicationIdentity ?? default) : default;
        bool willEmitBalloon = SuspensionBalloonBody(reason, _wasEnabledBeforeAutoDisable,
            _foregroundMonitor?.IsTrackingAvailable ?? true) != null
            && (IsSecuritySuspension(reason) || ConfigManager.NotificationsEnabled);

        switch (NextAnnouncement(ref _announcementState,
                    _foregroundMonitor?.IsTransientShellForeground == true, reason, application,
                    Environment.TickCount64, willEmitBalloon))
        {
            case CompatibilityAnnouncement.Suspension:
                AnnounceSuspension(reason, procName, procDisplay);
                break;
        }
    }

    private string? _compatibilityMenuProcessName;
    private string? _compatibilityMenuFullPath;

    /// <summary>
    /// Applique un override utilisateur (Auto/forceOn/forceOff) sur le process foreground actuel.
    /// Refuse forceOn sur process anti-cheat (sécurité utilisateur) avec bulle explicative.
    /// </summary>
    private void ApplyCompatibilityOverride(string? mode)
    {
        var proc = _compatibilityMenuProcessName;
        if (string.IsNullOrEmpty(proc)) return;

        if (mode == "forceOn" && GameRegistry.IsRemoteAccessProcess(proc))
        {
            ShowSecurityBalloon(L.Tray_ForceRefusedTitle, L.TrayClarity_RemoteForceRefusedBody);
            return;
        }

        if (mode == "forceOn" && GameRegistry.IsAntiCheatProcess(proc, _compatibilityMenuFullPath))
        {
            ShowSecurityBalloon(L.Tray_ForceRefusedTitle, L.TrayClarity_AntiCheatForceRefusedBody);
            return;
        }

        ConfigManager.SetCompatibilityOverride(proc, mode);
        _foregroundMonitor?.Recompute();
    }

    /// <summary>
    /// Crée une icône 32x32 avec texte sur fond coloré. Secours de <see cref="TrayIcon"/>
    /// quand le logo ne se charge pas, et icône de la bulle sans logo.
    /// Bleu = actif, gris = inactif. Barre orange en bas si CapsLock.
    /// </summary>
    internal static IntPtr CreateTextIcon(string text, bool active, bool capsLock = false, bool autoDisabled = false, int size = 32)
    {

        var hdcScreen = Win32.GetDC(IntPtr.Zero);
        var hdc = Win32.CreateCompatibleDC(hdcScreen);
        var hBitmap = Win32.CreateCompatibleBitmap(hdcScreen, size, size);
        var hBitmapOld = Win32.SelectObject(hdc, hBitmap);

        // Fond coloré (COLORREF = 0x00BBGGRR)
        uint bgColor = active ? 0x00D47800u : 0x00808080u; // Bleu Windows / Gris
        var hBrush = Win32.CreateSolidBrush(bgColor);
        var rect = new Win32.RECT { left = 0, top = 0, right = size, bottom = size };
        Win32.FillRect(hdc, ref rect, hBrush);
        Win32.DeleteObject(hBrush);

        // Indicateur CapsLock : barre orange en bas de l'icône
        if (capsLock)
        {
            var capsBar = new Win32.RECT { left = 0, top = size - 5, right = size, bottom = size };
            var hCapsBrush = Win32.CreateSolidBrush(0x0000A5FFu); // Orange (BBGGRR)
            Win32.FillRect(hdc, ref capsBar, hCapsBrush);
            Win32.DeleteObject(hCapsBrush);
        }

        // Indicateur "désactivé auto pour anti-cheat" : carré rouge en bas-droite
        if (autoDisabled)
        {
            var dot = new Win32.RECT { left = size - 12, top = size - 12, right = size - 2, bottom = size - 2 };
            var hRedBrush = Win32.CreateSolidBrush(0x000000FFu); // Rouge (BBGGRR)
            Win32.FillRect(hdc, ref dot, hRedBrush);
            Win32.DeleteObject(hRedBrush);
        }

        // Adapter la taille de police : plus petite pour les symboles longs, plus grande pour "AG"
        int fontSize = (text.Length <= 2 ? 22 : 18) * size / 32;
        // Remonter légèrement le texte si la barre CapsLock est présente
        var textRect = capsLock
            ? new Win32.RECT { left = 0, top = 0, right = size, bottom = size - 4 }
            : rect;

        var hFont = Win32.CreateFontW(fontSize, 0, 0, 0, 700, 0, 0, 0, 0, 0, 0, 4, 0, "Segoe UI");
        var hFontOld = Win32.SelectObject(hdc, hFont);
        Win32.SetBkMode(hdc, Win32.TRANSPARENT);
        Win32.SetTextColor(hdc, 0x00FFFFFFu); // Blanc
        Win32.DrawTextW(hdc, text, text.Length, ref textRect, Win32.DT_CENTER | Win32.DT_VCENTER | Win32.DT_SINGLELINE);

        Win32.SelectObject(hdc, hFontOld);
        Win32.DeleteObject(hFont);
        Win32.SelectObject(hdc, hBitmapOld);

        // Masque (tout noir = tout opaque)
        var maskBits = new byte[GdiHelpers.MonochromeMaskByteCount(size, size)];
        var hMask = Win32.CreateBitmap(size, size, 1, 1, maskBits);

        var iconInfo = new Win32.ICONINFO
        {
            fIcon = true,
            hbmMask = hMask,
            hbmColor = hBitmap
        };
        var hIcon = Win32.CreateIconIndirect(ref iconInfo);

        // Nettoyage GDI
        Win32.DeleteObject(hMask);
        Win32.DeleteObject(hBitmap);
        Win32.DeleteDC(hdc);
        Win32.ReleaseDC(IntPtr.Zero, hdcScreen);

        return hIcon;
    }

    public void Dispose()
    {
        Cleanup();
    }
}
