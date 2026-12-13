// Fenetre « A propos » — informations sur l'application, licence et liens.
using System.Runtime.InteropServices;

namespace AZERTYGlobal;

/// <summary>
/// Mini-fenetre custom GDI affichant version, licence EUPL 1.2, mention AMCF
/// et 3 liens cliquables (site, code source, licence). Calque sur SettingsWindow
/// pour le style (fond clair, double buffering, hover liens, DPI-aware).
/// </summary>
sealed class AboutWindow : IDisposable
{
    // ── Window constants ────────────────────────────────────────────

    // ── Control IDs ─────────────────────────────────────────────────
    internal const int IDC_LINK_SITE = 4101;
    internal const int IDC_LINK_GITHUB = 4102;
    internal const int IDC_LINK_LICENSE = 4103;
    private const int IDC_BTN_CLOSE = 4104;
    internal const int IDC_LINK_AMCF = 4105;

    private const int BASE_WIN_W = 550;
    // Audit 1.3.0, M9 : +28 pour la ligne de crédit des polices (OFL) sous la ligne AMCF.
    private const int BASE_WIN_H = 258;

    // ── Couleurs ────────────────────────────────────────────────────
    // A9 : palette papier des Leçons, ou celle du système en contraste élevé (lue à la
    // création, comme l'accueil).
    private PaperPalette _pal = PaperPalette.Now(); // T5 : relue sur WM_SETTINGCHANGE
    private uint LinkHover => _pal.HighContrast ? _pal.Action : PaperDraw.Blend(_pal.Ink, _pal.Action, 0.25f);

    private IntPtr _hWnd;
    private IntPtr _hWndLinkSite;
    private IntPtr _hWndLinkGithub;
    private IntPtr _hWndLinkLicense;
    private IntPtr _hWndLinkAmcf;
    private IntPtr _hWndBtnClose;

    // S1-1 : le lien HelloAsso n'existe que là où les liens externes sont permis. Ailleurs, le
    // nom de l'association s'écrit en texte simple, à la même place.
    // Liens de cette fenêtre, lus une fois : canal, ExternalLinksEnabled et OutboundLinksEnabled.
    private readonly int[] _linkEntries =
        LinkEntries(AppChannel.Current, PolicyManager.Current.ExternalLinks, PolicyManager.Current.OutboundLinks);

    private bool _supportLink => _linkEntries.Contains(IDC_LINK_AMCF);

    private readonly Win32.WNDPROC _wndProcDelegate;
    // F-10 : survol, Entrée, Échap et Tab des quatre liens.
    private readonly LinkBehavior _links;

    // Fond de la classe : Windows le détruit au désenregistrement (NativeWindow).
    private IntPtr _hBgBrush;

    private IntPtr _gdipLogo;
    private IntPtr _hIcon;

    private bool _visible;

    private float _dpiScale;
    private int S(int val) => (int)(val * _dpiScale);

    // A9 : polices du site (AG Titre, AG Texte), partagées par AppFonts : jamais détruites.
    // Seul le soulignement des liens STATIC demande une police à soi.
    private IntPtr FontTitle => FontSpec.Of(AppFonts.Title, TypeRamp.Title, TypeRamp.Semibold, _dpiScale).Handle;
    private IntPtr FontVersion => FontSpec.Of(AppFonts.Text, TypeRamp.Caption, TypeRamp.Regular, _dpiScale).Handle;
    private IntPtr FontText => FontSpec.Of(AppFonts.Text, TypeRamp.Body, TypeRamp.Regular, _dpiScale).Handle;
    private IntPtr FontButton => FontText;
    private IntPtr _hFontLink;

    public bool IsVisible => _visible;

    /// <summary>Langue de l'UI à la création : titre, liens et bouton sont figés au
    /// constructeur. Permet à TrayApplication de recréer la fenêtre si la langue a changé.</summary>
    public string UiLanguage { get; private set; } = L.Language;

    /// <summary>
    /// Liens de la fenêtre, dans l'ordre de tabulation. Site, code source et licence sont des
    /// cartes d'identité et restent sur les trois canaux ; le lien vers la page HelloAsso de
    /// l'association est une sollicitation, éteinte avec les liens externes (décision S1-1 du
    /// 2026-09-02 : canal sobre, ou politique <c>ExternalLinksEnabled</c> à 0). Liste pure pour
    /// la même raison que <see cref="TrayApplication.FeedbackMenuEntries"/>.
    /// </summary>
    internal static int[] LinkEntries(DistributionChannel channel, bool? externalLinksPolicy = null,
        bool? outboundLinksPolicy = null) =>
        // Stratégie OutboundLinksEnabled à 0 (1.3.0) : site, code source et licence aussi
        // (décision 2 du 2026-11-17, qui amende D4).
        !PolicyManager.OutboundLinksEnabled(outboundLinksPolicy) ? Array.Empty<int>()
        : PolicyManager.ExternalLinksEnabled(externalLinksPolicy, channel)
            ? new[] { IDC_LINK_SITE, IDC_LINK_GITHUB, IDC_LINK_LICENSE, IDC_LINK_AMCF }
            : new[] { IDC_LINK_SITE, IDC_LINK_GITHUB, IDC_LINK_LICENSE };

    public AboutWindow()
    {
        _wndProcDelegate = WndProc;
        _links = new LinkBehavior(() => _hWnd, Close, focusFrame: true);

        var hdcScreen = Win32.GetDC(IntPtr.Zero);
        int dpi = Win32.GetDeviceCaps(hdcScreen, 88);
        Win32.ReleaseDC(IntPtr.Zero, hdcScreen);
        _dpiScale = dpi / 96f;

        GdiPlus.EnsureStarted();
        _gdipLogo = GdiImageLoader.LoadFromEmbeddedResource(typeof(AboutWindow), ProductIdentity.LogoResourceName);

        CreateFonts();
        CreateMainWindow();
        CreateControls();
        ApplyFontsToControls();
        ConfigManager.AppLanguageChanged += OnLanguageChanged;
        // Plafonnée dès la création : sans cela, seule une fenêtre qui change d'échelle l'était.
        ResizeWindow();
        RepositionControls();

        if (NativeWindow.CorrectedScale(Win32.GetDpiForWindow(_hWnd), _dpiScale) is float windowScale)
        {
            _dpiScale = windowScale;
            // Mise en page seule : GetDpiForWindow ne lève pas (audit du 25/09, X-04).
            try
            {
                RecreateFonts();
                ResizeWindow();
                RepositionControls();
            }
            catch { }
        }
    }

    private void CreateFonts()
    {
        _hFontLink = TypeRamp.CreateIn(AppFonts.Text, TypeRamp.Body, TypeRamp.Regular, _dpiScale, underline: true);
    }

    private void DestroyFonts()
    {
        Win32.DeleteObject(_hFontLink);
    }

    private void RecreateFonts()
    {
        DestroyFonts();
        CreateFonts();
        ApplyFontsToControls();
    }

    private void ApplyFontsToControls()
    {
        if (_hWndLinkSite != IntPtr.Zero)
            Win32.SendMessageW(_hWndLinkSite, Win32.WM_SETFONT, _hFontLink, (IntPtr)1);
        if (_hWndLinkGithub != IntPtr.Zero)
            Win32.SendMessageW(_hWndLinkGithub, Win32.WM_SETFONT, _hFontLink, (IntPtr)1);
        if (_hWndLinkLicense != IntPtr.Zero)
            Win32.SendMessageW(_hWndLinkLicense, Win32.WM_SETFONT, _hFontLink, (IntPtr)1);
        if (_hWndLinkAmcf != IntPtr.Zero)
            Win32.SendMessageW(_hWndLinkAmcf, Win32.WM_SETFONT, _hFontLink, (IntPtr)1);
        Win32.SendMessageW(_hWndBtnClose, Win32.WM_SETFONT, FontButton, (IntPtr)1);
    }

    private void CreateMainWindow()
    {
        var hInstance = Win32.GetModuleHandleW(null);
        string className = ProductIdentity.WindowClass("About");
        // Audit du 25/09, X-01 : une classe refusée ne crée pas de fenêtre.
        if (!NativeWindow.RegisterClass(className, _wndProcDelegate))
            return;

        uint dwStyle = Win32.WS_OVERLAPPED | Win32.WS_CAPTION | Win32.WS_SYSMENU;
        var (windowW, windowH) = NativeWindow.OuterSize(S(BASE_WIN_W), S(BASE_WIN_H), dwStyle);
        var (x, y) = NativeWindow.CenterIn(NativeWindow.WorkArea(), windowW, windowH);

        _hWnd = Win32.CreateWindowExW(0, className, L.About_WindowTitle,
            dwStyle, x, y, windowW, windowH,
            IntPtr.Zero, IntPtr.Zero, hInstance, IntPtr.Zero);
        _hBgBrush = NativeWindow.ApplyClassBackground(_hWnd, _pal.Paper);

        // AG130-40 : cette fenetre veut Tab, Maj+Tab et Entree entre ses controles.
        DialogNavigation.Register(_hWnd);
        NativeWindow.ApplyFrame(_hWnd, dark: false);
    }

    private void CreateControls()
    {
        var hInstance = Win32.GetModuleHandleW(null);

        // Liens absents de _linkEntries (stratégie OutboundLinksEnabled à 0) : aucun contrôle,
        // comme le lien AMCF ci-dessous — rien à atteindre par Tab, rien à cliquer.
        if (_linkEntries.Contains(IDC_LINK_SITE))
        {
            _hWndLinkSite = Win32.CreateWindowExW(0, "STATIC", L.About_LinkSite,
                Win32.WS_CHILD | Win32.WS_VISIBLE | Win32.SS_NOTIFY | Win32.WS_TABSTOP,
                0, 0, 0, 0,
                _hWnd, (IntPtr)IDC_LINK_SITE, hInstance, IntPtr.Zero);
            _links.Attach(_hWndLinkSite, 1);
        }

        if (_linkEntries.Contains(IDC_LINK_GITHUB))
        {
            _hWndLinkGithub = Win32.CreateWindowExW(0, "STATIC", L.About_LinkGithub,
                Win32.WS_CHILD | Win32.WS_VISIBLE | Win32.SS_NOTIFY | Win32.WS_TABSTOP,
                0, 0, 0, 0,
                _hWnd, (IntPtr)IDC_LINK_GITHUB, hInstance, IntPtr.Zero);
            _links.Attach(_hWndLinkGithub, 2);
        }

        if (_linkEntries.Contains(IDC_LINK_LICENSE))
        {
            _hWndLinkLicense = Win32.CreateWindowExW(0, "STATIC", L.About_LinkLicense,
                Win32.WS_CHILD | Win32.WS_VISIBLE | Win32.SS_NOTIFY | Win32.WS_TABSTOP,
                0, 0, 0, 0,
                _hWnd, (IntPtr)IDC_LINK_LICENSE, hInstance, IntPtr.Zero);
            _links.Attach(_hWndLinkLicense, 3);
        }

        // Lien inline dans la ligne AMCF (positionné dans WM_PAINT après mesure). Sans lien
        // (S1-1), aucun contrôle : rien à atteindre par Tab, rien à cliquer.
        if (_supportLink)
        {
            _hWndLinkAmcf = Win32.CreateWindowExW(0, "STATIC", L.About_LinkAmcf,
                Win32.WS_CHILD | Win32.WS_VISIBLE | Win32.SS_NOTIFY | Win32.WS_TABSTOP,
                0, 0, 0, 0,
                _hWnd, (IntPtr)IDC_LINK_AMCF, hInstance, IntPtr.Zero);
            _links.Attach(_hWndLinkAmcf, 4);
        }

        _hWndBtnClose = Win32.CreateWindowExW(0, "BUTTON", L.About_Close,
            Win32.WS_CHILD | Win32.WS_VISIBLE | Win32.WS_TABSTOP | 0x0001 /* BS_DEFPUSHBUTTON */,
            0, 0, 0, 0,
            _hWnd, (IntPtr)IDC_BTN_CLOSE, hInstance, IntPtr.Zero);
        // Audit UX 1.3.0, #3 ; A9 : bouton papier. En contraste élevé, le dessin du système
        // (T5 : LightButton le décide à chaque dessin).
        LightButton.Attach(_hWndBtnClose, paper: true);

        RepositionControls();
    }

    /// <summary>
    /// Lot 130 C : la fenêtre à sa taille de référence, plafonnée à la zone de travail de son
    /// écran. À 200 % sur 1024×768, la référence (1100 px) dépasse l'écran, que Windows plafonne
    /// à 1030 px : le bouton « Fermer », placé sur la largeur de référence, se collait au bord.
    /// La hauteur est plafonnée de même : « Fermer » reste dans la zone cliente sur un écran bas.
    /// </summary>
    private void ResizeWindow()
    {
        const uint style = Win32.WS_OVERLAPPED | Win32.WS_CAPTION | Win32.WS_SYSMENU;
        var work = NativeWindow.WorkArea(_hWnd);
        var (frameW, frameH) = NativeWindow.NonClientSize(_hWnd, style);
        int clientW = Math.Min(S(BASE_WIN_W), Math.Max(1, work.right - work.left - frameW));
        int clientH = Math.Min(S(BASE_WIN_H), Math.Max(1, work.bottom - work.top - frameH));
        NativeWindow.ResizeAroundCenter(_hWnd, clientW, clientH, style);
        NativeWindow.KeepInWorkArea(_hWnd);
    }

    private void RepositionControls()
    {
        // La zone cliente réelle, pas la référence : plafonnée à l'écran, elle est plus étroite.
        Win32.GetClientRect(_hWnd, out var client);
        int winW = client.right > 0 ? client.right : S(BASE_WIN_W);
        int winH = client.bottom > 0 ? client.bottom : S(BASE_WIN_H);
        int margin = S(20);

        // Bouton Fermer en bas a droite (mesuré en premier pour ancrer les liens au-dessus, A7)
        int btnW = S(110);
        int btnH = S(32);
        int btnX = winW - margin - btnW;
        int btnY = winH - margin - btnH;
        Win32.MoveWindow(_hWndBtnClose, btnX, btnY, btnW, btnH, true);

        // Liens : ligne horizontale en bas du panel info — bornée dans la zone cliente réelle
        int linkH = S(22);
        int linksY = Math.Min(S(BASE_WIN_H - 90), Math.Max(margin, btnY - linkH - S(16)));
        _linksY = linksY;
        int linkGap = S(12);
        int wSite = S(70);
        int wGithub = S(140);
        int wLicense = S(220);
        int totalW = wSite + wGithub + wLicense + linkGap * 2;
        int maxTotalW = Math.Max(S(180), winW - 2 * margin);
        if (totalW > maxTotalW)
        {
            double ratio = (maxTotalW - linkGap * 2) / (double)(wSite + wGithub + wLicense);
            wSite = Math.Max(S(40), (int)(wSite * ratio));
            wGithub = Math.Max(S(60), (int)(wGithub * ratio));
            wLicense = Math.Max(S(80), maxTotalW - linkGap * 2 - wSite - wGithub);
            totalW = wSite + wGithub + wLicense + linkGap * 2;
        }
        int linksX = Math.Max(margin, (winW - totalW) / 2);

        if (_hWndLinkSite != IntPtr.Zero)
            Win32.MoveWindow(_hWndLinkSite, linksX, linksY, wSite, linkH, true);
        if (_hWndLinkGithub != IntPtr.Zero)
            Win32.MoveWindow(_hWndLinkGithub, linksX + wSite + linkGap, linksY, wGithub, linkH, true);
        if (_hWndLinkLicense != IntPtr.Zero)
            Win32.MoveWindow(_hWndLinkLicense, linksX + wSite + linkGap + wGithub + linkGap, linksY, wLicense, linkH, true);
    }

    // Ordonnée courante des liens de pied de page (audit v1.3.1 P1-20 : le filet suit ce repère).
    private int _linksY;

    public void Show()
    {
        RefreshPalette(); // T5 : le réglage a pu changer fenêtre cachée
        NativeWindow.KeepInWorkArea(_hWnd); // T6 (EW-18) : l'écran de la dernière ouverture a pu partir
        Win32.ShowWindow(_hWnd, 1);
        Win32.SetForegroundWindow(_hWnd);
        _visible = true;
    }

    public void Close()
    {
        Win32.ShowWindow(_hWnd, 0);
        _visible = false;
    }

    /// <summary>
    /// T5 (EW-15) : relit la palette (contraste élevé activé ou coupé fenêtre ouverte) ;
    /// fond, pinceaux, barre de titre et contrôles suivent. Rien quand elle n'a pas changé.
    /// </summary>
    private void RefreshPalette()
    {
        if (_hWnd == IntPtr.Zero || !NativeWindow.RefreshPalette(_hWnd, ref _pal))
            return;
        _hBgBrush = NativeWindow.ApplyClassBackground(_hWnd, _pal.Paper);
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
                case Win32.WM_PAINT:
                    OnPaint(hWnd);
                    return IntPtr.Zero;

                case Win32.WM_ERASEBKGND:
                    return (IntPtr)1;

                case Win32.WM_DPICHANGED:
                {
                    _dpiScale = NativeWindow.DpiFromChange(_hWnd, wParam) / 96f;
                    RecreateFonts();
                    NativeWindow.MoveToSuggestedRect(_hWnd, lParam);
                    // Le rectangle suggéré peut dépasser l'écran : plafonné avant la mise en page.
                    ResizeWindow();
                    RepositionControls();
                    Win32.InvalidateRect(_hWnd, IntPtr.Zero, true);
                    return IntPtr.Zero;
                }

                case Win32.WM_COMMAND:
                {
                    int id = wParam.ToInt32() & 0xFFFF;
                    int code = (wParam.ToInt32() >> 16) & 0xFFFF;
                    switch (id)
                    {
                        case IDC_LINK_SITE:
                            if (code == 0) OpenLink(ProductIdentity.SiteBaseUrl);
                            break;
                        case IDC_LINK_GITHUB:
                            if (code == 0) OpenLink(ProductIdentity.RepositoryUrl);
                            break;
                        case IDC_LINK_LICENSE:
                            if (code == 0) OpenLink("https://eupl.eu/1.2/fr/");
                            break;
                        case IDC_LINK_AMCF:
                            if (code == 0 && _supportLink) OpenLink("https://www.helloasso.com/associations/association-pour-la-modernisation-du-clavier-francais");
                            break;
                        case IDC_BTN_CLOSE:
                        // Revue du 2026-09-21, R5 : IsDialogMessageW traduit Entrée en IDOK et
                        // Échap en IDCANCEL ; le seul bouton étant « Fermer », les deux ferment.
                        case DialogNavigation.IDOK:
                        case DialogNavigation.IDCANCEL:
                            Close();
                            break;
                    }
                    return IntPtr.Zero;
                }

                case Win32.WM_CTLCOLORSTATIC:
                {
                    IntPtr hdcStatic = wParam;
                    IntPtr hCtrl = lParam;
                    Win32.SetBkMode(hdcStatic, 1);
                    Win32.SetBkColor(hdcStatic, _pal.Paper);
                    if (_links.Contains(hCtrl))
                        Win32.SetTextColor(hdcStatic, _links.IsActive(hCtrl) ? LinkHover : _pal.Action);
                    // A9 : le bouton papier lit ici la couleur de ses coins (LightButton.Backdrop) ;
                    // sans réponse, Windows rendait son gris (#F0F0F0).
                    return _hBgBrush;
                }

                case Win32.WM_SETCURSOR:
                    if (_links.TrySetHandCursor(wParam))
                        return (IntPtr)1;
                    break;

                case Win32.WM_KEYDOWN:
                    if (wParam == (IntPtr)0x1B) // VK_ESCAPE
                    {
                        Close();
                        return IntPtr.Zero;
                    }
                    break;

                case Win32.WM_CLOSE:
                    Close();
                    return IntPtr.Zero;
            }
        }
        catch (Exception ex)
        {
            ConfigManager.Log("AboutWindow WndProc", ex);
        }

        return Win32.DefWindowProcW(hWnd, msg, wParam, lParam);
    }

    private void OpenLink(string url) => OutboundLinks.Open(url);

    private void OnPaint(IntPtr hWnd)
    {
        using var paint = new PaintBuffer(hWnd);
        var clientRect = paint.Client;
        int cw = clientRect.right;
        int ch = clientRect.bottom;
        var hdc = paint.Hdc;

        Win32.FillRect(hdc, ref clientRect, _hBgBrush);
        Win32.SetBkMode(hdc, 1);

        Win32.GdipCreateFromHDC(hdc, out IntPtr gfx);
        if (gfx != IntPtr.Zero)
        {
            Win32.GdipSetSmoothingMode(gfx, 4);
            Win32.GdipSetInterpolationMode(gfx, 7);
            Win32.GdipSetTextRenderingHint(gfx, 4);
        }

        int margin = S(20);

        // Logo + titre + version sur la meme ligne en haut
        int logoSize = S(48);
        int logoX = margin;
        int logoY = S(14);
        if (gfx != IntPtr.Zero && _gdipLogo != IntPtr.Zero)
            Win32.GdipDrawImageRectI(gfx, _gdipLogo, logoX, logoY, logoSize, logoSize);

        int textX = logoX + logoSize + S(14);
        int titleY = logoY + S(2);
        Win32.SelectObject(hdc, FontTitle);
        Win32.SetTextColor(hdc, _pal.Ink);
        var titleRect = new Win32.RECT { left = textX, top = titleY, right = cw - margin, bottom = titleY + S(28) };
        Win32.DrawTextW(hdc, ProductIdentity.DisplayName, -1, ref titleRect, Win32.DT_LEFT | Win32.DT_SINGLELINE | Win32.DT_NOPREFIX);

        int versionY = titleY + S(28);
        Win32.SelectObject(hdc, FontVersion);
        Win32.SetTextColor(hdc, _pal.Muted);
        var versionRect = new Win32.RECT { left = textX, top = versionY, right = cw - margin, bottom = versionY + S(20) };
        Win32.DrawTextW(hdc, L.About_VersionLine(Program.Version, L.About_Channel(AppChannel.Current)), -1,
            ref versionRect, Win32.DT_LEFT | Win32.DT_SINGLELINE | Win32.DT_NOPREFIX);

        // Description
        int descY = logoY + logoSize + S(14);
        Win32.SelectObject(hdc, FontText);
        Win32.SetTextColor(hdc, _pal.Ink);
        var descRect = new Win32.RECT { left = margin, top = descY, right = cw - margin, bottom = descY + S(22) };
        Win32.DrawTextW(hdc, L.About_Description, -1, ref descRect,
            Win32.DT_LEFT | Win32.DT_SINGLELINE | Win32.DT_NOPREFIX);

        // Ligne AMCF : « Édité par l' » (GDI) + lien STATIC + « (AMCF) » (GDI)
        int amcfY = descY + S(26);
        int amcfH = S(20);
        Win32.SelectObject(hdc, FontText);
        Win32.SetTextColor(hdc, _pal.Ink);
        string amcfPrefix = L.About_AmcfPrefix;
        string amcfLinkText = L.About_LinkAmcf;
        string amcfSuffix = L.About_AmcfSuffix;
        // Mesurer chaque portion via DT_CALCRECT
        var measurePrefix = new Win32.RECT { left = 0, top = 0, right = 9999, bottom = 9999 };
        Win32.DrawTextW(hdc, amcfPrefix, -1, ref measurePrefix, Win32.DT_LEFT | Win32.DT_SINGLELINE | Win32.DT_NOPREFIX | Win32.DT_CALCRECT);
        int prefixW = measurePrefix.right;
        // Sans lien (S1-1), le nom se mesure et s'écrit dans la police du texte.
        Win32.SelectObject(hdc, _supportLink ? _hFontLink : FontText);
        var measureLink = new Win32.RECT { left = 0, top = 0, right = 9999, bottom = 9999 };
        Win32.DrawTextW(hdc, amcfLinkText, -1, ref measureLink, Win32.DT_LEFT | Win32.DT_SINGLELINE | Win32.DT_NOPREFIX | Win32.DT_CALCRECT);
        int linkW = measureLink.right;
        Win32.SelectObject(hdc, FontText);
        var measureSuffix = new Win32.RECT { left = 0, top = 0, right = 9999, bottom = 9999 };
        Win32.DrawTextW(hdc, amcfSuffix, -1, ref measureSuffix, Win32.DT_LEFT | Win32.DT_SINGLELINE | Win32.DT_NOPREFIX | Win32.DT_CALCRECT);
        int suffixW = measureSuffix.right;
        // Dessiner préfixe à margin
        var prefixRect = new Win32.RECT { left = margin, top = amcfY, right = margin + prefixW, bottom = amcfY + amcfH };
        Win32.DrawTextW(hdc, amcfPrefix, -1, ref prefixRect, Win32.DT_LEFT | Win32.DT_SINGLELINE | Win32.DT_NOPREFIX);
        // Repositionner le STATIC du lien, ou écrire le nom à sa place
        if (_hWndLinkAmcf != IntPtr.Zero)
        {
            Win32.SetWindowPos(_hWndLinkAmcf, IntPtr.Zero,
                margin + prefixW, amcfY, linkW, amcfH,
                Win32.SWP_NOZORDER | Win32.SWP_NOACTIVATE);
        }
        else
        {
            var nameRect = new Win32.RECT { left = margin + prefixW, top = amcfY, right = margin + prefixW + linkW, bottom = amcfY + amcfH };
            Win32.DrawTextW(hdc, amcfLinkText, -1, ref nameRect, Win32.DT_LEFT | Win32.DT_SINGLELINE | Win32.DT_NOPREFIX);
        }
        // Dessiner suffixe après le lien
        int suffixX = margin + prefixW + linkW;
        var suffixRect = new Win32.RECT { left = suffixX, top = amcfY, right = suffixX + suffixW, bottom = amcfY + amcfH };
        Win32.DrawTextW(hdc, amcfSuffix, -1, ref suffixRect, Win32.DT_LEFT | Win32.DT_SINGLELINE | Win32.DT_NOPREFIX);

        // Audit 1.3.0, M9 : crédit des polices embarquées (licence OFL).
        Win32.SelectObject(hdc, FontVersion);
        Win32.SetTextColor(hdc, _pal.Muted);
        int fontsY = amcfY + S(26);
        var fontsRect = new Win32.RECT { left = margin, top = fontsY, right = cw - margin, bottom = fontsY + S(20) };
        const uint fontsFormat = Win32.DT_LEFT | Win32.DT_SINGLELINE | Win32.DT_NOPREFIX | Win32.DT_END_ELLIPSIS;
        TruncationProbe.DrawText(hdc, L.About_FontCredit, fontsRect, fontsFormat); // audit UX du 09/11, W24
        Win32.DrawTextW(hdc, L.About_FontCredit, -1, ref fontsRect, fontsFormat);

        // Séparateur juste au-dessus des liens (audit v1.3.1 P1-20 : suit _linksY sur petit écran
        // et disparaît si la stratégie OutboundLinksEnabled retire tous les liens).
        if (_hWndLinkSite != IntPtr.Zero || _hWndLinkGithub != IntPtr.Zero || _hWndLinkLicense != IntPtr.Zero)
        {
            int sepY = _linksY > 0 ? _linksY - S(10) : S(BASE_WIN_H - 100);
            PaperDraw.Fill(hdc, margin, sepY, cw - margin, sepY + 1, _pal.Border);
        }

        if (gfx != IntPtr.Zero)
            Win32.GdipDeleteGraphics(gfx);
    }

    /// <summary>Audit 09/11, W8 : la langue change pendant que la fenêtre est ouverte. Les textes
    /// peints suivent d'eux-mêmes (L.* relu à chaque peinture) ; les contrôles, eux, portaient le texte
    /// de la création. Le titre, les liens et « Fermer » sont réécrits.</summary>
    internal void OnLanguageChanged(string language)
    {
        if (_hWnd == IntPtr.Zero) return;
        UiLanguage = L.Language;
        Win32.SetWindowTextW(_hWnd, L.About_WindowTitle);
        if (_hWndLinkSite != IntPtr.Zero)
            Win32.SetWindowTextW(_hWndLinkSite, L.About_LinkSite);
        if (_hWndLinkGithub != IntPtr.Zero)
            Win32.SetWindowTextW(_hWndLinkGithub, L.About_LinkGithub);
        if (_hWndLinkLicense != IntPtr.Zero)
            Win32.SetWindowTextW(_hWndLinkLicense, L.About_LinkLicense);
        if (_hWndLinkAmcf != IntPtr.Zero)
            Win32.SetWindowTextW(_hWndLinkAmcf, L.About_LinkAmcf);
        Win32.SetWindowTextW(_hWndBtnClose, L.About_Close);
        RepositionControls();
        Win32.InvalidateRect(_hWnd, IntPtr.Zero, true);
    }

    public void Dispose()
    {
        ConfigManager.AppLanguageChanged -= OnLanguageChanged;
        _links.Detach();
        if (_hWnd != IntPtr.Zero)
        {
            // AG130-40 : desinscrire AVANT de detruire — Windows recycle les HWND.
            DialogNavigation.Unregister(_hWnd);
            Win32.DestroyWindow(_hWnd);
            _hWnd = IntPtr.Zero;
        }
        if (_hIcon != IntPtr.Zero)
        {
            Win32.DestroyIcon(_hIcon);
            _hIcon = IntPtr.Zero;
        }

        DestroyFonts();

        if (_gdipLogo != IntPtr.Zero)
        {
            Win32.GdipDisposeImage(_gdipLogo);
            _gdipLogo = IntPtr.Zero;
        }

        NativeWindow.UnregisterClass(ProductIdentity.WindowClass("About"));
    }
}
