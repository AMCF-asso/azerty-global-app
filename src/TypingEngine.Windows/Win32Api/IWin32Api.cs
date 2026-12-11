// Abstraction des P/Invoke critiques utilisés par KeyMapper et ForegroundMonitor.
// Permet d'injecter une implémentation mock dans les tests unitaires.
//
// KeyboardHook conserve ses appels statiques SetWindowsHookEx : le callback natif
// reste couvert par les smoke tests, tandis que sa logique de mapping est testée
// via KeyMapper et cette interface.

namespace TypingEngine.Windows;

public interface IWin32Api
{
    // Layout / clavier
    short VkKeyScanExW(char ch, IntPtr hkl);
    uint MapVirtualKeyExW(uint code, uint mapType, IntPtr hkl);
    short GetKeyState(int vk);
    short GetAsyncKeyState(int vk);
    IntPtr GetKeyboardLayout(uint threadId);
    /// <summary>Fil d'une fenêtre (0 si inconnu). Sert à relire sa disposition à chaque émission (EW-2).</summary>
    uint GetWindowThreadId(IntPtr window) => 0;
    int ToUnicode(uint vk, uint scan, byte[] state, System.Text.StringBuilder buffer, int capacity, uint flags);
    int ToUnicodeEx(uint vk, uint scan, byte[] state, System.Text.StringBuilder buffer, int capacity, uint flags, IntPtr hkl);

    /// <summary>Page de code ANSI système (1252 = Windows-1252). Alt+0XXX n'écrit le caractère
    /// attendu au-delà de l'ASCII que lorsque la page ANSI est 1252 (audit v1.3.0 P1-2).</summary>
    uint GetAcp() => 1252;

    /// <summary>
    /// Position du curseur, en pixels écran. Les fenêtres du produit la lisent par ici : le banc
    /// de capture rend une position hors fenêtre sans toucher à la vraie souris. Membre par
    /// défaut : une implémentation qui ne le renseigne pas rend faux.
    /// </summary>
    bool GetCursorPos(out int x, out int y)
    {
        x = y = 0;
        return false;
    }

    // Injection de frappes
    uint SendInput(Win32.INPUT[] inputs);

    /// <summary>
    /// Code d'erreur Win32 du dernier SendInput qui a rendu 0 (AG130-09).
    /// Membre par defaut : une implementation qui ne le renseigne pas rend 0,
    /// ce qui reste lisible dans le journal comme « cause inconnue ».
    /// </summary>
    int LastSendInputError => 0;

    // Foreground / process inspection
    IntPtr GetForegroundWindow();

    /// <summary>
    /// Récupère le nom court (ex: "Minecraft.Windows.exe"), le chemin complet, le HKL
    /// du thread de la fenêtre capturée et le PID, sans relire le premier plan.
    /// Retourne false si la fenêtre ou son processus ne peut pas être inspecté.
    /// </summary>
    bool TryGetWindowProcess(IntPtr window, out string? processName, out string? fullPath, out IntPtr hkl, out uint pid);

    /// <summary>Retourne l'instant de création du processus en ticks FILETIME UTC.</summary>
    bool TryGetProcessStartTime(uint pid, out long startTimeTicks);

    /// <summary>
    /// Détection du contrôle sécurisé dans la fenêtre capturée. Cette méthode
    /// est appelée par ForegroundMonitor, jamais depuis le callback clavier.
    /// </summary>
    bool IsWindowPasswordField(IntPtr window);

    /// <summary>
    /// Classe Win32 de la fenêtre (null si inconnue). Permet de distinguer l'Explorateur de
    /// fichiers (CabinetWClass/ExploreWClass) de la barre des tâches et du bureau (explorer.exe).
    /// </summary>
    string? GetWindowClassName(IntPtr window) => null;

    /// <summary>
    /// Vrai si la fenêtre appartient à un processus de niveau d'intégrité supérieur au nôtre
    /// (UIPI : Windows refuse silencieusement nos frappes SendInput). Membre par défaut :
    /// faux pour les implémentations de test qui ne le simulent pas.
    /// </summary>
    bool IsWindowElevated(IntPtr window) => false;

    /// <summary>
    /// Énumère les modules (DLL) chargés dans un process. Retourne false si OpenProcess
    /// échoue (process protégé par anti-cheat ou privilèges insuffisants).
    /// </summary>
    bool TryEnumProcessModules(uint pid, out string[] moduleFileNames);

    // WinEvent (foreground change)
    IntPtr SetWinEventHook(uint eventMin, uint eventMax, Win32.WinEventDelegate cb);
    bool UnhookWinEvent(IntPtr hook);
}
