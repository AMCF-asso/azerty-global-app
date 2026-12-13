namespace AZERTYGlobal;

internal static partial class L
{
    // ── Clavier virtuel « couche active » (refonte 1.3.0, maquette A du 07/10) ──
    // Le bandeau dit ce que montre le clavier ; les mots en gras (modificateurs, signe de la
    // touche morte) sont posés par VirtualKeyboard entre ces morceaux.

    /// <summary>Barre de titre : « AZERTY Global, Clavier virtuel ».</summary>
    public static string VirtualKeyboardPaper_Title => T("Clavier virtuel", "Virtual keyboard");

    /// <summary>Description accessible : le clavier est un affichage, pas un clavier à cliquer (audit 09/11, W22).</summary>
    public static string VirtualKeyboardPaper_Description =>
        T("Affichage seul : le clavier montre ce que chaque touche tape, il ne se clique pas.",
          "Display only: the keyboard shows what each key types, it cannot be clicked.");

    /// <summary>Rien n'est tenu : « Chaque touche montre ce qu'elle tape. Tenez **Maj** ou **AltGr**… »</summary>
    public static string VirtualKeyboardPaper_IdleLead =>
        T("Chaque touche montre ce qu’elle tape. Tenez ", "Each key shows what it types. Hold ");
    public static string VirtualKeyboardPaper_Or => T(" ou ", " or ");
    public static string VirtualKeyboardPaper_IdleTail =>
        T(" pour voir les autres signes.", " to see the other characters.");

    /// <summary>Après « **AltGr** » : un modificateur tenu, puis le nom répété en fin de phrase.</summary>
    public static string VirtualKeyboardPaper_HeldOne =>
        T(" tenu : chaque touche montre ce qu’elle tape. Les touches effacées ne tapent rien avec ",
          " held: each key shows what it types. Faded keys type nothing with ");
    /// <summary>Après « **Maj** et **AltGr** » : deux modificateurs tenus.</summary>
    public static string VirtualKeyboardPaper_HeldMany =>
        T(" tenus : chaque touche montre ce qu’elle tape. Les touches effacées ne tapent rien avec ",
          " held: each key shows what it types. Faded keys type nothing with ");

    /// <summary>Après « **Verr. Maj.** », seul : le verrou est enclenché.</summary>
    public static string VirtualKeyboardPaper_CapsOn =>
        T(" activé : chaque touche montre ce qu’elle tape.", " is on: each key shows what it types.");

    /// <summary>Après « **Ctrl** » ou « **Alt** » : les touches servent de raccourcis.</summary>
    public static string VirtualKeyboardPaper_ShortcutHeld =>
        T(" tenu : les touches servent de raccourcis, elles ne tapent aucun signe.",
          " held: keys act as shortcuts and type no character.");

    /// <summary>Touche morte en attente : « La touche morte **´** (accent aigu) attend la touche suivante… »</summary>
    public static string VirtualKeyboardPaper_DeadKeyLead => T("La touche morte ", "The dead key ");
    public static string VirtualKeyboardPaper_DeadKeyWaits(string name) =>
        T($" ({name}) attend la touche suivante : chaque touche montre ce qu’elle donnera.",
          $" ({name}) waits for the next key: each key shows what it will give.");
    /// <summary>Ce qu'écrit Espace après la touche morte : « Espace écrit ´ seul. »</summary>
    public static string VirtualKeyboardPaper_DeadKeySpace(string sign) =>
        T($" Espace écrit {sign} seul.", $" Space types {sign} on its own.");

    /// <summary>Couche verrouillée (double appui) : distinct d'une touche morte qui attend une seule touche.</summary>
    public static string VirtualKeyboardPaper_LayerLockedLead => T("La couche ", "The ");
    public static string VirtualKeyboardPaper_LayerLockedBody(string name) =>
        T($" ({name}) est verrouillée\u00A0: chaque touche montre ce qu’elle tape. Échap pour quitter.",
          $" ({name}) layer is locked: each key shows what it types. Press Esc to exit.");

    /// <summary>Consultation du clavier virtuel alors que le remappage est en pause, désactivé ou suspendu.</summary>
    public static string VirtualKeyboardPaper_Paused => T("En pause", "Paused");
    public static string VirtualKeyboardPaper_Disabled => T("Désactivé", "Off");
    public static string VirtualKeyboardPaper_ConsultOnlyTail =>
        T(" — consultation seule, la frappe n’est pas remappée.",
          " — display only, typing is not remapped.");

    /// <summary>Entrée d'opacité ajoutée au menu système de la barre de titre du clavier virtuel.</summary>
    public static string VirtualKeyboardPaper_MenuOpacity(int percent) =>
        T($"Opacité\u00A0: {percent}\u00A0%", $"Opacity: {percent}%");
}
