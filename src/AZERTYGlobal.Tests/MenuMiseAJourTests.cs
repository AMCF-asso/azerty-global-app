using System.Reflection;
using AZERTYGlobal;
using Xunit;

namespace AZERTYGlobal.Tests;

/// <summary>
/// 1.3.2 — entrée de menu « Rechercher les mises à jour » (décision d'Antoine du 2026-12-19).
///
/// Mesuré le 2026-12-19 dans Partner Center : 70 % des appareils actifs restent en 1.1.0, qui
/// n'a ni le déclencheur d'avis de la 1.3.0 ni aucun code de mise à jour. Une vérification
/// automatique auprès du Store a été écartée : elle contredit la promesse « aucun envoi réseau
/// automatique » de la fiche Store, du guide entreprise et de la note RGPD. L'entrée ouvre la
/// page des mises à jour du Store au clic de l'utilisateur, rien de plus.
///
/// Chaque « non » est doublé de son « oui » (assertion réciproque) : sans lui, une entrée
/// devenue inerte passerait au vert.
/// </summary>
public sealed class MenuMiseAJourTests
{
    [Fact]
    public void SurStore_LEntreeEstPresente()
    {
        Assert.Equal(new[] { TrayApplication.IDM_UPDATE_STORE },
            TrayApplication.UpdateMenuEntries(DistributionChannel.Store, outboundLinksPolicy: true));
    }

    [Theory]
    [InlineData("Amcf")]
    [InlineData("Unpackaged")]
    public void HorsStore_LEntreeEstAbsente(string nomCanal)
    {
        // Le paquet AMCF se met à jour par son .appinstaller, le hors-paquet n'a pas de Store.
        Assert.Empty(TrayApplication.UpdateMenuEntries(Enum.Parse<DistributionChannel>(nomCanal), outboundLinksPolicy: true));
    }

    [Fact]
    public void LiensSortantsCoupesParStrategie_LEntreeTombeEtRevientQuandIlsReviennent()
    {
        Assert.Empty(TrayApplication.UpdateMenuEntries(DistributionChannel.Store, outboundLinksPolicy: false));
        Assert.Single(TrayApplication.UpdateMenuEntries(DistributionChannel.Store, outboundLinksPolicy: true));
    }

    [Fact]
    public void Libelle_EstTraduitEtDifferentDeLaNotation()
    {
        string avant = L.Language;
        try
        {
            L.Language = "fr";
            Assert.Equal("Rechercher les mises à jour", L.Tray_MenuUpdateStore);
            L.Language = "en";
            Assert.Equal("Check for updates", L.Tray_MenuUpdateStore);
            Assert.NotEqual(L.Tray_MenuRateStore, L.Tray_MenuUpdateStore);
        }
        finally { L.Language = avant; }
    }

    [Fact]
    public void Identifiant_EstUniqueParmiLesCommandesDuMenu()
    {
        var ids = typeof(TrayApplication)
            .GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
            .Where(f => f.IsLiteral && f.Name.StartsWith("IDM_", StringComparison.Ordinal))
            .Select(f => (f.Name, Valeur: (int)f.GetRawConstantValue()!))
            .ToList();

        Assert.Contains(ids, i => i.Name == "IDM_UPDATE_STORE");   // témoin : la constante est bien vue
        Assert.Equal(ids.Count, ids.Select(i => i.Valeur).Distinct().Count());
    }

    [Fact]
    public void UrlDuStore_PasseParLeProtocoleDuStoreEtPasParUnLienWeb()
    {
        Assert.Equal("ms-windows-store://downloadsandupdates", ProductIdentity.StoreUpdatesUrl);
        Assert.DoesNotContain("http", ProductIdentity.StoreUpdatesUrl, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void LeClicDuMenu_OuvreLaPageDesMisesAJourParLaPorteDesLiens()
    {
        using var iso = new BancCapture.Isolation();
        var (_, faux, wndProc) = OutilsTray130.Tray();

        wndProc(OutilsTray130.Fenetre, Win32.WM_COMMAND, (IntPtr)TrayApplication.IDM_UPDATE_STORE, IntPtr.Zero);

        Assert.Equal(new[] { ProductIdentity.StoreUpdatesUrl }, faux.Liens.ToArray());
    }
}
