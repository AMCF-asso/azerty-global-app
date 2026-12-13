// Moteur de remapping — traduit les scancodes en caractères AZERTY Global
namespace TypingEngine.Windows;

/// <summary>
/// Gère la logique de remapping clavier.
/// Reçoit les événements du hook et émet les caractères AZERTY Global.
/// </summary>
public sealed class KeyMapper
{
    // Virtual key codes
    private const uint VK_SHIFT = 0x10;
    private const uint VK_CONTROL = 0x11;
    private const uint VK_MENU = 0x12;       // Alt
    private const uint VK_LSHIFT = 0xA0;
    private const uint VK_RSHIFT = 0xA1;
    private const uint VK_LCONTROL = 0xA2;
    private const uint VK_RCONTROL = 0xA3;
    private const uint VK_LMENU = 0xA4;      // Left Alt
    private const uint VK_RMENU = 0xA5;      // Right Alt (AltGr)
    private const uint VK_CAPITAL = 0x14;     // Caps Lock
    private const uint VK_ESCAPE = 0x1B;
    private const uint VK_LWIN = 0x5B;
    private const uint VK_RWIN = 0x5C;

    // Flags dans KBDLLHOOKSTRUCT.flags
    private const uint LLKHF_EXTENDED = 0x01;

    private const uint INPUT_KEYBOARD = 1;
    private const uint KEYEVENTF_UNICODE = 0x0004;
    private const uint KEYEVENTF_KEYUP = 0x0002;
    private const uint KEYEVENTF_SCANCODE = 0x0008;
    private const uint KEYEVENTF_EXTENDEDKEY = 0x0001;

    private readonly Layout _layout;
    private readonly CompositionEngine _composition;
    private readonly IWin32Api _api;
    private readonly IWindowsTypingHost _host;
    private readonly MaintainableLayerManager _maintainableLayers = new();
    private ForegroundMonitor? _foregroundMonitor;

    private bool _capsLockState;

    // État des modificateurs (tracké manuellement pour fiabilité)
    private bool _leftShiftDown;
    private bool _rightShiftDown;
    private bool _leftCtrlDown;
    private bool _rightCtrlDown;
    private bool _leftAltDown;
    private bool _rightAltDown; // AltGr

    // Le modificateur ayant servi à atteindre le déclencheur ne doit pas modifier
    // les caractères de la couche. Il redevient effectif après relâchement complet.
    private bool _suppressShiftForLayer;
    private bool _suppressAltGrForLayer;
    // Touches Windows : trackées uniquement pour laisser passer les raccourcis
    // Win+<touche> (Win+. emoji, Win+V…) sans remapping. Pas de notification UI.
    private bool _leftWinDown;
    private bool _rightWinDown;

    // Touches passées en pass-through (compatibilité jeux) — ne pas bloquer leur keyup.
    // Lock obligatoire car ClearPassedThroughKeys peut être appelé depuis le thread
    // WinEventHook (OOC) tandis que ProcessKey accède au set depuis le thread keyboard hook.
    private readonly HashSet<uint> _passedThroughKeys = new();
    private readonly Dictionary<uint, ushort> _syntheticVirtualKeyDowns = new();
    private readonly object _passedThroughKeysLock = new();

    public bool CapsLockActive => _capsLockState;
    public string? ActiveDeadKey => _composition.ActiveDeadKey ??
        (_maintainableLayers.CurrentState.Mode == MaintainableLayerMode.OneShot
            ? _maintainableLayers.CurrentState.LayerId
            : null);

    /// <summary>Touche morte à visualiser sur le clavier virtuel : la composition en
    /// cours, sinon la couche maintenable active — quel que soit son mode, les tables
    /// des couches étant celles des touches mortes, le rendu existant s'applique tel
    /// quel. Distincte d'<see cref="ActiveDeadKey"/>, qui alimente l'infobulle du
    /// tray : celle-ci dit déjà la couche par sa ligne dédiée.</summary>
    public string? DisplayDeadKey => _composition.ActiveDeadKey ??
        (_maintainableLayers.CurrentState.IsActive ? _maintainableLayers.CurrentState.LayerId : null);
    public MaintainableLayerState MaintainableLayerState => _maintainableLayers.CurrentState;
    public bool AdvancedFeaturesSuppressed => _foregroundMonitor?.IsSecureInput == true;

    /// <summary>
    /// A20 (audit 1.3.0) : rien de la frappe en cours ne se dessine (touche appuyée,
    /// modificateurs tenus, touche morte) quand le champ est sécurisé, ou quand le snapshot
    /// décrit une autre fenêtre que le premier plan réel (focus pas encore recalculé). Nos
    /// propres fenêtres n'ont aucun champ mot de passe : une sonde qui s'y trompe (délai UIA)
    /// ne coupe ni les Leçons ni le tutoriel.
    /// </summary>
    public bool KeyDisplaySuppressed => _foregroundMonitor is { } monitor &&
        (monitor.IsWindowStale ||
         (monitor.IsSecureInput && monitor.CurrentIdentity.ProcessId != (uint)Environment.ProcessId));
    public bool ShiftDown => IsShiftDown;
    public bool AltGrDown => IsAltGrDown;
    public bool CtrlDown => IsCtrlDown;
    public bool AltDown => _leftAltDown;
    public bool WinDown => _leftWinDown || _rightWinDown;

    /// <summary>Événement déclenché quand l'état change (pour rafraîchir l'UI).</summary>
    public event Action? StateChanged;

    /// <summary>Événement déclenché quand Ctrl+Shift+CapsLock est pressé (toggle on/off).</summary>
    public event Action? ToggleRequested;

    /// <summary>
    /// Déclenché à la fin de chaque appui de touche traité par le moteur (répétitions comprises),
    /// avec la décision réelle : absorbée ou non, et le texte effectivement émis. Rien n'est
    /// déclenché quand l'émission est suspendue : la touche passe alors au système.
    /// </summary>
    public event Action<KeyDecision>? KeyDecided;

    // CE-T1 (CE-01) : ces trois événements partent du rappel du hook. Chaque abonné est prévenu
    // à part ; son exception est journalisée et ne décide plus du sort de la touche.
    private void RaiseStateChanged() => SubscriberGuard.Raise(StateChanged, _host, "KeyMapper.StateChanged");

    private readonly System.Text.StringBuilder _keyEmitted = new();
    private bool _recordingKey;

    /// <summary>
    /// Constructeur principal pour les tests (IWin32Api injecté).
    /// </summary>
    public KeyMapper(Layout layout, IWin32Api api, IWindowsTypingHost? host = null)
    {
        _layout = layout;
        _composition = new CompositionEngine(layout);
        _api = api;
        _host = host ?? NullWindowsTypingHost.Instance;
        _maintainableLayers.StateChanged += () => RaiseStateChanged();
        // Lire l'état initial du Caps Lock
        _capsLockState = (_api.GetKeyState(0x14) & 0x0001) != 0;
        // Vider le buffer de touche morte du layout Windows sous-jacent
        // (l'utilisateur a pu activer une DK système avant le démarrage du hook)
        FlushSystemDeadKey();
    }

    /// <summary>
    /// Injecte le ForegroundMonitor pour permettre l'émission en mode combo native.
    /// Null-safe : si non injecté, fallback Unicode (comportement v0.9.6).
    /// Appelé par le produit hôte après création de sa fenêtre principale.
    /// </summary>
    public void SetForegroundMonitor(ForegroundMonitor? monitor)
    {
        _foregroundMonitor = monitor;
        RefreshForegroundContext();
    }

    /// <summary>
    /// Applique les réglages des couches maintenables. Le moteur ne lit aucune
    /// configuration : le produit hôte pousse les siens ici, au démarrage puis à
    /// chaque modification depuis sa fenêtre de réglages.
    /// </summary>
    public void ApplyMaintainableLayerSettings(bool enabled, IEnumerable<string> enabledLayers, int doubleTapMilliseconds) =>
        _maintainableLayers.ApplySettings(enabled, enabledLayers, doubleTapMilliseconds);

    /// <summary>
    /// Met à jour l'identité de processus et le statut sécurisé depuis le snapshot
    /// du ForegroundMonitor. Appelé sur le thread UI, jamais depuis le hook LL.
    /// </summary>
    public void RefreshForegroundContext()
    {
        var identity = _foregroundMonitor?.CurrentIdentity ?? default;
        bool secure = _foregroundMonitor?.IsSecureInput == true;
        _maintainableLayers.SetForeground(identity, secure);
        ApplyForegroundApplication(_foregroundMonitor?.LastApplicationIdentity ?? default);

        // Nettoyage opportuniste des verrouillages dont le processus a disparu.
        _maintainableLayers.RemoveDeadProcessLocks(candidate =>
            _api.TryGetProcessStartTime(candidate.ProcessId, out long start) &&
            (candidate.StartTimeTicks == 0 || start == candidate.StartTimeTicks));
    }

    /// <summary>
    /// Force la desactivation du Verr.Maj. si actuellement actif. Utilise par LearningModule
    /// entre exercices (Recommencer / Suivant) pour reinciter l'utilisateur a appuyer sur
    /// Verr.Maj. quand le prochain exercice le requiert. No-op si Verr.Maj. deja off.
    ///
    /// Implementation : injection VK_CAPITAL down + up avec INJECTED_FLAG → le hook clavier
    /// IGNORE l'event (sinon, si l'utilisateur tient Ctrl+Shift au moment de l'injection,
    /// IsToggleShortcut() retournerait true et ToggleRequested desactiverait le remapping
    /// AZERTY Global complet). Windows met quand meme a jour son etat Caps Lock interne ;
    /// on synchronise _capsLockState manuellement et on declenche StateChanged pour l'UI.
    /// </summary>
    public void RequestCapsLockOff()
    {
        // Verifier l'etat reel Windows : si _capsLockState et Caps Lock systeme sont deja
        // tous deux a OFF, no-op. Sinon, toggler Windows si encore ON et forcer
        // _capsLockState a false. Resout les desynchros (inject manque, focus change, etc.).
        bool actualCaps = (_api.GetKeyState(0x14) & 0x0001) != 0;
        if (!_capsLockState && !actualCaps) return;

        if (actualCaps)
        {
            var inputs = new[]
            {
                new Win32.INPUT
                {
                    type = INPUT_KEYBOARD,
                    u = new Win32.INPUTUNION
                    {
                        ki = new Win32.KEYBDINPUT { wVk = (ushort)VK_CAPITAL, dwFlags = 0, dwExtraInfo = KeyboardHook.INJECTED_FLAG }
                    }
                },
                new Win32.INPUT
                {
                    type = INPUT_KEYBOARD,
                    u = new Win32.INPUTUNION
                    {
                        ki = new Win32.KEYBDINPUT { wVk = (ushort)VK_CAPITAL, dwFlags = KEYEVENTF_KEYUP, dwExtraInfo = KeyboardHook.INJECTED_FLAG }
                    }
                }
            };
            if (IsEmissionSuspended || !FlushInputRecovery() || SendInputsWithRecovery(inputs) != (uint)inputs.Length) return;
        }
        bool wasOn = _capsLockState;
        _capsLockState = false;
        // Notifier seulement si l'etat logique interne a effectivement change. Evite un repaint
        // UI inutile dans le cas de desync (Windows ON / interne deja OFF).
        if (wasOn) RaiseStateChanged();
    }

    /// <summary>
    /// Resynchronise l'état interne avec l'état réel du système.
    /// À appeler quand le remapping est réactivé (l'utilisateur a pu
    /// changer le CapsLock pendant que le hook était désactivé).
    /// </summary>
    public void SyncState(bool preservePendingDeadKey = false)
    {
        bool actualCaps = (_api.GetKeyState(0x14) & 0x0001) != 0;
        bool changed = _capsLockState != actualCaps;
        _capsLockState = actualCaps;

        // Réinitialiser une éventuelle touche morte en attente — sauf reprise d'une
        // pause volontaire (R4) : l'utilisateur reprend sa frappe là où il l'a laissée.
        if (!preservePendingDeadKey && _composition.Cancel())
        {
            changed = true;
        }

        // Resynchroniser les modificateurs (Shift, Ctrl, Alt). Cas reproduit en lançant
        // l'app pendant qu'un jeu tourne en arriere-plan : si Shift/Alt etait tenu au moment
        // de l'install du hook (genre ZQSD + Maj pour sprinter), le keydown a ete manque
        // et l'etat interne reste a true alors que la touche est physiquement relachee.
        // Bug visible : virgule remplacee par un autre caractere dans l'exo 2.
        // Une compensation peut avoir changé l'état logique Windows ; garder alors
        // le suivi physique du hook, qui continue passivement pendant la suspension.
        if (_pendingInputRecovery == null) CleanupStaleModifiers();
        _suppressShiftForLayer = false;
        _suppressAltGrForLayer = false;
        _maintainableLayers.ResetTransientState();

        // Vider le buffer de touche morte du layout Windows sous-jacent
        // (l'utilisateur a pu activer une DK système pendant que le remapping était désactivé)
        FlushSystemDeadKey();

        // Réinitialiser les touches en pass-through, en émettant un keyup synthétique
        // pour chaque scancode encore considéré enfoncé. Sans ça, une touche maintenue
        // au moment d'un toggle off→on resterait perçue comme down par le foreground app
        // (apps qui bindent par scancode : GLFW, SDL, DirectInput).
        ClearPassedThroughKeys();

        if (changed)
            RaiseStateChanged();
    }

    /// <summary>
    /// Vide le set des touches pass-through en émettant un keyup synthétique pour
    /// chacune. Inoffensif si la touche n'est plus physiquement enfoncée (Windows
    /// ignore proprement). Évite les "stuck keys" côté apps qui suivent l'état
    /// up/down par scancode.
    /// </summary>
    public void ClearPassedThroughKeys()
    {
        // Pendant la suspension, conserver les touches possédées en quarantaine.
        // La reprise sûre envoie leurs relâchements ; un échec ne détruit pas la trace.
        if (IsEmissionSuspended || !FlushInputRecovery()) return;
        var releases = new List<(uint Scan, ushort? Vk, Win32.INPUT Input)>();
        lock (_passedThroughKeysLock)
        {
            foreach (var scan in _passedThroughKeys)
                releases.Add((scan, null, MakeScanCodeInput((ushort)scan, true)));
            foreach (var (scan, vk) in _syntheticVirtualKeyDowns)
                releases.Add((scan, vk, MakeVkInput(vk, 0, true)));
        }
        if (releases.Count == 0) return;
        uint sent = SendInputs(releases.Select(r => r.Input).ToArray());
        // En cas de retour partiel, le contrat ne désigne pas quels événements ont
        // été acceptés. Garder tous les keyups : les répéter est sans effet de saisie.
        if (sent == (uint)releases.Count)
        {
            lock (_passedThroughKeysLock)
            {
                foreach (var release in releases)
                {
                    if (release.Vk is ushort vk)
                    {
                        if (_syntheticVirtualKeyDowns.TryGetValue(release.Scan, out var tracked) && tracked == vk)
                            _syntheticVirtualKeyDowns.Remove(release.Scan);
                    }
                    else _passedThroughKeys.Remove(release.Scan);
                }
            }
        }
    }

    /// <summary>
    /// Consomme toute touche morte en attente dans le buffer du layout Windows.
    /// Appelle ToUnicode deux fois : la première détecte la DK, la seconde la consomme.
    /// Nécessaire pour compenser les DK système (^, ¨, `, ~) de l'AZERTY trad sous-jacent
    /// qui peuvent rester en attente si le hook LL a subi un timeout (>300ms)
    /// ou si l'utilisateur a activé une DK pendant que le remapping était désactivé.
    /// </summary>
    private void FlushSystemDeadKey()
    {
        var buf = new System.Text.StringBuilder(8);
        var keyState = new byte[256];
        int result = _api.ToUnicode(0x20, 0x39, keyState, buf, buf.Capacity, 0);
        if (result < 0)
        {
            // -1 = touche morte détectée, appeler une seconde fois pour la consommer
            _api.ToUnicode(0x20, 0x39, keyState, buf, buf.Capacity, 0);
        }
    }

    /// <summary>
    /// Vérifie si le VK/scancode correspond à une touche morte sur le layout Windows
    /// sous-jacent et consomme l'état DK si c'est le cas.
    /// Appelé avant chaque émission de caractère pour éviter que le buffer DK système
    /// ne s'accumule (ex: si ^ sur AZERTY trad est traité par Windows malgré le hook).
    /// </summary>
    // Audit du 25/09 (M-05) : tampons de CompensateSystemDeadKey, réutilisés à chaque
    // caractère au lieu d'être alloués (368 octets). Le rappel du hook est mono-fil (cf.
    // _isDkCache). Remis à zéro avant usage : l'état porte les bits de Maj et d'AltGr.
    private readonly byte[] _compensateKeyState = new byte[256];
    private readonly System.Text.StringBuilder _compensateBuffer = new(8);

    private void CompensateSystemDeadKey(uint vkCode, uint scanCode)
    {
        var buf = _compensateBuffer;
        var keyState = _compensateKeyState;
        buf.Clear();
        Array.Clear(keyState);
        // Refléter les modificateurs actuels pour détecter correctement les DK
        // (ex: ¨ = Shift+^ sur AZERTY trad)
        if (IsShiftDown) { keyState[0x10] = 0x80; keyState[0xA0] = 0x80; }
        if (IsAltGrDown) { keyState[0xA5] = 0x80; keyState[0xA2] = 0x80; }

        int result = _api.ToUnicode(vkCode, scanCode, keyState, buf, buf.Capacity, 0);
        if (result < 0)
        {
            // C'est une touche morte système — appeler une 2e fois pour consommer
            _api.ToUnicode(vkCode, scanCode, keyState, buf, buf.Capacity, 0);
        }
        // Si result >= 0 et qu'il y avait une DK en attente d'un appel précédent,
        // ToUnicode l'a consommée en combinant — c'est le comportement voulu.
    }

    private static bool IsModifierVk(uint vk) => vk is
        0x10 or 0x11 or 0x12 or 0xA0 or 0xA1 or 0xA2 or 0xA3 or 0xA4 or 0xA5 or VK_LWIN or VK_RWIN;

    /// <summary>
    /// Vrai si la touche annule un coup de couche armé : toute touche qui n'est pas une touche de la
    /// disposition (touche étendue, ou scancode absent de la disposition), sauf les six exceptions.
    /// Elle recouvre les touches sans caractère (flèches, Début, Fin, Page préc./suiv., Inser, Suppr,
    /// Applications, Impr. écran, F1 à F24, Arrêt défil, Pause, Win, volume et multimédia) et les
    /// touches du pavé numérique qui écrivent un caractère (Verr. num allumé : chiffres, + - * / et
    /// séparateur décimal, VK 0x60 à 0x6F), qui sortent leur caractère normalement. Maj, Ctrl, Alt,
    /// AltGr, Verr. maj et Verr. num sont les exceptions : elles préparent la frappe suivante
    /// (majuscule de l'autre alphabet) et n'annulent jamais l'attente.
    /// </summary>
    private bool CancelsOneShot(uint vkCode, uint scanCode, bool isExtended)
    {
        if (vkCode is 0x10 or 0x11 or 0x12 or 0xA0 or 0xA1 or 0xA2 or 0xA3 or 0xA4 or 0xA5
            or VK_CAPITAL or Win32.VK_NUMLOCK)
            return false;
        if (vkCode is VK_LWIN or VK_RWIN)
            return true;
        return isExtended || !_layout.Keys.ContainsKey(scanCode);
    }

    /// <summary>
    /// Un raccourci abandonne sans rien écrire la touche morte armée et le coup de couche
    /// (M1.1 I3). La couche verrouillée n'est pas touchée. Appelé par le chemin des raccourcis
    /// Ctrl, Alt et Win ci-dessous, et par le hook pour les raccourcis qu'il sert lui-même
    /// (recherche, clavier virtuel), qui ne passent jamais par <see cref="ProcessKey"/> :
    /// sans cela l'accent restait armé après Ctrl+Maj+W (audit par frappe au hasard, AFH-2).
    /// </summary>
    internal void AbandonPendingForShortcut()
    {
        bool abandoned = _composition.ActiveDeadKey != null && _composition.Cancel();
        abandoned |= _maintainableLayers.CancelOneShot();
        if (abandoned)
            RaiseStateChanged();
    }

    /// <summary>
    /// Toute touche hors disposition annule le coup de couche armé : la lettre suivante sort en
    /// français, seule la toute prochaine touche peut sortir dans l'autre alphabet (ME-12, constat
    /// C1.5, décisions d'Antoine du 16 novembre 2026 : « Toutes annulent », « Le chiffre annule »).
    /// Seul le coup est annulé : la couche verrouillée et l'attente d'une touche morte seule gardent
    /// leur comportement, et la touche n'est jamais absorbée ni transformée (un chiffre du pavé
    /// numérique sort normalement). Seul le premier appui compte : l'auto-répétition d'une touche
    /// tenue ne défait pas un coup armé depuis (un accord promu par cette même touche).
    /// </summary>
    private void CancelOneShotOnKeyOutsideLayout(uint vkCode, uint scanCode, bool isExtended)
    {
        if (!CancelsOneShot(vkCode, scanCode, isExtended)) return;
        if (_keyDownOwnership.ContainsKey((scanCode, isExtended))) return;
        if (_maintainableLayers.CancelOneShot())
            RaiseStateChanged();
    }

    private bool IsShiftDown => _leftShiftDown || _rightShiftDown;
    // AltGr = Right Alt (envoie aussi un phantom LCtrl)
    // ou Right Ctrl + Left Alt (convention Windows : Ctrl+Alt = AltGr)
    private bool IsAltGrDown => _rightAltDown || (_rightCtrlDown && _leftAltDown);
    private bool IsCtrlDown => _leftCtrlDown || _rightCtrlDown;

    /// <summary>
    /// Met à jour l'état des modificateurs sans traiter la touche.
    /// Appelé par le hook même quand le remapping est désactivé.
    /// </summary>
    public void TrackModifiers(uint vkCode, uint scanCode, uint flags, bool isKeyDown, bool notify = true)
    {
        if (vkCode == Win32.VK_NUMLOCK && isKeyDown)
            _pendingInputRecovery?.CancelNumLockRestoration();

        bool oldShift = IsShiftDown;
        bool oldAltGr = IsAltGrDown;
        bool oldCtrl = IsCtrlDown;
        bool oldAlt = _leftAltDown;

        bool isExtended = (flags & LLKHF_EXTENDED) != 0;
        switch (vkCode)
        {
            case VK_LSHIFT: _leftShiftDown = isKeyDown; break;
            case VK_RSHIFT: _rightShiftDown = isKeyDown; break;
            case VK_LCONTROL: if (!isExtended) _leftCtrlDown = isKeyDown; break;
            case VK_RCONTROL: _rightCtrlDown = isKeyDown; break;
            case VK_LMENU: _leftAltDown = isKeyDown; break;
            case VK_RMENU: _rightAltDown = isKeyDown; break;
            case VK_LWIN: _leftWinDown = isKeyDown; break;
            case VK_RWIN: _rightWinDown = isKeyDown; break;
            case VK_SHIFT:
                if (scanCode == 0x2A) _leftShiftDown = isKeyDown;
                else if (scanCode == 0x36) _rightShiftDown = isKeyDown;
                break;
            case VK_CONTROL:
                if (isExtended) _rightCtrlDown = isKeyDown;
                else _leftCtrlDown = isKeyDown;
                break;
            case VK_MENU:
                if (isExtended) _rightAltDown = isKeyDown;
                else _leftAltDown = isKeyDown;
                break;
        }

        // Le modificateur d'activation d'une couche est consommé tant qu'il reste
        // physiquement enfoncé ; dès son relâchement complet, un nouveau Shift ou
        // AltGr redevient effectif (majuscules, symboles).
        if (!IsShiftDown)
            _suppressShiftForLayer = false;
        if (!IsAltGrDown)
            _suppressAltGrForLayer = false;

        // Notifier si l'état d'un modificateur a changé (pour le clavier virtuel)
        if (notify && (IsShiftDown != oldShift || IsAltGrDown != oldAltGr ||
            IsCtrlDown != oldCtrl || _leftAltDown != oldAlt))
            RaiseStateChanged();
    }

    /// <summary>Vérifie si Ctrl+Shift sont enfoncés (pour le raccourci toggle). Win exclu
    /// pour ne pas capturer les raccourcis système Win+Ctrl+Maj+<touche>.</summary>
    public bool IsToggleShortcut() => IsShiftDown && IsCtrlDown && !IsAltGrDown && !_leftAltDown
        && !_leftWinDown && !_rightWinDown;

    /// <summary>
    /// Audit v1.3.0 P0-5 + v1.3.1 P1-3 : rompt une séquence Alt+Maj ou Ctrl+Maj lors de
    /// l'absorption d'un raccourci global afin que Windows ne bascule pas la disposition système
    /// au relâchement. Utilise le code virtuel non assigné 0xE8 (convention AHK/PowerToys) avec
    /// notre marqueur d'injection, sans incrémenter les compteurs d'émission ni journaliser un
    /// refus UIPI. Reste actif en pause volontaire, sous UserOverride et sous NonFrenchLayout ;
    /// bloqué uniquement sur les suspensions de sécurité/élévation ou un premier plan périmé.
    /// </summary>
    internal void EmitNeutralKeyToPreventLayoutSwitch()
    {
        if (IsNeutralKeyBlocked) return;
        if (_pendingInputRecovery != null && !FlushInputRecovery()) return;
        const ushort VK_UNASSIGNED = 0xE8;
        var inputs = new[]
        {
            MakeVkInput(VK_UNASSIGNED, 0, false),
            MakeVkInput(VK_UNASSIGNED, 0, true),
        };
        bool numLockBefore = (_api.GetKeyState((int)Win32.VK_NUMLOCK) & 1) != 0;
        uint sent = _api.SendInput(inputs);
        if (sent > 0 && sent < inputs.Length)
        {
            _pendingInputRecovery = new InputRecovery(inputs, numLockBefore);
            FlushInputRecovery();
        }
    }

    private bool IsNeutralKeyBlocked
    {
        get
        {
            if (_foregroundMonitor == null) return false;
            if (!_foregroundMonitor.IsTrackingAvailable || _foregroundMonitor.IsWindowStale)
                return true;
            return _foregroundMonitor.CurrentSuspendReason is
                CompatibilitySuspendReason.AntiCheat
                or CompatibilitySuspendReason.RemoteAccess
                or CompatibilitySuspendReason.UnknownForeground
                or CompatibilitySuspendReason.ElevatedForeground;
        }
    }

    /// <summary>Vérifie si les modificateurs tenus correspondent exactement au raccourci configuré.
    /// AltGr réel et Win sont toujours exclus (touches mortes et raccourcis système).
    /// Audit v1.3.0 P1-1 : Ctrl droit + Alt gauche est accepté lorsque le raccourci configuré
    /// demande explicitement Ctrl + Alt.</summary>
    public bool MatchesShortcutModifiers(ShortcutModifiers expected)
    {
        if (!ShortcutModifierRules.IsValid(expected))
            return false;
        bool wantsCtrlAlt = (expected & ShortcutModifiers.Ctrl) != 0 && (expected & ShortcutModifiers.Alt) != 0;
        if (_rightAltDown || (!wantsCtrlAlt && IsAltGrDown) || _leftWinDown || _rightWinDown)
            return false;
        return IsCtrlDown == ((expected & ShortcutModifiers.Ctrl) != 0)
            && IsShiftDown == ((expected & ShortcutModifiers.Shift) != 0)
            && _leftAltDown == ((expected & ShortcutModifiers.Alt) != 0);
    }

    /// <summary>
    /// Verifie si l'evenement correspond a un raccourci configure.
    /// Les lettres/chiffres sont interpretes par position AZERTY Global afin que
    /// Ctrl+Maj+Q reste sur C01 meme si la disposition Windows active est QWERTY.
    /// </summary>
    public bool MatchesShortcutKey(uint shortcutVk, uint eventVk, uint scanCode)
    {
        if (shortcutVk == 0)
            return false;

        if (TryGetLayoutShortcutScancode(shortcutVk, out var expectedScancode))
            return scanCode == expectedScancode;

        return eventVk == shortcutVk;
    }

    private bool TryGetLayoutShortcutScancode(uint vk, out uint scancode)
    {
        scancode = 0;
        char? target = VkToShortcutCharacter(vk);
        if (!target.HasValue)
            return false;

        foreach (var pair in _layout.Keys)
        {
            if (MatchesShortcutCharacter(pair.Value.Base, target.Value) ||
                MatchesShortcutCharacter(pair.Value.Shift, target.Value))
            {
                scancode = pair.Key;
                return true;
            }
        }

        return false;
    }

    private static char? VkToShortcutCharacter(uint vk)
    {
        if (vk >= 0x30 && vk <= 0x39)
            return (char)vk;
        if (vk >= 0x41 && vk <= 0x5A)
            return char.ToLowerInvariant((char)vk);
        return null;
    }

    private static bool MatchesShortcutCharacter(string? value, char target)
    {
        return !string.IsNullOrEmpty(value) &&
            value.Length == 1 &&
            char.ToLowerInvariant(value[0]) == char.ToLowerInvariant(target);
    }

    /// <summary>Gère le raccourci Ctrl+Shift+CapsLock (toggle on/off du remapping).</summary>
    public void HandleToggleShortcut()
    {
        // Ne PAS toucher à _capsLockState — ce raccourci active/désactive le remapping,
        // pas le Caps Lock. Le CapsLock est bloqué dans le hook.
        SubscriberGuard.Raise(ToggleRequested, _host, "KeyMapper.ToggleRequested");
    }

    /// <summary>
    /// Constat EW-1 : un relâchement fait sur le bureau sécurisé (Win+L, Ctrl+Alt+Suppr, UAC)
    /// n'atteint jamais le hook. Le hook appelle cette méthode à chaque appui, avant de tester
    /// ses raccourcis, y compris remappage coupé ou en pause où ProcessKey ne tourne pas.
    /// </summary>
    public void ResyncModifiersWithPhysicalState()
    {
        if (_pendingInputRecovery == null) CleanupStaleModifiers();
    }

    /// <summary>
    /// Resynchronise les modificateurs avec l'état physique réel des touches.
    /// Corrige les modificateurs "collés" quand un keyup est manqué pendant
    /// le traitement d'une séquence SendInput.
    /// </summary>
    private void CleanupStaleModifiers()
    {
        bool changed = false;

        // GetAsyncKeyState : bit 15 = touche physiquement enfoncée maintenant
        if (_leftShiftDown && (_api.GetAsyncKeyState((int)VK_LSHIFT) & 0x8000) == 0)
        { _leftShiftDown = false; changed = true; }
        if (_rightShiftDown && (_api.GetAsyncKeyState((int)VK_RSHIFT) & 0x8000) == 0)
        { _rightShiftDown = false; changed = true; }
        if (_leftCtrlDown && (_api.GetAsyncKeyState((int)VK_LCONTROL) & 0x8000) == 0)
        { _leftCtrlDown = false; changed = true; }
        if (_rightCtrlDown && (_api.GetAsyncKeyState((int)VK_RCONTROL) & 0x8000) == 0)
        { _rightCtrlDown = false; changed = true; }
        if (_leftAltDown && (_api.GetAsyncKeyState((int)VK_LMENU) & 0x8000) == 0)
        { _leftAltDown = false; changed = true; }
        if (_rightAltDown && (_api.GetAsyncKeyState((int)VK_RMENU) & 0x8000) == 0)
        { _rightAltDown = false; changed = true; }
        // Win : resync silencieuse (pas d'impact UI, mais conditionne IsToggleShortcut
        // et le pass-through Win+<touche> dans ProcessKey)
        if (_leftWinDown && (_api.GetAsyncKeyState((int)VK_LWIN) & 0x8000) == 0)
            _leftWinDown = false;
        if (_rightWinDown && (_api.GetAsyncKeyState((int)VK_RWIN) & 0x8000) == 0)
            _rightWinDown = false;

        if (changed)
            RaiseStateChanged();
    }

    /// <summary>
    /// Traite un événement clavier. Retourne true si la touche a été gérée
    /// (et doit être bloquée), false sinon (laisser passer).
    /// </summary>
    private readonly Dictionary<(uint Scan, bool Extended), bool> _keyDownOwnership = new();

    // Appuis de _keyDownOwnership antérieurs au dernier passage par un écran sécurisé, un
    // verrouillage ou un décrochage du hook : leur relâche a pu se perdre. Un nouvel appui de
    // la touche est neuf ; une relâche tardive garde la décision de l'ancien appui (M1.4 I4).
    private readonly HashSet<(uint Scan, bool Extended)> _staleKeyDowns = new();

    /// <summary>
    /// Oublie les appuis en cours : à appeler à chaque passage par un écran sécurisé
    /// (Ctrl+Alt+Suppr, UAC, écran de verrouillage), une ouverture de session ou un hook
    /// décroché, où les relâches n'atteignent pas le hook. Sans cela, l'appui suivant d'une
    /// touche dont la relâche s'est perdue passait pour une répétition et rejouait l'ancienne
    /// décision (audit par frappe au hasard, AFH-4 ; décision d'Antoine du 16 novembre 2026,
    /// « Corriger »). Le déclencheur de couche en attente est abandonné sans armer de coup.
    /// </summary>
    /// <param name="pressedBeforeTransition">
    /// Vrai pour une touche (scancode, étendue) dont le dernier appui précède le passage ;
    /// null : toutes. Une touche tapée après le passage, traitée avant son avis, reste en cours.
    /// </param>
    public void ForgetHeldKeys(Func<(uint Scan, bool Extended), bool>? pressedBeforeTransition = null)
    {
        foreach (var key in _keyDownOwnership.Keys)
            if (pressedBeforeTransition == null || pressedBeforeTransition(key))
                _staleKeyDowns.Add(key);
        if (_maintainableLayers.PendingTriggerScanCode is uint trigger &&
            (pressedBeforeTransition == null || pressedBeforeTransition((trigger, false))) &&
            _maintainableLayers.AbandonPendingTrigger())
            RaiseStateChanged();
    }

    /// <summary>
    /// M1.5 I4 (1.3.0) : l'état de suspension est lu une seule fois par frappe. Le contexte
    /// d'émission (mode du premier plan et HKL) est pris à l'entrée et sert à toutes les
    /// gardes et émissions de l'appel : un premier plan qui change au milieu ne peut plus
    /// rendre la touche absorbée sans émission (frappe perdue) ni transmise après émission
    /// (doublon). Le changement est vu à la frappe suivante. Un appel imbriqué (rappel de
    /// l'hôte pendant la frappe) garde l'instantané de l'appel extérieur.
    /// </summary>
    public bool ProcessKey(uint vkCode, uint scanCode, uint flags, bool isKeyDown)
    {
        if (_keyEmitContext != null)
            return ProcessKeyWithContext(vkCode, scanCode, flags, isKeyDown);
        _keyEmitContext = LiveEmitContext();
        try { return ProcessKeyWithContext(vkCode, scanCode, flags, isKeyDown); }
        finally { _keyEmitContext = null; }
    }

    private (CompatibilityMode Mode, IntPtr Hkl)? _keyEmitContext;

    private (CompatibilityMode Mode, IntPtr Hkl) LiveEmitContext() =>
        _foregroundMonitor?.GetEmitContext() ?? (CompatibilityMode.Default, IntPtr.Zero);

    /// <summary>L'instantané de la frappe en cours, sinon une lecture fraîche (appel hors hook).</summary>
    private (CompatibilityMode Mode, IntPtr Hkl) EmitContext() => _keyEmitContext ?? LiveEmitContext();

    private bool ProcessKeyWithContext(uint vkCode, uint scanCode, uint flags, bool isKeyDown)
    {
        var key = (scanCode, (flags & LLKHF_EXTENDED) != 0);
        if (_staleKeyDowns.Remove(key) && isKeyDown)
            _keyDownOwnership.Remove(key);
        if (IsEmissionSuspended)
        {
            ArbitratePendingDeadKeyWhileSuspended();
            TrackPassThroughKey(scanCode, flags, isKeyDown);
            return false;
        }
        bool hadDown = _keyDownOwnership.TryGetValue(key, out bool consumed);
        // Répétition du déclencheur de couche tenu : la décision de l'appui initial suffit.
        // Rejouer ProcessKeyCore après le relâchement du modificateur d'activation lirait la
        // touche sans Maj (étoile émise, ou scancode périmé dans _passedThroughKeys).
        if (isKeyDown && hadDown && consumed && !key.Item2 &&
            _maintainableLayers.PendingTriggerScanCode == scanCode)
        {
            SubscriberGuard.Raise(KeyDecided, new KeyDecision(scanCode, true, string.Empty), _host, "KeyMapper.KeyDecided");
            return true;
        }
        bool recording = isKeyDown && KeyDecided != null;
        if (recording)
        {
            _keyEmitted.Clear();
            _recordingKey = true;
        }
        bool handled;
        try { handled = ProcessKeyCore(vkCode, scanCode, flags, isKeyDown); }
        finally { _recordingKey = false; }
        if (isKeyDown)
        {
            // Chaque répétition garde la décision de l'appui initial.
            if (hadDown) handled = consumed;
            _keyDownOwnership[key] = handled;
        }
        else
        {
            // La relâche suit la décision de l'appui (M1.4 I3 et I4), pas les modificateurs du
            // moment : ProcessKeyCore a fait ses nettoyages (touche virtuelle relâchée, trace
            // de passage), mais un appui absorbé puis Ctrl, Alt ou Win enfoncé, ou AltGr
            // relâché, laissait partir sa relâche seule vers l'application (audit par frappe
            // au hasard, AFH-1).
            if (hadDown) handled = consumed;
            _keyDownOwnership.Remove(key);
        }
        if (recording)
            SubscriberGuard.Raise(KeyDecided, new KeyDecision(scanCode, handled, _keyEmitted.ToString()), _host, "KeyMapper.KeyDecided");
        return handled;
    }

    internal void TrackPassThroughKey(uint scanCode, uint flags, bool isKeyDown)
    {
        var key = (scanCode, (flags & LLKHF_EXTENDED) != 0);
        _staleKeyDowns.Remove(key);   // l'appui ou la relâche remplace la trace périmée
        if (isKeyDown) _keyDownOwnership[key] = false;
        else _keyDownOwnership.Remove(key);
        // La cible suspendue peut différer de celle qui a reçu l'ancien down.
        // Conserver les relâchements de secours jusqu'à une reprise sûre.
    }

    private bool ProcessKeyCore(uint vkCode, uint scanCode, uint flags, bool isKeyDown)
    {
        // Suspendu : conserver les relâchements jusqu'à la reprise sûre.
        if (IsEmissionSuspended) return false;
        bool isExtended = (flags & LLKHF_EXTENDED) != 0;

        // Les modificateurs sont déjà trackés par TrackModifiers() en amont dans le hook.
        // Ici on les laisse simplement passer sans les bloquer.
        switch (vkCode)
        {
            case VK_LSHIFT: case VK_RSHIFT: case VK_SHIFT:
            case VK_LCONTROL: case VK_RCONTROL: case VK_CONTROL:
            case VK_LMENU: case VK_RMENU: case VK_MENU:
                return false;
            case VK_LWIN: case VK_RWIN:
                // Win seule : n'écrit rien, annule le coup de couche. Win + touche : la touche
                // suivante l'annule aussi (bloc des raccourcis plus bas).
                if (isKeyDown)
                    CancelOneShotOnKeyOutsideLayout(vkCode, scanCode, isExtended);
                return false;
        }

        // Finaliser les keydowns déjà absorbés avant de bloquer une nouvelle émission.
        if (!isKeyDown)
        {
            bool released = TryReleaseSyntheticVirtualKey(scanCode);
            bool triggerEnded = _maintainableLayers.EndTrigger(scanCode);
            if (released || triggerEnded)
                return !_keyDownOwnership.TryGetValue((scanCode, isExtended), out bool consumed) || consumed;
        }
        if (!FlushInputRecovery())
        {
            var key = (scanCode, isExtended);
            if (_keyDownOwnership.TryGetValue(key, out bool consumed))
                return consumed; // Absorber les répétitions/keyup d'un down absorbé.
            if (!isKeyDown)
            {
                lock (_passedThroughKeysLock)
                    if (_passedThroughKeys.Remove(scanCode)) return false;
                return !isExtended && _layout.Keys.ContainsKey(scanCode);
            }
            return false; // Un nouveau down physique passe ; son keyup reste associé.
        }

        // Resynchroniser _capsLockState avec l'etat Caps Lock systeme avant traitement.
        // Sans cela, une desynchro (RequestCapsLockOff inject ignore par le hook mais
        // executed par Windows, focus change pendant un toggle, app externe modifiant
        // Caps Lock) peut faire passer une frappe en majuscule via le pass-through
        // alors que GetOutput utilise un _capsLockState=false desynchros. Bug observe
        // en transition entre exos du LearningModule (Verr.Maj. Windows reste ON apres
        // ex2 mais _capsLockState interne passe a OFF -> J en majuscule au debut ex3).
        bool actualCaps = (_api.GetKeyState(0x14) & 0x0001) != 0;
        if (_capsLockState != actualCaps && vkCode != VK_CAPITAL)
        {
            _capsLockState = actualCaps;
            RaiseStateChanged();
        }

        // Resynchroniser les modificateurs uniquement pour les touches non-modificateur.
        // Ne PAS appeler pendant un événement modificateur : le hook fire AVANT que
        // GetAsyncKeyState ne reflète le nouvel état, ce qui effacerait le modificateur
        // que TrackModifiers vient de positionner.
        CleanupStaleModifiers();

        // Garde : si des keyup ont été manqués, le HashSet grandit sans limite.
        // 20 touches simultanées est physiquement impossible — vider le set,
        // en émettant des keyup synthétiques pour éviter des stuck keys côté apps.
        bool overflow;
        lock (_passedThroughKeysLock) overflow = _passedThroughKeys.Count + _syntheticVirtualKeyDowns.Count > 20;
        if (overflow)
            ClearPassedThroughKeys();

        // Caps Lock : tracker l'état interne
        // Note : Ctrl+Shift+CapsLock (toggle on/off) est géré en amont dans le hook
        // et n'atteint jamais ProcessKey.
        if (vkCode == VK_CAPITAL)
        {
            if (isKeyDown)
            {
                _capsLockState = !_capsLockState;
                RaiseStateChanged();
            }
            return false; // Laisser Windows gérer la LED
        }

        // Échap : le premier appui déverrouille la couche du processus et est absorbé.
        if (vkCode == VK_ESCAPE && _maintainableLayers.HandleEscape(isKeyDown))
            return true;

        // Backspace : annuler la touche morte / couche ponctuelle active et laisser passer
        if (vkCode == 0x08 && isKeyDown)
        {
            bool compositionCancelled = _composition.Cancel();
            bool oneShotCancelled = _maintainableLayers.CancelOneShot();
            if (compositionCancelled || oneShotCancelled)
            {
                RaiseStateChanged();
                return false; // Laisser Windows traiter le Backspace normalement
            }
        }

        // Entrée (principale ou pavé numérique) et Tab : annuler la touche morte armée
        // et laisser passer la touche. Sans cela l'accent restait en attente et
        // s'accolait au premier caractère de la ligne ou du champ suivant. Le coup de couche
        // (grec d'une lettre) suit la même règle : après Entrée ou Tab la lettre suivante sort
        // en français, plus en grec (ME-12, constat C1.5, décision d'Antoine du 16 novembre 2026).
        // La couche verrouillée n'est pas touchée.
        if ((vkCode == 0x0D || vkCode == 0x09) && isKeyDown)
        {
            bool compositionCancelled = _composition.Cancel();
            bool oneShotCancelled = _maintainableLayers.CancelOneShot();
            if (compositionCancelled || oneShotCancelled)
            {
                RaiseStateChanged();
                return false;
            }
        }

        // Toute autre touche hors disposition (flèches, Début, Fin, Page préc./suiv., Inser, Suppr,
        // Applications, Impr. écran, F1 à F24, Arrêt défil, Pause, volume et multimédia, pavé
        // numérique qui écrit un caractère) annule le coup de couche de la même façon, sans
        // l'absorber ni la transformer, et sans toucher à la touche morte.
        if (isKeyDown)
            CancelOneShotOnKeyOutsideLayout(vkCode, scanCode, isExtended);

        // Échap ou raccourci (Ctrl, Alt ou Win + touche) : la touche morte armée est abandonnée
        // sans rien écrire, et la touche suit son chemin habituel (remappage Ctrl compris).
        // Sans cela, après « ^ » puis Ctrl+X ou Échap, l'accent restait en attente et
        // s'accolait à la lettre suivante (audit 09/11, E15). La couche ponctuelle (grec d'un coup,
        // armée pour une seule lettre) suit la même règle : un raccourci annule toute composition
        // en attente, sans quoi la lettre suivante sortait en grec après un copier-coller (audit
        // de régression 10/11, RA3, décision d'Antoine). La couche verrouillée n'est pas touchée.
        if (isKeyDown && !IsModifierVk(vkCode) &&
            (vkCode == VK_ESCAPE || (IsCtrlDown && !IsAltGrDown) || (_leftAltDown && !_rightCtrlDown) ||
             _leftWinDown || _rightWinDown))
        {
            AbandonPendingForShortcut();
        }

        // Une répétition déjà transmise reste physique. Backspace et Échap ont
        // néanmoins pu annuler un nouvel état de composition ci-dessus.
        if (isKeyDown && _keyDownOwnership.TryGetValue((scanCode, isExtended), out bool previouslyConsumed) &&
            !previouslyConsumed)
            return false;

        // Toute autre frappe pendant un déclencheur en attente consomme l'accord
        // comme un appui simple : un one-shot pour cette frappe, rien au-delà.
        // Y compris quand la frappe part en raccourci (Ctrl, Alt, touches
        // étendues) : sinon le relâchement armerait un one-shot non demandé —
        // celui de l'accord est repris par EndTrigger s'il n'a pas servi.
        if (isKeyDown && _maintainableLayers.PendingTriggerScanCode is uint pendingTrigger &&
            pendingTrigger != scanCode)
        {
            _maintainableLayers.PromotePendingTriggerToOneShot();
        }

        // Touches étendues (pavé numérique /, Enter, flèches, etc.) : laisser passer
        if (isExtended)
            return false;

        // Si Alt gauche est enfoncé SANS Right Ctrl → raccourcis système (Alt+Tab, Alt+F4, etc.)
        // Note : Right Ctrl + Left Alt = AltGr simulé → ne PAS laisser passer
        if (_leftAltDown && !_rightCtrlDown)
            return false;

        // Si une touche Windows est enfoncée → raccourcis système (Win+., Win+V, Win+chiffre…) :
        // laisser passer keydown ET keyup sans remapping (même convention que Alt ci-dessus).
        if (_leftWinDown || _rightWinDown)
            return false;

        if (!isKeyDown && _keyDownOwnership.TryGetValue((scanCode, isExtended), out bool downConsumed) && !downConsumed)
        {
            lock (_passedThroughKeysLock) _passedThroughKeys.Remove(scanCode);
            return false;
        }

        // Si Ctrl (gauche OU droit) est enfoncé SANS AltGr → remapper les raccourcis Ctrl+touche
        // Ex: Ctrl+A doit fonctionner selon la position AZERTY Global, pas le layout Windows
        // Exclut : AltGr réel (RAlt + phantom LCtrl) et AltGr simulé (RCtrl + LAlt)
        if (IsCtrlDown && !IsAltGrDown)
        {
            if (!_layout.Keys.TryGetValue(scanCode, out var ctrlKeyDef))
                return false;

            // Obtenir le caractère de base (sans modificateurs) pour trouver le VK
            var baseChar = ctrlKeyDef.Base;
            if (baseChar == null || baseChar.Length == 0 || baseChar.StartsWith("dk_", StringComparison.Ordinal))
                return false;

            // Lettre A-Z → VK 0x41-0x5A
            char c = char.ToUpperInvariant(baseChar[0]);
            if (c >= 'A' && c <= 'Z')
            {
                // Si la touche physique produit déjà ce VK sur le layout natif,
                // pass-through pour préserver le scancode (apps qui bindent par
                // position physique : GLFW, SDL, DirectInput — ex Ctrl+A drop dans Minecraft).
                var hkl = GetTargetKeyboardLayout();
                if (hkl != IntPtr.Zero && _api.MapVirtualKeyExW(scanCode, 1, hkl) == c)
                    return false;
                SendVirtualKey(scanCode, (ushort)c, isKeyDown);
                return true;
            }

            // Chiffre 0-9 → VK 0x30-0x39
            if (c >= '0' && c <= '9')
            {
                var hkl = GetTargetKeyboardLayout();
                if (hkl != IntPtr.Zero && _api.MapVirtualKeyExW(scanCode, 1, hkl) == c)
                    return false;
                SendVirtualKey(scanCode, (ushort)c, isKeyDown);
                return true;
            }

            // En AZERTY, les chiffres sont souvent en couche Shift — vérifier aussi
            var shiftChar = ctrlKeyDef.Shift;
            if (shiftChar != null && shiftChar.Length > 0 && !shiftChar.StartsWith("dk_", StringComparison.Ordinal))
            {
                char sc = shiftChar[0];
                if (sc >= '0' && sc <= '9')
                {
                    var hkl = GetTargetKeyboardLayout();
                    if (hkl != IntPtr.Zero && _api.MapVirtualKeyExW(scanCode, 1, hkl) == sc)
                        return false;
                    SendVirtualKey(scanCode, (ushort)sc, isKeyDown);
                    return true;
                }
            }

            // Autres caractères : utiliser VkKeyScanExW pour trouver le VK
            // dans le layout Windows actif (fonctionne pour -, =, [, ], etc.)
            var targetHkl = GetTargetKeyboardLayoutOrCurrent();
            short vkResult = targetHkl != IntPtr.Zero ? _api.VkKeyScanExW(baseChar[0], targetHkl) : (short)-1;
            if (vkResult != -1)
            {
                byte vk = (byte)(vkResult & 0xFF);
                byte mods = (byte)((vkResult >> 8) & 0xFF);
                // N'utiliser que si aucun modificateur supplémentaire n'est requis
                // (sinon le VK correspondrait à une autre touche sur le layout Windows).
                // Passe-droit si la touche physique porte déjà ce VK (préserve wScan, A8).
                if (vk != 0 && mods == 0)
                {
                    var hkl = GetTargetKeyboardLayout();
                    if (hkl != IntPtr.Zero && _api.MapVirtualKeyExW(scanCode, 1, hkl) == vk)
                        return false;
                    SendVirtualKey(scanCode, vk, isKeyDown);
                    return true;
                }
            }

            // Pas de VK trouvé — laisser passer l'original
            return false;
        }

        // Ne traiter que les keydown pour l'émission de caractères.
        // Bloquer les keyup des touches remappées, mais laisser passer celles en pass-through.
        if (!isKeyDown)
        {
            bool wasPassedThrough;
            lock (_passedThroughKeysLock) wasPassedThrough = _passedThroughKeys.Remove(scanCode);
            if (wasPassedThrough)
                return false; // Laisser passer le keyup (touche identique au layout natif)
            return _layout.Keys.ContainsKey(scanCode);
        }

        // Chercher la touche dans le layout
        if (!_layout.Keys.TryGetValue(scanCode, out var keyDef))
            return false;

        // Détecter les trois déclencheurs avec les modificateurs physiques bruts.
        // La touche morte classique reste inchangée lorsque la fonctionnalité est off.
        // Win enfoncé = raccourci système : jamais un déclencheur de couche.
        string? triggerOutput = keyDef.GetOutput(IsShiftDown, IsAltGrDown, _capsLockState);
        if (isKeyDown && _composition.ActiveDeadKey == null && !_leftWinDown && !_rightWinDown &&
            triggerOutput != null &&
            Array.IndexOf(MaintainableLayerManager.SupportedLayers, triggerOutput) >= 0 && // M-05 : ordinal, sans LINQ
            _maintainableLayers.BeginTrigger(triggerOutput, scanCode))
        {
            _suppressShiftForLayer |= IsShiftDown;
            _suppressAltGrForLayer |= IsAltGrDown;
            return true;
        }

        // Compensation DK système : si cette touche est une touche morte sur le layout
        // Windows sous-jacent (ex: ^ ou ¨ sur AZERTY trad), consommer l'état DK avant
        // de traiter notre propre logique. Cela évite qu'un état résiduel (dû à un
        // timeout du hook LL ou à une désactivation temporaire) ne corrompe la suite.
        CompensateSystemDeadKey(vkCode, scanCode);

        // Obtenir le caractère selon les modificateurs, en neutralisant celui qui a
        // servi à activer la couche tant qu'il n'a pas été physiquement relâché.
        bool effectiveShift = IsShiftDown && !_suppressShiftForLayer;
        bool effectiveAltGr = IsAltGrDown && !_suppressAltGrForLayer;
        string? output = keyDef.GetOutput(effectiveShift, effectiveAltGr, _capsLockState);

        if (output == null || output == "")
        {
            // Touche sans caractère à ce niveau (ex. Maj+AltGr+S) : comme toute touche sans
            // caractère, elle annule le coup de couche (M1.2 I5, « Toutes annulent », audit par
            // frappe au hasard AFH-5). La touche morte et la couche verrouillée ne bougent pas.
            if (_maintainableLayers.CancelOneShot())
                RaiseStateChanged();
            // Audit v1.3.0 P1-1 : sous AltGr, la couche est volontairement clairsemée pour limiter
            // les conflits Ctrl+Alt. Si la disposition Windows sous-jacente ne produit aucun
            // caractère sur cette touche avec AltGr, la laisser passer pour préserver les raccourcis.
            if (effectiveAltGr && !NativeLayoutProducesCharOnAltGr(vkCode, scanCode, effectiveShift))
                return false;
            return true; // Bloquer pour éviter qu'un caractère parasite du layout Windows ne sorte
        }

        // Couche ponctuelle ou verrouillée. Les tables des touches mortes
        // restent l'unique source de transformation. Win enfoncé = raccourci système :
        // laisser la touche suivre le chemin ordinaire (pass-through), sinon Win+E
        // serait remplacé par un caractère de couche.
        var layerState = _maintainableLayers.CurrentState;
        if (layerState.IsActive && !_leftWinDown && !_rightWinDown &&
            _composition.ActiveDeadKey == null && !output.StartsWith("dk_", StringComparison.Ordinal))
        {
            var layer = _layout.DeadKeys.GetValueOrDefault(layerState.LayerId!);
            bool oneShot = layerState.Mode == MaintainableLayerMode.OneShot;

            if (output == " " && !oneShot)
            {
                EmitText(" ");
                return true;
            }

            string? transformed = layer?.Apply(output);
            if (transformed != null)
            {
                EmitText(transformed);
            }
            else if (oneShot)
            {
                var isolated = layer?.GetIsolated();
                if (isolated != null)
                    EmitText(isolated);
                EmitText(output);
            }
            else
            {
                // Touche non mappée : sortie AZERTY Global ordinaire, couche conservée.
                EmitText(output);
            }

            if (oneShot)
                _maintainableLayers.ConsumeOneShot();
            return true;
        }

        // La composition est pure et portable ; l'émission reste dans l'adaptateur Windows.
        if (output.StartsWith("dk_", StringComparison.Ordinal) || _composition.ActiveDeadKey != null)
        {
            if (IsEmissionSuspended)
            {
                // Filet : depuis M1.5 I4, l'instantane de la frappe ne change pas pendant
                // l'appel ; seule une pause volontaire posee entre-temps (EmissionPaused)
                // arrive ici. Consommer detruirait la touche morte pour une emission qui
                // n'aura pas lieu : le caractere disparaitrait entierement. Meme traitement
                // que la garde d'entree, pour que les deux chemins suspendus se ressemblent.
                ArbitratePendingDeadKeyWhileSuspended();
                TrackPassThroughKey(scanCode, flags, isKeyDown);
                return false;
            }

            var result = _composition.Process(output);
            // Une seule attente à la fois : la touche morte qui arme une composition annule le
            // coup de couche en cours, la lettre suivante est alors une lettre française accentuée
            // (ME-12, constat C1.1, décision d'Antoine du 16 novembre 2026). Après une composition
            // déjà armée, il n'y a plus de coup à annuler : ce garde ne coûte rien.
            if (output.StartsWith("dk_", StringComparison.Ordinal) && _composition.ActiveDeadKey != null)
                _maintainableLayers.CancelOneShot();
            if (result.Text.Length > 0)
                EmitText(result.Text);
            if (result.StateChanged)
                RaiseStateChanged();
            return true;
        }

        // Caractère normal — si le layout Windows natif produit le même caractère,
        // laisser passer la touche originale (compatibilité jeux/DirectInput)
        if (CanPassThrough(vkCode, scanCode, output, keyDef, effectiveShift, effectiveAltGr))
        {
            lock (_passedThroughKeysLock) _passedThroughKeys.Add(scanCode);
            return false;
        }

        EmitText(output);
        return true;
    }

    /// <summary>
    /// Vérifie si le layout Windows natif produit le même caractère pour ce scancode.
    /// Si oui, on peut laisser passer la touche originale (compatibilité jeux).
    /// </summary>
    private bool CanPassThrough(uint vkCode, uint scanCode, string output, KeyDefinition keyDef,
        bool effectiveShift, bool effectiveAltGr)
    {
        // Le système lit les modificateurs physiques : si l'un d'eux est neutralisé (celui qui
        // a activé une couche, tenu), la touche native sortirait un autre caractère (A, pas a).
        if (effectiveShift != IsShiftDown || effectiveAltGr != IsAltGrDown) return false;

        // Seulement pour les caractères simples, pas AltGr (qui produit des chars spéciaux).
        if (output.Length != 1 || effectiveAltGr) return false;

        char outChar = output[0];
        char upper = char.ToUpperInvariant(outChar);
        if (upper >= 'A' && upper <= 'Z' && vkCode == upper)
            return true;
        if (outChar == ' ' && vkCode == 0x20) // VK_SPACE
            return true;

        // Pas de pass-through avec Caps Lock pour les autres touches : le Smart Caps Lock
        // d'AZERTY Global diffère du comportement Windows natif sur la rangée numérique.
        if (_capsLockState) return false;

        // VK correspondant à ce scancode sur le layout Windows de la fenêtre cible.
        // Le layout du thread app peut différer du foreground (ex: app AZERTY, cible QWERTY).
        var hkl = GetTargetKeyboardLayout();
        if (hkl == IntPtr.Zero) return false;
        uint vk = _api.MapVirtualKeyExW(scanCode, 1, hkl); // MAPVK_VSC_TO_VK
        if (vk == 0) return false;

        // VK+mods qui produisent notre caractère sur le layout Windows
        short vkForChar = _api.VkKeyScanExW(output[0], hkl);
        if (vkForChar == -1) return false;

        byte charVk = (byte)(vkForChar & 0xFF);
        byte charMods = (byte)((vkForChar >> 8) & 0xFF);

        // Même VK et mêmes modificateurs → le layout Windows produit le même caractère
        bool needsShift = (charMods & 1) != 0;
        bool needsCtrl = (charMods & 2) != 0;
        bool needsAlt = (charMods & 4) != 0;

        // Si base == shift sur la touche AZ Global, le Shift est non-pertinent pour
        // sa sortie : on autorise le pass-through quel que soit son état (cas de la
        // barre d'espace, qui produit ' ' aussi bien sans qu'avec Shift — sinon
        // sprinter en maintenant Shift cassait le keydown VK_SPACE en jeu).
        bool shiftIrrelevant = keyDef.Base != null && keyDef.Base == keyDef.Shift;

        return charVk == (byte)vk
            && (shiftIrrelevant || needsShift == effectiveShift)
            && !needsCtrl && !needsAlt;
    }

    private readonly byte[] _altGrProbeState = new byte[256];
    private readonly System.Text.StringBuilder _altGrProbeBuf = new(8);

    /// <summary>
    /// Audit v1.3.0 P1-1 : vérifie sans modifier l'état des touches mortes (drapeau 0x04)
    /// si le layout Windows sous-jacent produit un caractère ou une touche morte sur cette
    /// touche avec AltGr. Rend true dans le doute (HKL inconnu) pour ne rien laisser fuir.
    /// </summary>
    private bool NativeLayoutProducesCharOnAltGr(uint vkCode, uint scanCode, bool shift)
    {
        var hkl = GetTargetKeyboardLayout();
        if (hkl == IntPtr.Zero) return true;
        Array.Clear(_altGrProbeState);
        _altGrProbeState[0x11] = 0x80; // VK_CONTROL
        _altGrProbeState[0x12] = 0x80; // VK_MENU
        _altGrProbeState[0xA2] = 0x80; // VK_LCONTROL
        _altGrProbeState[0xA5] = 0x80; // VK_RMENU
        if (shift) { _altGrProbeState[0x10] = 0x80; _altGrProbeState[0xA0] = 0x80; }
        _altGrProbeBuf.Clear();
        int r = _api.ToUnicodeEx(vkCode, scanCode, _altGrProbeState, _altGrProbeBuf, _altGrProbeBuf.Capacity, 0x04, hkl);
        return r != 0;
    }

    private IntPtr GetTargetKeyboardLayout()
    {
        var (_, hkl) = EmitContext();
        return hkl;
    }

    private IntPtr GetTargetKeyboardLayoutOrCurrent()
    {
        var hkl = GetTargetKeyboardLayout();
        return hkl != IntPtr.Zero ? hkl : _api.GetKeyboardLayout(0);
    }

    /// <summary>
    /// Envoie un virtual key (pour les raccourcis Ctrl+lettre).
    /// Le Ctrl est déjà enfoncé par l'utilisateur, on envoie juste la lettre remappée.
    /// </summary>
    private bool TryReleaseSyntheticVirtualKey(uint scanCode)
    {
        ushort vk;
        lock (_passedThroughKeysLock)
        {
            if (!_syntheticVirtualKeyDowns.TryGetValue(scanCode, out vk))
                return false;
        }

        if (SendVirtualKeyInput(vk, false) == 1)
        {
            lock (_passedThroughKeysLock) _syntheticVirtualKeyDowns.Remove(scanCode);
        }
        return true;
    }

    private void SendVirtualKey(uint scanCode, ushort vk, bool keyDown)
    {
        lock (_passedThroughKeysLock)
        {
            if (keyDown)
                _syntheticVirtualKeyDowns[scanCode] = vk;
            else
                _syntheticVirtualKeyDowns.Remove(scanCode);
        }

        SendVirtualKeyInput(vk, keyDown);
    }

    private uint SendVirtualKeyInput(ushort vk, bool keyDown)
    {
        var input = new Win32.INPUT
        {
            type = INPUT_KEYBOARD,
            u = new Win32.INPUTUNION
            {
                ki = new Win32.KEYBDINPUT
                {
                    wVk = vk,
                    wScan = 0,
                    dwFlags = keyDown ? 0u : KEYEVENTF_KEYUP,
                    time = 0,
                    dwExtraInfo = KeyboardHook.INJECTED_FLAG
                }
            }
        };
        return SendInputs(new[] { input });
    }

    /// <summary>
    /// Émet une chaîne de caractères vers la fenêtre active.
    /// Dispatch selon le mode foreground :
    /// - Default → KEYEVENTF_UNICODE (comportement v0.9.6)
    /// - NativeCombo → combo native via VkKeyScanExW + Alt+code fallback
    /// - DisabledAntiCheat → aucune émission, y compris les appels hors hook.
    /// Tous les events d'une chaîne sont concaténés en un INPUT[] global puis envoyés
    /// en un seul SendInput pour atomicité (cf. plan v0.9.7 § Limites SendInput).
    /// </summary>
    public void EmitText(string text) => TryEmitText(text);

    // Audit du 25/09 (M-05) : liste de construction des événements, réutilisée au lieu d'une
    // List(16 × longueur) par émission. Prise puis rendue : un appel imbriqué ou concurrent
    // reçoit la sienne. SendInput reçoit toujours un tableau exact (ToArray) : InputRecovery
    // le garde, et l'API de test le copie.
    private List<Win32.INPUT>? _emitInputs = new();

    /// <summary>Rapporte les événements acceptés par Windows, sans réessayer un lot partiel.</summary>
    public TextEmissionResult TryEmitText(string text)
    {
        if (IsEmissionSuspended || !FlushInputRecovery()) return new(0, 0, Blocked: true);
        // Audit sécu 2026-05 SEV-A2-05 : lecture atomique single-shot du snapshot
        // ForegroundMonitor. Évite race mode/hkl discordants pendant alt-tab.
        var (mode, hkl) = EmitContext();

        var inputs = Interlocked.Exchange(ref _emitInputs, null) ?? new List<Win32.INPUT>(text.Length * 16);
        try
        {
            return BuildAndSendText(text, mode, hkl, inputs);
        }
        finally
        {
            inputs.Clear();
            _emitInputs = inputs;
        }
    }

    /// <summary>
    /// Audit v1.3.1 P1-1 : émission explicite d'un caractère choisi dans la recherche.
    /// Sous <c>UserOverride</c> ou <c>NonFrenchLayout</c> (hors pause, sécurité, élévation ou
    /// cliché périmé), injecte directement en Unicode au lieu de renvoyer <c>Blocked</c>.
    /// </summary>
    public TextEmissionResult TryEmitSearchText(string text)
    {
        if (EmissionPaused || IsNeutralKeyBlocked)
            return new(0, 0, Blocked: true);
        var reason = _foregroundMonitor?.CurrentSuspendReason ?? CompatibilitySuspendReason.None;
        if (reason is CompatibilitySuspendReason.UserOverride or CompatibilitySuspendReason.NonFrenchLayout)
        {
            if (!FlushInputRecovery()) return new(0, 0, Blocked: true);
            var inputs = Interlocked.Exchange(ref _emitInputs, null) ?? new List<Win32.INPUT>(text.Length * 4);
            try
            {
                return BuildAndSendText(text, CompatibilityMode.Default, IntPtr.Zero, inputs,
                    allowUserOrLayoutSuspension: true);
            }
            finally
            {
                inputs.Clear();
                _emitInputs = inputs;
            }
        }
        return TryEmitText(text);
    }

    /// <summary>Corps de <see cref="TryEmitText"/> : les événements de <paramref name="text"/>
    /// dans <paramref name="inputs"/> (vide), puis un seul SendInput.</summary>
    private TextEmissionResult BuildAndSendText(string text, CompatibilityMode mode, IntPtr hkl,
        List<Win32.INPUT> inputs, bool allowUserOrLayoutSuspension = false)
    {
        // ME-06 (suite) : pour un lot partiel, le décompte d'événements au début de chaque caractère
        // dit quels caractères ont commencé à partir. Tenu seulement quand une décision est attendue.
        List<(int Events, int Chars)>? boundaries = _recordingKey ? new() : null;
        for (int i = 0; i < text.Length; i++)
        {
            boundaries?.Add((inputs.Count, i));
            char c = text[i];
            // Surrogate pair → fallback Unicode (Alt+code ne couvre pas > 0xFFFF)
            if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                BuildUnicodeInputs(c, text[++i], inputs);
                continue;
            }
            if (char.IsSurrogate(c))
                continue; // Surrogate orphelin invalide : ne rien émettre.

            if (mode == CompatibilityMode.NativeCombo && hkl != IntPtr.Zero)
            {
                // Tenter combo native ; si caractère inaccessible sur layout natif → Alt+code
                // seulement si le caractère est ASCII ou si la page ANSI système est Windows-1252
                // (audit v1.3.0 P1-2 : sous une autre page ANSI, Alt+0XXX produirait du mojibake).
                if (!BuildNativeComboInputs(c, hkl, inputs))
                {
                    if (TryGetWindows1252AltCode(c, out int altCode) && (altCode < 128 || _api.GetAcp() == 1252))
                        BuildAltCodeInputs(altCode, inputs);
                    else
                        BuildUnicodeInputs(c, null, inputs);
                }
            }
            else
            {
                BuildUnicodeInputs(c, null, inputs);
            }
        }

        boundaries?.Add((inputs.Count, text.Length));
        if (inputs.Count == 0) return new(0, 0);
        if (IsDirectEmissionBlocked(allowUserOrLayoutSuspension))
            return new(inputs.Count, 0, Blocked: true);
        uint sent = SendInputsWithRecovery(inputs.ToArray(), allowUserOrLayoutSuspension);
        var result = new TextEmissionResult(inputs.Count, sent);
        // Un retour positif ne prouve pas que le contrôle cible a accepté le texte.
        // Compter seulement les lots complets ; un lot partiel ne sera jamais rejoué. Rien
        // de ce qui est tapé dans un champ mot de passe ne va aux statistiques (audit 1.3.0,
        // test SaisieSecuriseeStatsTests, choix d'Antoine du 21/10).
        if (result.IsComplete && _recordingKey) _keyEmitted.Append(text);
        // Lot partiel (ME-06, suite) : des événements sont partis, un caractère a pu s'écrire. La
        // décision annonce les caractères dont au moins un événement est parti, pas « rien émis » :
        // la file des Leçons garde alors un attendu cohérent avec ce qui a pu partir. Rien n'est
        // parti (sent == 0) : rien n'est annoncé, comme avant.
        else if (_recordingKey && boundaries != null && sent > 0 && !result.IsComplete)
            _keyEmitted.Append(text, 0, CharsStartedBy(boundaries, sent));
        if (result.IsComplete && _foregroundMonitor?.IsSecureInput != true) _host.RecordEmittedText(text);
        return result;
    }

    /// <summary>Longueur du préfixe de texte dont au moins un événement figure parmi les
    /// <paramref name="sent"/> premiers. <paramref name="boundaries"/> : (événements construits,
    /// caractères consommés) au début de chaque caractère, puis à la fin du texte.</summary>
    internal static int CharsStartedBy(List<(int Events, int Chars)> boundaries, uint sent)
    {
        int last = 0;
        for (int k = 0; k + 1 < boundaries.Count; k++)
            if ((uint)boundaries[k].Events < sent) last = k + 1;
        return boundaries[last].Chars;
    }

    /// <summary>Pause volontaire poussée par l'hôte ; couvre aussi les appels hors hook.</summary>
    public bool EmissionPaused { get; set; }

    private InputRecovery? _pendingInputRecovery;

    /// <summary>
    /// Vrai quand l'emission est suspendue parce que le premier plan l'exige, et non
    /// par une simple pause volontaire. La distinction decide du sort d'une touche
    /// morte en attente.
    /// </summary>
    private bool IsSuspendedByForeground =>
        EmitContext().Mode == CompatibilityMode.DisabledAntiCheat;

    /// <summary>
    /// Arbitre le sort d'une touche morte en attente quand l'emission devient
    /// indisponible (AG130-08 (b), decision d'Antoine du 2026-09-20).
    ///
    /// Pause volontaire : la touche morte attend. L'utilisateur reste dans la meme
    /// fenetre et reprendra sa frappe ou il l'a laissee.
    ///
    /// Suspension imposee par le premier plan : il a change d'application, la touche
    /// morte est abandonnee. La garder ferait surgir un accent sur une lettre tapee
    /// bien plus tard, dans un autre contexte - c'est le « meme geste, deux resultats »
    /// de la recette VM du 2026-09-19.
    /// </summary>
    private void ArbitratePendingDeadKeyWhileSuspended()
    {
        if (!IsSuspendedByForeground) return;
        if (_composition.Cancel()) RaiseStateChanged();
    }

    private ForegroundProcessIdentity _lastApplicationIdentity;

    /// <summary>
    /// Decide si une touche morte en attente doit etre abandonnee parce que l'utilisateur
    /// a change d'application (R13 de la revue du 2026-09-21).
    ///
    /// L'arbitrage ci-dessus ne couvrait que les suspensions imposees - anti-triche, acces
    /// distant, premier plan inconnu. Passer par Alt+Tab d'un traitement de texte a un
    /// navigateur ne suspend rien : la touche morte survivait, et l'accent surgissait sur
    /// une lettre tapee bien plus tard, dans une autre application. C'est le « meme geste,
    /// deux resultats » de la recette VM du 2026-09-19, a ceci pres que la cible est
    /// ordinaire. Le motif est le meme, donc la regle doit l'etre.
    ///
    /// ⛔ L'identite comparee est celle de la derniere *application* et non du premier plan
    /// courant. Un clic sur la barre des taches, l'ouverture du selecteur Alt+Tab ou l'une de
    /// nos propres fenetres changent le premier plan sans changer d'application : les
    /// comparer detruirait la composition au geste le plus banal, exactement la faute que le
    /// correctif de la course avec le shell a reparee en 1.3.0.
    ///
    /// Une identite nulle - aucune application encore vue, ou suivi indisponible - n'est pas
    /// un changement. Aux deux bouts : elle ne declenche rien en arrivant, et ne fait rien
    /// oublier en partant.
    /// </summary>
    internal static bool ShouldAbandonDeadKeyOnApplicationChange(
        ForegroundProcessIdentity previous, ForegroundProcessIdentity current) =>
        previous != default && current != default && previous != current;

    /// <summary>
    /// Couture entre le moniteur de premier plan et la decision ci-dessus. Separee pour que
    /// la suite puisse la jouer sans construire de ForegroundMonitor ni toucher Win32.
    /// </summary>
    internal void ApplyForegroundApplication(ForegroundProcessIdentity application)
    {
        if (ShouldAbandonDeadKeyOnApplicationChange(_lastApplicationIdentity, application)
            && _composition.Cancel())
            RaiseStateChanged();
        _lastApplicationIdentity = application;
    }

    private bool IsEmissionSuspended => EmissionPaused ||
        EmitContext().Mode == CompatibilityMode.DisabledAntiCheat;

    private bool IsDirectEmissionBlocked(bool allowUserOrLayoutSuspension) =>
        allowUserOrLayoutSuspension ? (EmissionPaused || IsNeutralKeyBlocked) : IsEmissionSuspended;

    private uint SendInputsWithRecovery(Win32.INPUT[] inputs, bool allowUserOrLayoutSuspension = false)
    {
        bool numLockBefore = (_api.GetKeyState((int)Win32.VK_NUMLOCK) & 1) != 0;
        uint sent = SendInputs(inputs, allowUserOrLayoutSuspension);
        if (sent > 0 && sent < inputs.Length)
        {
            _pendingInputRecovery = new InputRecovery(inputs, numLockBefore);
            FlushInputRecovery(); // Une tentative, jamais un rejeu du texte.
        }
        return sent;
    }

    /// <summary>
    /// M1.6 I5 (1.3.0) : plafond des essais de réparation d'un lot incomplet. Sous un refus
    /// persistant (UIPI, bureau sécurisé, session verrouillée), chaque frappe retentait la
    /// réparation sans fin, et la frappe passait en natif tant qu'elle était en attente. Au
    /// plafond, la réparation est abandonnée et journalisée : les frappes suivantes repartent
    /// sur le chemin normal (refus total compté par <see cref="RecordEmissionLoss"/>).
    /// </summary>
    internal const int MaxInputRecoveryAttempts = 8;

    private bool FlushInputRecovery()
    {
        if (_pendingInputRecovery == null) return true;
        if (IsEmissionSuspended) return false;
        var recovery = _pendingInputRecovery.Build(_api, IsPhysicalModifierDown);
        uint sent = SendInputs(recovery);
        _pendingInputRecovery.MarkDeferred();
        if (sent == (uint)recovery.Length)
        {
            _pendingInputRecovery = null;
            return true;
        }
        if (_pendingInputRecovery.RecordFailedAttempt() < MaxInputRecoveryAttempts) return false;
        _host.LogCompatibilityCriticalEvent(
            "ReparationAbandonnee",
            $"{MaxInputRecoveryAttempts} essais de reparation refuses ; dernier : {sent}/{recovery.Length} evenement(s), " +
            $"erreur Win32 {_api.LastSendInputError} ; touches du lot laissees a l'etat ou Windows les tient");
        _pendingInputRecovery = null;
        return true;
    }

    private bool IsPhysicalModifierDown(ushort vk) => (uint)vk switch
    {
        VK_LSHIFT => _leftShiftDown,
        VK_RSHIFT => _rightShiftDown,
        VK_LCONTROL => _leftCtrlDown,
        VK_RCONTROL => _rightCtrlDown,
        VK_LMENU => _leftAltDown,
        VK_RMENU => _rightAltDown,
        VK_LWIN => _leftWinDown,
        VK_RWIN => _rightWinDown,
        _ => false
    };

    private int _emissionLossCount;
    private int _emissionLossStreak;

    /// <summary>
    /// Nombre de lots refuses en bloc par Windows depuis le demarrage (AG130-09).
    /// Chacun est un caractere perdu : la touche physique avait deja ete bloquee.
    /// </summary>
    public int EmissionLossCount => _emissionLossCount;

    /// <summary>
    /// Point de passage unique des sept sites d'emission. Un retour 0 sur un lot non
    /// vide, emission non suspendue, est un refus total : UIPI (fenetre plus privilegiee
    /// au premier plan), bureau securise ou session verrouillee. La 1.3.0 le compte et le
    /// journalise sans rien changer au blocage de la touche physique - laisser passer la
    /// touche rendrait le caractere *natif*, donc un mauvais caractere plutot qu'aucun,
    /// et touche les sept sites (decision d'Antoine du 2026-09-20, reporte en 1.3.1).
    /// </summary>
    /// <remarks>
    /// <c>internal</c> et non <c>private</c> : la garde de suspension qui ouvre cette methode
    /// est un filet de securite que tous les appelants doublent deja, donc aucun chemin public
    /// ne l'atteint - un temoin ecrit par l'API publique serait vert pour la mauvaise raison
    /// (mesure par mutation le 2026-09-20). Le temoin l'appelle donc directement.
    /// </remarks>
    internal uint SendInputs(Win32.INPUT[] inputs, bool allowUserOrLayoutSuspension = false)
    {
        if (IsDirectEmissionBlocked(allowUserOrLayoutSuspension)) return 0;
        uint sent = _api.SendInput(inputs);
        if (inputs.Length == 0) return sent;
        if (sent == 0) RecordEmissionLoss(inputs.Length);
        else _emissionLossStreak = 0;
        return sent;
    }

    /// <summary>
    /// Journalise le refus. Le canal critique ecrit sur disque a chaque appel et une
    /// session verrouillee refuserait une frappe sur deux : on trace le premier refus
    /// d'une serie puis un sur cinquante, et la serie se remet a zero des qu'une emission
    /// repasse. Le compteur, lui, n'en perd aucun.
    /// </summary>
    private void RecordEmissionLoss(int requested)
    {
        _emissionLossCount++;
        _emissionLossStreak++;
        if (_emissionLossStreak != 1 && _emissionLossStreak % 50 != 0) return;
        _host.LogCompatibilityCriticalEvent(
            "EmissionRefusee",
            $"SendInput a rendu 0 pour {requested} evenement(s) ; erreur Win32 {_api.LastSendInputError} ; " +
            $"serie {_emissionLossStreak}, total {_emissionLossCount}");
    }

    /// <summary>
    /// Tente de construire la séquence d'INPUT pour produire le caractère via une combo
    /// native du layout sous-jacent (VK + mods + scancode valide). Retourne false si le
    /// caractère n'est pas accessible directement (l'appelant tombera sur Alt+code).
    /// </summary>
    internal bool BuildNativeComboInputs(char c, IntPtr hkl, List<Win32.INPUT> inputs)
    {
        short vkScan = _api.VkKeyScanExW(c, hkl);
        if (vkScan == -1) return false;

        byte vk = (byte)(vkScan & 0xFF);
        if (vk == 0) return false;

        int mods = (vkScan >> 8) & 0xFF;
        bool needsShift = (mods & 1) != 0;
        bool needsCtrl  = (mods & 2) != 0;
        bool needsAlt   = (mods & 4) != 0;
        bool needsAltGr = needsCtrl && needsAlt; // convention Win32 : Ctrl|Alt = AltGr

        // Si la touche native est elle-meme une dead key sur ce layout (cas `^` `¨` `~` ` `
        // en AZERTY trad), envoyer la combo native ferait entrer Windows en mode DK et le
        // caractere ne s'afficherait pas immediatement. Fallback Alt+code qui bypass DK.
        if (IsDeadKeyOnLayout(vk, mods, hkl))
            return false;

        uint scanCode = _api.MapVirtualKeyExW(vk, 0 /*MAPVK_VK_TO_VSC*/, hkl);
        if (scanCode == 0) return false;

        BuildVkComboInputs(vk, (ushort)scanCode, needsShift, needsAltGr,
            needsCtrl && !needsAltGr, needsAlt && !needsAltGr, hkl, inputs);
        return true;
    }

    /// <summary>
    /// Détermine si VK + mods produit une dead key sur le layout natif. ToUnicodeEx renvoie
    /// -1 pour les dead keys. Cache par (vk, mods, hkl). Utilise flags=4 (sans modification) pour
    /// ne pas perturber le dead-key state du système.
    /// </summary>
    // Thread affinity: UI thread uniquement (LL hook callback exécute sur le thread qui a
    // appelé SetWindowsHookEx, soit notre main thread). Ne pas accéder depuis un timer worker
    // ou une async task — Dictionary<> n'est pas thread-safe.
    private readonly Dictionary<(byte, int, IntPtr), bool> _isDkCache = new();
    private bool IsDeadKeyOnLayout(byte vk, int mods, IntPtr hkl)
    {
        if (hkl == IntPtr.Zero) return false;
        var key = (vk, mods, hkl);
        if (_isDkCache.TryGetValue(key, out bool cached)) return cached;

        var state = new byte[256];
        if ((mods & 1) != 0) state[0x10] = 0x80; // Shift
        if ((mods & 2) != 0) state[0x11] = 0x80; // Ctrl
        if ((mods & 4) != 0) state[0x12] = 0x80; // Alt
        var buf = new System.Text.StringBuilder(8);
        int r = _api.ToUnicodeEx(vk, 0, state, buf, buf.Capacity, 0x04, hkl);
        bool isDk = r < 0;
        _isDkCache[key] = isDk;
        return isDk;
    }

    /// <summary>
    /// Construit les events pour un caractère via KEYEVENTF_UNICODE (méthode v0.9.6).
    /// Pour un BMP : down+up. Pour surrogate pair : 4 events (down+down, up+up).
    /// </summary>
    internal void BuildUnicodeInputs(char high, char? low, List<Win32.INPUT> inputs)
    {
        if (low.HasValue)
        {
            inputs.Add(MakeUnicodeInput(high, false));
            inputs.Add(MakeUnicodeInput(low.Value, false));
            inputs.Add(MakeUnicodeInput(high, true));
            inputs.Add(MakeUnicodeInput(low.Value, true));
        }
        else
        {
            inputs.Add(MakeUnicodeInput(high, false));
            inputs.Add(MakeUnicodeInput(high, true));
        }
    }

    private static Win32.INPUT MakeUnicodeInput(char c, bool keyUp) => new()
    {
        type = INPUT_KEYBOARD,
        u = new Win32.INPUTUNION
        {
            ki = new Win32.KEYBDINPUT
            {
                wVk = 0,
                wScan = c,
                dwFlags = KEYEVENTF_UNICODE | (keyUp ? KEYEVENTF_KEYUP : 0),
                time = 0,
                dwExtraInfo = KeyboardHook.INJECTED_FLAG
            }
        }
    };

    /// <summary>
    /// Construit la séquence d'INPUT pour produire un caractère via une combo VK + mods
    /// avec un scancode valide (compatible apps qui bindent par scancode : GLFW, SDL).
    /// Aligne les modificateurs physiques sur ceux requis (release/press temporaires
    /// uniquement si l'état physique diffère), toggle CapsLock conditionnellement.
    /// </summary>
    internal void BuildVkComboInputs(byte vk, ushort scanCode, bool needsShift, bool needsAltGr,
        bool needsCtrl, bool needsAlt, IntPtr hkl, List<Win32.INPUT> inputs)
    {
        bool hasLShift = _leftShiftDown;
        bool hasRShift = _rightShiftDown;
        bool hasShift = hasLShift || hasRShift;
        bool hasAltGr = IsAltGrDown;
        bool hasCtrlAlone = IsCtrlDown && !hasAltGr;
        bool hasAltAlone = _leftAltDown && !hasAltGr;
        bool capsActive = _capsLockState;

        // Neutralisation de Caps Lock sans toggle physique. Caps Lock affecte certaines
        // touches (lettres A-Z, rangée numérique, certaines OEM en AZERTY) mais pas d'autres
        // (VK_OEM_102 `<>` notamment). On le détecte dynamiquement via ToUnicodeEx pour
        // chaque (vk, hkl). Si affecté, on inverse needsShift : Caps Lock + Shift s'annulent
        // pour ces touches — sans toggle physique qui spammerait la notification "Verr.Maj.".
        // Bugs résolus 2026-05-03 : `,` `.` `:` `!` (lettres en VK), `<` `>` (OEM_102 non affecté).
        // Le hkl est passe en parametre depuis BuildNativeComboInputs (snapshot atomique fait
        // dans EmitText) pour garantir la coherence avec le VK/scancode resolus en amont.
        bool capsAffectsThisVk = capsActive && !needsAltGr && DoesCapsLockAffectVk(vk, hkl);
        bool effectiveNeedsShift = capsAffectsThisVk ? !needsShift : needsShift;

        // Préparation : aligner les modifs physiques sur celles requises.
        // MakeVkInput(vk, scan, keyUp) — keyUp=true envoie KEYEVENTF_KEYUP.
        // Si hasX (déjà tenu) et !needsX → on doit RELEASE (keyUp=true).
        // Si !hasX et needsX → on doit PRESS (keyUp=false).
        // Audit v1.3.0 P1-2 : en AltGr simulé (Ctrl droit + Alt gauche), relâcher ces deux
        // touches au lieu d'émettre un VK_RMENU factice qui laisserait Ctrl+Alt enfoncés.
        bool releaseSimulatedAltGr = hasAltGr && !needsAltGr && !_rightAltDown && _rightCtrlDown && _leftAltDown;
        if (!effectiveNeedsShift)
        {
            if (hasLShift) inputs.Add(MakeModifierInput(VK_LSHIFT, true));
            if (hasRShift) inputs.Add(MakeModifierInput(VK_RSHIFT, true));
        }
        else if (!hasShift) inputs.Add(MakeModifierInput(VK_LSHIFT, false));
        if (releaseSimulatedAltGr)
        {
            inputs.Add(MakeModifierInput(VK_RCONTROL, true));
            inputs.Add(MakeModifierInput(VK_LMENU, true));
        }
        else if (needsAltGr != hasAltGr)
        {
            inputs.Add(MakeModifierInput(VK_RMENU, hasAltGr));
        }
        if (!needsAltGr)
        {
            if (needsCtrl != hasCtrlAlone) inputs.Add(MakeModifierInput(VK_LCONTROL, hasCtrlAlone));
            if (needsAlt != hasAltAlone)   inputs.Add(MakeModifierInput(VK_LMENU, hasAltAlone));
        }

        // Press + release par scancode : les jeux/frameworks qui bindent les touches
        // physiquement (GLFW, SDL, Unity) ignorent souvent un SendInput VK-only.
        inputs.Add(MakeScanCodeInput(scanCode, false));
        inputs.Add(MakeScanCodeInput(scanCode, true));

        // Restauration symétrique : action inverse de la préparation
        if (!needsAltGr)
        {
            if (needsAlt != hasAltAlone)   inputs.Add(MakeModifierInput(VK_LMENU, !hasAltAlone));
            if (needsCtrl != hasCtrlAlone) inputs.Add(MakeModifierInput(VK_LCONTROL, !hasCtrlAlone));
        }
        if (releaseSimulatedAltGr)
        {
            inputs.Add(MakeModifierInput(VK_LMENU, false));
            inputs.Add(MakeModifierInput(VK_RCONTROL, false));
        }
        else if (needsAltGr != hasAltGr)
        {
            inputs.Add(MakeModifierInput(VK_RMENU, !hasAltGr));
        }
        if (!effectiveNeedsShift)
        {
            if (hasRShift) inputs.Add(MakeModifierInput(VK_RSHIFT, false));
            if (hasLShift) inputs.Add(MakeModifierInput(VK_LSHIFT, false));
        }
        else if (!hasShift) inputs.Add(MakeModifierInput(VK_LSHIFT, true));
    }

    /// <summary>
    /// Construit la séquence Alt+0XXX pour injecter un caractère universellement
    /// (Alt down + Numpad 0/X/X/X + Alt up → Windows produit le WM_CHAR au release Alt).
    /// Toggle NumLock si OFF, release des modifs physiques tenus, restore symétrique.
    /// Le code doit être un octet Windows-1252 (0..255) pour que Alt+code décimal fonctionne.
    ///
    /// Note AltGr simulé (RCtrl+LAlt, courant en RDP/VPN) : les modifs physiques RCtrl
    /// et LAlt doivent être relâchés malgré IsAltGrDown=true. Sans cela, l'app foreground
    /// reçoit Ctrl+Alt+0XXX au lieu de Alt+0XXX et interprète comme un raccourci.
    /// LCtrl est phantom uniquement quand RAlt (AltGr réel) est tenu — ne pas le manipuler
    /// dans ce cas, le driver le gère.
    /// </summary>
    internal void BuildAltCodeInputs(int code, List<Win32.INPUT> inputs)
    {
        bool numLockOn = (_api.GetKeyState((int)Win32.VK_NUMLOCK) & 0x0001) != 0;

        // Snapshot modifs physiques tenus à release temporairement.
        // hasLCtrl exclut le phantom LCtrl émis par le driver quand RAlt (AltGr réel) est tenu.
        bool hasLShift = _leftShiftDown;
        bool hasRShift = _rightShiftDown;
        bool hasRAlt  = _rightAltDown;
        bool hasRCtrl = _rightCtrlDown;
        bool hasLAlt  = _leftAltDown;
        bool hasLCtrl = _leftCtrlDown && !_rightAltDown;

        // Préparation : NumLock ON, release des modifs en trop
        if (!numLockOn)
        {
            inputs.Add(MakeVkInput(Win32.VK_NUMLOCK, 0, false));
            inputs.Add(MakeVkInput(Win32.VK_NUMLOCK, 0, true));
        }
        if (hasLShift) inputs.Add(MakeModifierInput(VK_LSHIFT, true));
        if (hasRShift) inputs.Add(MakeModifierInput(VK_RSHIFT, true));
        if (hasRAlt)  inputs.Add(MakeModifierInput(VK_RMENU, true));
        if (hasRCtrl) inputs.Add(MakeModifierInput(VK_RCONTROL, true));
        if (hasLAlt)  inputs.Add(MakeModifierInput(VK_LMENU, true));
        if (hasLCtrl) inputs.Add(MakeModifierInput(VK_LCONTROL, true));

        // LAlt down + Numpad 0XXX + LAlt up
        inputs.Add(MakeVkInput(VK_LMENU, 0x38 /*SC_LMENU*/, false));
        // 4 chiffres décimaux : 0, centaines, dizaines, unités
        AppendNumpadDigit(0, inputs);
        AppendNumpadDigit((code / 100) % 10, inputs);
        AppendNumpadDigit((code / 10) % 10, inputs);
        AppendNumpadDigit(code % 10, inputs);
        inputs.Add(MakeVkInput(VK_LMENU, 0x38, true));

        // Restauration symétrique (ordre inverse)
        if (hasLCtrl) inputs.Add(MakeModifierInput(VK_LCONTROL, false));
        if (hasLAlt)  inputs.Add(MakeModifierInput(VK_LMENU, false));
        if (hasRCtrl) inputs.Add(MakeModifierInput(VK_RCONTROL, false));
        if (hasRAlt)  inputs.Add(MakeModifierInput(VK_RMENU, false));
        if (hasRShift) inputs.Add(MakeModifierInput(VK_RSHIFT, false));
        if (hasLShift) inputs.Add(MakeModifierInput(VK_LSHIFT, false));
        if (!numLockOn)
        {
            inputs.Add(MakeVkInput(Win32.VK_NUMLOCK, 0, false));
            inputs.Add(MakeVkInput(Win32.VK_NUMLOCK, 0, true));
        }
    }

    /// <summary>
    /// Retourne le byte Windows-1252 à utiliser pour Alt+0XXX. Les caractères hors
    /// CP1252 doivent passer par KEYEVENTF_UNICODE, même si leur codepoint Unicode est ≤ 0xFF.
    /// </summary>
    internal static bool TryGetWindows1252AltCode(char c, out int code)
    {
        if (c <= '\u007F')
        {
            code = c;
            return true;
        }

        if (c >= '\u00A0' && c <= '\u00FF')
        {
            code = c;
            return true;
        }

        code = c switch
        {
            '\u20AC' => 0x80, // €
            '\u201A' => 0x82, // ‚
            '\u0192' => 0x83, // ƒ
            '\u201E' => 0x84, // „
            '\u2026' => 0x85, // …
            '\u2020' => 0x86, // †
            '\u2021' => 0x87, // ‡
            '\u02C6' => 0x88, // ˆ
            '\u2030' => 0x89, // ‰
            '\u0160' => 0x8A, // Š
            '\u2039' => 0x8B, // ‹
            '\u0152' => 0x8C, // Œ
            '\u017D' => 0x8E, // Ž
            '\u2018' => 0x91, // ‘
            '\u2019' => 0x92, // ’
            '\u201C' => 0x93, // “
            '\u201D' => 0x94, // ”
            '\u2022' => 0x95, // •
            '\u2013' => 0x96, // –
            '\u2014' => 0x97, // —
            '\u02DC' => 0x98, // ˜
            '\u2122' => 0x99, // ™
            '\u0161' => 0x9A, // š
            '\u203A' => 0x9B, // ›
            '\u0153' => 0x9C, // œ
            '\u017E' => 0x9E, // ž
            '\u0178' => 0x9F, // Ÿ
            _ => -1
        };
        return code >= 0;
    }

    /// <summary>Append press+release pour un chiffre du Numpad (0-9). Utilisé par Alt+code.</summary>
    private static void AppendNumpadDigit(int digit, List<Win32.INPUT> inputs)
    {
        // Scancodes Numpad : 0=SC52, 1=SC4F, 2=SC50, 3=SC51, 4=SC4B, 5=SC4C, 6=SC4D, 7=SC47, 8=SC48, 9=SC49
        ushort scan = digit switch
        {
            0 => 0x52, 1 => 0x4F, 2 => 0x50, 3 => 0x51, 4 => 0x4B,
            5 => 0x4C, 6 => 0x4D, 7 => 0x47, 8 => 0x48, 9 => 0x49,
            _ => 0
        };
        byte vk = (byte)(0x60 + digit); // VK_NUMPAD0 = 0x60
        inputs.Add(MakeVkInput(vk, scan, false));
        inputs.Add(MakeVkInput(vk, scan, true));
    }

    // Cache de la détection « Caps Lock affecte ce VK ? » par (vk, hkl). Évite des appels
    // répétés à ToUnicodeEx pour chaque frappe. Invalidé si jamais on switche de HKL.
    // Thread affinity: UI thread uniquement (LL hook callback exécute sur le thread qui a
    // appelé SetWindowsHookEx, soit notre main thread). Ne pas accéder depuis un timer worker
    // ou une async task — Dictionary<> n'est pas thread-safe.
    private readonly Dictionary<(byte, IntPtr), bool> _capsAffectsCache = new();

    /// <summary>
    /// Détermine si Caps Lock change le caractère produit par ce VK sur le layout natif (hkl).
    /// Pour les lettres A-Z et la rangée numérique en AZERTY → oui. Pour VK_OEM_102 (`<>`),
    /// VK_OEM_PLUS, etc. → généralement non. Détection dynamique via ToUnicodeEx avec et
    /// sans Caps Lock simulé (flags=4 pour préserver l'état des touches mortes).
    /// </summary>
    private bool DoesCapsLockAffectVk(byte vk, IntPtr hkl)
    {
        if (hkl == IntPtr.Zero) return false;
        var key = ((byte)vk, hkl);
        if (_capsAffectsCache.TryGetValue(key, out bool cached)) return cached;

        var stateNoCaps = new byte[256];
        var stateWithCaps = new byte[256];
        stateWithCaps[0x14] = 0x01; // VK_CAPITAL toggled
        var bufN = new System.Text.StringBuilder(8);
        var bufC = new System.Text.StringBuilder(8);

        int rN = _api.ToUnicodeEx(vk, 0, stateNoCaps, bufN, bufN.Capacity, 0x04, hkl);
        int rC = _api.ToUnicodeEx(vk, 0, stateWithCaps, bufC, bufC.Capacity, 0x04, hkl);

        bool affects;
        if (rN <= 0 || rC <= 0)
        {
            // Dead key (-1), pas de caractère (0) ou invalide : par défaut on considère
            // « non affecté » (pas d'inversion needsShift) — comportement neutre safe.
            affects = false;
        }
        else
        {
            affects = bufN.ToString() != bufC.ToString();
        }
        _capsAffectsCache[key] = affects;
        return affects;
    }

    /// <summary>
    /// Scan code et bit etendu d'une touche modificatrice, tels que le clavier physique
    /// les produit. (0, false) pour un VK qui n'est pas un modificateur lateralise.
    ///
    /// Emis nus (wScan = 0, sans KEYEVENTF_EXTENDEDKEY), RAlt et RCtrl sont indiscernables
    /// de leurs jumelles gauches pour toute cible qui lit le scan code — GLFW, SDL, Unity,
    /// et le commentaire d'origine de cette classe le dit deja des touches de caractere.
    /// C'est le mecanisme (a) de l'ecart 5 (AG130-08) : AltGr est detecte comme RAlt+LCtrl
    /// mais emis comme un VK_RMENU nu, donc la cible voit Alt gauche et le « @ » d'AZERTY
    /// peut declencher un accelerateur de menu au lieu de produire son caractere.
    ///
    /// La faute vaut aussi au relachement : relacher un RAlt non etendu apres l'avoir
    /// enfonce etendu laisse la cible croire RAlt toujours enfoncee.
    /// </summary>
    private static (ushort Scan, bool Extended) ModifierScanCode(uint vk) => vk switch
    {
        VK_LSHIFT => ((ushort)0x2A, false),
        VK_RSHIFT => ((ushort)0x36, false),
        VK_LCONTROL => ((ushort)0x1D, false),
        VK_RCONTROL => ((ushort)0x1D, true),
        VK_LMENU => ((ushort)0x38, false),
        VK_RMENU => ((ushort)0x38, true),
        _ => ((ushort)0, false)
    };

    /// <summary>Evenement d'une touche modificatrice, avec son scan code et son bit etendu.</summary>
    private static Win32.INPUT MakeModifierInput(uint vk, bool keyUp)
    {
        var (scan, extended) = ModifierScanCode(vk);
        return MakeVkInput(vk, scan, keyUp, extended);
    }

    private static Win32.INPUT MakeVkInput(uint vk, ushort scanCode, bool keyUp, bool extended = false) => new()
    {
        type = INPUT_KEYBOARD,
        u = new Win32.INPUTUNION
        {
            ki = new Win32.KEYBDINPUT
            {
                wVk = (ushort)vk,
                wScan = scanCode,
                dwFlags = (keyUp ? KEYEVENTF_KEYUP : 0) | (extended ? KEYEVENTF_EXTENDEDKEY : 0),
                time = 0,
                dwExtraInfo = KeyboardHook.INJECTED_FLAG
            }
        }
    };

    private static Win32.INPUT MakeScanCodeInput(ushort scanCode, bool keyUp) => new()
    {
        type = INPUT_KEYBOARD,
        u = new Win32.INPUTUNION
        {
            ki = new Win32.KEYBDINPUT
            {
                wVk = 0,
                wScan = scanCode,
                dwFlags = KEYEVENTF_SCANCODE | (keyUp ? KEYEVENTF_KEYUP : 0),
                time = 0,
                dwExtraInfo = KeyboardHook.INJECTED_FLAG
            }
        }
    };
}
