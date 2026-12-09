// Palette « papier » de la refonte 1.3.0 (direction Tablature, maquettes du 07/10).
namespace AZERTYGlobal;

/// <summary>
/// Les couleurs des quatre écrans refondus en 1.3.0 — Leçons, recherche de caractères,
/// clavier virtuel, Paramètres (COLORREF, 0x00BBGGRR). Ce sont les jetons de la charte du
/// site, repris des maquettes validées par Antoine le 07/10 : un jeton par rôle.
/// </summary>
static class PaperTheme
{
    /// <summary>Fond des fenêtres (--papier).</summary>
    internal const uint Paper = 0x00F1F8FA; // #FAF8F1
    /// <summary>Fond des surfaces posées sur le papier : tablature, liste, touches (--surface).</summary>
    internal const uint Surface = 0x00FFFFFF; // #FFFFFF
    /// <summary>Texte principal, traits « tenir » déjà joués (--encre).</summary>
    internal const uint Ink = 0x0013181B; // #1B1813
    /// <summary>Texte secondaire : étiquettes, légendes, mentions (--texte-2).</summary>
    internal const uint TextSecondary = 0x004A555B; // #5B554A
    /// <summary>Filets, contours des surfaces et des touches (--bordure).</summary>
    internal const uint Border = 0x00C3D2D9; // #D9D2C3
    /// <summary>Action, colonne en cours, geste à faire, liens, focus (--action).</summary>
    internal const uint Action = 0x00F23E1A; // #1A3EF2
    /// <summary>Étape 1 d'un geste à deux temps (touche morte) : contour ambre et pastille. Les
    /// deux étapes avaient le même bleu, « pas archi lisible » (Antoine, 15/10) ; il a choisi le
    /// jaune sur planche (vague 4) : l'étape 1 est la plus voyante, le caractère reste noir.</summary>
    internal const uint Step1 = 0x000762A1; // #A16207
    /// <summary>Fond de la touche de l'étape 1 ; la surface blanche s'il n'y en a pas.</summary>
    internal const uint Step1Fill = 0x003BD4FF; // #FFD43B
    /// <summary>Étape 2 d'un geste à deux temps : l'action.</summary>
    internal const uint Step2 = Action;
    /// <summary>Ce qui reste à venir : caractères et gestes pas encore joués (--pale).</summary>
    internal const uint Pale = 0x0074848C; // #8C8474
    /// <summary>Le même « à venir », en texte de corps : <see cref="Pale"/> ne donnait que
    /// 3,49:1 sur le papier (A15, audit 1.3.0). Au moins 4,7:1 sur Paper, Surface,
    /// FunctionKey et ActionTint ; <see cref="Pale"/> reste pour les traits et contours.</summary>
    internal const uint PaleText = 0x005A686F; // #6F685A
    /// <summary>Touches de fonction (Tab, Maj, Entrée…).</summary>
    internal const uint FunctionKey = 0x00E2EDF1; // #F1EDE2
    /// <summary>Texte posé sur l'action.</summary>
    internal const uint OnAction = 0x00FFFFFF; // #FFFFFF
    /// <summary>Teinte de la colonne en cours et de la ligne choisie : l'action à 7 % sur la
    /// surface blanche (rgba(26,62,242,.07)).</summary>
    internal const uint ActionTint = 0x00FEF1EF; // #EFF1FE
    /// <summary>Fond d'un texte sélectionné dans un champ (mode Libre, « Votre texte ») :
    /// l'action à 22 % sur blanc, assez franche pour se voir, l'encre restant lisible dessus.</summary>
    internal const uint SelectionFill = 0x00FCD5CD; // #CDD5FC
    /// <summary>La même teinte posée sur le papier.</summary>
    internal const uint ActionTintOnPaper = 0x00F1EBEA; // #EAEBF1
    /// <summary>Contour d'une touche effacée du clavier virtuel, posée à même le papier : elle
    /// ne tape rien sur la couche tenue.</summary>
    internal const uint KeyFadedBorder = 0x00D3E0E6; // #E6E0D3
    /// <summary>Fond d'une touche non ciblée quand au moins une touche est guidée (décision
    /// d'Antoine du 2026-12-09) : assombrit le reste du clavier pour faire ressortir la cible.</summary>
    internal const uint DimmedKey = 0x00D8E2E7; // #E7E2D8
    /// <summary>Fond d'une touche de fonction non ciblée pendant un guidage.</summary>
    internal const uint DimmedFunctionKey = 0x00CCD7DD; // #DDD7CC
    /// <summary>Contour d'une touche assombrie pendant un guidage.</summary>
    internal const uint DimmedBorder = 0x00B8C5CC; // #CCC5B8
    /// <summary>Faute de frappe, refus.</summary>
    internal const uint Error = 0x001A26A3; // #A3261A
    /// <summary>Réussite.</summary>
    internal const uint Success = 0x000F7B0F; // #0F7B0F
}
