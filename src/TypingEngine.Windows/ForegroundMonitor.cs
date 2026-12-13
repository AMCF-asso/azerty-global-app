// Détection du process foreground et du mode de compatibilité courant.
//
// Mécanique :
// - SetWinEventHook(EVENT_SYSTEM_FOREGROUND) au démarrage (après création de la fenêtre tray)
// - Le callback est routé vers le thread de la boucle de messages (WINEVENT_OUTOFCONTEXT
//   sur le thread qui a appelé SetWinEventHook, soit notre thread principal)
// - Recalcul immédiat sur le thread UI à chaque changement de fenêtre ou de contrôle.
// - Recompute() :
//   1. lit le process foreground via IWin32Api.TryGetWindowProcess
//   2. énumère les modules du process via IWin32Api.TryEnumProcessModules
//   3. calcule CurrentMode selon la liste anti-cheat / DLL signatures / overrides utilisateur
//   4. déclenche ForegroundChanged
//
// Si le suivi foreground/focus n'est pas disponible, suspendre les émissions jusqu'au redémarrage.

namespace TypingEngine.Windows;

public enum CompatibilityMode
{
    /// <summary>Comportement v0.9.6 — injection KEYEVENTF_UNICODE.</summary>
    Default,
    /// <summary>Process avec framework gaming détecté — injection combo native + Alt+code fallback.</summary>
    NativeCombo,
    /// <summary>Process protégé ou explicitement désactivé — désactivation totale.</summary>
    DisabledAntiCheat
}

public enum CompatibilitySuspendReason
{
    None,
    AntiCheat,
    RemoteAccess,
    UserOverride,
    UnknownForeground,
    ElevatedForeground,
    NonFrenchLayout
}

public sealed class ForegroundMonitor : IDisposable
{
    private readonly IWin32Api _api;
    private readonly IWindowsTypingHost _host;
    private readonly Func<long> _clock;
    private long _secureRetryAfter;
    // Audit v1.3.0 P0-4 + v1.3.1 P1-5 : éviter EnumProcessModulesEx (OpenProcess PROCESS_VM_READ
    // + toutes les DLL) à chaque EVENT_OBJECT_FOCUS dans le même processus. Un résultat positif
    // reste valable toute la vie du processus ; un résultat négatif expire au bout de 5 s ou
    // dès changement de fenêtre (DLL de jeu chargée tardivement après le lancement).
    internal const long NegativeModulesCacheTtlMs = 5_000;
    private ForegroundProcessIdentity _cachedModulesIdentity;
    private IntPtr _cachedModulesWindow;
    private bool _cachedHasGameFramework;
    private long _cachedModulesAt;
    // Audit v1.3.1 P2 : niveau d'intégrité (élévation) fixe pour la durée de vie d'un processus.
    private ForegroundProcessIdentity _cachedElevatedIdentity;
    private bool _cachedIsElevated;

    // Anti-GC : le delegate doit rester rooté tant que le hook est installé
    private Win32.WinEventDelegate? _winEventDelegate;
    private IntPtr _winEventHook = IntPtr.Zero;
    private IntPtr _focusEventHook = IntPtr.Zero;
    private IntPtr _switchEventHook = IntPtr.Zero;
    private IntPtr _desktopSwitchEventHook = IntPtr.Zero;

    /// <summary>
    /// Le bureau d'entrée a changé : aller ou retour d'un écran sécurisé (Ctrl+Alt+Suppr, UAC,
    /// verrouillage). Les relâches faites là-bas n'atteignent pas le hook (AFH-4). Levé sur le
    /// fil qui a créé le moniteur, avant le recalcul du premier plan. Argument : heure de
    /// l'événement (<c>dwmsEventTime</c>, même base que <c>KBDLLHOOKSTRUCT.time</c>).
    /// </summary>
    public event Action<uint>? InputDesktopSwitched;

    // Snapshot immuable atomique pour cohérence cross-thread. Tous les champs sont
    // mis à jour en une seule écriture de référence (atomique CLR pour les types ref).
    // Évite que le hook thread lise des combinaisons mixtes (ex. nouveau
    // processName / ancien hkl) pendant que le tray thread écrit séquentiellement.
    private sealed record class Snapshot(
        IntPtr Window,
        string? ProcessName,
        string? FullPath,
        IntPtr Hkl,
        CompatibilityMode Mode,
        CompatibilitySuspendReason SuspendReason,
        ForegroundProcessIdentity Identity,
        bool SecureInput);
    private volatile Snapshot? _snapshot;
    private Snapshot? _lastApplication;

    /// <summary>
    /// Numéro du dernier <see cref="Recompute"/> commencé (audit des accès concurrents, R1).
    /// La sonde du champ mot de passe et le verrou de la sonde attendent sur le fil STA : ces
    /// attentes distribuent les WinEvent, donc un Recompute imbriqué peut s'exécuter et écrire
    /// l'état de la nouvelle fenêtre avant que l'appel externe reprenne. L'appel externe, dont
    /// les lectures sont plus anciennes, n'écrit alors rien : l'appel imbriqué a déjà publié un
    /// état plus récent et levé <see cref="ForegroundChanged"/>. Fil d'interface seul.
    /// </summary>
    private int _recomputeGeneration;

    /// <summary>Dernière application hors shell, destinée uniquement au menu de compatibilité.</summary>
    public string? LastApplicationProcessName => _lastApplication?.ProcessName;
    public string? LastApplicationFullPath => _lastApplication?.FullPath;

    /// <summary>
    /// Instance exacte de la derniere application reelle : ni une surface ephemere du shell
    /// (selecteur Alt+Tab, barre des taches, menu Demarrer), ni une de nos propres fenetres.
    /// C'est elle, et non <see cref="CurrentIdentity"/>, qui dit « l'utilisateur a change
    /// d'application » - un clic sur la barre des taches change le premier plan sans changer
    /// d'application (R13 de la revue du 2026-09-21).
    /// </summary>
    public ForegroundProcessIdentity LastApplicationIdentity => _lastApplication?.Identity ?? default;

    /// <summary>
    /// Vrai quand le premier plan est une surface ephemere du shell Windows. Le tray s'en sert
    /// pour ne pas annoncer une reprise que le prochain evenement defera aussitot (R15 : rafale
    /// de bulles a chaque Alt+Tab entre deux applications suspendues).
    /// </summary>
    public bool IsTransientShellForeground { get; private set; }

    /// <summary>
    /// Vrai quand le premier plan est une vraie application : ni aucune fenêtre, ni une surface
    /// du shell (barre des tâches, bureau), ni une de nos propres fenêtres. Ailleurs, aucun
    /// champ de texte ne peut recevoir une frappe : <see cref="IsSecureInput"/> y vaut vrai
    /// par prudence (aucune fenêtre, ou aucun contrôle qui a le focus, ce qui est l'état de la
    /// barre des tâches), pas parce qu'un champ de mot de passe est là. Le menu de la zone de
    /// notification, ouvert depuis la barre des tâches, ne doit pas s'y fier.
    /// </summary>
    public bool ForegroundIsApplication { get; private set; } = true;

    /// <summary>Nom court du process foreground (ex: "Minecraft.Windows.exe"). Null si pas de fenêtre foreground.</summary>
    public string? CurrentProcessName => _snapshot?.ProcessName;

    /// <summary>HKL du layout natif du thread foreground.</summary>
    public IntPtr CurrentHkl => _snapshot?.Hkl ?? IntPtr.Zero;

    /// <summary>Mode de compatibilité résolu pour le process foreground actuel.</summary>
    public CompatibilityMode CurrentMode => _snapshot?.Mode ?? CompatibilityMode.Default;

    /// <summary>Motif précis de la suspension, indépendant du mode d'injection.</summary>
    public CompatibilitySuspendReason CurrentSuspendReason =>
        _snapshot?.SuspendReason ?? CompatibilitySuspendReason.None;

    /// <summary>Instance exacte du processus foreground (PID + création).</summary>
    public ForegroundProcessIdentity CurrentIdentity => _snapshot?.Identity ?? default;

    /// <summary>True lorsqu'un contrôle de mot de passe identifié possède le focus.</summary>
    public bool IsSecureInput => _snapshot?.SecureInput == true;

    /// <summary>
    /// Audit sécu 2026-05 SEV-A2-05 : lecture atomique des deux champs critiques
    /// pour EmitText. Évite la race entre lecture séquentielle de Mode puis Hkl
    /// (un OnWinEvent pouvait remplacer _snapshot entre les deux lectures, donnant
    /// mode/hkl discordants → faux caractère pendant alt-tab rapide).
    /// Un seul accès à _snapshot (déréf. atomique CLR sur ref types).
    /// </summary>
    public (CompatibilityMode Mode, IntPtr Hkl) GetEmitContext()
    {
        var snap = _snapshot;  // capture atomique
        if (!IsTrackingAvailable || snap == null || snap.Window != _api.GetForegroundWindow())
            return (CompatibilityMode.DisabledAntiCheat, IntPtr.Zero);
        // EW-2 : une bascule de disposition dans la même fenêtre (Alt+Maj, Ctrl+Maj, barre de
        // langue) ne déclenche aucun évènement suivi ; le HKL du snapshot serait périmé. Relire
        // celui du fil de la fenêtre à chaque émission : deux appels user32, sans OpenProcess.
        var hkl = snap.Hkl;
        uint tid = _api.GetWindowThreadId(snap.Window);
        if (tid != 0)
        {
            var live = _api.GetKeyboardLayout(tid);
            if (live != IntPtr.Zero) hkl = live;
        }
        if (_host.SuspendOnNonFrenchLayout && !IsFrenchKeyboardLayout(hkl))
            return (CompatibilityMode.DisabledAntiCheat, hkl);
        return (snap.Mode, hkl);
    }

    /// <summary>
    /// Audit v1.3.0 P0-5 + v1.3.1 P2 : vrai si le HKL correspond à une langue primaire française
    /// (LANG_FRENCH = 0x0C : fr-FR, fr-BE, fr-CA, fr-CH…) et à une disposition française (mot haut
    /// français, nul ou étendu 0xFxxx — exclut par exemple un QWERTY US 0x0409040C sous langue FR).
    /// </summary>
    public static bool IsFrenchKeyboardLayout(IntPtr hkl)
    {
        if (hkl == IntPtr.Zero) return true;
        long raw = hkl.ToInt64();
        int langId = unchecked((int)(raw & 0xFFFF));
        if ((langId & 0x03FF) != 0x0C) return false;
        int device = unchecked((int)((raw >> 16) & 0xFFFF));
        if (device != 0 && (device & 0xF000) != 0xF000 && (device & 0x03FF) != 0x0C)
            return false;
        return true;
    }

    /// <summary>
    /// Vrai lorsque le snapshot décrit une autre fenêtre que le premier plan réel, qu'une
    /// saisie sécurisée est due pour un nouveau contrôle, ou que la disposition clavier active
    /// a basculé entre français et non-français quand <see cref="IWindowsTypingHost.SuspendOnNonFrenchLayout"/>
    /// est actif (audit v1.3.1 P1-2 : Alt+Maj, Win+Espace, barre de langue).
    /// </summary>
    public bool IsSnapshotStale
    {
        get
        {
            var snap = _snapshot;
            if (snap == null) return false;
            if (snap.Window != _api.GetForegroundWindow()) return true;
            if (snap.SecureInput && snap.Window != IntPtr.Zero && !IsTransientShellForeground && _clock() >= _secureRetryAfter)
                return true;
            if (_host.SuspendOnNonFrenchLayout && snap.Window != IntPtr.Zero)
            {
                uint tid = _api.GetWindowThreadId(snap.Window);
                if (tid != 0)
                {
                    IntPtr live = _api.GetKeyboardLayout(tid);
                    if (live != IntPtr.Zero && IsFrenchKeyboardLayout(live) != IsFrenchKeyboardLayout(snap.Hkl))
                        return true;
                }
            }
            return false;
        }
    }

    /// <summary>
    /// A20 : le snapshot décrit une autre fenêtre que le premier plan réel. Sans la relance
    /// périodique du champ sécurisé d'<see cref="IsSnapshotStale"/>, qui couperait sinon nos
    /// propres fenêtres une seconde après chaque sonde trompée.
    /// </summary>
    public bool IsWindowStale
    {
        get
        {
            var snap = _snapshot;
            return snap != null && snap.Window != _api.GetForegroundWindow();
        }
    }

    /// <summary>Indique si le suivi des changements de fenêtre a pu être installé.</summary>
    public bool IsHookInstalled => _winEventHook != IntPtr.Zero;
    public bool IsTrackingAvailable => IsHookInstalled && _focusEventHook != IntPtr.Zero;

    /// <summary>Déclenché à chaque changement effectif de mode (pas à chaque event foreground).</summary>
    public event Action? ForegroundChanged;

    /// <summary>
    /// Crée le monitor et installe le WinEventHook foreground.
    /// trayHwnd est conservé pour compatibilité avec les hôtes existants.
    /// Le recalcul se fait immédiatement, hors callback clavier.
    /// </summary>
    public ForegroundMonitor(IWin32Api api, IntPtr trayHwnd, IWindowsTypingHost? host = null, Func<long>? clock = null)
    {
        _api = api;
        _host = host ?? NullWindowsTypingHost.Instance;
        _clock = clock ?? (() => Environment.TickCount64);

        try
        {
            _winEventDelegate = OnWinEvent;
            _winEventHook = _api.SetWinEventHook(
                Win32.EVENT_SYSTEM_FOREGROUND, Win32.EVENT_SYSTEM_FOREGROUND, _winEventDelegate);
            _focusEventHook = _api.SetWinEventHook(
                Win32.EVENT_OBJECT_FOCUS, Win32.EVENT_OBJECT_FOCUS, _winEventDelegate);
            // Fermeture du sélecteur Alt+Tab : la fenêtre d'arrivée ne produit pas
            // toujours un EVENT_SYSTEM_FOREGROUND, le snapshot restait alors figé sur
            // le sélecteur (Écart 7). Ce troisième suivi n'entre pas dans
            // IsTrackingAvailable : son absence ne justifie aucune suspension, le
            // chien de garde de l'hôte couvre le même cas.
            _switchEventHook = _api.SetWinEventHook(
                Win32.EVENT_SYSTEM_SWITCHSTART, Win32.EVENT_SYSTEM_SWITCHEND, _winEventDelegate);
            // Passage par un écran sécurisé : hors IsTrackingAvailable aussi. Sans lui, une
            // relâche perdue là-bas fait passer l'appui suivant pour une répétition (AFH-4) ;
            // le verrouillage reste couvert par WM_WTSSESSION_CHANGE côté hôte.
            _desktopSwitchEventHook = _api.SetWinEventHook(
                Win32.EVENT_SYSTEM_DESKTOPSWITCH, Win32.EVENT_SYSTEM_DESKTOPSWITCH, _winEventDelegate);
            // Un échec de l'un des deux suivis impose une suspension de précaution.
        }
        catch (Exception ex)
        {
            _host.Log("ForegroundMonitor.ctor", ex);
            // Conserver tout handle déjà installé pour le libérer dans Dispose.
        }

        // Premier calcul initial (synchrone)
        Recompute();
    }

    private void OnWinEvent(IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
        int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
    {
        // Le snapshot de frappe suit aussi le focus dans une même fenêtre
        // (champ de mot de passe), sans garder l'identité précédente pendant 100 ms.
        if (eventType == Win32.EVENT_SYSTEM_DESKTOPSWITCH)
        {
            try { InputDesktopSwitched?.Invoke(dwmsEventTime); }
            catch (Exception ex) { _host.Log("ForegroundMonitor.InputDesktopSwitched", ex); }
        }
        Recompute();
    }

    /// <summary>
    /// Force le recalcul immédiat du process foreground et du mode.
    /// Appelé : (1) au démarrage, (2) à l'expiration du timer debounce, (3) sur WM_INPUTLANGCHANGE,
    /// (4) après modification d'un override utilisateur via le menu tray.
    /// </summary>
    public void Recompute()
    {
        int generation = ++_recomputeGeneration;
        // CE-T1 (CE-02) : l'abonné est prévenu hors du try du calcul. Avant, son exception tombait
        // dans le catch ci-dessous : le bon état était remplacé par le repli « premier plan inconnu,
        // champ sécurisé », puis l'abonné rappelé hors de tout try faisait remonter l'exception dans
        // le rappel WinEvent. Le catch ne couvre plus que le calcul de l'état.
        bool notify;
        try
        {
            string? processName = null;
            string? fullPath = null;
            IntPtr hkl = IntPtr.Zero;
            uint pid = 0;
            IntPtr window = _api.GetForegroundWindow();
            bool hasFg = _api.TryGetWindowProcess(window, out processName, out fullPath, out hkl, out pid);
            long startTimeTicks = 0;
            if (hasFg && pid != 0)
                _api.TryGetProcessStartTime(pid, out startTimeTicks);
            var identity = new ForegroundProcessIdentity(pid, startTimeTicks);

            // Le menu conserve la dernière application utile ; la frappe suit toujours
            // la vraie cible, y compris Explorer, la recherche Windows et nos fenêtres.
            // Audit v1.3.0 A8 : une vraie fenêtre de l'Explorateur de fichiers (CabinetWClass /
            // ExploreWClass) est une application (renommage, barre d'adresse), pas le shell.
            bool isExplorerFileWindow = hasFg &&
                string.Equals(processName, "explorer.exe", StringComparison.OrdinalIgnoreCase) &&
                _api.GetWindowClassName(window) is "CabinetWClass" or "ExploreWClass";
            bool isTransientShell = hasFg && processName != null && !isExplorerFileWindow && (
                string.Equals(processName, "explorer.exe", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(processName, "SearchHost.exe", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(processName, "StartMenuExperienceHost.exe", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(processName, "ShellExperienceHost.exe", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(processName, "TextInputHost.exe", StringComparison.OrdinalIgnoreCase));
            // Toutes les inspections portent sur window : un aller-retour A-B-A ne
            // peut plus associer le HWND A au processus B (audit A22-04).
            // GetEmitContext refuse une autre fenêtre. Ne pas créer une suspension
            // transitoire du shell : le prochain événement recalcule sa propre cible.
            var resolved = IsTrackingAvailable
                ? ResolveState(window, processName, fullPath, pid, identity, hkl, hasFg)
                : (Mode: CompatibilityMode.DisabledAntiCheat, Reason: CompatibilitySuspendReason.UnknownForeground);
            CompatibilityMode mode = resolved.Mode;
            // A21 (audit 1.3.0, CMP-2) : la suspension se décide d'abord par le processus
            // et la liste. Un jeu anti-triche ou un client distant ne reçoit aucune requête
            // UIA : l'émission y est déjà coupée, le champ mot de passe ne change rien, et
            // false évite que IsSnapshotStale relance un Recompute chaque seconde en jeu.
            // Sans suivi des fenêtres, tout est suspendu (UnknownForeground) : pas de sonde non plus.
            bool secureInput = !hasFg || (IsTrackingAvailable && !SkipsPasswordProbe(resolved.Reason)
                && _api.IsWindowPasswordField(window));
            // Un Recompute imbriqué pendant une attente qui pompe a déjà écrit un état plus
            // récent : écrire le nôtre le remplacerait par une fenêtre qui n'est plus au
            // premier plan (R1). Aucune attente qui pompe entre ce test et l'écriture.
            if (generation != _recomputeGeneration) return;
            _secureRetryAfter = _clock() + 1000;

            // Snapshot atomique : une seule écriture de référence (atomique CLR sur ref types).
            var oldSnapshot = _snapshot;
            CompatibilityMode oldMode = oldSnapshot?.Mode ?? CompatibilityMode.Default;
            _snapshot = new Snapshot(window, processName, fullPath, hkl, mode, resolved.Reason, identity, secureInput);
            bool isApplication = hasFg && !isTransientShell && pid != (uint)Environment.ProcessId;
            if (isApplication)
                _lastApplication = _snapshot;
            ForegroundIsApplication = isApplication;
            IsTransientShellForeground = isTransientShell;

            // Le motif et hasFg sont journalisés avec le mode : sans eux, deux Recompute
            // successifs se lisent comme un seul événement et le motif réellement vu par
            // le tray reste invisible (recette VM du 2026-09-19).
            var oldReason = oldSnapshot?.SuspendReason ?? CompatibilitySuspendReason.None;
            if ((oldMode != mode || oldReason != resolved.Reason) && _host.CompatibilityDebugLog)
            {
                _host.LogCompatibilityEvent("CompatMode",
                    $"{oldMode} → {mode} [{oldReason} → {resolved.Reason}] "
                    + $"(process={_host.AnonymizeProcessName(processName)}, hasFg={hasFg}, "
                    + $"pid={pid}, tracking={IsTrackingAvailable})");
            }

            // Toujours notifier sur changement effectif de process pour permettre à
            // au produit hôte de mettre à jour son état UI (override changes, etc., M2.4 I5).
            notify = oldMode != mode || oldReason != resolved.Reason || oldSnapshot?.Identity != identity ||
                oldSnapshot?.SecureInput != secureInput ||
                (oldMode == mode && processName != null);
        }
        catch (Exception ex)
        {
            _host.Log("ForegroundMonitor.Recompute", ex);
            // Même règle qu'au succès : un appel imbriqué plus récent a déjà publié son état.
            if (generation != _recomputeGeneration) return;
            _snapshot = new Snapshot(IntPtr.Zero, null, null, IntPtr.Zero,
                CompatibilityMode.DisabledAntiCheat, CompatibilitySuspendReason.UnknownForeground, default, true);
            IsTransientShellForeground = false;
            notify = true;
        }
        if (notify)
            SubscriberGuard.Raise(ForegroundChanged, _host, "ForegroundMonitor.ForegroundChanged");
    }

    /// <summary>
    /// Suspensions imposées où la sonde du champ mot de passe ne part pas (A21). Pas
    /// l'override utilisateur ni la disposition non française (audit v1.3.1 P1-1) : la
    /// recherche et le clavier virtuel y restent servis, la sonde protège ces raccourcis (R11).
    /// Fenêtre élevée (P0-1) : UIA y échoue toujours et relancerait Recompute chaque seconde,
    /// tandis que la recherche passe par le repli copie presse-papiers dédié (EW-7).
    /// </summary>
    internal static bool SkipsPasswordProbe(CompatibilitySuspendReason reason) =>
        reason is CompatibilitySuspendReason.AntiCheat
            or CompatibilitySuspendReason.RemoteAccess
            or CompatibilitySuspendReason.ElevatedForeground;

    private (CompatibilityMode Mode, CompatibilitySuspendReason Reason) ResolveState(
        IntPtr window, string? processName, string? fullPath, uint pid, ForegroundProcessIdentity identity, IntPtr hkl, bool hasFg)
    {
        if (!hasFg)
        {
            // Si un PID foreground existe mais que son nom/chemin est inaccessible,
            // on privilégie la sécurité utilisateur : ne pas laisser le hook actif
            // face à un process potentiellement protégé par anti-cheat.
            if (pid != 0)
                return (CompatibilityMode.DisabledAntiCheat, CompatibilitySuspendReason.UnknownForeground);
            return (CompatibilityMode.Default, CompatibilitySuspendReason.None);
        }

        if (string.IsNullOrEmpty(processName))
            return (CompatibilityMode.Default, CompatibilitySuspendReason.None);

        // Override utilisateur lu en premier (mais l'anti-cheat le surclasse pour la sécurité)
        // Les clients de connexion à distance surclassent les overrides : si AZERTY Global
        // tourne aussi sur le poste distant, le passthrough provoquerait un double remapping.
        if (GameRegistry.IsRemoteAccessProcess(processName))
            return (CompatibilityMode.DisabledAntiCheat, CompatibilitySuspendReason.RemoteAccess);

        var userOverride = _host.GetCompatibilityOverride(processName);

        // Anti-cheat : surclasse tout override forceOn (sécurité utilisateur)
        if (GameRegistry.IsAntiCheatProcess(processName, fullPath))
            return (CompatibilityMode.DisabledAntiCheat, CompatibilitySuspendReason.AntiCheat);

        if (userOverride == "forceOff")
            return (CompatibilityMode.DisabledAntiCheat, CompatibilitySuspendReason.UserOverride);

        // Audit v1.3.0 P0-1 (UIPI) : fenêtre de niveau d'intégrité supérieur (administrateur).
        // Vérifié après anti-triche, accès distant et forceOff (A21 : aucune requête OpenProcessToken
        // vers eux), mais avant forceOn et l'énumération des modules : Windows rejette SendInput
        // en silence vers un processus élevé ; suspendre laisse la disposition Windows prendre le relais.
        if (window != IntPtr.Zero && pid != 0 && pid != (uint)Environment.ProcessId)
        {
            bool isElevated;
            if (identity != default && identity == _cachedElevatedIdentity)
            {
                isElevated = _cachedIsElevated;
            }
            else
            {
                isElevated = _api.IsWindowElevated(window);
                if (identity != default)
                {
                    _cachedElevatedIdentity = identity;
                    _cachedIsElevated = isElevated;
                }
            }
            if (isElevated)
                return (CompatibilityMode.DisabledAntiCheat, CompatibilitySuspendReason.ElevatedForeground);
        }

        // Audit v1.3.0 P0-5 : option opt-in pour les utilisateurs multilingues (QWERTY, IME…).
        if (_host.SuspendOnNonFrenchLayout && !IsFrenchKeyboardLayout(hkl))
            return (CompatibilityMode.DisabledAntiCheat, CompatibilitySuspendReason.NonFrenchLayout);

        if (userOverride == "forceOn")
            return (CompatibilityMode.NativeCombo, CompatibilitySuspendReason.None);

        // Détection auto via modules chargés (mise en cache par identité de processus, P0-4 + P1-5).
        if (pid != 0)
        {
            bool hasGameFramework;
            long now = _clock();
            bool cacheHit = identity != default && identity == _cachedModulesIdentity &&
                (_cachedHasGameFramework ||
                 (window == _cachedModulesWindow && now >= _cachedModulesAt && now - _cachedModulesAt < NegativeModulesCacheTtlMs));
            if (cacheHit)
            {
                hasGameFramework = _cachedHasGameFramework;
            }
            else if (_api.TryEnumProcessModules(pid, out var modules))
            {
                hasGameFramework = GameRegistry.HasGameFrameworkLoaded(modules);
                if (identity != default)
                {
                    _cachedModulesIdentity = identity;
                    _cachedModulesWindow = window;
                    _cachedHasGameFramework = hasGameFramework;
                    _cachedModulesAt = now;
                }
            }
            else
            {
                hasGameFramework = false;
            }
            if (hasGameFramework)
                return (CompatibilityMode.NativeCombo, CompatibilitySuspendReason.None);
        }

        return (CompatibilityMode.Default, CompatibilitySuspendReason.None);
    }

    public void Dispose()
    {
        if (_winEventHook != IntPtr.Zero)
        {
            try { _api.UnhookWinEvent(_winEventHook); } catch { }
            _winEventHook = IntPtr.Zero;
        }
        if (_focusEventHook != IntPtr.Zero)
        {
            try { _api.UnhookWinEvent(_focusEventHook); } catch { }
            _focusEventHook = IntPtr.Zero;
        }
        if (_switchEventHook != IntPtr.Zero)
        {
            try { _api.UnhookWinEvent(_switchEventHook); } catch { }
            _switchEventHook = IntPtr.Zero;
        }
        if (_desktopSwitchEventHook != IntPtr.Zero)
        {
            try { _api.UnhookWinEvent(_desktopSwitchEventHook); } catch { }
            _desktopSwitchEventHook = IntPtr.Zero;
        }
        _winEventDelegate = null;
    }
}
