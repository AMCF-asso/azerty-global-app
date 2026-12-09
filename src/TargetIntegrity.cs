using TypingEngine.Windows;

namespace AZERTYGlobal;

/// <summary>
/// Audit de l'environnement Windows, EW-7 : Windows refuse les frappes simulées
/// (<c>SendInput</c>) d'un processus vers une fenêtre de niveau d'intégrité supérieur
/// (UIPI), sans le dire de façon fiable. Délègue à <see cref="ProcessIntegrity"/>,
/// partagé avec <see cref="ForegroundMonitor"/> (audit v1.3.0 P0-1).
/// </summary>
internal static class TargetIntegrity
{
    internal const uint MediumRid = ProcessIntegrity.MediumRid;

    internal static bool IsAbove(bool processOpened, uint? targetLevel, uint ourLevel) =>
        ProcessIntegrity.IsAbove(processOpened, targetLevel, ourLevel);

    internal static bool IsWindowAboveUs(IntPtr window) =>
        ProcessIntegrity.IsWindowAboveUs(window);

    internal static bool TryReadLevel(IntPtr process, out uint level) =>
        ProcessIntegrity.TryReadLevel(process, out level);
}
