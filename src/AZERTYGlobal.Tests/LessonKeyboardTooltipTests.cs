using AZERTYGlobal;
using Xunit;

namespace AZERTYGlobal.Tests;

/// <summary>
/// Audit du 25/09, L-06 : les infobulles des 62 touches du clavier des Leçons ne sont plus
/// construites à chaque repeint, mais au survol, pour la seule touche visée. Ce témoin vérifie
/// que le texte et l'ancre obtenus au survol sont ceux que le repeint déclarait : une zone par
/// touche au texte non vide, dans l'ordre des touches, la première qui contient le point.
///
/// Ce qui n'est pas éprouvé ici, et reste à la recette : la tenue des zones par la fenêtre
/// (repeint, OnMouseMove) et l'affichage de l'infobulle.
/// </summary>
public class LessonKeyboardTooltipTests : IDisposable
{
    public LessonKeyboardTooltipTests() => L.Language = "fr";
    public void Dispose() => L.Language = "fr";

    private static readonly Win32.RECT Cadre = new() { left = 24, top = 310, right = 904, bottom = 610 };

    /// <summary>Les zones que le repeint déclarait avant L-06 (forme en L pour l'Entrée ISO depuis v1.3.1).</summary>
    private static List<(VirtualKeyboard.VisualKey Key, Win32.RECT Rect, string Tooltip)> ZonesDuRepeint(Layout layout, KeyboardRenderState state)
    {
        var zones = new List<(VirtualKeyboard.VisualKey, Win32.RECT, string)>();
        var visualKeys = KeyboardRenderer.VisualKeys;
        int idx = 0;
        foreach (var hit in KeyboardRenderer.BuildHitTestRects(Cadre))
        {
            var vk = visualKeys[idx++];
            string texte = KeyboardRenderer.BuildTooltipText(layout, KeyboardRenderProfile.Lesson, state, hit.Scancode, hit.Label);
            if (!string.IsNullOrWhiteSpace(texte))
                zones.Add((vk, hit.Rect, texte));
        }
        return zones;
    }

    private static bool DansTouchePeinte(VirtualKeyboard.VisualKey key, Win32.RECT r, int x, int y)
    {
        if (x < r.left || x > r.right || y < r.top || y > r.bottom)
            return false;
        // L'Entrée ISO (0x1C) est peinte en L : l'encoche bas-gauche appartient à la touche « * ».
        if (key.Scancode == 0x1C && key.H > VirtualKeyboard.KEY_H)
        {
            int stepY = r.top + (int)((r.bottom - r.top) * (VirtualKeyboard.KEY_H / key.H));
            int bottomLeft = r.right - (int)((r.right - r.left) * (1.25f / key.W));
            return y < stepY || x >= bottomLeft;
        }
        return true;
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(null, false)]
    [InlineData("dk_tilde", true)]  // touche morte active : bien des touches n'ont aucun texte
    public void LInfobulleAuSurvolEstCelleQueLeRepeintDeclarait(string? toucheMorte, bool invisibles)
    {
        var layout = LayoutLoader.LoadFromResource();
        var state = new KeyboardRenderState { ActiveDeadKey = toucheMorte, ShowInvisibleMarkers = invisibles };
        var zones = ZonesDuRepeint(layout, state);
        int points = 0, sansTexte = 0;
        foreach (var hit in KeyboardRenderer.BuildHitTestRects(Cadre))
        {
            var r = hit.Rect;
            int cx = (r.left + r.right) / 2, cy = (r.top + r.bottom) / 2;
            // Centre, quatre coins (bornes incluses), et un pixel de part et d'autre.
            foreach (var (x, y) in new[] { (cx, cy), (r.left, r.top), (r.right, r.top), (r.left, r.bottom),
                                           (r.right, r.bottom), (r.left - 1, cy), (r.right + 1, cy), (cx, r.bottom + 1) })
            {
                int i = zones.FindIndex(z => DansTouchePeinte(z.Key, z.Rect, x, y));
                bool trouve = LessonsWindow.TryGetKeyboardTooltip(layout, Cadre, KeyboardRenderProfile.Lesson, state,
                    x, y, out var texte, out var ancre);
                Assert.Equal(i >= 0, trouve);
                if (i >= 0)
                {
                    Assert.Equal(zones[i].Tooltip, texte);
                    Assert.Equal(zones[i].Rect, ancre);
                }
                else sansTexte++;
                points++;
            }
        }
        Assert.True(points >= 62 * 8);
        Assert.True(sansTexte > 0);
    }
}
