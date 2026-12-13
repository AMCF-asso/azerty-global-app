// Déclarations Win32 partagées — P/Invoke, structures et constantes communes
using System.Runtime.InteropServices;

namespace AZERTYGlobal;

/// <summary>
/// Structures Win32 partagées entre les fenêtres de l'application.
/// Évite la duplication de RECT, POINT, WNDCLASSEXW, PAINTSTRUCT, etc.
/// </summary>
static class Win32
{
    // ═══════════════════════════════════════════════════════════════
    // Structures
    // ═══════════════════════════════════════════════════════════════

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int left, top, right, bottom; }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT { public int x, y; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct WNDCLASSEXW
    {
        public uint cbSize;
        public uint style;
        public WNDPROC lpfnWndProc;
        public int cbClsExtra, cbWndExtra;
        public IntPtr hInstance, hIcon, hCursor, hbrBackground;
        public string? lpszMenuName;
        public string lpszClassName;
        public IntPtr hIconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PAINTSTRUCT
    {
        public IntPtr hdc;
        public bool fErase;
        public RECT rcPaint;
        public bool fRestore;
        public bool fIncUpdate;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
        public byte[] rgbReserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct ICONINFO
    {
        public bool fIcon;
        public int xHotspot, yHotspot;
        public IntPtr hbmMask, hbmColor;
    }

    // ═══════════════════════════════════════════════════════════════
    // Delegates
    // ═══════════════════════════════════════════════════════════════

    [StructLayout(LayoutKind.Sequential)]
    public struct MSG
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam, lParam;
        public uint time;
        public POINT pt;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct NOTIFYICONDATAW
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uID, uFlags, uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szTip;
        public uint dwState, dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string szInfo;
        public uint uVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string szInfoTitle;
        public uint dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct GdiplusStartupInput
    {
        public uint GdiplusVersion;
        public IntPtr DebugEventCallback;
        public int SuppressBackgroundThread;
        public int SuppressExternalCodecs;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct TRACKMOUSEEVENT
    {
        public uint cbSize;
        public uint dwFlags;
        public IntPtr hwndTrack;
        public uint dwHoverTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MINMAXINFO
    {
        public POINT ptReserved;
        public POINT ptMaxSize;
        public POINT ptMaxPosition;
        public POINT ptMinTrackSize;
        public POINT ptMaxTrackSize;
    }

    // ═══════════════════════════════════════════════════════════════
    // Delegates
    // ═══════════════════════════════════════════════════════════════

    public delegate IntPtr WNDPROC(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
    public delegate IntPtr SUBCLASSPROC(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, UIntPtr uIdSubclass, IntPtr dwRefData);

    // ═══════════════════════════════════════════════════════════════
    // Constantes — Messages Windows
    // ═══════════════════════════════════════════════════════════════

    public const uint WM_DESTROY = 0x0002;
    public const uint WM_SIZE = 0x0005;
    public const uint WM_SETFOCUS = 0x0007;
    public const uint WM_KILLFOCUS = 0x0008;
    public const uint WM_PAINT = 0x000F;
    public const uint WM_CLOSE = 0x0010;
    public const uint WM_ERASEBKGND = 0x0014;
    public const uint WM_PRINTCLIENT = 0x0318;
    public const uint WM_CREATE = 0x0001;
    public const uint WM_SETFONT = 0x0030;
    public const uint WM_KEYDOWN = 0x0100;
    public const uint WM_KEYUP = 0x0101;
    public const uint WM_CHAR = 0x0102;
    public const uint WM_SYSCHAR = 0x0106;
    public const uint WM_SYSDEADCHAR = 0x0107;
    public const uint WM_COMMAND = 0x0111;
    public const uint WM_SYSCOMMAND = 0x0112;
    public const uint WM_INITMENUPOPUP = 0x0117;
    public const uint WM_NOTIFY = 0x004E;

    // ── Contrôle d'onglets (comctl32) ─────────────────────────────
    // Un vrai SysTabControl32, et non trois libellés dessinés à la main : lui seul
    // est annoncé comme « onglet 1 sur 3 » par les lecteurs d'écran et répond aux
    // flèches gauche/droite sans code de notre part.
    public const string WC_TABCONTROL = "SysTabControl32";
    public const uint TCM_FIRST = 0x1300;
    public const uint TCM_GETITEMRECT = TCM_FIRST + 10;
    public const uint TCM_GETCURSEL = TCM_FIRST + 11;
    public const uint TCM_SETCURSEL = TCM_FIRST + 12;
    public const uint TCM_INSERTITEMW = TCM_FIRST + 62;
    public const uint TCM_SETITEMW = TCM_FIRST + 61;
    public const int TCN_FIRST = -550;
    public const int TCN_SELCHANGE = TCN_FIRST - 1;
    public const uint TCIF_TEXT = 0x0001;
    public const uint ICC_TAB_CLASSES = 0x00000008;

    // ── Contrôle Up-down (comctl32) : les flèches Windows collées à un champ ──
    public const string UPDOWN_CLASS = "msctls_updown32";
    public const uint ICC_UPDOWN_CLASS = 0x00000010;
    public const uint UDS_SETBUDDYINT = 0x0002;
    public const uint UDS_ALIGNRIGHT = 0x0004;
    public const uint UDS_ARROWKEYS = 0x0020;
    public const uint UDS_NOTHOUSANDS = 0x0080;
    public const uint UDS_HOTTRACK = 0x0100;
    public const uint UDM_SETBUDDY = 0x0469;   // WM_USER + 105
    public const uint UDM_SETACCEL = 0x046B;   // WM_USER + 107
    public const uint UDM_SETRANGE32 = 0x046F; // WM_USER + 111
    public const uint UDM_SETPOS32 = 0x0471;   // WM_USER + 113
    public const uint EN_CHANGE = 0x0300;

    [StructLayout(LayoutKind.Sequential)]
    public struct UDACCEL { public uint nSec; public uint nInc; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct TCITEMW
    {
        public uint mask;
        public uint dwState;
        public uint dwStateMask;
        public IntPtr pszText;
        public int cchTextMax;
        public int iImage;
        public IntPtr lParam;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct NMHDR
    {
        public IntPtr hwndFrom;
        public IntPtr idFrom;
        public int code;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct INITCOMMONCONTROLSEX
    {
        public uint dwSize;
        public uint dwICC;
    }

    [DllImport("comctl32.dll")]
    public static extern bool InitCommonControlsEx(ref INITCOMMONCONTROLSEX picce);

    public const uint WM_TIMER = 0x0113;
    public const uint WM_CTLCOLORBTN = 0x0135;
    public const uint WM_GETDLGCODE = 0x0087;
    public const uint WM_MOUSEMOVE = 0x0200;
    public const uint WM_LBUTTONDOWN = 0x0201;
    public const uint WM_LBUTTONUP = 0x0202;
    public const uint WM_MOUSEWHEEL = 0x020A;
    public const uint WM_MOUSELEAVE = 0x02A3;
    public const uint WM_ENTERSIZEMOVE = 0x0231;
    public const uint WM_EXITSIZEMOVE = 0x0232;
    public const uint WM_RBUTTONDOWN = 0x0204;
    public const uint WM_RBUTTONUP = 0x0205;
    public const uint WM_LBUTTONDBLCLK = 0x0203;
    public const uint WM_ACTIVATE = 0x0006;
    public const uint WM_GETMINMAXINFO = 0x0024;
    public const uint WM_SIZING = 0x0214;
    public const uint WM_DPICHANGED = 0x02E0;
    public const uint WM_SYSKEYDOWN = 0x0104;
    public const uint WM_SYSKEYUP = 0x0105;
    public const uint WM_CTLCOLOREDIT = 0x0133;
    public const uint WM_CTLCOLORSTATIC = 0x0138;
    public const uint WM_PASTE = 0x0302;
    public const uint WM_CUT = 0x0300;
    public const uint WM_CLEAR = 0x0303;
    public const uint WM_UNDO = 0x0304;
    public const uint WM_CONTEXTMENU = 0x007B;
    public const uint WM_SETCURSOR = 0x0020;
    public const uint WM_GETTEXT = 0x000D;
    public const uint WM_GETTEXTLENGTH = 0x000E;
    public const uint WM_DRAWITEM = 0x002B;
    public const uint BS_OWNERDRAW = 0x000B;
    // Audit du 25/09, X-02 : styles et messages de contrôles que neuf fenêtres redéclaraient.
    public const uint SS_NOTIFY = 0x0100;
    public const uint BS_PUSHBUTTON = 0x0000;
    public const uint BS_DEFPUSHBUTTON = 0x0001;
    public const uint BS_AUTOCHECKBOX = 0x0003;
    public const uint BS_AUTORADIOBUTTON = 0x0009;
    // Liens de commande (Common-Controls 6.0) : un titre et une note sous lui.
    public const uint BS_COMMANDLINK = 0x000E;
    public const uint BS_DEFCOMMANDLINK = 0x000F;
    public const uint BCM_GETIDEALSIZE = 0x1601;
    public const uint BCM_SETNOTE = 0x1609;
    public const uint BM_GETCHECK = 0x00F0;
    public const uint BM_SETCHECK = 0x00F1;
    public const uint BM_CLICK = 0x00F5;
    public const uint BST_CHECKED = 0x0001;
    public const uint ES_CENTER = 0x0001;
    public const uint ES_UPPERCASE = 0x0008;
    public const uint ES_AUTOHSCROLL = 0x0080;
    public const uint ES_NUMBER = 0x2000;
    /// <summary>DRAWITEMSTRUCT.itemState : le contrôle owner-draw a le focus clavier.</summary>
    public const uint ODS_FOCUS = 0x0010;
    public const int NULL_BRUSH = 5;  // GetStockObject index

    [StructLayout(LayoutKind.Sequential)]
    public struct BLENDFUNCTION
    {
        public byte BlendOp;
        public byte BlendFlags;
        public byte SourceConstantAlpha;
        public byte AlphaFormat;
    }
    public const byte AC_SRC_OVER = 0x00;

#if DEBUG
    public static bool AlphaBlend(IntPtr hdcDest, int xDest, int yDest, int wDest, int hDest,
        IntPtr hdcSrc, int xSrc, int ySrc, int wSrc, int hSrc, BLENDFUNCTION blend)
    {
        DevRects.Image(hdcDest, xDest, yDest, wDest, hDest);
        return AlphaBlend_Native(hdcDest, xDest, yDest, wDest, hDest, hdcSrc, xSrc, ySrc, wSrc, hSrc, blend);
    }

    [DllImport("msimg32.dll", EntryPoint = "AlphaBlend")]
    private static extern bool AlphaBlend_Native(IntPtr hdcDest, int xDest, int yDest, int wDest, int hDest,
        IntPtr hdcSrc, int xSrc, int ySrc, int wSrc, int hSrc, BLENDFUNCTION blend);
#else
    [DllImport("msimg32.dll")]
    public static extern bool AlphaBlend(IntPtr hdcDest, int xDest, int yDest, int wDest, int hDest,
        IntPtr hdcSrc, int xSrc, int ySrc, int wSrc, int hSrc, BLENDFUNCTION blend);
#endif

    [StructLayout(LayoutKind.Sequential)]
    public struct DRAWITEMSTRUCT
    {
        public uint CtlType;
        public uint CtlID;
        public uint itemID;
        public uint itemAction;
        public uint itemState;
        public IntPtr hwndItem;
        public IntPtr hDC;
        public RECT rcItem;
        public IntPtr itemData;
    }

    // ═══════════════════════════════════════════════════════════════
    // Constantes — Styles
    // ═══════════════════════════════════════════════════════════════

    public const uint WS_POPUP = 0x80000000;
    public const uint WS_VISIBLE = 0x10000000;
    public const uint WS_CHILD = 0x40000000;
    public const uint WS_BORDER = 0x00800000;
    public const uint WS_CAPTION = 0x00C00000;
    public const uint WS_SYSMENU = 0x00080000;
    public const uint WS_THICKFRAME = 0x00040000;
    public const uint WS_CLIPCHILDREN = 0x02000000;
    public const uint WS_TABSTOP = 0x00010000;
    public const uint WS_OVERLAPPED = 0x00000000;
    public const uint WS_EX_TOPMOST = 0x00000008;
    public const uint WS_EX_TOOLWINDOW = 0x00000080;
    public const uint WS_EX_NOACTIVATE = 0x08000000;
    public const uint WS_EX_LAYERED = 0x00080000;
    public const uint LWA_ALPHA = 0x00000002;
    public const int SW_SHOWNOACTIVATE = 4;
    public const int SM_CXSCREEN = 0;
    public const uint WS_VSCROLL = 0x00200000;

    // ═══════════════════════════════════════════════════════════════
    // Constantes — GDI / DrawText
    // ═══════════════════════════════════════════════════════════════

    public const int TRANSPARENT = 1;
    public const uint DT_LEFT = 0x00;
    public const uint DT_CENTER = 0x01;
    public const uint DT_VCENTER = 0x04;
    public const uint DT_WORDBREAK = 0x10;
    public const uint DT_SINGLELINE = 0x20;
    public const uint DT_NOCLIP = 0x100;
    public const uint DT_RIGHT = 0x02;
    public const uint DT_CALCRECT = 0x400;
    public const uint DT_NOPREFIX = 0x800;
    public const uint DT_EDITCONTROL = 0x2000;
    public const uint DT_END_ELLIPSIS = 0x8000;
    public const uint SRCCOPY = 0x00CC0020;
    public const uint TME_LEAVE = 0x02;

    // ═══════════════════════════════════════════════════════════════
    // P/Invoke — Window
    // ═══════════════════════════════════════════════════════════════

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern uint RegisterWindowMessageW(string lpString);

    // Heure du dernier message POSTÉ retiré de la file, même base que KBDLLHOOKSTRUCT.time
    // (AFH-4). Pendant un message envoyé, elle date du message posté précédent : voir
    // TrayApplication.SessionTransitionTime.
    [DllImport("user32.dll")]
    public static extern int GetMessageTime();

    // ISMEX_NOSEND (0) : le message en cours a été posté (ou envoyé par ce même thread).
    public const uint ISMEX_NOSEND = 0x00000000;

    [DllImport("user32.dll")]
    public static extern uint InSendMessageEx(IntPtr lpReserved);

    [DllImport("kernel32.dll")]
    public static extern uint GetTickCount();

    // SetLastError : NativeWindow.RegisterClass lit l'erreur 1410 (classe déjà enregistrée).
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern ushort RegisterClassExW(ref WNDCLASSEXW lpwcx);

    public const int GCLP_HBRBACKGROUND = -10;

    /// <summary>Rend l'ancienne valeur, ou 0 en cas d'échec : 0 est aussi une ancienne valeur
    /// légitime, seul le code d'erreur les distingue (CE-16).</summary>
    [DllImport("user32.dll", SetLastError = true)]
    public static extern IntPtr SetClassLongPtrW(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool UnregisterClassW(string lpClassName, IntPtr hInstance);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr CreateWindowExW(uint dwExStyle, string lpClassName, string lpWindowName,
        uint dwStyle, int x, int y, int w, int h, IntPtr hParent, IntPtr hMenu, IntPtr hInst, IntPtr lpParam);

    [DllImport("user32.dll")]
    public static extern IntPtr DefWindowProcW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    public static extern bool DestroyWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool InvalidateRect(IntPtr hWnd, IntPtr lpRect, bool bErase);

    [DllImport("user32.dll")]
    public static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    public static extern IntPtr BeginPaint(IntPtr hWnd, out PAINTSTRUCT lpPaint);

    [DllImport("user32.dll")]
    public static extern bool EndPaint(IntPtr hWnd, ref PAINTSTRUCT lpPaint);

    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool IsHungAppWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool IsIconic(IntPtr hWnd);

    public const uint WS_EX_TRANSPARENT = 0x00000020;
    public const int SW_RESTORE = 9;
    public const int QUNS_NOT_PRESENT = 1;
    public const int QUNS_BUSY = 2;
    public const int QUNS_RUNNING_D3D_FULL_SCREEN = 3;
    public const int QUNS_PRESENTATION_MODE = 4;
    public const int QUNS_ACCEPTS_NOTIFICATIONS = 5;
    public const int QUNS_QUIET_TIME = 6;
    public const int QUNS_APP = 7;

    [DllImport("shell32.dll")]
    public static extern int SHQueryUserNotificationState(out int pquns);

    public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern bool EnumChildWindows(IntPtr hWndParent, EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern bool EnableWindow(IntPtr hWnd, bool bEnable);

    [DllImport("user32.dll")]
    public static extern bool IsWindowEnabled(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    public static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);

    [DllImport("user32.dll")]
    public static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    [DllImport("user32.dll")]
    public static extern bool MoveWindow(IntPtr hWnd, int x, int y, int w, int h, bool bRepaint);

    // Barre de défilement verticale — Écart 4 de la recette VM du 2026-09-19 : la
    // fenêtre Paramètres était plus haute que l'écran en 1366×768 à 150 %, et le
    // troisième bouton radio de compatibilité devenait inatteignable. Le modèle
    // v2.0.0 (audit du 2026-08-28, § 17) impose qu'aucune fenêtre ne dépasse la zone
    // de travail : ce qui ne tient pas défile au lieu de sortir de l'écran.
    public const uint WM_VSCROLL = 0x0115;
    public const int SB_VERT = 1;
    public const int SB_LINEUP = 0;
    public const int SB_LINEDOWN = 1;
    public const int SB_PAGEUP = 2;
    public const int SB_PAGEDOWN = 3;
    public const int SB_THUMBTRACK = 5;
    public const int SB_TOP = 6;
    public const int SB_BOTTOM = 7;
    public const uint SIF_RANGE = 0x0001;
    public const uint SIF_PAGE = 0x0002;
    public const uint SIF_POS = 0x0004;
    public const uint SIF_TRACKPOS = 0x0010;
    public const int SM_CXVSCROLL = 2;
    // Audit du 30/10, M2 : les Leçons défilent aussi en largeur (1920 × 1080 à 200 %). Les
    // codes SB_LINEUP à SB_BOTTOM valent aussi pour la barre horizontale (gauche, droite).
    public const uint WM_HSCROLL = 0x0114;
    public const uint WM_MOUSEHWHEEL = 0x020E;
    public const int SB_HORZ = 0;
    public const uint WS_HSCROLL = 0x00100000;
    public const int SM_CYHSCROLL = 3;

    [StructLayout(LayoutKind.Sequential)]
    public struct SCROLLINFO
    {
        public uint cbSize;
        public uint fMask;
        public int nMin;
        public int nMax;
        public uint nPage;
        public int nPos;
        public int nTrackPos;
    }

    [DllImport("user32.dll", SetLastError = true)]
    public static extern int SetScrollInfo(IntPtr hWnd, int nBar, ref SCROLLINFO lpsi, bool redraw);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool GetScrollInfo(IntPtr hWnd, int nBar, ref SCROLLINFO lpsi);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool ShowScrollBar(IntPtr hWnd, int wBar, bool bShow);

    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr hWnd);

    // SetLastError : la cause d'un refus se journalise (CE-T3, pause sans minuterie).
    [DllImport("user32.dll", SetLastError = true)]
    public static extern UIntPtr SetTimer(IntPtr hWnd, UIntPtr nIDEvent, uint uElapse, IntPtr lpTimerFunc);

    [DllImport("user32.dll")]
    public static extern bool KillTimer(IntPtr hWnd, UIntPtr uIDEvent);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr SendMessageW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr GetModuleHandleW(string? lpModuleName);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr ShellExecuteW(IntPtr hwnd, string op, string file,
        string? param, string? dir, int nShow);

    // ═══════════════════════════════════════════════════════════════
    // P/Invoke — GDI
    // ═══════════════════════════════════════════════════════════════

    [DllImport("user32.dll")]
    public static extern IntPtr GetDC(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

    [DllImport("gdi32.dll")]
    public static extern IntPtr CreateCompatibleDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    public static extern bool DeleteDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    public static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int cx, int cy);

    [DllImport("gdi32.dll")]
    public static extern IntPtr SelectObject(IntPtr hdc, IntPtr h);

    [DllImport("gdi32.dll")]
    public static extern bool DeleteObject(IntPtr ho);

    [DllImport("gdi32.dll")]
    public static extern IntPtr CreateSolidBrush(uint crColor);

    [DllImport("gdi32.dll")]
    public static extern int SetBkMode(IntPtr hdc, int mode);

    [DllImport("gdi32.dll")]
    public static extern bool SetViewportOrgEx(IntPtr hdc, int x, int y, IntPtr lpPoint);

    [DllImport("gdi32.dll")]
    public static extern bool GetViewportOrgEx(IntPtr hdc, out POINT lpPoint);

    [DllImport("gdi32.dll")]
    public static extern int SaveDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    public static extern bool RestoreDC(IntPtr hdc, int nSavedDC);

    [DllImport("gdi32.dll")]
    public static extern uint SetTextColor(IntPtr hdc, uint crColor);

    [DllImport("gdi32.dll")]
    public static extern uint SetBkColor(IntPtr hdc, uint crColor);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr CreateFontW(int h, int w, int esc, int orient, int weight,
        uint italic, uint underline, uint strike, uint charset, uint outPrec,
        uint clipPrec, uint quality, uint pitchFamily, string faceName);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetTextFaceW(IntPtr hdc, int count, char[] faceName);

    /// <summary>Police privée au processus, lue en mémoire (polices embarquées de la 1.3.0).</summary>
    [DllImport("gdi32.dll")]
    public static extern IntPtr AddFontMemResourceEx(IntPtr pbFont, uint cbFont, IntPtr pdv, out uint pcFonts);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    public static extern uint GetGlyphIndicesW(IntPtr hdc, string lpstr, int c, [Out] ushort[] pgi, uint fl);

    /// <summary>Glyphe absent de la police : index 0xFFFF au lieu du glyphe par défaut.</summary>
    public const uint GGI_MARK_NONEXISTING_GLYPHS = 1;

    [StructLayout(LayoutKind.Sequential)]
    public struct SIZE { public int cx; public int cy; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct TEXTMETRICW
    {
        public int tmHeight, tmAscent, tmDescent, tmInternalLeading, tmExternalLeading,
            tmAveCharWidth, tmMaxCharWidth, tmWeight, tmOverhang, tmDigitizedAspectX, tmDigitizedAspectY;
        public char tmFirstChar, tmLastChar, tmDefaultChar, tmBreakChar;
        public byte tmItalic, tmUnderlined, tmStruckOut, tmPitchAndFamily, tmCharSet;
    }

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    public static extern bool GetTextMetricsW(IntPtr hdc, out TEXTMETRICW lptm);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    public static extern bool GetTextExtentPoint32W(IntPtr hdc, string lpString, int c, out SIZE psizl);

#if DEBUG
    public static bool TextOutW(IntPtr hdc, int x, int y, string lpString, int c)
    {
        bool ok = TextOutW_Native(hdc, x, y, lpString, c);
        if (DevRects.Active && lpString is not null)
        {
            string shown = c >= 0 && c < lpString.Length ? lpString.Substring(0, c) : lpString;
            DevRects.TextOut(hdc, x, y, shown);
        }
        return ok;
    }

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode, EntryPoint = "TextOutW")]
    private static extern bool TextOutW_Native(IntPtr hdc, int x, int y, string lpString, int c);
#else
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    public static extern bool TextOutW(IntPtr hdc, int x, int y, string lpString, int c);
#endif

    [DllImport("gdi32.dll")]
    public static extern uint SetTextAlign(IntPtr hdc, uint align);

    [DllImport("gdi32.dll")]
    public static extern int IntersectClipRect(IntPtr hdc, int left, int top, int right, int bottom);

    public const int PS_SOLID = 0;
    public const int PS_DASH = 1;
    public const int PS_DOT = 2;

    public const uint TA_LEFT = 0;
    public const uint TA_TOP = 0;
    public const uint TA_BASELINE = 24;

#if DEBUG
    public static int DrawTextW(IntPtr hdc, string text, int count, ref RECT rc, uint format)
    {
        var box = rc;
        int result = DrawTextW_Native(hdc, text, count, ref rc, format);
        if ((format & 0x400) == 0 && DevRects.Active && text is not null) // 0x400 = DT_CALCRECT : rien n'est dessiné
        {
            string shown = count >= 0 && count < text.Length ? text.Substring(0, count) : text;
            // Rectangle du texte seul : mesuré avec DT_CALCRECT, puis aligné comme DrawText l'a fait
            // (DT_CENTER 1, DT_RIGHT 2, DT_VCENTER 4, DT_BOTTOM 8, DT_SINGLELINE 0x20).
            var calc = box;
            DrawTextW_Native(hdc, text, count, ref calc, format | 0x400);
            int tw = calc.right - calc.left, th = calc.bottom - calc.top;
            int bw = box.right - box.left, bh = box.bottom - box.top;
            int x = (format & 1) != 0 ? box.left + (bw - tw) / 2 : (format & 2) != 0 ? box.right - tw : box.left;
            int y = (format & 0x20) == 0 ? box.top : (format & 4) != 0 ? box.top + (bh - th) / 2 : (format & 8) != 0 ? box.bottom - th : box.top;
            DevRects.Text(hdc, shown, x, y, x + tw, y + th);
        }
        return result;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "DrawTextW")]
    private static extern int DrawTextW_Native(IntPtr hdc, string text, int count, ref RECT rc, uint format);
#else
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int DrawTextW(IntPtr hdc, string text, int count, ref RECT rc, uint format);
#endif

    /// <summary>Rectangle de focus système (pointillé, en XOR : à tracer une fois par dessin complet).</summary>
    [DllImport("user32.dll")]
    public static extern bool DrawFocusRect(IntPtr hDC, ref RECT lprc);

    public const uint WM_GETOBJECT = 0x003D;

    // Caret système : un par fil, créé caché ; seul ShowCaret l'afficherait.
    [DllImport("user32.dll")]
    public static extern bool CreateCaret(IntPtr hWnd, IntPtr hBitmap, int nWidth, int nHeight);

    [DllImport("user32.dll")]
    public static extern bool SetCaretPos(int x, int y);

    [DllImport("user32.dll")]
    public static extern bool DestroyCaret();

#if DEBUG
    public static int FillRect(IntPtr hDC, ref RECT rc, IntPtr hbr)
    {
        DevRects.Fill(hDC, rc.left, rc.top, rc.right, rc.bottom, "aplat");
        return FillRect_Native(hDC, ref rc, hbr);
    }

    [DllImport("user32.dll", EntryPoint = "FillRect")]
    private static extern int FillRect_Native(IntPtr hDC, ref RECT rc, IntPtr hbr);
#else
    [DllImport("user32.dll")]
    public static extern int FillRect(IntPtr hDC, ref RECT rc, IntPtr hbr);
#endif

    [DllImport("gdi32.dll")]
    public static extern bool BitBlt(IntPtr hdcDest, int x, int y, int cx, int cy,
        IntPtr hdcSrc, int x1, int y1, uint rop);

#if DEBUG
    public static bool StretchBlt(IntPtr hdcDest, int x, int y, int cx, int cy,
        IntPtr hdcSrc, int x1, int y1, int cxSrc, int cySrc, uint rop)
    {
        DevRects.Image(hdcDest, x, y, cx, cy);
        return StretchBlt_Native(hdcDest, x, y, cx, cy, hdcSrc, x1, y1, cxSrc, cySrc, rop);
    }

    [DllImport("gdi32.dll", EntryPoint = "StretchBlt")]
    private static extern bool StretchBlt_Native(IntPtr hdcDest, int x, int y, int cx, int cy,
        IntPtr hdcSrc, int x1, int y1, int cxSrc, int cySrc, uint rop);
#else
    [DllImport("gdi32.dll")]
    public static extern bool StretchBlt(IntPtr hdcDest, int x, int y, int cx, int cy,
        IntPtr hdcSrc, int x1, int y1, int cxSrc, int cySrc, uint rop);
#endif

    [DllImport("gdi32.dll")]
    public static extern int SetStretchBltMode(IntPtr hdc, int mode);

    public const int HALFTONE = 4;

    [DllImport("gdi32.dll")]
    public static extern IntPtr CreateBitmap(int w, int h, uint planes, uint bpp, byte[]? bits);

    [DllImport("user32.dll")]
    public static extern IntPtr CreateIconIndirect(ref ICONINFO info);

    [DllImport("user32.dll")]
    public static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("gdi32.dll")]
    public static extern IntPtr CreatePen(int fnPenStyle, int nWidth, uint crColor);

    [DllImport("gdi32.dll")]
    public static extern bool MoveToEx(IntPtr hdc, int x, int y, IntPtr lpPoint);

    [DllImport("gdi32.dll")]
    public static extern bool LineTo(IntPtr hdc, int x, int y);

#if DEBUG
    public static bool RoundRect(IntPtr hdc, int left, int top, int right, int bottom, int w, int h)
    {
        DevRects.Fill(hdc, left, top, right, bottom, "arrondi");
        return RoundRect_Native(hdc, left, top, right, bottom, w, h);
    }

    [DllImport("gdi32.dll", EntryPoint = "RoundRect")]
    private static extern bool RoundRect_Native(IntPtr hdc, int left, int top, int right, int bottom, int w, int h);
#else
    [DllImport("gdi32.dll")]
    public static extern bool RoundRect(IntPtr hdc, int left, int top, int right, int bottom, int w, int h);
#endif

    [DllImport("gdi32.dll")]
    public static extern bool Polygon(IntPtr hdc, POINT[] apt, int cpt);

    [DllImport("gdi32.dll")]
    public static extern int GetDeviceCaps(IntPtr hdc, int nIndex);

    [DllImport("user32.dll")]
    public static extern bool AdjustWindowRectEx(ref RECT lpRect, uint dwStyle, bool bMenu, uint dwExStyle);

    [DllImport("user32.dll")]
    public static extern int GetSystemMetrics(int nIndex);

    [DllImport("user32.dll")]
    public static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);

    // Multi-monitor support — ToggleNotification utilise MonitorFromWindow pour s'afficher
    // sur le moniteur du jeu en foreground, pas seulement sur le primary.
    [DllImport("user32.dll")]
    public static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    public const uint MONITOR_DEFAULTTOPRIMARY = 1;
    public const uint MONITOR_DEFAULTTONEAREST = 2;

    // DwmSetWindowAttribute — utilisé pour activer le dark mode des barres de titre sur Win11.
    [DllImport("dwmapi.dll")]
    public static extern int DwmSetWindowAttribute(IntPtr hwnd, uint dwAttribute, ref int pvAttribute, uint cbAttribute);

    [DllImport("dwmapi.dll")]
    public static extern int DwmGetWindowAttribute(IntPtr hwnd, uint dwAttribute, out int pvAttribute, int cbAttribute);

    public const uint DWMWA_CLOAKED = 14;
    public const uint DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

    /// <summary>
    /// Barre de titre claire ou sombre sur Windows 11 (sans effet sur Windows 10 1809 et avant,
    /// qui rendent un HRESULT d'erreur sans lever). Lot visuel 1.3.0 : la barre suit la palette
    /// de la fenêtre, claire sur les fenêtres à contrôles, sombre sur les autres. Passer par
    /// <see cref="NativeWindow.ApplyFrame"/>, qui pose aussi l'icône.
    /// </summary>
    public static void SetTitleBarTheme(IntPtr hwnd, bool dark)
    {
        if (hwnd == IntPtr.Zero) return;
        int useDarkMode = dark ? 1 : 0;
        DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDarkMode, sizeof(int));
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr LoadCursorW(IntPtr hInstance, IntPtr lpCursorName);

    [DllImport("user32.dll")]
    public static extern IntPtr SetCursor(IntPtr hCursor);

    [DllImport("user32.dll")]
    public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    // Constantes pour SetWindowPos — hWndInsertAfter
    public static readonly IntPtr HWND_TOPMOST = (IntPtr)(-1);
    public static readonly IntPtr HWND_NOTOPMOST = (IntPtr)(-2);

    // Constantes pour SetWindowPos — uFlags
    public const uint SWP_NOSIZE = 0x0001;
    public const uint SWP_NOMOVE = 0x0002;
    public const uint SWP_NOZORDER = 0x0004;
    public const uint SWP_NOACTIVATE = 0x0010;
    public const uint SWP_SHOWWINDOW = 0x0040;

    [DllImport("user32.dll")]
    public static extern bool TrackMouseEvent(ref TRACKMOUSEEVENT lpEventTrack);

    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("gdi32.dll")]
    public static extern bool Ellipse(IntPtr hdc, int left, int top, int right, int bottom);

    // ═══════════════════════════════════════════════════════════════
    // P/Invoke — Message loop
    // ═══════════════════════════════════════════════════════════════

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetMessageW(out MSG lpMsg, IntPtr hWnd, uint min, uint max);

    [DllImport("user32.dll")]
    public static extern bool TranslateMessage(ref MSG lpMsg);

    // AG130-40 : navigation clavier de dialogue (Tab, Maj+Tab, Entree, Echap).
    // GA_ROOT remonte d'un controle enfant a sa fenetre racine — IsDialogMessageW
    // veut la racine, la boucle voit les enfants.
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern bool IsDialogMessageW(IntPtr hDlg, ref MSG lpMsg);

    [DllImport("user32.dll")]
    public static extern IntPtr GetAncestor(IntPtr hwnd, uint gaFlags);

    public const uint GA_ROOT = 2;

    [DllImport("user32.dll")]
    public static extern IntPtr DispatchMessageW(ref MSG lpMsg);

    [DllImport("user32.dll")]
    public static extern void PostQuitMessage(int nExitCode);

    [DllImport("user32.dll")]
    public static extern bool PostMessageW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    // ═══════════════════════════════════════════════════════════════
    // P/Invoke — Menu
    // ═══════════════════════════════════════════════════════════════

    [DllImport("user32.dll")]
    public static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll")]
    public static extern IntPtr GetSystemMenu(IntPtr hWnd, bool bRevert);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern bool AppendMenuW(IntPtr hMenu, uint uFlags, nuint uIDNewItem, string? lpNewItem);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern bool ModifyMenuW(IntPtr hMnu, uint uPosition, uint uFlags, nuint uIDNewItem, string? lpNewItem);

    public const uint MF_STRING = 0x00000000;
    public const uint MF_SEPARATOR = 0x00000800;

    [DllImport("user32.dll")]
    public static extern bool TrackPopupMenuEx(IntPtr hMenu, uint uFlags, int x, int y, IntPtr hWnd, IntPtr lptpm);

    [DllImport("user32.dll", EntryPoint = "TrackPopupMenuEx")]
    public static extern uint TrackPopupMenuExCmd(IntPtr hMenu, uint uFlags, int x, int y, IntPtr hWnd, IntPtr lptpm);

    public const uint TPM_NONOTIFY = 0x0080;
    public const uint TPM_RETURNCMD = 0x0100;

    [DllImport("user32.dll")]
    public static extern bool DestroyMenu(IntPtr hMenu);

    // ═══════════════════════════════════════════════════════════════
    // P/Invoke — Shell (tray icon)
    // ═══════════════════════════════════════════════════════════════

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    public static extern bool Shell_NotifyIconW(uint dwMessage, ref NOTIFYICONDATAW lpData);

    // Audit du 25/09, M-08 et X-02 : GetKeyState, MapVirtualKeyExW, ToUnicodeEx,
    // GetKeyboardLayout, GetGUIThreadInfo (et GUITHREADINFO) et
    // GetWindowThreadProcessIdOut ne sont déclarés qu'une fois, dans le moteur :
    // TypingEngine.Windows.Win32, à écrire en entier, puisqu'ici « Win32 » désigne cette classe.

    // ═══════════════════════════════════════════════════════════════
    // P/Invoke — Focus / Thread
    // ═══════════════════════════════════════════════════════════════

    [DllImport("user32.dll")]
    public static extern IntPtr SetFocus(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern int GetDpiForWindow(IntPtr hWnd);

    [DllImport("kernel32.dll")]
    public static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    public static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool ClientToScreen(IntPtr hWnd, ref POINT lpPoint);

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr hWnd, IntPtr lpdwProcessId);

    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    public static extern int GetDlgCtrlID(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern IntPtr GetFocus();

    [DllImport("user32.dll")]
    public static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

    // ═══════════════════════════════════════════════════════════════
    // P/Invoke — Subclass (comctl32)
    // ═══════════════════════════════════════════════════════════════

    [DllImport("comctl32.dll")]
    public static extern bool SetWindowSubclass(IntPtr hWnd, SUBCLASSPROC pfnSubclass, UIntPtr uIdSubclass, IntPtr dwRefData);

    [DllImport("comctl32.dll")]
    public static extern bool RemoveWindowSubclass(IntPtr hWnd, SUBCLASSPROC pfnSubclass, UIntPtr uIdSubclass);

    [DllImport("comctl32.dll")]
    public static extern IntPtr DefSubclassProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    // ═══════════════════════════════════════════════════════════════
    // P/Invoke — Clipboard
    // ═══════════════════════════════════════════════════════════════

    [DllImport("user32.dll")]
    public static extern bool OpenClipboard(IntPtr hWndNewOwner);

    [DllImport("user32.dll")]
    public static extern bool CloseClipboard();

    [DllImport("user32.dll")]
    public static extern bool EmptyClipboard();

    [DllImport("user32.dll")]
    public static extern bool IsClipboardFormatAvailable(uint format);

    [DllImport("user32.dll")]
    public static extern IntPtr GetClipboardData(uint uFormat);

    [DllImport("user32.dll")]
    public static extern IntPtr SetClipboardData(uint uFormat, IntPtr hMem);

    [DllImport("kernel32.dll")]
    public static extern IntPtr GlobalAlloc(uint uFlags, UIntPtr dwBytes);

    [DllImport("kernel32.dll")]
    public static extern IntPtr GlobalLock(IntPtr hMem);

    [DllImport("kernel32.dll")]
    public static extern bool GlobalUnlock(IntPtr hMem);

    [DllImport("kernel32.dll")]
    public static extern IntPtr GlobalFree(IntPtr hMem);

    // ═══════════════════════════════════════════════════════════════
    // P/Invoke — GDI+
    // ═══════════════════════════════════════════════════════════════

    [DllImport("gdiplus.dll")]
    public static extern int GdiplusStartup(out IntPtr token, ref GdiplusStartupInput input, IntPtr output);

    [DllImport("gdiplus.dll")]
    public static extern int GdiplusShutdown(IntPtr token);

    [DllImport("gdiplus.dll")]
    public static extern int GdipCreateBitmapFromStream(IntPtr stream, out IntPtr bitmap);

    [DllImport("gdiplus.dll")]
    public static extern int GdipDisposeImage(IntPtr image);

    [DllImport("gdiplus.dll")]
    public static extern int GdipCreateFromHDC(IntPtr hdc, out IntPtr graphics);

    [DllImport("gdiplus.dll")]
    public static extern int GdipDeleteGraphics(IntPtr graphics);

    [DllImport("gdiplus.dll")]
    public static extern int GdipSetSmoothingMode(IntPtr graphics, int smoothingMode);

    [DllImport("gdiplus.dll")]
    public static extern int GdipSetInterpolationMode(IntPtr graphics, int interpolationMode);

    [DllImport("gdiplus.dll")]
    public static extern int GdipDrawImageRectI(IntPtr graphics, IntPtr image, int x, int y, int w, int h);

    [DllImport("gdiplus.dll")]
    public static extern int GdipSetTextRenderingHint(IntPtr graphics, int mode);

    [DllImport("gdiplus.dll")]
    public static extern int GdipCreateBitmapFromScan0(int w, int h, int stride, int format, IntPtr scan0, out IntPtr bitmap);

    [DllImport("gdiplus.dll")]
    public static extern int GdipGetImageGraphicsContext(IntPtr image, out IntPtr graphics);

    [DllImport("gdiplus.dll")]
    public static extern int GdipCreateHBITMAPFromBitmap(IntPtr bitmap, out IntPtr hbmReturn, uint background);

    // Tracés lissés (cadres arrondis antialiasés, PaperDraw.SmoothRoundBox).
    [DllImport("gdiplus.dll")]
    public static extern int GdipCreatePath(int fillMode, out IntPtr path);

    [DllImport("gdiplus.dll")]
    public static extern int GdipDeletePath(IntPtr path);

    [DllImport("gdiplus.dll")]
    public static extern int GdipAddPathArc(IntPtr path, float x, float y, float w, float h, float start, float sweep);

    [DllImport("gdiplus.dll")]
    public static extern int GdipClosePathFigure(IntPtr path);

    [DllImport("gdiplus.dll")]
    public static extern int GdipCreateSolidFill(uint argb, out IntPtr brush);

    [DllImport("gdiplus.dll")]
    public static extern int GdipDeleteBrush(IntPtr brush);

    [DllImport("gdiplus.dll")]
    public static extern int GdipCreatePen1(uint argb, float width, int unit, out IntPtr pen);

    [DllImport("gdiplus.dll")]
    public static extern int GdipDeletePen(IntPtr pen);

    [DllImport("gdiplus.dll")]
    public static extern int GdipFillPath(IntPtr graphics, IntPtr brush, IntPtr path);

    [DllImport("gdiplus.dll")]
    public static extern int GdipDrawPath(IntPtr graphics, IntPtr pen, IntPtr path);

    [DllImport("gdiplus.dll")]
    public static extern int GdipSetPixelOffsetMode(IntPtr graphics, int mode);

    // ═══════════════════════════════════════════════════════════════
    // P/Invoke — OLE / COM streams
    // ═══════════════════════════════════════════════════════════════

    [DllImport("ole32.dll")]
    public static extern int CreateStreamOnHGlobal(IntPtr hGlobal, bool fDeleteOnRelease, out IntPtr ppstm);

    // Enregistrement du serveur COM d'activation de toast (ToastActivation, v1.2.0)
    [DllImport("ole32.dll")]
    public static extern int CoRegisterClassObject(in Guid rclsid, IntPtr pUnk, uint dwClsContext, uint flags, out uint lpdwRegister);

    [DllImport("ole32.dll")]
    public static extern int CoRevokeClassObject(uint dwRegister);

    // ═══════════════════════════════════════════════════════════════
    // P/Invoke — Boîte de dialogue Ouvrir (onglet Apps suspendues, v1.2.0)
    // ═══════════════════════════════════════════════════════════════

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct OPENFILENAMEW
    {
        public int lStructSize;
        public IntPtr hwndOwner;
        public IntPtr hInstance;
        [MarshalAs(UnmanagedType.LPWStr)] public string? lpstrFilter;
        public IntPtr lpstrCustomFilter;
        public int nMaxCustFilter;
        public int nFilterIndex;
        public IntPtr lpstrFile;          // buffer alloué par l'appelant
        public int nMaxFile;
        public IntPtr lpstrFileTitle;
        public int nMaxFileTitle;
        [MarshalAs(UnmanagedType.LPWStr)] public string? lpstrInitialDir;
        [MarshalAs(UnmanagedType.LPWStr)] public string? lpstrTitle;
        public uint Flags;
        public ushort nFileOffset;
        public ushort nFileExtension;
        public IntPtr lpstrDefExt;
        public IntPtr lCustData;
        public IntPtr lpfnHook;
        public IntPtr lpTemplateName;
        public IntPtr pvReserved;
        public uint dwReserved;
        public uint FlagsEx;
    }

    public const uint OFN_FILEMUSTEXIST = 0x00001000;
    public const uint OFN_PATHMUSTEXIST = 0x00000800;
    public const uint OFN_HIDEREADONLY = 0x00000004;
    public const uint OFN_NOCHANGEDIR = 0x00000008;

    [DllImport("comdlg32.dll", CharSet = CharSet.Unicode)]
    public static extern bool GetOpenFileNameW(ref OPENFILENAMEW ofn);

    // ═══════════════════════════════════════════════════════════════
    // P/Invoke — DPI
    // ═══════════════════════════════════════════════════════════════

    [DllImport("user32.dll")]
    public static extern int SetProcessDpiAwarenessContext(IntPtr value);

    [DllImport("user32.dll")]
    public static extern uint GetDoubleClickTime();

    [DllImport("gdi32.dll")]
    public static extern IntPtr GetStockObject(int fnObject);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern bool SetWindowTextW(IntPtr hWnd, string lpString);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetWindowTextW(IntPtr hWnd, System.Text.StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetWindowTextLengthW(IntPtr hWnd);

    // ═══════════════════════════════════════════════════════════════
    // P/Invoke — Menu radio items (sous-menu compatibilité)
    // ═══════════════════════════════════════════════════════════════

    [DllImport("user32.dll")]
    public static extern bool CheckMenuRadioItem(IntPtr hMenu, uint idFirst, uint idLast, uint idCheck, uint flags);

    public const uint MF_BYCOMMAND = 0x00000000;

    // ═══════════════════════════════════════════════════════════════
    // Constantes additionnelles (changement de disposition)
    // ═══════════════════════════════════════════════════════════════

    public const uint WM_INPUTLANGCHANGE = 0x0051;

    // ═══════════════════════════════════════════════════════════════
    // P/Invoke — Alimentation / session (réinstallation du hook)
    // ═══════════════════════════════════════════════════════════════

    public const uint WM_POWERBROADCAST = 0x0218;
    public const int PBT_APMRESUMESUSPEND = 0x0007;
    public const int PBT_APMRESUMEAUTOMATIC = 0x0012;

    public const uint WM_WTSSESSION_CHANGE = 0x02B1;
    public const int WTS_CONSOLE_CONNECT = 0x1;
    public const int WTS_REMOTE_CONNECT = 0x3;
    public const int WTS_CONSOLE_DISCONNECT = 0x2;
    public const int WTS_REMOTE_DISCONNECT = 0x4;
    public const int WTS_SESSION_LOCK = 0x7;
    public const int WTS_SESSION_UNLOCK = 0x8;
    public const uint NOTIFY_FOR_THIS_SESSION = 0;

    public const uint WM_QUERYENDSESSION = 0x0011;
    public const uint WM_ENDSESSION = 0x0016;

    [DllImport("user32.dll")]
    public static extern bool ScreenToClient(IntPtr hWnd, ref POINT lpPoint);

    [DllImport("wtsapi32.dll", SetLastError = true)]
    public static extern bool WTSRegisterSessionNotification(IntPtr hWnd, uint dwFlags);

    [DllImport("wtsapi32.dll")]
    public static extern bool WTSUnRegisterSessionNotification(IntPtr hWnd);
}
