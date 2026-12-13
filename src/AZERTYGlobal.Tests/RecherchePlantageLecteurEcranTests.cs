using System.Runtime.InteropServices;
using AZERTYGlobal;
using Xunit;

namespace AZERTYGlobal.Tests;

/// <summary>
/// Essai NVDA du 11/12 sur 22659fa : la Recherche faisait planter l'application,
/// « OverflowException », quatre lignes FATAL. Cause : le sous-classement du champ convertissait
/// le wParam de tout message en entier 32 bits dès que la saisie était en pause
/// (<c>BlockedWhilePaused(msg, wParam.ToInt32())</c>). Un client d'accessibilité envoie au champ
/// des messages dont le wParam est un pointeur, comme EM_GETSEL : sur 64 bits, la conversion
/// levait, hors de tout try, et l'exception tuait le processus. La boîte d'erreur fatale pompait
/// ensuite les messages suivants, d'où plusieurs lignes FATAL.
/// Vraie fenêtre, isolée et invisible par <see cref="BancCapture.Isolation"/>.
/// </summary>
public sealed class RecherchePlantageLecteurEcranTests
{
    private const uint EM_GETSEL = 0x00B0;
    private const uint MEM_COMMIT = 0x1000, MEM_RESERVE = 0x2000, MEM_TOP_DOWN = 0x100000, MEM_RELEASE = 0x8000;
    private const uint PAGE_READWRITE = 0x04;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr VirtualAlloc(IntPtr address, UIntPtr size, uint type, uint protect);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool VirtualFree(IntPtr address, UIntPtr size, uint type);

    private static CharacterSearch Create() =>
        new(new TextInsertionService(_ => default, _ => false, () => false));

    /// <summary>
    /// Une page au sommet de l'espace d'adresses : son adresse dépasse toujours un entier
    /// 32 bits, comme les pointeurs qu'un lecteur d'écran fait passer en wParam.
    /// </summary>
    private static IntPtr HighPage()
    {
        IntPtr page = VirtualAlloc(IntPtr.Zero, (UIntPtr)4096u, MEM_COMMIT | MEM_RESERVE | MEM_TOP_DOWN, PAGE_READWRITE);
        Assert.NotEqual(IntPtr.Zero, page);
        Assert.True(page.ToInt64() > int.MaxValue, $"page à 0x{page.ToInt64():X} : le test exige une adresse au-delà de 32 bits");
        return page;
    }

    [Fact]
    public void ChampEnPause_EmGetselAvecPointeurs64Bits_NeLevePas()
    {
        using var isolation = new BancCapture.Isolation();
        var search = Create();
        IntPtr page = HighPage();
        try
        {
            search.Show();
            search.SetInputPaused(true);
            IntPtr edit = BancCapture.Field<IntPtr>(search, "_hEdit");
            Marshal.WriteInt32(page, 0, -1);
            Marshal.WriteInt32(page, 4, -1);

            // Le sous-classement lui-même, appelé comme Windows l'appelle.
            var erreur = Record.Exception(() => BancCapture.Call(search, "EditSubclassProc",
                edit, EM_GETSEL, page, page + 4, (UIntPtr)1u, IntPtr.Zero));

            // Hors de l'appel de Windows, DefSubclassProc ne transmet rien : seule l'absence
            // d'exception compte ici. Le test par SendMessage vérifie la réponse du champ.
            Assert.Null(erreur);
        }
        finally
        {
            VirtualFree(page, UIntPtr.Zero, MEM_RELEASE);
            BancCapture.Teardown(search);
        }
    }

    [Fact]
    public void ChampEnPause_EmGetselParSendMessage_LeProcessusSurvit()
    {
        using var isolation = new BancCapture.Isolation();
        var search = Create();
        IntPtr page = HighPage();
        try
        {
            search.Show();
            search.SetInputPaused(true);
            IntPtr edit = BancCapture.Field<IntPtr>(search, "_hEdit");
            Win32.SetWindowTextW(edit, "alpha");
            Win32.SendMessageW(edit, 0x00B1 /* EM_SETSEL */, (IntPtr)1, (IntPtr)3);

            // Le chemin réel : Windows → sous-classement → champ. Avant le correctif, ce
            // SendMessage tuait le processus de test.
            Win32.SendMessageW(edit, EM_GETSEL, page, page + 4);

            Assert.Equal(1, Marshal.ReadInt32(page, 0));
            Assert.Equal(3, Marshal.ReadInt32(page, 4));
        }
        finally
        {
            VirtualFree(page, UIntPtr.Zero, MEM_RELEASE);
            BancCapture.Teardown(search);
        }
    }

    [Theory]
    [InlineData(0x0100u /* WM_KEYDOWN */, 0x1B /* Échap */, false)]
    [InlineData(0x0100u /* WM_KEYDOWN */, 0x09 /* Tab */, false)]
    [InlineData(0x0100u /* WM_KEYDOWN */, 0x41 /* A */, true)]
    [InlineData(0x0102u /* WM_CHAR */, 0x61, true)]
    [InlineData(0x0302u /* WM_PASTE */, 0, true)]
    [InlineData(EM_GETSEL, 0, false)]
    public void Pause_BloqueLaSaisie_JamaisLesMessagesDeLecture(uint msg, int keyOrChar, bool bloque)
        => Assert.Equal(bloque, CharacterSearch.BlockedWhilePaused(msg, (IntPtr)keyOrChar));

    [Fact]
    public void Pause_WParamAuDelaDe32Bits_NeLevePas()
    {
        // Un WM_CHAR ou un WM_KEYDOWN n'a jamais un tel wParam ; un message de lecture, si.
        IntPtr grand = unchecked((IntPtr)0x0000_7FF0_0000_1000L);
        bool? lecture = null, touche = null;
        Assert.Null(Record.Exception(() => lecture = CharacterSearch.BlockedWhilePaused(EM_GETSEL, grand)));
        Assert.Null(Record.Exception(() => touche = CharacterSearch.BlockedWhilePaused(0x0100u, grand)));
        Assert.False(lecture);
        Assert.True(touche); // une frappe reste refusée en pause, quel que soit le wParam
    }
}
