using System.Text;

namespace AZERTYGlobal;

/// <summary>
/// « Personnaliser… » du sous-menu Pause : une durée en heures et minutes. Refaite le
/// 2026-09-28 sur décision d'Antoine : les durées courantes sont dans le menu de l'icône,
/// et cette fenêtre n'a plus de boutons ▲▼ au-dessus et au-dessous des champs, mais les
/// flèches Windows (Up-down) collées à droite de chacun. La ligne « Reprise à … » dit
/// l'heure de fin à mesure de la saisie, et le bouton reste grisé tant que la durée est
/// hors bornes : plus de boîte d'erreur après coup.
/// Atelier du 2026-11-03, variante G2 choisie par Antoine : quatre pastilles de durées
/// courantes (5 min, 15 min, 30 min, 1 h) au-dessus, les champs restent pour « Autre durée »,
/// et la reprise s'affiche en gras juste au-dessus des boutons.
/// </summary>
sealed class PauseDurationDialog : IDisposable
{
    private static readonly string ClassName = ProductIdentity.WindowClass("PauseDuration");
    private const int IDOK = 1;
    private const int IDCANCEL = 2;
    private const int IDC_EDIT_HOURS = 4301;
    private const int IDC_EDIT_MINUTES = 4302;
    private const int IDC_CHIP_FIRST = 4311;
    private const uint BN_CLICKED = 0;
    private const uint WS_GROUP = 0x00020000;
    private const uint EM_SETSEL = 0x00B1;

    internal const int MaxHours = 23;
    internal const int MaxMinutes = 59;
    internal const int MinutesStep = 5;
    private const int DefaultMinutes = 5;
    /// <summary>Durées des pastilles, en minutes.</summary>
    internal static readonly int[] QuickMinutes = { 5, 15, 30, 60 };

    // Zone client de référence, à 96 DPI.
    private const int BASE_CLIENT_W = 330;
    private const int BASE_CLIENT_H = 174;
    // A9 : cible de pointage d'au moins 24 px (WCAG 2.5.8). Le contrôle Up-down s'imposait sa
    // largeur système (18 px) quand il s'accrochait au bord de son champ (UDS_ALIGNRIGHT) :
    // il est donc posé à côté du champ, à sa propre largeur, et suit la mise à l'échelle.
    internal const int SPIN_W = 24;
    private const int EDIT_W = 36;
    private const uint Style = Win32.WS_OVERLAPPED | Win32.WS_CAPTION | Win32.WS_SYSMENU;

    private readonly Win32.WNDPROC _wndProcDelegate;
    private IntPtr _hWnd;
    private readonly IntPtr[] _hChips = new IntPtr[QuickMinutes.Length];
    private IntPtr _hLabel;
    private IntPtr _hEditHours;
    private IntPtr _hSpinHours;
    private IntPtr _hHours;
    private IntPtr _hEditMinutes;
    private IntPtr _hSpinMinutes;
    private IntPtr _hMinutes;
    private IntPtr _hResume;
    private IntPtr _hBtnOk;
    private IntPtr _hBtnCancel;
    private IntPtr _hFont;
    private IntPtr _hFontStrong;
    // Fond de la classe : Windows le détruit au désenregistrement (NativeWindow).
    private IntPtr _hBgBrush;
    // A9 : palette papier des Leçons, ou celle du système en contraste élevé (lue à la
    // création, comme l'accueil). Les champs prennent la surface blanche du papier.
    private PaperPalette _pal = PaperPalette.Now(); // T5 : relue sur WM_SETTINGCHANGE
    private IntPtr _hFieldBrush;
    // D1 (accessibilité 1.3.0) : DPI de l'écran de la fenêtre, et géométrie de référence à
    // 96 DPI de chaque contrôle, remise à l'échelle sur WM_DPICHANGED.
    private int _dpi = 96;
    private readonly ControlLayout _layout = new(redrawOnFont: false);
    private Action<string>? _onAppLanguageChanged;
    private bool _durationValid = true;
    private bool _fieldBusy; // garde contre la réentrée d'EN_CHANGE quand Sanitize réécrit le champ
    private readonly SettingsScrollState _hoursWheel = new();
    private readonly SettingsScrollState _minutesWheel = new();
    private bool _done;
    private TimeSpan? _result;

    public PauseDurationDialog()
    {
        _wndProcDelegate = WndProc;
    }

    public static TimeSpan? Show(IntPtr owner)
    {
        using var dialog = new PauseDurationDialog();
        return dialog.ShowModal(owner);
    }

    private TimeSpan? ShowModal(IntPtr owner)
    {
        CreateWindow(owner);
        if (_hWnd == IntPtr.Zero)
            return null;

        if (owner != IntPtr.Zero)
            Win32.EnableWindow(owner, false);

        Win32.ShowWindow(_hWnd, 1);
        Win32.SetForegroundWindow(_hWnd);
        FocusMinutes();

        try
        {
            while (!_done)
            {
                int ret = Win32.GetMessageW(out var msg, IntPtr.Zero, 0, 0);
                // Audit 24/09 : 0 = WM_QUIT retiré de la file. Le reposter, sinon la boucle
                // principale ne le voit jamais et le processus survit sans icône. -1 (erreur)
                // reste une sortie simple.
                if (ret == 0)
                {
                    Win32.PostQuitMessage((int)msg.wParam);
                    break;
                }
                if (ret < 0)
                    break;
                // AG130-40 : cette boucle modale a la meme omission que la principale.
                if (DialogNavigation.TryRoute(ref msg)) continue;
                Win32.TranslateMessage(ref msg);
                Win32.DispatchMessageW(ref msg);
            }
        }
        finally
        {
            if (owner != IntPtr.Zero)
            {
                Win32.EnableWindow(owner, true);
                Win32.SetForegroundWindow(owner);
            }
        }

        return _result;
    }

    private void CreateWindow(IntPtr owner)
    {
        // Audit du 25/09, X-01 : une classe refusée ne crée pas de fenêtre.
        if (!NativeWindow.RegisterClass(ClassName, _wndProcDelegate))
            return;

        var hInstance = Win32.GetModuleHandleW(null);
        var work = NativeWindow.WorkArea(owner);
        var (windowW, windowH) = NativeWindow.OuterSize(BASE_CLIENT_W, BASE_CLIENT_H, Style);
        var (x, y) = NativeWindow.CenterIn(work, windowW, windowH);

        _hWnd = Win32.CreateWindowExW(0, ClassName, L.Pause_WindowTitle,
            Style, x, y, windowW, windowH, owner, IntPtr.Zero, hInstance, IntPtr.Zero);
        // La classe n'avait aucun fond : rien n'effaçait la fenêtre, que DWM montrait en
        // noir sous des étiquettes grises (vu par Antoine le 26/09). Même fond que les
        // autres fenêtres à contrôles.
        _hBgBrush = NativeWindow.ApplyClassBackground(_hWnd, _pal.Paper);
        _hFieldBrush = Win32.CreateSolidBrush(_pal.Surface);

        // D1 (accessibilité 1.3.0) : la fenêtre existe, son DPI est celui de l'écran qui
        // l'accueille. Taille, positions et police en découlent. Invisible jusqu'à
        // ShowModal, le redimensionnement ne se voit pas.
        _dpi = NativeWindow.DpiOf(_hWnd);
        NativeWindow.FitToDpi(_hWnd, BASE_CLIENT_W, BASE_CLIENT_H, _dpi, Style, 0, work);

        // AG130-40 : cette fenetre veut Tab, Maj+Tab et Entree entre ses controles.
        DialogNavigation.Register(_hWnd);

        _hFont = CreateScaledFont();
        _hFontStrong = CreateScaledFont(TypeRamp.Semibold);
        CreateControls(hInstance);
        NativeWindow.ApplyFrame(_hWnd, dark: false);

        // La pop-up est modale mais l'icône tray reste accessible : un changement de
        // langue via le menu tray pendant qu'elle est ouverte doit la retraduire sur
        // place (sinon elle garde la langue d'ouverture — constat visuel 2026-07-23).
        _onAppLanguageChanged = _ => RefreshLanguage();
        ConfigManager.AppLanguageChanged += _onAppLanguageChanged;
    }

    private void RefreshLanguage()
    {
        if (_hWnd == IntPtr.Zero)
            return;
        Win32.SetWindowTextW(_hWnd, L.Pause_WindowTitle);
        for (int i = 0; i < _hChips.Length; i++)
            Win32.SetWindowTextW(_hChips[i], L.Pause_QuickChip(QuickMinutes[i]));
        Win32.SetWindowTextW(_hLabel, L.Pause_Label);
        Win32.SetWindowTextW(_hHours, L.Pause_UnitHours);
        Win32.SetWindowTextW(_hMinutes, L.Pause_UnitMinutes);
        Win32.SetWindowTextW(_hBtnOk, L.Pause_BtnConfirm);
        Win32.SetWindowTextW(_hBtnCancel, L.Pause_BtnCancel);
        AnnotateFields();
        UpdateResumeLine();
    }

    private int S(int value) => WindowSizing.ScaleForDpi(value, _dpi);

    // A9 : AG Texte, la police d'interface du papier.
    private IntPtr CreateScaledFont(int weight = TypeRamp.Regular)
    {
        AppFonts.EnsureLoaded();
        return Win32.CreateFontW(S(-TypeRamp.Body), 0, 0, 0, weight, 0, 0, 0, 0, 0, 0, 5, 0, AppFonts.Text);
    }

    /// <summary>D1 : police et géométrie des contrôles au nouveau DPI (WM_DPICHANGED).</summary>
    private void ApplyDpiToControls()
    {
        IntPtr oldFont = _hFont;
        IntPtr oldStrong = _hFontStrong;
        _hFont = CreateScaledFont();
        _hFontStrong = CreateScaledFont(TypeRamp.Semibold);
        _layout.Apply(_dpi, _hFont);
        Win32.SendMessageW(_hResume, Win32.WM_SETFONT, _hFontStrong, (IntPtr)1);
        if (oldFont != IntPtr.Zero) Win32.DeleteObject(oldFont);
        if (oldStrong != IntPtr.Zero) Win32.DeleteObject(oldStrong);
    }

    private void CreateControls(IntPtr hInstance)
    {
        var icc = new Win32.INITCOMMONCONTROLSEX
        {
            dwSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf<Win32.INITCOMMONCONTROLSEX>(),
            dwICC = Win32.ICC_UPDOWN_CLASS
        };
        Win32.InitCommonControlsEx(ref icc);

        // L'ordre de création fait l'ordre Z : le Up-down suit son champ, et l'unité « h »
        // ou « min » le suit à son tour. Les champs portent leur propre nom accessible
        // (AnnotateFields) : sans lui, le Narrateur nommerait le champ des minutes « h ».
        // Les pastilles sont un seul groupe de boutons radio : le « Autre durée » qui suit
        // ouvre un nouveau groupe (WS_GROUP), sinon les flèches continueraient jusqu'aux champs.
        for (int i = 0; i < _hChips.Length; i++)
            _hChips[i] = CreateChip(hInstance, IDC_CHIP_FIRST + i, L.Pause_QuickChip(QuickMinutes[i]),
                15 + i * 74, 11, 74, 34, first: i == 0);
        _hLabel = CreateStatic(hInstance, L.Pause_Label, 18, 59, 104, 22, WS_GROUP);
        _hEditHours = CreateEdit(hInstance, IDC_EDIT_HOURS, "0", 126, 54, EDIT_W, 28);
        _hSpinHours = CreateSpin(hInstance, _hEditHours, MaxHours, 1, 126 + EDIT_W, 54, 28);
        _hHours = CreateStatic(hInstance, L.Pause_UnitHours, 190, 59, 20, 22);
        _hEditMinutes = CreateEdit(hInstance, IDC_EDIT_MINUTES, DefaultMinutes.ToString(System.Globalization.CultureInfo.InvariantCulture), 214, 54, EDIT_W, 28);
        _hSpinMinutes = CreateSpin(hInstance, _hEditMinutes, MaxMinutes, MinutesStep, 214 + EDIT_W, 54, 28);
        _hMinutes = CreateStatic(hInstance, L.Pause_UnitMinutes, 278, 59, 38, 22);
        _hResume = CreateStatic(hInstance, string.Empty, 18, 96, 294, 22);
        Win32.SendMessageW(_hResume, Win32.WM_SETFONT, _hFontStrong, (IntPtr)1);

        _hBtnOk = CreateButton(hInstance, IDOK, L.Pause_BtnConfirm, 90, 128, 124, 32, Win32.BS_DEFPUSHBUTTON);
        _hBtnCancel = CreateButton(hInstance, IDCANCEL, L.Pause_BtnCancel, 222, 128, 90, 32, Win32.BS_PUSHBUTTON);
        AnnotateFields();
        UpdateResumeLine();
    }

    private void AnnotateFields()
    {
        AccessibleName.TrySet(_hEditHours, L.Pause_Hours);
        AccessibleName.TrySet(_hEditMinutes, L.Pause_Minutes);
        // Chaque Up-down s'annonçait « spinner » sans nom, et ses boutons « Plus » et
        // « Moins » : ni le champ ni le sens.
        AnnotateSpin(_hSpinHours, L.Pause_Hours, L.Pause_HoursUp, L.Pause_HoursDown);
        AnnotateSpin(_hSpinMinutes, L.Pause_Minutes, L.Pause_MinutesUp, L.Pause_MinutesDown);
    }

    private static void AnnotateSpin(IntPtr spin, string field, string up, string down)
    {
        AccessibleName.TrySet(spin, field);
        AccessibleName.TrySet(spin, up, AccessibleName.UpDownIncrease);
        AccessibleName.TrySet(spin, down, AccessibleName.UpDownDecrease);
    }

    private IntPtr CreateStatic(IntPtr hInstance, string text, int x, int y, int w, int h, uint extraStyle = 0)
    {
        var hwnd = Win32.CreateWindowExW(0, "STATIC", text,
            Win32.WS_CHILD | Win32.WS_VISIBLE | extraStyle,
            S(x), S(y), S(w), S(h), _hWnd, IntPtr.Zero, hInstance, IntPtr.Zero);
        _layout.Track(hwnd, x, y, w, h);
        Win32.SendMessageW(hwnd, Win32.WM_SETFONT, _hFont, (IntPtr)1);
        return hwnd;
    }

    /// <summary>Pastille de durée : bouton radio natif à aspect de bouton, peint par
    /// <see cref="ChipButton"/> ; en contraste élevé, le dessin du système.</summary>
    private IntPtr CreateChip(IntPtr hInstance, int id, string text, int x, int y, int w, int h, bool first)
    {
        var hwnd = Win32.CreateWindowExW(0, "BUTTON", text,
            Win32.WS_CHILD | Win32.WS_VISIBLE | Win32.WS_TABSTOP | Win32.BS_AUTORADIOBUTTON | ChipButton.BS_PUSHLIKE |
            (first ? WS_GROUP : 0),
            S(x), S(y), S(w), S(h), _hWnd, (IntPtr)id, hInstance, IntPtr.Zero);
        _layout.Track(hwnd, x, y, w, h);
        Win32.SendMessageW(hwnd, Win32.WM_SETFONT, _hFont, (IntPtr)1);
        ChipButton.Attach(hwnd); // T5 : en contraste élevé, le dessin du système, décidé au dessin
        return hwnd;
    }

    private IntPtr CreateEdit(IntPtr hInstance, int id, string text, int x, int y, int w, int h)
    {
        var hwnd = Win32.CreateWindowExW(0, "EDIT", text,
            Win32.WS_CHILD | Win32.WS_VISIBLE | Win32.WS_BORDER | Win32.WS_TABSTOP |
            Win32.ES_AUTOHSCROLL | Win32.ES_CENTER | Win32.ES_NUMBER,
            S(x), S(y), S(w), S(h), _hWnd, (IntPtr)id, hInstance, IntPtr.Zero);
        _layout.Track(hwnd, x, y, w, h);
        Win32.SendMessageW(hwnd, Win32.WM_SETFONT, _hFont, (IntPtr)1);
        NumericField.Limit(hwnd, 2); // 0 à 23 h, 0 à 59 min : le collage est tronqué lui aussi (E28)
        return hwnd;
    }

    /// <summary>Flèches Windows d'un champ : bornes 0..<paramref name="max"/>, pas de
    /// <paramref name="step"/>, flèches du clavier, texte du champ tenu à jour par le
    /// contrôle lui-même (UDS_SETBUDDYINT).</summary>
    private IntPtr CreateSpin(IntPtr hInstance, IntPtr buddy, int max, uint step, int x, int y, int h)
    {
        // Sans UDS_ALIGNRIGHT : le contrôle garde la position et la largeur qu'on lui donne.
        var hwnd = Win32.CreateWindowExW(0, Win32.UPDOWN_CLASS, string.Empty,
            Win32.WS_CHILD | Win32.WS_VISIBLE | Win32.UDS_SETBUDDYINT |
            Win32.UDS_ARROWKEYS | Win32.UDS_NOTHOUSANDS | Win32.UDS_HOTTRACK,
            S(x), S(y), S(SPIN_W), S(h), _hWnd, IntPtr.Zero, hInstance, IntPtr.Zero);
        if (hwnd == IntPtr.Zero)
            return hwnd;
        _layout.Track(hwnd, x, y, SPIN_W, h);

        Win32.SendMessageW(hwnd, Win32.UDM_SETRANGE32, IntPtr.Zero, (IntPtr)max);
        Win32.SendMessageW(hwnd, Win32.UDM_SETBUDDY, buddy, IntPtr.Zero);
        Win32.SendMessageW(hwnd, Win32.UDM_SETPOS32, IntPtr.Zero, (IntPtr)ReadInt(buddy));
        // Le contrôle reprend sa largeur système (17-18 px) à la création et à l'accrochage
        // au champ : on la rétablit en dernier, c'est elle que la main vise (A9, ≥ 24 px).
        Win32.MoveWindow(hwnd, S(x), S(y), S(SPIN_W), S(h), true);

        var accel = new Win32.UDACCEL { nSec = 0, nInc = step };
        IntPtr pAccel = System.Runtime.InteropServices.Marshal.AllocHGlobal(
            System.Runtime.InteropServices.Marshal.SizeOf<Win32.UDACCEL>());
        try
        {
            System.Runtime.InteropServices.Marshal.StructureToPtr(accel, pAccel, false);
            Win32.SendMessageW(hwnd, Win32.UDM_SETACCEL, (IntPtr)1, pAccel);
        }
        finally { System.Runtime.InteropServices.Marshal.FreeHGlobal(pAccel); }
        return hwnd;
    }

    private IntPtr CreateButton(IntPtr hInstance, int id, string text, int x, int y, int w, int h, uint style)
    {
        var hwnd = Win32.CreateWindowExW(0, "BUTTON", text,
            Win32.WS_CHILD | Win32.WS_VISIBLE | Win32.WS_TABSTOP | style,
            S(x), S(y), S(w), S(h), _hWnd, (IntPtr)id, hInstance, IntPtr.Zero);
        _layout.Track(hwnd, x, y, w, h);
        Win32.SendMessageW(hwnd, Win32.WM_SETFONT, _hFont, (IntPtr)1);
        // Audit UX 1.3.0, #3 : « Confirmer » porte l'accent. A9 : boutons papier ; en
        // contraste élevé, le dessin du système.
        LightButton.Attach(hwnd, paper: true); // T5 : idem
        return hwnd;
    }

    /// <summary>N3 : Entrée annule quand le focus est sur « Annuler », confirme sinon.</summary>
    internal static bool EnterCancels(IntPtr focused, IntPtr cancelButton) =>
        cancelButton != IntPtr.Zero &&
        DialogNavigation.ButtonToPressOnEnter(DialogNavigation.IDOK, focused, new[] { cancelButton }) == cancelButton;

    /// <summary>
    /// T5 (EW-15) : relit la palette (contraste élevé activé ou coupé fenêtre ouverte) ;
    /// fond, pinceaux, barre de titre et contrôles suivent. Rien quand elle n'a pas changé.
    /// </summary>
    private void RefreshPalette()
    {
        if (_hWnd == IntPtr.Zero || !NativeWindow.RefreshPalette(_hWnd, ref _pal))
            return;
        _hBgBrush = NativeWindow.ApplyClassBackground(_hWnd, _pal.Paper);
        IntPtr oldField = _hFieldBrush;
        _hFieldBrush = Win32.CreateSolidBrush(_pal.Surface);
        if (oldField != IntPtr.Zero) Win32.DeleteObject(oldField);
        NativeWindow.RepaintAll(_hWnd);
    }

    private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            // T5 (EW-15) : contraste élevé ou couleurs du système changés, fenêtre ouverte.
            if (NativeWindow.IsThemeChange(msg))
                RefreshPalette();
            // T6 (EW-18) : écran débranché, définition ou zone de travail changée : la fenêtre,
            // affichée ou cachée, revient dans la zone de travail de son écran.
            if (NativeWindow.IsDisplayChange(msg, wParam))
                NativeWindow.KeepInWorkArea(hWnd);
            switch (msg)
            {
                case Win32.WM_COMMAND:
                {
                    int id = wParam.ToInt32() & 0xFFFF;
                    int code = (wParam.ToInt32() >> 16) & 0xFFFF;
                    if (id == IDOK)
                    {
                        // N3 : IsDialogMessageW envoie IDOK quoi qu'il arrive. Entrée sur
                        // « Annuler » annule ; partout ailleurs elle confirme, comme avant.
                        if (EnterCancels(Win32.GetFocus(), _hBtnCancel))
                            Close(null);
                        else
                            ValidateAndClose();
                        return IntPtr.Zero;
                    }
                    if (id == IDCANCEL)
                    {
                        Close(null);
                        return IntPtr.Zero;
                    }
                    if (id >= IDC_CHIP_FIRST && id < IDC_CHIP_FIRST + QuickMinutes.Length && code == BN_CLICKED)
                    {
                        SetDuration(QuickMinutes[id - IDC_CHIP_FIRST]);
                        return IntPtr.Zero;
                    }
                    if ((id == IDC_EDIT_HOURS || id == IDC_EDIT_MINUTES) && code == Win32.EN_CHANGE)
                    {
                        OnFieldChanged(lParam);
                        return IntPtr.Zero;
                    }
                    break;
                }
                case Win32.WM_MOUSEWHEEL:
                {
                    // La molette remonte du champ qui a le focus jusqu'ici (DefWindowProc
                    // la transmet au parent) : accumulateur 120 unités par champ (pavé tactile,
                    // décision d'Antoine du 2026-12-09).
                    IntPtr focus = Win32.GetFocus();
                    int delta = (short)((wParam.ToInt64() >> 16) & 0xFFFF);
                    if (focus == _hEditHours)
                    {
                        int notches = _hoursWheel.ConsumeWheel(delta);
                        if (notches != 0) Step(_hEditHours, notches, MaxHours);
                    }
                    else if (focus == _hEditMinutes)
                    {
                        int notches = _minutesWheel.ConsumeWheel(delta);
                        if (notches != 0) Step(_hEditMinutes, notches * MinutesStep, MaxMinutes);
                    }
                    else
                        break;
                    return IntPtr.Zero;
                }
                case Win32.WM_CTLCOLORSTATIC:
                    // Les étiquettes posent leur texte sur le fond de la fenêtre ; la ligne
                    // de reprise passe au rouge quand la durée est hors bornes.
                    Win32.SetBkMode(wParam, 1);
                    Win32.SetBkColor(wParam, _pal.Paper);
                    Win32.SetTextColor(wParam, lParam == _hResume ? ResumeLineColor(_durationValid, _pal) : _pal.Ink);
                    return _hBgBrush;
                case Win32.WM_CTLCOLOREDIT:
                    // A9 : les champs d'heures et de minutes, encre sur la surface du papier.
                    Win32.SetTextColor(wParam, _pal.Ink);
                    Win32.SetBkColor(wParam, _pal.Surface);
                    return _hFieldBrush;
                case Win32.WM_KEYDOWN:
                    if (wParam == (IntPtr)0x1B)
                    {
                        Close(null);
                        return IntPtr.Zero;
                    }
                    break;
                case Win32.WM_DPICHANGED:
                    // D1 : fenêtre au rectangle suggéré, police et contrôles au nouveau DPI.
                    _dpi = NativeWindow.ApplyDpiChange(_hWnd, wParam, lParam);
                    ApplyDpiToControls();
                    return IntPtr.Zero;
                case Win32.WM_CLOSE:
                    Close(null);
                    return IntPtr.Zero;
            }
        }
        catch (Exception ex)
        {
            ConfigManager.Log("PauseDurationDialog.WndProc", ex);
            Close(null);
            return IntPtr.Zero;
        }

        return Win32.DefWindowProcW(hWnd, msg, wParam, lParam);
    }

    /// <summary>
    /// Le focus va aux minutes, leur contenu sélectionné : la première frappe le remplace.
    /// Audit final 1.3.0, A11-02 : <c>SetFocus</c> seul laissait le curseur avant le « 5 »
    /// par défaut (seule la tabulation sélectionne tout), et « 30 » tapé faisait « 305 ».
    /// </summary>
    private void FocusMinutes()
    {
        Win32.SetFocus(_hEditMinutes);
        Win32.SendMessageW(_hEditMinutes, EM_SETSEL, IntPtr.Zero, (IntPtr)(-1));
    }

    /// <summary>Durée saisie, ou null hors de 1 min à 23 h 59, minutes de 0 à 59.
    /// Audit final 1.3.0, A11-02 (décision d'Antoine du 05/10) : « 0 h 75 » n'est plus lu
    /// 1 h 15. Une frappe ajoutée au « 5 » par défaut (« 305 », « 530 ») faisait une pause
    /// de plusieurs heures sans refus ; elle est désormais refusée comme hors bornes.</summary>
    internal static TimeSpan? ParseDuration(int hours, int minutes)
    {
        int total = hours * 60 + minutes;
        return hours < 0 || minutes < 0 || minutes > MaxMinutes || total < 1 || total > MaxHours * 60 + MaxMinutes
            ? null
            : TimeSpan.FromMinutes(total);
    }

    // Même rouge que les refus des Paramètres (A9 : celui du papier). En contraste élevé,
    // l'erreur prend le texte du système : le message dit seul que la durée est refusée.
    internal static uint ResumeLineColor(bool valid, PaperPalette palette) => valid ? palette.Ink : palette.Error;

    // Heure de la ligne de reprise. Le banc de captures la fige : l'heure réelle rendait
    // la fenêtre différente d'une passe à l'autre (16 captures instables, run 36427331772).
    internal static Func<DateTime> Clock = () => DateTime.Now;

    private TimeSpan? CurrentDuration() => ParseDuration(ReadInt(_hEditHours), ReadInt(_hEditMinutes));

    /// <summary>Frappe ou collage dans un champ d'heures ou de minutes : le texte garde ses chiffres
    /// (audit 09/11, E28 ; <c>ES_NUMBER</c> ne filtre que la frappe), puis la reprise suit.</summary>
    private void OnFieldChanged(IntPtr edit)
    {
        if (_fieldBusy) return;
        _fieldBusy = true;
        try { NumericField.Sanitize(edit); }
        finally { _fieldBusy = false; }
        UpdateResumeLine();
    }

    private void UpdateResumeLine()
    {
        if (_hResume == IntPtr.Zero || _hBtnOk == IntPtr.Zero)
            return; // les champs se remplissent avant que la ligne et le bouton existent
        TimeSpan? duration = CurrentDuration();
        _durationValid = duration.HasValue;
        DateTime now = Clock();
        // Audit temps et horloge du 17/11, TH-05 : la pause finit à UtcNow + durée ; « now + d »
        // en heure locale naïve affichait une heure d'écart quand la pause chevauche un
        // changement d'heure. Même calcul que le menu de la zone de notification.
        Win32.SetWindowTextW(_hResume, duration is { } d
            ? L.Pause_Resumes(PauseSchedule.DescribeResume(now, (new DateTimeOffset(now).ToUniversalTime() + d).LocalDateTime))
            : L.Pause_InvalidDuration);
        Win32.InvalidateRect(_hResume, IntPtr.Zero, true);
        Win32.EnableWindow(_hBtnOk, _durationValid);
        SyncChips(duration);
    }

    /// <summary>Une pastille est cochée quand elle dit la durée des champs, aucune sinon.</summary>
    private void SyncChips(TimeSpan? duration)
    {
        for (int i = 0; i < _hChips.Length; i++)
        {
            if (_hChips[i] == IntPtr.Zero) continue;
            bool on = duration is { } d && (int)d.TotalMinutes == QuickMinutes[i];
            bool now = Win32.SendMessageW(_hChips[i], Win32.BM_GETCHECK, IntPtr.Zero, IntPtr.Zero) == (IntPtr)Win32.BST_CHECKED;
            if (on != now)
                Win32.SendMessageW(_hChips[i], Win32.BM_SETCHECK, on ? (IntPtr)Win32.BST_CHECKED : IntPtr.Zero, IntPtr.Zero);
        }
    }

    /// <summary>Une pastille remplit les deux champs : la ligne de reprise suit (EN_CHANGE).</summary>
    private void SetDuration(int totalMinutes)
    {
        Win32.SetWindowTextW(_hEditHours, (totalMinutes / 60).ToString(System.Globalization.CultureInfo.InvariantCulture));
        Win32.SetWindowTextW(_hEditMinutes, (totalMinutes % 60).ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    private void ValidateAndClose()
    {
        // Entrée arrive jusqu'ici même quand le bouton est grisé.
        if (CurrentDuration() is { } duration)
            Close(duration);
    }

    private static void Step(IntPtr edit, int delta, int max)
    {
        int value = Math.Clamp(ReadInt(edit) + delta, 0, max);
        Win32.SetWindowTextW(edit, value.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    private static int ReadInt(IntPtr hwnd)
    {
        var sb = new StringBuilder(16);
        Win32.GetWindowTextW(hwnd, sb, sb.Capacity);
        return int.TryParse(sb.ToString(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int value) ? value : 0;
    }

    private void Close(TimeSpan? result)
    {
        _result = result;
        _done = true;
        if (_hWnd != IntPtr.Zero)
            Win32.ShowWindow(_hWnd, 0);
    }

    public void Dispose()
    {
        if (_onAppLanguageChanged != null)
        {
            ConfigManager.AppLanguageChanged -= _onAppLanguageChanged;
            _onAppLanguageChanged = null;
        }
        if (_hWnd != IntPtr.Zero)
        {
            // AG130-40 : desinscrire AVANT de detruire — Windows recycle les HWND.
            DialogNavigation.Unregister(_hWnd);
            Win32.DestroyWindow(_hWnd);
            _hWnd = IntPtr.Zero;
        }
        if (_hFont != IntPtr.Zero)
        {
            Win32.DeleteObject(_hFont);
            _hFont = IntPtr.Zero;
        }
        if (_hFontStrong != IntPtr.Zero)
        {
            Win32.DeleteObject(_hFontStrong);
            _hFontStrong = IntPtr.Zero;
        }
        if (_hFieldBrush != IntPtr.Zero)
        {
            Win32.DeleteObject(_hFieldBrush);
            _hFieldBrush = IntPtr.Zero;
        }
        NativeWindow.UnregisterClass(ClassName);
    }
}
