// Le clavier « papier » de la refonte 1.3.0 : Leçons F (carte à quatre légendes) et clavier
// virtuel A (couche active), maquettes du 07/10. Le tutoriel d'accueil garde KeyboardRenderer.
namespace AZERTYGlobal;

internal enum PaperKeyboardMode
{
    /// <summary>Leçons : les quatre légendes de chaque touche, lettre seule en haut à gauche.</summary>
    Map,
    /// <summary>Clavier virtuel : un signe par touche, celui qu'elle tape maintenant.</summary>
    ActiveLayer,
}

/// <summary>Ce que le clavier montre : modificateurs tenus, touche morte en attente, touches à
/// frapper et leur ordre.</summary>
internal sealed class PaperKeyboardState
{
    public bool Shift { get; init; }
    public bool AltGr { get; init; }
    public bool CapsLock { get; init; }
    public bool Ctrl { get; init; }
    public bool Alt { get; init; }
    public string? ActiveDeadKey { get; init; }
    /// <summary>Audit v1.3.1 P1-14 : vrai quand ActiveDeadKey est une couche maintenable verrouillée.</summary>
    public bool LayerLocked { get; init; }
    public uint PressedScancode { get; init; }
    /// <summary>Touche de la dernière faute (Leçons), cerclée jusqu'à la correction.</summary>
    public uint ErrorScancode { get; init; }
    /// <summary>Touches à frapper ou tenir (cernées). Les touches de contexte sans
    /// scancode (Maj, AltGr, Alt) se donnent par <see cref="TargetContextLabels"/>.</summary>
    public HashSet<uint> TargetScancodes { get; } = new();
    public HashSet<string> TargetContextLabels { get; } = new(StringComparer.Ordinal);
    /// <summary>Ordre des gestes venus de la recherche : pastille « 1 » ou « 2 ».</summary>
    public Dictionary<uint, int> StepBadges { get; } = new();
    /// <summary>Pastilles des touches de contexte sans scancode (Maj, AltGr), par étiquette.</summary>
    public Dictionary<string, int> ContextStepBadges { get; } = new(StringComparer.Ordinal);
    /// <summary>Clavier virtuel : le nom que la consigne donne à une touche à pastille
    /// (« Frappez ù »), gravure de <see cref="Gesture.KeyLabel"/>. La touche le montre en
    /// grand, et ce qu'elle tape dans la couche courante en petit (revue du 07/10, P1 n°2).</summary>
    public Dictionary<uint, string> StepKeyNames { get; } = new();
    /// <summary>Leçons : filtre des légendes (<see cref="KeyboardRenderProfile.Lesson"/>) ou
    /// carte complète (<see cref="KeyboardRenderProfile.Full"/>).</summary>
    public KeyboardRenderProfile Profile { get; init; } = KeyboardRenderProfile.Full;
    public HashSet<string> LessonVisibleCharacters { get; } = new(StringComparer.Ordinal);
    public string? HintCharacter { get; init; }
    /// <summary>Accueil (<see cref="PaperKeyboardMode.Map"/>) : la couche de base seule, centrée
    /// sur chaque touche comme une gravure du commerce.</summary>
    public bool CenteredBase { get; init; }
    /// <summary>Accueil : touches dont le signe est encadré de bleu, celles qui changent.</summary>
    public HashSet<uint> FramedScancodes { get; } = new();
    /// <summary>Accueil : touches de fonction qui gardent leur nom (<see cref="VirtualKeyboard.VisualKey.Label"/>) ;
    /// les autres restent muettes.</summary>
    public HashSet<string> NamedFunctionLabels { get; } = new(StringComparer.Ordinal);
    /// <summary>Carte (<see cref="PaperKeyboardMode.Map"/>) du parcours : toutes les légendes
    /// restent à leur place, celles de la couche active en encre, les autres en
    /// <see cref="PaperKeyboard.InactiveLegendInk"/> (remontée n° 10 d'Antoine, 07/11).</summary>
    public bool EmphasizeActiveLayer { get; init; }
    /// <summary>Assombrit les touches non ciblées dès qu'au moins une touche est guidée
    /// (parcours + Leçons, décision d'Antoine du 2026-12-09).</summary>
    public bool DimUntargetedKeys { get; init; }
}

internal static class PaperKeyboard
{
    /// <summary>Touche de 48 px des maquettes : les tailles de légende s'y rapportent.</summary>
    private const float MockKey = 48f;

    private const uint ScanSpace = 0x39;
    private const uint ScanBackspace = 0x0E;
    private const uint ScanEnter = 0x1C;

    /// <summary>Le clavier centré dans <paramref name="bounds"/>, à la plus grande échelle qui
    /// tient ; même géométrie que <see cref="KeyboardRenderer"/>, donc mêmes zones de clic
    /// (<see cref="KeyboardRenderer.BuildHitTestRects(KeyboardPlacement)"/>).</summary>
    internal static KeyboardPlacement Place(Win32.RECT bounds) => KeyboardRenderer.Place(bounds);

    /// <summary>Le clavier à une taille de touche fixe (px par unité), en haut à gauche de
    /// <paramref name="origin"/>.</summary>
    internal static KeyboardPlacement PlaceAt(int x, int y, float unit) => new(x, y, unit);

    /// <summary>Taille occupée par le clavier à une échelle donnée.</summary>
    internal static (int Width, int Height) Size(float unit)
    {
        float right = 0, bottom = 0;
        foreach (var k in KeyboardRenderer.VisualKeys)
        {
            right = Math.Max(right, k.X + k.W);
            bottom = Math.Max(bottom, k.Y + k.H);
        }
        return ((int)(right * unit), (int)(bottom * unit));
    }

    internal static void Draw(IntPtr hdc, KeyboardPlacement placement, Layout layout, PaperKeyboardMode mode,
        PaperKeyboardState state, WindowFonts? fonts)
    {
        Win32.SetBkMode(hdc, Win32.TRANSPARENT);
        var k = new FontScale(placement.Scale / MockKey, fonts);
        foreach (var key in KeyboardRenderer.VisualKeys)
            DrawKey(hdc, ToRect(key, placement), key, layout, mode, state, k);
    }

    /// <summary>Le cadre d'une touche, comme <see cref="KeyboardRenderer"/> le calcule.</summary>
    internal static Win32.RECT ToRect(VirtualKeyboard.VisualKey key, KeyboardPlacement p) => new()
    {
        left = p.OriginX + (int)(key.X * p.Scale),
        top = p.OriginY + (int)(key.Y * p.Scale),
        right = p.OriginX + (int)((key.X + key.W) * p.Scale) - 1,
        bottom = p.OriginY + (int)((key.Y + key.H) * p.Scale) - 1,
    };

    // ── Une touche ─────────────────────────────────────────────────────

    internal static bool HasGuidedTargets(PaperKeyboardState state) =>
        state.TargetScancodes.Count > 0 || state.TargetContextLabels.Count > 0
        || state.StepBadges.Count > 0 || state.ContextStepBadges.Count > 0;

    internal static bool ShouldDimKey(PaperKeyboardState state, bool target, int step, bool held,
        bool armed, bool pressed, bool error) =>
        state.DimUntargetedKeys && HasGuidedTargets(state)
        && !target && step == 0 && !held && !armed && !pressed && !error;

    private static void DrawKey(IntPtr hdc, Win32.RECT rect, VirtualKeyboard.VisualKey key, Layout layout,
        PaperKeyboardMode mode, PaperKeyboardState state, FontScale k)
    {
        bool isoEnter = key.Scancode == ScanEnter && key.H > VirtualKeyboard.KEY_H;
        bool function = key.IsContextual;
        KeyDefinition? def = null;
        if (!function && key.Scancode != 0)
            layout.Keys.TryGetValue(key.Scancode, out def);
        if (def != null && state.Profile != KeyboardRenderProfile.Full)
            def = Filter(def, key.Scancode, state);

        bool held = function && IsHeld(key, state);
        bool target = (key.Scancode != 0 && state.TargetScancodes.Contains(key.Scancode))
                      || (function && state.TargetContextLabels.Contains(key.ContextId ?? key.Label));
        state.StepBadges.TryGetValue(key.Scancode, out int step);
        if (key.Scancode == 0) step = 0;
        if (function && step == 0 && state.ContextStepBadges.TryGetValue(key.ContextId ?? key.Label, out int contextStep))
            step = contextStep;
        bool pressed = key.Scancode != 0 && key.Scancode == state.PressedScancode;
        bool error = key.Scancode != 0 && key.Scancode == state.ErrorScancode;

        // Ce que la touche montre en couche active.
        string? active = null;
        bool activeIsDeadKey = false, armed = false;
        if (mode == PaperKeyboardMode.ActiveLayer && def != null)
        {
            if (state.ActiveDeadKey != null)
            {
                string? raw = def.GetOutput(state.Shift, state.AltGr, state.CapsLock);
                armed = raw == state.ActiveDeadKey;
                active = DeadKeyResult(raw, layout, state.ActiveDeadKey, state.LayerLocked);
                activeIsDeadKey = state.LayerLocked && IsDeadKeyRef(active);
            }
            else
            {
                active = def.GetOutput(state.Shift, state.AltGr, state.CapsLock);
                activeIsDeadKey = IsDeadKeyRef(active);
            }
        }
        bool empty = mode == PaperKeyboardMode.ActiveLayer && !function && key.Scancode != ScanSpace
                     && string.IsNullOrEmpty(active);
        bool dimmed = ShouldDimKey(state, target, step, held, armed, pressed, error);

        // Fond et contour.
        uint fill = function ? PaperTheme.FunctionKey : PaperTheme.Surface;
        uint border = PaperTheme.Border;
        int borderWidth = 1;
        int penStyle = Win32.PS_SOLID;
        bool onAction = false;
        int stateWidth = Math.Max(2, (int)Math.Round(2 * k.Value));
        if (!held && (target || step > 0))
        {
            // Le plein bleu dit « tenu ou allumé en ce moment » ; un geste à faire est cerné et
            // numéroté (revue du 07/10, P1 du clavier A), de la couleur de son étape. Les Leçons
            // aussi depuis le 24/10 : une cible pleine cachait l'appui et Verr. Maj. allumée.
            border = StepColor(step);
            borderWidth = stateWidth;
            if (step == 1 && PaperTheme.Step1Fill != PaperTheme.Surface)
            {
                fill = PaperTheme.Step1Fill;
                onAction = PaperTheme.Step1Fill == PaperTheme.Step1;
            }
        }
        else if (held)
        {
            fill = border = PaperTheme.Action;
            onAction = true;
        }
        else if (armed)
        {
            fill = PaperTheme.ActionTint;
            border = PaperTheme.Action;
            borderWidth = stateWidth;
        }
        else if (dimmed)
        {
            fill = function ? PaperTheme.DimmedFunctionKey : PaperTheme.DimmedKey;
            border = PaperTheme.DimmedBorder;
        }
        else if (empty)
        {
            fill = PaperTheme.Paper;
            border = PaperTheme.KeyFadedBorder;
        }
        else if (activeIsDeadKey)
        {
            border = PaperTheme.TextSecondary;
            penStyle = Win32.PS_DASH;
        }
        if (error)
        {
            border = PaperTheme.Error;
            borderWidth = stateWidth;
        }
        else if (pressed && !onAction)
        {
            fill = PaperTheme.ActionTint;
            border = PaperTheme.Action;
            borderWidth = stateWidth;
        }

        int radius = Math.Max(2, (int)Math.Round(3 * k.Value));
        if (isoEnter)
            DrawIsoEnter(hdc, rect, key, fill, border, borderWidth);
        else
            PaperDraw.RoundBox(hdc, rect, fill, border, radius, borderWidth, penStyle);

        // La faute se voit aussi hors de la touche : un anneau rouge dans l'interstice. Le
        // liseré seul disparaissait sur une touche cible pleine bleue (faute à l'espace fine).
        if (error)
            ErrorRing(hdc, rect, radius, stateWidth);

        // Contenu.
        var nameArea = isoEnter ? IsoEnterTop(rect, key) : rect;
        if (state.CenteredBase && mode == PaperKeyboardMode.Map)
        {
            DrawCenteredContent(hdc, rect, nameArea, key, def, state, k);
            return;
        }
        if (function || (def == null && key.Scancode != ScanSpace))
            DrawFunctionName(hdc, nameArea, key, mode, onAction, k, dimmed);
        else if (mode == PaperKeyboardMode.ActiveLayer && step > 0
                 && state.StepKeyNames.TryGetValue(key.Scancode, out var stepName))
            DrawStepKeyName(hdc, rect, key, stepName, active, onAction, k);
        else if (mode == PaperKeyboardMode.ActiveLayer)
            DrawActiveSign(hdc, rect, key, active, activeIsDeadKey, onAction, k, dimmed);
        else if (def != null)
            DrawLegends(hdc, rect, key, def, onAction, k,
                state.EmphasizeActiveLayer ? ActiveLegend(def, key.Scancode, state.Shift, state.AltGr, state.CapsLock) ?? "" : null,
                state.EmphasizeActiveLayer ? def.GetOutput(state.Shift, state.AltGr, state.CapsLock) : null,
                dimmed);

        if (step > 0)
            DrawBadge(hdc, rect, step, k);
    }

    private static bool IsHeld(VirtualKeyboard.VisualKey key, PaperKeyboardState state) => key.Label switch
    {
        "Maj ⇧" => state.Shift,
        "AltGr" => state.AltGr,
        "Verr. Maj." => state.CapsLock,
        "Ctrl" => state.Ctrl,
        "Alt" => state.Alt,
        _ => false,
    };

    private static KeyDefinition Filter(KeyDefinition def, uint scancode, PaperKeyboardState state)
    {
        string? F(int layer, string? value) => KeyboardRenderer.IsSlotVisible(state.Profile, scancode, layer, value,
            state.LessonVisibleCharacters, state.HintCharacter) ? value : null;
        return new KeyDefinition
        {
            Position = def.Position, Scancode = def.Scancode,
            Base = F(0, def.Base), Shift = F(1, def.Shift), AltGr = F(2, def.AltGr), ShiftAltGr = F(3, def.ShiftAltGr),
            Caps = F(4, def.Caps), CapsShift = F(5, def.CapsShift), CapsAltGr = F(6, def.CapsAltGr),
            CapsShiftAltGr = F(7, def.CapsShiftAltGr),
        };
    }

    /// <summary>Ce que donne la touche après la touche morte en attente ; suit exactement
    /// <see cref="TypingEngine.Core.CompositionEngine"/> : la table de la première touche morte
    /// s'applique au signe isolé de la seconde (sauf l'espace isolé d'une autre touche morte,
    /// audit du 03/12/2026), et le double appui sur la même touche morte garde son repli isolé.
    /// En couche maintenable verrouillée (<paramref name="layerLocked"/>), suit <c>KeyMapper</c> :
    /// Espace émet une espace ordinaire et les touches mortes <c>dk_*</c> s'arment sans chaînage.</summary>
    internal static string? DeadKeyResult(string? raw, Layout layout, string activeDeadKey, bool layerLocked = false)
    {
        if (string.IsNullOrEmpty(raw) || !layout.DeadKeys.TryGetValue(activeDeadKey, out var dk))
            return null;
        if (layerLocked)
        {
            if (raw == " ") return " ";
            if (IsDeadKeyRef(raw)) return raw;
            return dk.Apply(raw);
        }
        if (IsDeadKeyRef(raw))
        {
            var secondDk = layout.DeadKeys.GetValueOrDefault(raw);
            string? secondIsolated = secondDk?.GetIsolated();
            if (string.IsNullOrEmpty(secondIsolated))
                return null;
            if (string.Equals(raw, activeDeadKey, StringComparison.Ordinal))
                return dk.Apply(secondIsolated) ?? secondIsolated;
            if (secondIsolated == " ")
                return null;
            return dk.Apply(secondIsolated);
        }
        return dk.Apply(raw);
    }

    // ── Touches de fonction ────────────────────────────────────────────

    /// <summary>Nom d'une touche de fonction : centré au clavier virtuel (choix d'Antoine, 07/10),
    /// en bas à gauche aux Leçons comme sur la maquette F.</summary>
    private static void DrawFunctionName(IntPtr hdc, Win32.RECT rect, VirtualKeyboard.VisualKey key, PaperKeyboardMode mode,
        bool onAction, FontScale k, bool dimmed = false)
    {
        string name = FunctionName(key.Label);
        bool backspace = key.Scancode == ScanBackspace;
        uint color = onAction ? PaperTheme.OnAction : dimmed ? PaperTheme.PaleText : PaperTheme.TextSecondary;
        if (mode == PaperKeyboardMode.ActiveLayer || backspace)
        {
            int size = backspace ? 20 : 12;
            var font = k.Font(backspace ? AppFonts.Symbols : AppFonts.Text, Scaled(size, k.Value * MockKey / 50f), onAction ? TypeRamp.Semibold : TypeRamp.Regular);
            PaperText.DrawLine(hdc, name, font, rect, color, TextAlign.Center);
            return;
        }
        // Centré comme sur le clavier virtuel : un seul style de touche de fonction (QCM du 07/10).
        var small = k.Font(AppFonts.Text, Scaled(11, k), onAction ? TypeRamp.Semibold : TypeRamp.Regular);
        PaperText.DrawLine(hdc, name, small, rect, color, TextAlign.Center);
    }

    /// <summary>Nom affiché : « Maj » sans flèche ; le reste comme partout ailleurs.</summary>
    private static string FunctionName(string label) => label switch
    {
        "Maj ⇧" => L.Gesture_LineShift,
        _ => L.Keyboard_KeyCap(label),
    };

    /// <summary>Partie haute de l'Entrée ISO, où se pose son nom.</summary>
    private static Win32.RECT IsoEnterTop(Win32.RECT rect, VirtualKeyboard.VisualKey key)
    {
        int height = rect.bottom - rect.top;
        return rect with { bottom = rect.top + (int)(height * (VirtualKeyboard.KEY_H / key.H)) };
    }

    private static void DrawIsoEnter(IntPtr hdc, Win32.RECT rect, VirtualKeyboard.VisualKey key, uint fill, uint border, int borderWidth)
    {
        int width = rect.right - rect.left;
        int stepY = IsoEnterTop(rect, key).bottom;
        int bottomLeft = rect.right - (int)(width * (1.25f / key.W));
        var pts = new Win32.POINT[]
        {
            new() { x = rect.left, y = rect.top },
            new() { x = rect.right, y = rect.top },
            new() { x = rect.right, y = rect.bottom },
            new() { x = bottomLeft, y = rect.bottom },
            new() { x = bottomLeft, y = stepY },
            new() { x = rect.left, y = stepY },
        };
        var brush = Win32.CreateSolidBrush(fill);
        var pen = Win32.CreatePen(Win32.PS_SOLID, borderWidth, border);
        var oldBrush = Win32.SelectObject(hdc, brush);
        var oldPen = Win32.SelectObject(hdc, pen);
        Win32.Polygon(hdc, pts, pts.Length);
        Win32.SelectObject(hdc, oldPen);
        Win32.SelectObject(hdc, oldBrush);
        Win32.DeleteObject(pen);
        Win32.DeleteObject(brush);
    }

    // ── Couche active (clavier virtuel A) ──────────────────────────────

    private static void DrawActiveSign(IntPtr hdc, Win32.RECT rect, VirtualKeyboard.VisualKey key, string? value,
        bool deadKey, bool onAction, FontScale k, bool dimmed = false)
    {
        if (string.IsNullOrEmpty(value)) return;
        var u = k.Times(MockKey / 50f); // tailles de la maquette A, touche de 50 px
        uint ink = onAction ? PaperTheme.OnAction : dimmed ? PaperTheme.PaleText : PaperTheme.Ink;
        uint secondary = onAction ? PaperTheme.OnAction : dimmed ? PaperTheme.PaleText : PaperTheme.TextSecondary;

        // Espace : ce qu'elle tape se dit en mots (« insécable fine »).
        if (key.Scancode == ScanSpace && value.Length == 1 && char.IsWhiteSpace(value[0]))
        {
            if (value == " ") return;
            var nameFont = u.Font(AppFonts.Text, Scaled(12, u), TypeRamp.Regular);
            PaperText.DrawLine(hdc, SpaceName(value), nameFont, rect, secondary, TextAlign.Center);
            return;
        }

        string display = Display(value);
        if (display.Length > 2 && !display.StartsWith('◌'))
        {
            // Nom d'un invisible (« esp. ins. ») : petit, comme un nom de touche.
            var nameFont = u.Font(AppFonts.Text, Scaled(12, u), TypeRamp.Regular);
            PaperText.DrawLine(hdc, display, nameFont, rect, secondary, TextAlign.Center);
            return;
        }
        var font = u.Font(AppFonts.Title, Scaled(deadKey ? 28 : 23, u), TypeRamp.Semibold);
        PaperText.DrawLine(hdc, display, font, rect, ink, TextAlign.Center);
    }

    /// <summary>Touche à pastille : le nom que dit la consigne (« ù ») en grand, ce qu'elle tape
    /// maintenant (« ´ ») en petit en haut à gauche ; la pastille garde le coin haut droit.</summary>
    private static void DrawStepKeyName(IntPtr hdc, Win32.RECT rect, VirtualKeyboard.VisualKey key, string name,
        string? active, bool onAction, FontScale k)
    {
        var u = k.Times(MockKey / 50f);
        uint ink = onAction ? PaperTheme.OnAction : PaperTheme.Ink;
        uint secondary = onAction ? PaperTheme.OnAction : PaperTheme.TextSecondary;
        bool space = key.Scancode == ScanSpace;
        // Un mot (« Espace ») se pose comme un nom de touche ; une gravure comme un signe.
        var nameFont = name.Length > 2
            ? u.Font(AppFonts.Text, Scaled(12, u), TypeRamp.Semibold)
            : u.Font(AppFonts.Title, Scaled(23, u), TypeRamp.Semibold);
        PaperText.DrawLine(hdc, name, nameFont, rect, ink, TextAlign.Center);

        string? typed = TypedBesideName(name, active, space);
        if (typed == null) return;
        // Le signe dans la police des signes, assez grand pour qu'un accent seul se lise.
        // Un accent seul a un trait fin : il garde la taille et l'encre d'un signe.
        bool accent = IsDeadKeyRef(active);
        var font = space
            ? u.Font(AppFonts.Text, Scaled(11, u), TypeRamp.Regular)
            : u.Font(AppFonts.Title, Scaled(accent ? 22 : 13, u), TypeRamp.Semibold);
        var (ascent, descent) = PaperText.Metrics(hdc, font);
        // En haut à gauche : un accent seul y reste un accent (en bas, « ´ » passait pour une
        // virgule) ; la pastille tient le coin d'en face.
        int lineTop = rect.top + Scaled(accent ? -2 : 2, u);
        int baseline = lineTop + (font.Height - (ascent + descent)) / 2 + ascent;
        int x = rect.left + Scaled(6, u);
        PaperText.Draw(hdc, typed, font, x, baseline, accent ? ink : secondary);
    }

    /// <summary>Le petit signe d'une touche à pastille : ce qu'elle tape dans la couche courante,
    /// ou rien s'il redit son nom (« z » sous « Z ») ou si elle ne tape rien.</summary>
    internal static string? TypedBesideName(string name, string? active, bool space)
    {
        if (string.IsNullOrEmpty(active) || (space && active == " ")) return null;
        string typed = space && active.Length == 1 && char.IsWhiteSpace(active[0]) ? SpaceName(active) : Display(active);
        return string.Equals(typed, name, StringComparison.OrdinalIgnoreCase) ? null : typed;
    }

    // ── Carte à quatre légendes (Leçons F) ─────────────────────────────

    /// <summary>Encre des légendes hors couche active, sur la carte de l'onboarding : lisible,
    /// en retrait. Réglée en direct avec Antoine (remontée n° 10, 07/11).</summary>
    internal static uint InactiveLegendInk = PaperTheme.Pale;

    /// <summary>Encre des légendes de la couche active, sur la carte du parcours : bleu foncé
    /// (#1A2FA0), demandé par Antoine le 07/11 (remontée n° 10).</summary>
    // Constante : un champ statique ajouté à chaud n'est pas initialisé (il valait 0, du noir).
    internal const uint ActiveLegendInk = PaperTheme.Action; // #1A3EF2, QCM d'Antoine du 07/11 : « Bleu plus clair »

    /// <summary>Ce que montre une légende : la lettre gravée devient sa capitale quand c'est elle
    /// que la touche tape (a → A sous Maj ou Verr. Maj., é → É en Verr. Maj.).</summary>
    internal static string? ShownLegend(string? value, string? activeLegend, string? output)
        => value != null && value == activeLegend && !string.IsNullOrEmpty(output) ? output : value;

    /// <summary>Légendes gravées sur la carte : Base, Maj (sauf sur une lettre, dont la capitale
    /// se lit dans la lettre), Maj+AltGr (s'il diffère d'AltGr), AltGr ; l'espace n'a que ses deux
    /// légendes de droite.</summary>
    internal static string?[] DrawnLegends(KeyDefinition def, uint scancode)
    {
        if (scancode == ScanSpace) return new[] { def.ShiftAltGr, def.AltGr };
        bool letter = KeyboardRenderer.IsLetterKey(scancode) && def.Base is { Length: 1 } b && char.IsLetter(b[0]);
        return new[] { def.Base, letter ? null : def.Shift, def.ShiftAltGr != def.AltGr ? def.ShiftAltGr : null, def.AltGr };
    }

    /// <summary>La légende gravée qui dit ce que la touche tape avec ces modificateurs : à
    /// l'identique, sinon la base en lettre pour sa capitale (a pour A sous Maj, é pour É en
    /// Verr. Maj.) ; null si aucune ne le dit.</summary>
    internal static string? ActiveLegend(KeyDefinition def, uint scancode, bool shift, bool altGr, bool capsLock)
    {
        string? output = def.GetOutput(shift, altGr, capsLock);
        if (string.IsNullOrEmpty(output)) return null;
        var drawn = DrawnLegends(def, scancode);
        if (drawn.Contains(output)) return output;
        return drawn[0] is { } baseLegend && scancode != ScanSpace
               && string.Equals(baseLegend, output, StringComparison.OrdinalIgnoreCase) ? baseLegend : null;
    }

    private static void DrawLegends(IntPtr hdc, Win32.RECT rect, VirtualKeyboard.VisualKey key, KeyDefinition def,
        bool onAction, FontScale k, string? active = null, string? output = null, bool dimmed = false)
    {
        uint inkBase = onAction ? PaperTheme.OnAction : dimmed ? PaperTheme.PaleText : PaperTheme.Ink;
        uint secondaryBase = onAction ? PaperTheme.OnAction : dimmed ? PaperTheme.Pale : PaperTheme.TextSecondary;
        // Couche active (onboarding) : la légende qu'elle tape en encre, les autres en retrait.
        bool letter = KeyboardRenderer.IsLetterKey(key.Scancode) && def.Base is { Length: 1 } b && char.IsLetter(b[0]);
        string? shiftAltGr = def.ShiftAltGr != def.AltGr ? def.ShiftAltGr : null;
        uint Ink(string? value, uint normal) => active == null || onAction || dimmed ? normal
            : !string.IsNullOrEmpty(value) && value == active ? ActiveLegendInk : InactiveLegendInk;
        int left = rect.left + Scaled(6, k), right = rect.right - Scaled(5, k);
        int top = rect.top + Scaled(5, k), bottom = rect.bottom - Scaled(6, k);

        if (key.Scancode == ScanSpace)
        {
            var nameFont = k.Font(AppFonts.Text, Scaled(10, k), onAction ? TypeRamp.Semibold : TypeRamp.Regular);
            Corner(hdc, SpaceLegend(def.ShiftAltGr), nameFont, left, right, top, bottom, Corner_.TopRight, Ink(def.ShiftAltGr, secondaryBase));
            Corner(hdc, SpaceLegend(def.AltGr), nameFont, left, right, top, bottom, Corner_.BottomRight, Ink(def.AltGr, secondaryBase));
            return;
        }

        // Medium (ag-mono-500) : les signes fins se lisent mieux qu’en Regular (QCM du 07/10).
        var mono = (int size) => k.Font(AppFonts.Mono, Scaled(size, k), TypeRamp.Medium);
        if (letter)
        {
            Corner(hdc, ShownLegend(def.Base, active, output), mono(17), left, right, top, bottom, Corner_.TopLeft, Ink(def.Base, inkBase));
        }
        else
        {
            Corner(hdc, def.Shift, mono(SecondaryLegend), left, right, top, bottom, Corner_.TopLeft, Ink(def.Shift, secondaryBase));
            Corner(hdc, ShownLegend(def.Base, active, output), mono(15), left, right, top, bottom, Corner_.BottomLeft, Ink(def.Base, inkBase));
        }
        // Maj+AltGr égal à AltGr n'est gravé qu'une fois : la légende AltGr vaut pour les deux.
        Corner(hdc, shiftAltGr, mono(SecondaryLegend), left, right, top, bottom, Corner_.TopRight, Ink(shiftAltGr, secondaryBase));
        Corner(hdc, def.AltGr, mono(SecondaryLegend), left, right, top, bottom, Corner_.BottomRight, Ink(def.AltGr, secondaryBase));
    }

    /// <summary>Taille commune des trois légendes secondaires (Maj, AltGr, Maj+AltGr) : 10 et
    /// 11 px rendaient ẞ plus petit que ß et les signes fins (! ¡ #) peu lisibles (QCM du 07/10).</summary>
    private const int SecondaryLegend = 13;

    // ── Accueil : couche de base centrée (maquette v4 « Cadres », 15/10) ──

    /// <summary>Le signe que la touche tape sans modificateur, au centre ; cadre bleu si la touche
    /// change. Les tailles viennent de la maquette, en fraction de la touche (0,42 u).</summary>
    private static void DrawCenteredContent(IntPtr hdc, Win32.RECT rect, Win32.RECT nameArea, VirtualKeyboard.VisualKey key,
        KeyDefinition? def, PaperKeyboardState state, FontScale k)
    {
        if (key.IsContextual || (def == null && key.Scancode != ScanSpace))
        {
            if (state.NamedFunctionLabels.Contains(key.Label))
            {
                var nameFont = k.Font(AppFonts.Text, Scaled(0.27f * MockKey, k), TypeRamp.Regular);
                PaperText.DrawLine(hdc, FunctionName(key.Label), nameFont, nameArea, PaperTheme.TextSecondary, TextAlign.Center);
            }
            return;
        }
        if (key.Scancode == ScanSpace || def == null || string.IsNullOrEmpty(def.Base)) return;

        string text = Display(def.Base);
        int cx = (rect.left + rect.right + 1) / 2, cy = (rect.top + rect.bottom + 1) / 2;
        int letterSize = Scaled(0.42f * MockKey, k);
        if (state.FramedScancodes.Contains(key.Scancode))
        {
            // Centré sur l'œil du caractère, accents et jambages compris.
            var u = k.Times(MockKey);
            int bw = (int)Math.Round(u.Value * 0.64f), bh = (int)Math.Round(u.Value * 0.8f);
            int top = cy + (int)Math.Round(letterSize * 0.08f) - bh / 2;
            var frame = new Win32.RECT { left = cx - bw / 2, top = top, right = cx - bw / 2 + bw - 1, bottom = top + bh - 1 };
            if (FrameSmooth)
                PaperDraw.SmoothRoundBox(hdc, frame, PaperTheme.Surface, PaperTheme.Action, bw * FrameRadiusRatio,
                    Math.Max(1f, u.Value * 1.25f / 38f));
            else
                PaperDraw.RoundBox(hdc, frame, PaperTheme.Surface, PaperTheme.Action, (int)Math.Round(bw * FrameRadiusRatio),
                    Math.Max(1, (int)Math.Round(u.Value * 1.25f / 38f)));
        }
        // Un accent seul (´ ` ¨ ˜) est minuscule à la taille des lettres : plus grand, abaissé vers le centre.
        bool thinAccent = IsDeadKeyRef(def.Base) && text is "´" or "`" or "¨" or "˜";
        int size = thinAccent ? Scaled(ThinAccentRatio * MockKey, k) : letterSize;
        var font = thinAccent
            ? k.Font(ThinAccentFont, size, ThinAccentWeight)
            : k.Font(AppFonts.Mono, size, TypeRamp.Medium);
        int baseline = cy + (int)Math.Round(size * (thinAccent ? ThinAccentBaseline : 0.34f));
        PaperText.Draw(hdc, text, font, cx - PaperText.Width(hdc, text, font) / 2, baseline, PaperTheme.Ink);
    }

    /// <summary>Rayon des cadres bleus, en fraction de leur largeur (0,5 = pastille). Réglable
    /// par le banc des contours (remontée n° 2 d'Antoine, 07/11).</summary>
    internal static float FrameRadiusRatio = 0.36f; // choix d'Antoine sur la planche, 07/11 (variante C, lissée)

    /// <summary>Cadres bleus lissés (GDI+) ; false = l'ancien tracé GDI en escalier, gardé pour le banc.</summary>
    internal static bool FrameSmooth = true;

    // Accent seul (´ ` ¨ ˜) sur une touche morte : taille (en touche), police, graisse, ligne de base
    // (en taille). Remontée d'Antoine du 07/11 : le ´ de la touche ù s'affichait en gros trait
    // (Mono medium) ; choix d'Antoine sur la planche, 07/11 : variante C, police Texte regular.
    internal static float ThinAccentRatio = 0.8f;
    internal static string ThinAccentFont = AppFonts.Text;
    internal static int ThinAccentWeight = TypeRamp.Regular;
    internal static float ThinAccentBaseline = 0.62f;

    private enum Corner_ { TopLeft, TopRight, BottomLeft, BottomRight }

    /// <summary>Une légende dans un coin ; une touche morte a son signe seul, sans cadre (Antoine, 12/10).</summary>
    private static void Corner(IntPtr hdc, string? value, FontSpec font, int left, int right, int top, int bottom,
        Corner_ corner, uint color)
    {
        if (string.IsNullOrEmpty(value)) return;
        string text = Display(value);
        int width = PaperText.Width(hdc, text, font);
        var (ascent, descent) = PaperText.Metrics(hdc, font);
        bool atTop = corner is Corner_.TopLeft or Corner_.TopRight;
        bool atLeft = corner is Corner_.TopLeft or Corner_.BottomLeft;
        // Les maquettes placent la boîte de ligne (line-height 1) contre le bord : le haut des
        // capitales y touche presque, le bas des jambages aussi.
        int lineHeight = font.Height;
        int lineTop = atTop ? top : bottom - lineHeight;
        int baseline = lineTop + (lineHeight - (ascent + descent)) / 2 + ascent;
        int x = atLeft ? left : right - width;
        PaperText.Draw(hdc, text, font, x, baseline, color);
    }

    private static void ErrorRing(IntPtr hdc, Win32.RECT r, int radius, int width)
    {
        var pen = Win32.CreatePen(Win32.PS_SOLID, 1, PaperTheme.Error);
        var oldPen = Win32.SelectObject(hdc, pen);
        var oldBrush = Win32.SelectObject(hdc, Win32.GetStockObject(Win32.NULL_BRUSH));
        for (int i = 1; i <= width; i++)
        {
            int round = (radius + i) * 2;
            Win32.RoundRect(hdc, r.left - i, r.top - i, r.right + 1 + i, r.bottom + 1 + i, round, round);
        }
        Win32.SelectObject(hdc, oldBrush);
        Win32.SelectObject(hdc, oldPen);
        Win32.DeleteObject(pen);
    }

    // ── Pastille d'ordre ───────────────────────────────────────────────

    /// <summary>Pastille « 1 » ou « 2 » : dans quel ordre frapper les gestes venus de la recherche.</summary>
    private static void DrawBadge(IntPtr hdc, Win32.RECT rect, int step, FontScale k)
    {
        var u = k.Times(MockKey / 50f);
        int size = Scaled(17, u), inset = Scaled(4, u);
        var r = new Win32.RECT { left = rect.right - inset - size, top = rect.top + inset, right = rect.right - inset, bottom = rect.top + inset + size };
        var brush = Win32.CreateSolidBrush(PaperTheme.Surface);
        var pen = Win32.CreatePen(Win32.PS_SOLID, 1, StepColor(step));
        var oldBrush = Win32.SelectObject(hdc, brush);
        var oldPen = Win32.SelectObject(hdc, pen);
        Win32.Ellipse(hdc, r.left, r.top, r.right + 1, r.bottom + 1);
        Win32.SelectObject(hdc, oldPen);
        Win32.SelectObject(hdc, oldBrush);
        Win32.DeleteObject(pen);
        Win32.DeleteObject(brush);
        PaperText.DrawLine(hdc, step.ToString(System.Globalization.CultureInfo.InvariantCulture),
            u.Font(AppFonts.Text, Scaled(11, u), TypeRamp.Semibold), r, StepColor(step), TextAlign.Center);
    }

    /// <summary>Couleur d'une étape de geste : l'étape 2 se distingue de l'étape 1 ; sans étape,
    /// l'action.</summary>
    internal static uint StepColor(int step) => step switch
    {
        1 => PaperTheme.Step1,
        2 => PaperTheme.Step2,
        _ => PaperTheme.Action,
    };

    // ── Signes ─────────────────────────────────────────────────────────

    /// <summary>Le signe affiché : accent d'une touche morte, « ◌ » devant une marque
    /// combinante, nom d'un invisible.</summary>
    private static string Display(string value)
    {
        string result = IsDeadKeyRef(value) ? TrayApplication.GetDeadKeySymbol(value) : KeyboardRenderer.DisplayInvisible(value);
        return result.Length == 1 && KeyboardRenderer.IsCombiningMark(result[0]) ? "◌" + result : result;
    }

    private static string SpaceName(string value) => value switch
    {
        " " => L.PaperKeyboard_Nbsp,
        " " => L.PaperKeyboard_NarrowNbsp,
        _ => KeyboardRenderer.DisplayInvisible(value),
    };

    private static string? SpaceLegend(string? value) => string.IsNullOrEmpty(value) ? null : SpaceName(value);

    private static bool IsDeadKeyRef(string? s) => s != null && s.StartsWith("dk_", StringComparison.Ordinal);

    private static int Scaled(float size, float k) => Math.Max(1, (int)Math.Round(size * k));
    private static int Scaled(float size, FontScale k) => Scaled(size, k.Value);
}
