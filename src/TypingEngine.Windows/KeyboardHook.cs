// Low-level keyboard hook — intercepte toutes les frappes sans droits admin
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace TypingEngine.Windows;

/// <summary>
/// Hook clavier bas niveau (WH_KEYBOARD_LL).
/// Intercepte les frappes au niveau système et les redirige vers le KeyMapper.
/// </summary>
public sealed class KeyboardHook : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;

    // AG130-07 : bit « evenement injecte » de KBDLLHOOKSTRUCT.flags. Windows le pose
    // sur tout ce qui vient de SendInput/keybd_event, jamais sur une frappe physique.
    private const uint LLKHF_INJECTED = 0x10;

    // Audit 24/09 B1 : VK_PACKET livre un caractere Unicode deja decide (SendInput
    // KEYEVENTF_UNICODE) ; son scanCode contient ce caractere, pas une position de touche.
    internal const uint VK_PACKET = 0xE7;

    // Audit sécu 2026-05 SEV-A3-01 : marker runtime random pour éviter qu'un
    // attaquant qui lit le code source (open source EUPL) puisse bypass le hook
    // en injectant des frappes avec le même flag. Bits hauts forcés à 0xA pour
    // rester dans une plage user-defined courante (Windows réserve les valeurs
    // basses < 0x10000 pour ses propres marqueurs internes). Régénéré à chaque
    // démarrage : un crash + redémarrage ne préserve pas la valeur, donc une
    // frappe « en vol » au moment du crash peut être retraitée par le nouveau
    // hook (cas accepté, fréquence négligeable).
    internal static readonly IntPtr INJECTED_FLAG = ComputeInjectedFlag();

    private static IntPtr ComputeInjectedFlag()
    {
        // Random 28-bit dans la plage 0xA0000000..0xAFFFFFFF.
        int random = RandomNumberGenerator.GetInt32(0, 0x10000000);
        return (IntPtr)(unchecked((int)0xA0000000) | random);
    }

    private IntPtr _hookId = IntPtr.Zero;

    // M2.1 I2 / M3.8 I2 (1.3.0) : pendant Reinstall, l'ancien hook reste posé le temps de traiter
    // les frappes qui lui étaient déjà adressées ; une frappe vue par les deux hooks n'est traitée
    // qu'une fois. Hors Reinstall, _retiringHookId vaut zéro et rien ne change.
    private IntPtr _retiringHookId = IntPtr.Zero;
    private (uint Vk, uint Scan, uint Flags, uint Time, IntPtr Extra, IntPtr Msg)? _derniereFrappeVue;

    // AG130-10 : instant du dernier rappel recu de Windows. Sans lui, un hook
    // decroche en silence (LowLevelHooksTimeout depasse, reprise de veille) ne se
    // voit nulle part - l'application reinstalle a l'aveugle toutes les 60 s et
    // l'utilisateur tape en AZERTY natif entre-temps, sans signal.
    private long _lastCallbackTicks = Environment.TickCount64;
    private readonly Win32.LowLevelKeyboardProc _proc;
    private readonly KeyMapper _mapper;
    private readonly IWindowsTypingHost _host;
    private bool _enabled = true;
    private bool _passThroughAll;
    // C5 : un hote de prise en main a distance tourne dans la session. Ecrit par une
    // sonde hors du rappel (toutes les 5 s), lu seul par le rappel : volatile suffit.
    private volatile bool _remoteSessionActive;

    // VK codes et modificateurs des raccourcis configurables (lus depuis config.json)
    private uint _vkSearch;
    private uint _vkVirtualKeyboard;
    private ShortcutModifiers _modsSearch = ShortcutModifierRules.Default;
    private ShortcutModifiers _modsVirtualKeyboard = ShortcutModifierRules.Default;

    // Détection changement de layout via Ctrl+Shift
    private bool _nonModifierPressed;

    // Touches servies comme raccourci par le hook (Ctrl+Maj+Verr. maj, recherche, clavier
    // virtuel), jusqu'à leur relâche. Une répétition automatique garde la décision de l'appui
    // (M1.4 I1) : sans cela, Ctrl+Maj+Q tenu basculait le clavier virtuel à chaque répétition
    // (audit par frappe au hasard, AFH-3). La relâche est absorbée comme l'appui (M1.4 I4).
    // Seul le fil du hook y touche.
    private readonly HashSet<uint> _shortcutKeysHeld = new();

    // Touches non modificatrices vues enfoncées par le hook. Le hook bas niveau ne dit pas si un
    // appui est une répétition : une touche déjà enfoncée qui se répète garde la décision de son
    // appui. Sans cela, Q tapé puis Ctrl+Maj enfoncés faisaient de la répétition de Q un
    // raccourci, dont la relâche absorbée laissait Q enfoncé pour Windows (banc aléatoire,
    // graines 0x4147015D et 0x41470133). Les relâches perdues (écran sécurisé, verrouillage,
    // hook décroché) sont oubliées par ForgetHeldKeys, appelé à ces transitions (AFH-4).
    // Valeur : heure (KBDLLHOOKSTRUCT.time) du dernier appui vu.
    private readonly Dictionary<uint, uint> _keysDownSeen = new();

    // Heure du dernier appui vu par touche physique (scancode, étendue), pour ForgetHeldKeys :
    // seuls les appuis antérieurs au passage sont oubliés. Seul le fil du hook y touche.
    private readonly Dictionary<(uint Scan, bool Extended), uint> _lastDownTime = new();

    /// <summary>Événement déclenché pour chaque keydown (scancode) — pour animation clavier virtuel.</summary>
    public event Action<uint>? RawKeyDown;

    /// <summary>
    /// Même keydown, avec le bit « touche étendue ». Le « / » du pavé numérique partage le
    /// scancode 0x35 de la touche « ! » : sans ce bit, les Leçons attendaient « ! » (audit 09/11, E3).
    /// </summary>
    public event Action<uint, bool>? RawKeyDownDetailed;

    /// <summary>Événement déclenché quand Ctrl+Maj+W est pressé (ouvrir recherche de caractère).</summary>
    public event Action? SearchRequested;

    /// <summary>
    /// Audit v1.3.0 P0-3 : Ctrl+Maj+W (ou raccourci de recherche configuré) pressé sur un champ
    /// sécurisé. La touche est absorbée pour ne pas fermer le navigateur (Ctrl+Maj+W), et l'hôte
    /// peut informer l'utilisateur sans ouvrir la fenêtre (R11 préservé).
    /// </summary>
    public event Action? SearchBlockedBySecureInput;

    /// <summary>Événement déclenché quand Ctrl+Maj+Q est pressé (ouvrir/fermer clavier virtuel).</summary>
    public event Action? VirtualKeyboardRequested;

    /// <summary>
    /// Audit v1.3.1 : Ctrl+Maj+Q (ou raccourci du clavier virtuel configuré) pressé sur un
    /// champ sécurisé. La touche est absorbée pour ne pas fermer la fenêtre cible, et l'hôte
    /// peut fermer un clavier virtuel déjà ouvert ou l'ouvrir hors application (bureau/barre).
    /// </summary>
    public event Action? VirtualKeyboardBlockedBySecureInput;

    /// <summary>Événement déclenché quand Ctrl+Shift est relâché sans 3e touche (possible changement de layout système).</summary>
    public event Action? LayoutMayHaveChanged;

    public bool Enabled
    {
        get => _enabled;
        set => _enabled = value;
    }

    /// <summary>
    /// Vrai quand une session de prise en main a distance est ouverte dans notre session
    /// Windows (GameRegistry.RemoteSessionMarkers ; decision du 2026-10-30, audit M1). Un
    /// service installe qui tourne sans session ne suffit plus. Les injections etrangeres
    /// sont alors traitees comme des frappes physiques. Mis a jour par l'hote, jamais
    /// dans le rappel.
    /// </summary>
    public bool RemoteSessionActive
    {
        get => _remoteSessionActive;
        set => _remoteSessionActive = value;
    }

    public bool PassThroughAll
    {
        get => _passThroughAll;
        set => _passThroughAll = value;
    }

    /// <summary>
    /// En mode pass-through « pause volontaire » (pas anti-cheat), autorise la seule
    /// détection des raccourcis (Ctrl+Maj+Verr.Maj / recherche / clavier virtuel)
    /// pour que l'utilisateur puisse reprendre au clavier. Aucun remapping n'a lieu.
    /// Doit rester false en suspension de compatibilité subie — anti-cheat, accès distant,
    /// premier plan inconnu : aucun raccourci n'y est exécuté. Depuis l'Écart 8 de la
    /// recette VM du 2026-09-19, l'hôte la remet à true pour la seule désactivation
    /// choisie par l'utilisateur (motif UserOverride), où l'inertie totale ne protégeait
    /// rien et laissait Ctrl+Maj+W fermer la fenêtre cible.
    /// </summary>
    public bool ShortcutsWhilePassThrough { get; set; }

    public KeyboardHook(KeyMapper mapper, IWindowsTypingHost? host = null)
    {
        _mapper = mapper;
        _host = host ?? NullWindowsTypingHost.Instance;
        _proc = HookCallbackSansDoublon;
        ReloadShortcuts();
    }

    /// <summary>Recharge les raccourcis depuis la configuration.</summary>
    public void ReloadShortcuts()
    {
        _vkSearch = _host.ShortcutCharacterSearchVk;
        _vkVirtualKeyboard = _host.ShortcutVirtualKeyboardVk;
        _modsSearch = ShortcutModifierRules.IsValid(_host.ShortcutCharacterSearchModifiers)
            ? _host.ShortcutCharacterSearchModifiers : ShortcutModifierRules.Default;
        _modsVirtualKeyboard = ShortcutModifierRules.IsValid(_host.ShortcutVirtualKeyboardModifiers)
            ? _host.ShortcutVirtualKeyboardModifiers : ShortcutModifierRules.Default;
        // Sécurité : si les deux raccourcis sont identiques (mêmes modificateurs et même touche), désactiver le second
        if (_vkSearch != 0 && _vkSearch == _vkVirtualKeyboard && _modsSearch == _modsVirtualKeyboard)
            _vkVirtualKeyboard = 0;
        // Sécurité : ne pas entrer en conflit avec Verr.Maj (toggle on/off = 0x14)
        if (_vkSearch == 0x14) _vkSearch = 0;
        if (_vkVirtualKeyboard == 0x14) _vkVirtualKeyboard = 0;
    }

    /// <summary>
    /// Oublie les appuis en cours, ici et dans le moteur (<see cref="KeyMapper.ForgetHeldKeys"/>) :
    /// à appeler à chaque passage par un écran sécurisé ou un verrouillage, à l'ouverture d'une
    /// session et après un décrochage du hook, quand des relâches n'ont pas atteint le hook
    /// (AFH-4). L'appui suivant de chaque touche est neuf ; une relâche tardive d'un raccourci
    /// servi reste absorbée (_shortcutKeysHeld est conservé). Ne pas appeler à une simple
    /// réinstallation de routine : une répétition de raccourci tenu redeviendrait un appui neuf.
    /// </summary>
    /// <param name="transitionTime">
    /// Heure du passage, dans la base de <c>KBDLLHOOKSTRUCT.time</c> (<c>dwmsEventTime</c>,
    /// <c>GetMessageTime</c> d'un message posté, <c>GetTickCount</c>). Seuls les appuis vus à cette heure ou avant sont oubliés : l'avis
    /// du retour peut être traité après l'appel du hook pour une touche tapée juste après, qui
    /// doit rester un appui en cours. Sans heure, tous les appuis sont oubliés.
    /// </param>
    public void ForgetHeldKeys(uint? transitionTime = null)
    {
        bool Avant(uint t) => transitionTime is not uint since || unchecked((int)(t - since)) <= 0;
        var oubliees = new List<uint>();
        foreach (var (vk, t) in _keysDownSeen)
            if (Avant(t)) oubliees.Add(vk);
        foreach (var vk in oubliees)
            _keysDownSeen.Remove(vk);
        _mapper.ForgetHeldKeys(key => !_lastDownTime.TryGetValue(key, out uint t) || Avant(t));
    }

    /// <summary>Vrai une fois le hook Win32 posé (Install ou Reinstall réussi).</summary>
    public bool IsInstalled => Volatile.Read(ref _hookId) != IntPtr.Zero;

    public void Install()
    {
#if DEBUG
        // Aperçu de dev (AG_DEV_PREVIEW) : aucun hook clavier, jamais dans le binaire Release.
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("AG_DEV_PREVIEW")))
            return;
#endif
        // M2.1-I1 : Install() idempotent — évite d'écraser _hookId et de laisser un hook orphelin.
        if (Volatile.Read(ref _hookId) != IntPtr.Zero)
            return;

        // GetModuleHandle(null) retourne le handle du module principal — suffisant pour WH_KEYBOARD_LL
        // et compatible avec PublishTrimmed (pas de dépendance à System.Diagnostics.Process)
        var hook = Win32.SetWindowsHookEx(WH_KEYBOARD_LL, _proc, Win32.GetModuleHandleW(null), 0);
        if (hook == IntPtr.Zero)
            throw new InvalidOperationException("Impossible d'installer le hook clavier.");
        Volatile.Write(ref _hookId, hook);
    }

    /// <summary>
    /// Réinstalle le hook Win32 SANS changer l'identité de cet objet : les abonnés
    /// (RawKeyDown de l'onboarding, des leçons, du clavier virtuel) restent valides.
    /// Le nouveau hook est posé AVANT de décrocher l'ancien : aucun callback ne peut
    /// s'intercaler (Install/Unhook et les callbacks s'exécutent sur le même thread).
    /// Les frappes déjà adressées à l'ancien hook sont traitées avant qu'il soit décroché,
    /// et une frappe vue par les deux n'est traitée qu'une fois (M2.1 I2, M3.8 I2).
    /// Retourne false si SetWindowsHookEx échoue (l'ancien hook, s'il existe, est conservé).
    /// </summary>
    public bool Reinstall()
    {
#if DEBUG
        // Aperçu de dev (AG_DEV_PREVIEW) : aucun hook clavier, jamais dans le binaire Release.
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("AG_DEV_PREVIEW")))
            return true;
#endif
        var newId = Win32.SetWindowsHookEx(WH_KEYBOARD_LL, _proc, Win32.GetModuleHandleW(null), 0);
        if (newId == IntPtr.Zero)
        {
            // Journaliser aussi le cas « ancien hook conservé » (retour true) : si cet
            // ancien hook a été décroché silencieusement par Windows (cas visé par le
            // watchdog), l'échec resterait sinon invisible jusqu'au tick suivant.
            _host.LogCompatibilityCriticalEvent("HookReinstallFailed",
                _hookId != IntPtr.Zero
                    ? "SetWindowsHookEx returned NULL; keeping previous hook"
                    : "SetWindowsHookEx returned NULL; no hook installed");
            return _hookId != IntPtr.Zero; // ancien hook encore posé → état inchangé
        }

        // M2.1 I2 / M3.8 I2 (1.3.0) : une frappe arrivée avant le nouveau hook attend encore
        // l'ancien. Le décrocher tout de suite la laissait passer à l'application, non remappée.
        // On traite d'abord ce qui est en attente (PeekMessage livre les rappels du hook), puis on
        // décroche. Le nouveau hook reçoit les frappes suivantes ; un doublon est écarté.
        var ancien = Volatile.Read(ref _hookId);
        Volatile.Write(ref _hookId, newId);
        if (ancien != IntPtr.Zero)
        {
            Volatile.Write(ref _retiringHookId, ancien);
            try { Win32.PeekMessageW(out _, IntPtr.Zero, 0, 0, Win32.PM_NOREMOVE); }
            finally
            {
                var toUnhook = Interlocked.Exchange(ref _retiringHookId, IntPtr.Zero);
                if (toUnhook != IntPtr.Zero)
                    Win32.UnhookWindowsHookEx(toUnhook);
                _derniereFrappeVue = null;
            }
        }
        return true;
    }

    /// <summary>
    /// Pendant le relais de Reinstall (deux hooks posés, même rappel), une frappe déjà vue par
    /// l'un des deux est rendue à la chaîne sans second traitement : ni double émission ni
    /// double RawKeyDown. Hors relais, appel direct de HookCallback.
    /// </summary>
    private IntPtr HookCallbackSansDoublon(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && _retiringHookId != IntPtr.Zero)
        {
            var s = ReadHookStruct(lParam);
            var cle = (s.vkCode, s.scanCode, s.flags, s.time, s.dwExtraInfo, wParam);
            if (_derniereFrappeVue == cle)
                return Win32.CallNextHookEx(_hookId, nCode, wParam, lParam);
            _derniereFrappeVue = cle;
        }
        return HookCallback(nCode, wParam, lParam);
    }

    /// <summary>
    /// Instant du dernier rappel recu du hook (AG130-10). Compare a la fenetre d'une
    /// sonde, il distingue un hook vivant d'un hook decroche en silence.
    /// </summary>
    public long LastCallbackTicks => Interlocked.Read(ref _lastCallbackTicks);

    /// <summary>
    /// Vrai si une touche du clavier a ete pressee depuis l'appel precedent, vue
    /// autrement que par le hook (AG130-10).
    ///
    /// Le bit de poids faible rendu par <c>GetAsyncKeyState</c> signifie « pressee
    /// depuis le precedent appel », et le lire le consomme : cette sonde est donc le
    /// seul appelant regulier, et elle balaie 0x08 a 0xFE - les boutons de souris
    /// 0x01 a 0x06 sont volontairement hors plage, une souris ne prouve rien sur un
    /// hook clavier. Environ 247 lectures d'une table partagee par tick de sonde.
    /// </summary>
    public static bool AnyKeyPressedSinceLastPoll() => AnyKeyPressed(Win32.GetAsyncKeyState);

    /// <summary>Le balayage seul, sans Win32, pour que le temoin puisse l'eprouver.</summary>
    internal static bool AnyKeyPressed(Func<int, short> readAsyncKeyState)
    {
        bool pressed = false;
        for (int vk = 0x08; vk <= 0xFE; vk++)
        {
            // Pas de sortie anticipee : le bit doit etre consomme sur TOUTES les
            // touches, sinon celles qui restent le rendraient a la sonde suivante et
            // feraient croire a une frappe pendant une fenetre ou personne ne tapait.
            if ((readAsyncKeyState(vk) & 0x0001) != 0) pressed = true;
        }
        return pressed;
    }

    internal static void ObserveSuspendedModifiers(KeyMapper mapper, uint vk, uint scan, uint flags, bool down)
    {
        mapper.TrackPassThroughKey(scan, flags, down);
        if (IsModifierKey(vk) || vk == Win32.VK_NUMLOCK)
            mapper.TrackModifiers(vk, scan, flags, down, notify: false);
    }

    /// <summary>
    /// Audit 1.3.0 n° 5 (corrigé en 1.3.1) : pendant une suspension sans raccourcis, tenir à jour
    /// les tables d'appuis du hook comme hors suspension, sans rien décider. Avant, la sortie
    /// anticipée laissait « tenue » une touche relâchée pendant la suspension : à la reprise,
    /// son appui suivant était lu comme une répétition — avalé s'il avait servi de raccourci,
    /// ou privé du raccourci (Ctrl+Maj+W partait à l'application).
    /// <list type="bullet">
    /// <item>relâche : la touche n'est plus tenue, ni comme appui (<c>_keysDownSeen</c>) ni comme
    /// raccourci servi (<c>_shortcutKeysHeld</c>) ; la relâche elle-même passe à l'application ;</item>
    /// <item>appui : noté, pour qu'une répétition qui se prolonge après la reprise ne devienne pas
    /// un raccourci ; un appui neuf d'une touche de raccourci (relâche perdue) rompt sa tenue,
    /// comme hors suspension.</item>
    /// </list>
    /// Les modificateurs restent à <see cref="ObserveSuspendedModifiers"/>.
    /// </summary>
    private void ObserveSuspendedHeldKey(uint vk, uint time, bool down)
    {
        if (IsModifierKey(vk)) return;
        if (down)
        {
            bool firstPress = !_keysDownSeen.ContainsKey(vk);
            _keysDownSeen[vk] = time;
            if (firstPress) _shortcutKeysHeld.Remove(vk);
        }
        else
        {
            _keysDownSeen.Remove(vk);
            _shortcutKeysHeld.Remove(vk);
        }
    }

    /// <summary>
    /// AG130-07 — une frappe injectee par un AUTRE programme ne nous concerne pas.
    ///
    /// Jusqu'ici seul <c>LLKHF_EXTENDED</c> etait lu : AutoHotkey, le clavier visuel
    /// de Windows et les outils d'accessibilite voyaient leurs frappes remappees
    /// comme des frappes physiques. C'est faux dans les deux sens :
    ///
    /// <list type="bullet">
    /// <item>une macro injecte le caractere qu'elle veut ecrire, pas la touche qu'on
    /// aurait pressee pour l'ecrire — la remapper la trahit ;</item>
    /// <item>le clavier visuel affiche la disposition NATIVE de Windows. Cliquer
    /// « e » y produit « e » ; remapper ce clic ferait mentir ses propres etiquettes.</item>
    /// </list>
    ///
    /// Aucun flag Win32 ne dit QUI a injecte, et c'est sans importance : la reponse
    /// est la meme pour tous. Nos propres injections sont reconnues a leur marqueur
    /// et sortent plus haut, avant celle-ci.
    /// </summary>
    internal static bool IsForeignInjection(IntPtr dwExtraInfo, uint flags, IntPtr ourMarker)
        => (flags & LLKHF_INJECTED) != 0 && dwExtraInfo != ourMarker;

    /// <summary>
    /// AG130-07 revu le 2026-09-24 (C5, decision d'Antoine) : la frappe suit-elle le
    /// chemin physique (modificateurs, raccourcis, RawKeyDown, ProcessKey) ?
    ///
    /// Mesure sur un hote Parsec : toutes les frappes distantes arrivent LLKHF_INJECTED,
    /// dwExtraInfo a 0, avec les scan codes physiques du poste client. AG130-07 les
    /// ecartait toutes : plus aucun remappage, exercices muets. Pendant une session
    /// distante active (revu le 2026-10-30, audit M1 : plus des qu'un hote tourne), une
    /// injection etrangere est donc traitee comme physique ; sinon AG130-07 est inchange
    /// et l'auto-saisie de KeePass ou Bitwarden passe telle quelle. Limites (Parsec sans
    /// signal de session, AnyDesk, RustDesk) : GameRegistry.RemoteSessionMarkers.
    /// Nos propres injections (marqueur) restent exclues dans tous les cas.
    /// </summary>
    internal static bool ShouldTreatAsPhysical(IntPtr dwExtraInfo, uint flags, IntPtr ourMarker, bool remoteSessionActive)
    {
        if (dwExtraInfo == ourMarker) return false;
        return !IsForeignInjection(dwExtraInfo, flags, ourMarker) || remoteSessionActive;
    }

    /// <summary>
    /// Audit 24/09 B1 : la frappe entre-t-elle dans le traitement (modificateurs,
    /// raccourcis, RawKeyDown, ProcessKey) ?
    ///
    /// Un VK_PACKET jamais : Espanso, AutoHotkey <c>SendText</c>, un gestionnaire de mots
    /// de passe, la dictee ou une session RDP y livrent un caractere, et son scanCode
    /// contient ce caractere. Depuis C5, un hote distant le faisait lire comme une touche
    /// physique : « . » (U+002E) devenait la touche C (SC 0x2E), « (3) » donnait « ´.@ ».
    /// Pour toute autre touche, <see cref="ShouldTreatAsPhysical"/> decide.
    /// </summary>
    internal static bool ShouldProcessKeystroke(uint vkCode, IntPtr dwExtraInfo, uint flags, IntPtr ourMarker, bool remoteSessionActive)
    {
        if (vkCode == VK_PACKET) return false;
        return ShouldTreatAsPhysical(dwExtraInfo, flags, ourMarker, remoteSessionActive);
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        // AG130-10 : avant tout filtrage. Un rappel prouve le hook vivant meme quand
        // son contenu est ignore (injection a nous, suspension, pass-through).
        Interlocked.Exchange(ref _lastCallbackTicks, Environment.TickCount64);

        // Audit sécu 2026-05 SEV-A2-04 : try/catch défensif. Une exception remontant
        // d'un callback Win32 LL crash le process sans passer par AppDomain.
        // UnhandledException correctement (callback natif). Hardening défense en
        // profondeur — happy path inchangé.
        try
        {
        if (nCode >= 0)
        {
            // Audit du 25/09 (M-05) : lecture directe. Marshal.PtrToStructure rendait une boîte
            // à chaque rappel (104 octets en AOT) ; la structure est blittable, la copie identique.
            var hookStruct = ReadHookStruct(lParam);

            // Ne pas traiter nos propres injections
            if (hookStruct.dwExtraInfo == INJECTED_FLAG)
                return Win32.CallNextHookEx(_hookId, nCode, wParam, lParam);

            // AG130-07 : ni celles d'un tiers. Sortie avant TrackModifiers : un Maj
            // injecte n'est pas un Maj physique, et le faire entrer dans l'etat des
            // modificateurs desynchroniserait le remappage de la frappe physique
            // suivante. C5 : sauf sur un hote de prise en main a distance, ou ces
            // injections SONT les frappes de l'utilisateur (lecture d'un booleen).
            // Audit 24/09 B1 : jamais un VK_PACKET, hote distant ou non - son scanCode est
            // un caractere, ni a remapper ni a faire entrer dans TrackModifiers.
            if (!ShouldProcessKeystroke(hookStruct.vkCode, hookStruct.dwExtraInfo, hookStruct.flags, INJECTED_FLAG, _remoteSessionActive))
                return Win32.CallNextHookEx(_hookId, nCode, wParam, lParam);

            int msg = wParam.ToInt32();
            bool isKeyDown = msg == (int)Win32.WM_KEYDOWN || msg == (int)Win32.WM_SYSKEYDOWN;
            bool isKeyUp = msg == (int)Win32.WM_KEYUP || msg == (int)Win32.WM_SYSKEYUP;
            if (isKeyDown || isKeyUp)
            {
                var physicalKey = (hookStruct.scanCode, (hookStruct.flags & 0x01) != 0);   // LLKHF_EXTENDED, même clé que KeyMapper
                if (isKeyDown) _lastDownTime[physicalKey] = hookStruct.time;
                else _lastDownTime.Remove(physicalKey);
            }

            // Suspension : aucun remappage, raccourci, notification ni émission.
            // Garder les modificateurs physiques et l'association down/up pour la reprise ;
            // nos injections ont déjà été exclues ci-dessus.
            if (_passThroughAll && !ShortcutsWhilePassThrough)
            {
                if (isKeyDown || isKeyUp)
                {
                    ObserveSuspendedModifiers(_mapper, hookStruct.vkCode, hookStruct.scanCode, hookStruct.flags, isKeyDown);
                    ObserveSuspendedHeldKey(hookStruct.vkCode, hookStruct.time, isKeyDown);
                }
                return Win32.CallNextHookEx(_hookId, nCode, wParam, lParam);
            }

            if (isKeyDown || isKeyUp)
            {
                // ── Détection changement de layout via Ctrl+Shift ──
                // Windows change le layout du foreground thread quand Ctrl+Shift
                // est pressé et relâché SANS qu'une 3e touche ait été pressée.
                if (isKeyDown) _mapper.ResyncModifiersWithPhysicalState(); // EW-1 : relâchement perdu
                bool wasCtrlShift = _mapper.IsToggleShortcut();

                // Toujours tracker les modificateurs (même quand désactivé)
                // pour que Ctrl+Shift+CapsLock fonctionne dans tous les cas
                _mapper.TrackModifiers(hookStruct.vkCode, hookStruct.scanCode, hookStruct.flags, isKeyDown);

                bool isCtrlShift = _mapper.IsToggleShortcut();

                // Ctrl+Shift vient de s'activer sur un appui → reset du flag (audit v1.3.1 P1-4 :
                // jamais sur le relâchement d'AltGr ou d'Alt qui ferait redevenir IsToggleShortcut vrai).
                if (isKeyDown && !wasCtrlShift && isCtrlShift)
                    _nonModifierPressed = false;

                // Touche non-modificateur pressée pendant Ctrl+Shift → c'était un raccourci.
                // Audit v1.3.0 P1-6 : Right Alt (AltGr = 0xA5) envoie aussi un LCtrl fantôme ;
                // Shift+AltGr ne doit jamais déclencher LayoutMayHaveChanged.
                if (isKeyDown && ((isCtrlShift && !IsModifierKey(hookStruct.vkCode)) || hookStruct.vkCode == 0xA5))
                    _nonModifierPressed = true;

                // Ctrl+Shift relâché sans touche intermédiaire → possible changement de layout
                if (wasCtrlShift && !isCtrlShift && !_nonModifierPressed)
                    SubscriberGuard.Raise(LayoutMayHaveChanged, _host, "KeyboardHook.LayoutMayHaveChanged");

                // Appui neuf ou répétition (M1.4 I1) : seul un appui neuf peut devenir raccourci.
                bool firstPress = false;
                if (!IsModifierKey(hookStruct.vkCode))
                {
                    if (isKeyDown)
                    {
                        firstPress = !_keysDownSeen.ContainsKey(hookStruct.vkCode);
                        _keysDownSeen[hookStruct.vkCode] = hookStruct.time;
                    }
                    else _keysDownSeen.Remove(hookStruct.vkCode);
                }

                // Touche servie comme raccourci : sa répétition et sa relâche restent au
                // raccourci, sans le redéclencher (AFH-3), même si Ctrl ou Maj est lâché avant.
                // Un appui neuf (relâche perdue) reprend le chemin normal.
                if (_shortcutKeysHeld.Contains(hookStruct.vkCode))
                {
                    if (!isKeyDown)
                    {
                        _shortcutKeysHeld.Remove(hookStruct.vkCode);
                        return (IntPtr)1;
                    }
                    if (!firstPress)
                        return (IntPtr)1;
                    _shortcutKeysHeld.Remove(hookStruct.vkCode);
                }

                // Détecter Ctrl+Shift+CapsLock même quand désactivé
                if (hookStruct.vkCode == 0x14 && isKeyDown && firstPress && _mapper.IsToggleShortcut())
                {
                    _shortcutKeysHeld.Add(hookStruct.vkCode);
                    _mapper.EmitNeutralKeyToPreventLayoutSwitch();
                    _mapper.HandleToggleShortcut();
                    return (IntPtr)1; // Bloquer le CapsLock — seul le toggle on/off est voulu
                }

                // Détecter Ctrl+Shift+<touche> → ouvrir/fermer la recherche de caractère.
                // Audit du 25/09 (M-04) : l'appui et modificateurs d'abord.
                // Audit v1.3.0 P0-3 : en saisie sécurisée, absorber la touche pour qu'elle ne
                // ferme jamais la fenêtre du navigateur (Ctrl+Maj+W), sans ouvrir la recherche (R11).
                if (isKeyDown && firstPress && _mapper.MatchesShortcutModifiers(_modsSearch) &&
                    _vkSearch != 0 &&
                    _mapper.MatchesShortcutKey(_vkSearch, hookStruct.vkCode, hookStruct.scanCode))
                {
                    var action = ClassifyShortcut(_mapper.AdvancedFeaturesSuppressed, _vkSearch);
                    if (action != ShortcutAction.Ignore)
                    {
                        _shortcutKeysHeld.Add(hookStruct.vkCode);
                        _mapper.AbandonPendingForShortcut(); // M1.1 I3 : un raccourci abandonne l'accent (AFH-2)
                        _mapper.EmitNeutralKeyToPreventLayoutSwitch();
                        if (action == ShortcutAction.OpenWindow)
                            SubscriberGuard.Raise(SearchRequested, _host, "KeyboardHook.SearchRequested");
                        else
                            SubscriberGuard.Raise(SearchBlockedBySecureInput, _host, "KeyboardHook.SearchBlockedBySecureInput");
                        return (IntPtr)1;
                    }
                }

                // Détecter Ctrl+Shift+<touche> → ouvrir/fermer le clavier virtuel
                // R11 : même garde « saisie sécurisée » que la recherche — sans elle, le
                // clavier virtuel s'affiche au-dessus d'un champ mot de passe.
                // Audit v1.3.0 P0-3 : absorber la touche en saisie sécurisée pour éviter Ctrl+Maj+Q.
                if (isKeyDown && firstPress && _mapper.MatchesShortcutModifiers(_modsVirtualKeyboard) &&
                    _vkVirtualKeyboard != 0 &&
                    _mapper.MatchesShortcutKey(_vkVirtualKeyboard, hookStruct.vkCode, hookStruct.scanCode))
                {
                    var action = ClassifyShortcut(_mapper.AdvancedFeaturesSuppressed, _vkVirtualKeyboard);
                    if (action != ShortcutAction.Ignore)
                    {
                        _shortcutKeysHeld.Add(hookStruct.vkCode);
                        _mapper.AbandonPendingForShortcut(); // M1.1 I3 : un raccourci abandonne l'accent (AFH-2)
                        _mapper.EmitNeutralKeyToPreventLayoutSwitch();
                        if (action == ShortcutAction.OpenWindow)
                            SubscriberGuard.Raise(VirtualKeyboardRequested, _host, "KeyboardHook.VirtualKeyboardRequested");
                        else
                            SubscriberGuard.Raise(VirtualKeyboardBlockedBySecureInput, _host, "KeyboardHook.VirtualKeyboardBlockedBySecureInput");
                        return (IntPtr)1;
                    }
                }

                // Notifier le keydown pour animation du clavier virtuel (pas en pass-through).
                // A20 (audit 1.3.0, SEC-1) : rien en saisie sécurisée. Clavier virtuel, Leçons
                // et tutoriel surlignaient sinon les touches d'un mot de passe, à l'écran.
                if (ShouldNotifyRawKeyDown(isKeyDown, _passThroughAll, _mapper.KeyDisplaySuppressed))
                {
                    SubscriberGuard.Raise(RawKeyDown, hookStruct.scanCode, _host, "KeyboardHook.RawKeyDown");
                    SubscriberGuard.Raise(RawKeyDownDetailed, hookStruct.scanCode, (hookStruct.flags & 0x01) != 0, _host, "KeyboardHook.RawKeyDownDetailed");
                }

                if (_enabled)
                {
                    bool handled = _mapper.ProcessKey(
                        hookStruct.vkCode,
                        hookStruct.scanCode,
                        hookStruct.flags,
                        isKeyDown);

                    if (handled)
                        return (IntPtr)1; // Bloquer la touche originale
                }
                else
                {
                    _mapper.TrackPassThroughKey(hookStruct.scanCode, hookStruct.flags, isKeyDown);
                }
            }
        }

        return Win32.CallNextHookEx(_hookId, nCode, wParam, lParam);
        }
        catch (Exception ex)
        {
            // SEV-A2-04 : log + fallthrough vers CallNextHookEx pour ne pas perdre
            // la frappe et ne pas crash le process. Le service de log hôte absorbe
            // ses propres erreurs en interne.
            try { _host.Log("KeyboardHook.HookCallback", ex); } catch { }
            return Win32.CallNextHookEx(_hookId, nCode, wParam, lParam);
        }
    }

    private static unsafe Win32.KBDLLHOOKSTRUCT ReadHookStruct(IntPtr lParam) => *(Win32.KBDLLHOOKSTRUCT*)lParam;

    /// <summary>Sort d'un raccourci de fenêtre (audit v1.3.0 P0-3 + R11).</summary>
    internal enum ShortcutAction { Ignore, OpenWindow, AbsorbBlocked }

    /// <summary>
    /// R11 + P0-3 : un raccourci non configuré (VK nul) est ignoré ; hors saisie sécurisée,
    /// il ouvre sa fenêtre ; en saisie sécurisée, il n'ouvre rien mais absorbe la touche pour
    /// empêcher la fenêtre active (ex. Chrome sur Ctrl+Maj+W) de se fermer.
    /// </summary>
    internal static ShortcutAction ClassifyShortcut(bool advancedFeaturesSuppressed, uint configuredVk)
    {
        if (configuredVk == 0) return ShortcutAction.Ignore;
        return advancedFeaturesSuppressed ? ShortcutAction.AbsorbBlocked : ShortcutAction.OpenWindow;
    }

    /// <summary>
    /// R11 : un raccourci qui fait surgir une fenêtre par-dessus le premier plan ne
    /// s'arme pas au-dessus d'une saisie sécurisée.
    /// </summary>
    internal static bool ShortcutOpensWindow(bool advancedFeaturesSuppressed, uint configuredVk) =>
        ClassifyShortcut(advancedFeaturesSuppressed, configuredVk) == ShortcutAction.OpenWindow;

    /// <summary>A20 : un appui n'est annoncé aux fenêtres qui le dessinent ni en passage total, ni en saisie sécurisée.</summary>
    internal static bool ShouldNotifyRawKeyDown(bool isKeyDown, bool passThroughAll, bool keyDisplaySuppressed) =>
        isKeyDown && !passThroughAll && !keyDisplaySuppressed;

    private static bool IsModifierKey(uint vkCode) => vkCode is
        0xA0 or 0xA1 or 0x10 or  // LShift, RShift, Shift
        0xA2 or 0xA3 or 0x11 or  // LCtrl, RCtrl, Ctrl
        0xA4 or 0xA5 or 0x12 or  // LAlt, RAlt, Alt
        0x5B or 0x5C;             // LWin, RWin

    public void Dispose()
    {
        // Audit v1.3.1 P2 (ARM64) : échange atomique pour EmergencyUnhook appelé depuis un fil tiers.
        var hook = Interlocked.Exchange(ref _hookId, IntPtr.Zero);
        if (hook != IntPtr.Zero)
            Win32.UnhookWindowsHookEx(hook);
        var retiring = Interlocked.Exchange(ref _retiringHookId, IntPtr.Zero);
        if (retiring != IntPtr.Zero)
            Win32.UnhookWindowsHookEx(retiring);
    }
}
