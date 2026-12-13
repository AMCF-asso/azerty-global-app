// AZERTY Global
// © 2017-2026 Antoine Olivier — Licence EUPL 1.2
// https://azerty.global

namespace AZERTYGlobal;

static class Program
{
    /// <summary>Version affichée partout (tooltip, À propos, etc.).</summary>
    internal const string Version = "1.3.1";

    private static string BuildSecondInstanceLogDetails(bool packaged, string[] args) =>
        $"packaged={packaged}, argCount={args.Length}";

    /// <summary>
    /// Les deux noms d'objet qui gardent l'instance unique (AG130-11 b).
    ///
    /// <c>Local\</c> ne porte que la session Windows courante : il attrape la relance
    /// d'activation d'un paquet MSIX, qui doit mourir en silence. <c>Global\</c>
    /// traverse les sessions : il attrape la console et le Bureau a distance du meme
    /// compte, qui ecriraient sinon dans les memes config.json, usage-stats.json et
    /// error.log, dernier ecrivain gagnant.
    ///
    /// Le SID reste dans les deux noms : sans lui, un autre compte de la machine
    /// squatterait le nom et empecherait le demarrage (audit secu 2026-05 SEV-A2-03).
    /// C'est aussi pourquoi la portee reste un compte, et non la machine entiere : deux
    /// comptes distincts ont des fichiers de reglages distincts.
    /// </summary>
    internal static (string Local, string Global) BuildSingleInstanceMutexNames(string? sid)
    {
        var qualifier = string.IsNullOrEmpty(sid) ? "anon" : sid;
        return ($"Local\\{ProductIdentity.SingleInstanceMutexName}.{qualifier}",
                $"Global\\{ProductIdentity.SingleInstanceMutexName}.{qualifier}");
    }

    internal enum SingleInstanceOutcome
    {
        /// <summary>Premier lancement : les deux noms sont pris (ou le nom global est indisponible).</summary>
        Winner,
        /// <summary>Une instance de la MEME session tourne deja (y compris une instance elevee).</summary>
        SecondInstance,
        /// <summary>Une instance d'une AUTRE session du meme compte tourne deja.</summary>
        OtherSession,
    }

    /// <summary>Cree ou ouvre le mutex nomme : rend le mutex et vrai s'il vient d'etre cree.</summary>
    private static (Mutex Mutex, bool IsNew) CreateNamedMutex(string name)
    {
        var mutex = new Mutex(true, name, out bool isNew);
        return (mutex, isNew);
    }

    /// <summary>
    /// Prend les deux mutex d'instance unique et dit qui l'on est (ME-09, C4.1). Separee de
    /// <c>Main</c> pour etre eprouvee sans creer de vrai mutex : la fabrique est remplacable.
    ///
    /// Le mutex <c>Local\</c> existe deja quand une instance ELEVEE tourne : son DACL est celui
    /// du jeton eleve, et le lancement non eleve du meme compte ne peut pas l'ouvrir
    /// (<see cref="UnauthorizedAccessException"/>). Ce refus est la preuve qu'une instance du
    /// meme compte et de la meme session tourne : seconde instance, jamais un plantage.
    /// L'appelant garde les deux mutex rendus (le possede jusqu'a la fin du processus) et
    /// libere celui de <c>Global\</c> quand il refuse de demarrer.
    /// </summary>
    internal static SingleInstanceOutcome AcquireSingleInstance(
        string localName, string globalName,
        Func<string, (Mutex Mutex, bool IsNew)> createMutex,
        Action<string, string> log,
        out Mutex? localMutex, out Mutex? crossSessionMutex)
    {
        localMutex = null;
        crossSessionMutex = null;
        bool isNew;
        try
        {
            (localMutex, isNew) = createMutex(localName);
        }
        catch (UnauthorizedAccessException ex)
        {
            // ME-09 (C4.1) : le mutex existe deja, cree par une instance ELEVEE (DACL du jeton
            // eleve), et ce jeton non eleve n'a pas le droit de l'ouvrir. C'est la preuve qu'une
            // instance du meme compte et de la meme session tourne deja : seconde instance.
            log("SingleInstanceMutexDenied", ex.GetType().Name);
            return SingleInstanceOutcome.SecondInstance;
        }
        catch (WaitHandleCannotBeOpenedException ex)
        {
            // CE-13 (K65) : le nom est pris par un objet d'un autre type (evenement, semaphore).
            // Aucune instance d'AZERTY Global ne cree autre chose qu'un mutex sous ce nom : ce
            // n'est donc pas la preuve d'une instance vivante. L'exception sortait de Main avant
            // le gestionnaire d'erreur fatale : pas de demarrage, sans message. On demarre sans
            // ce mutex, comme sans le mutex global ; celui-ci, s'il est pris, protege encore
            // d'une seconde instance (elle se dit alors « autre session »).
            log("SingleInstanceMutexNameTaken", ex.GetType().Name);
            localMutex = null;
            isNew = true;
        }

        // AG130-11 (b) : le mutex ci-dessus ne porte que la session courante. Une
        // console et une session RDP du meme compte lancaient donc deux instances sur
        // les memes config.json, usage-stats.json et error.log, dernier ecrivain
        // gagnant. Le second mutex, lui, traverse les sessions.
        //
        // Consequence assumee (decision d'Antoine, 2026-09-20) : la seconde session
        // refuse de demarrer et dit pourquoi, au lieu de corrompre en silence.
        //
        // Creer un objet du namespace Global\ demande SeCreateGlobalPrivilege, que
        // tous les comptes n'ont pas. Quand il manque, on retombe sur le comportement
        // d'avant plutot que d'empecher le demarrage : la protection est au mieux
        // possible, jamais un prerequis.
        bool isNewCrossSession = true;
        try
        {
            (crossSessionMutex, isNewCrossSession) = createMutex(globalName);
        }
        // CE-13 (K66) : WaitHandleCannotBeOpenedException, nom pris par un objet d'un autre type,
        // faisait planter le lancement ; meme repli que les autres refus.
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or NotSupportedException
                                       or WaitHandleCannotBeOpenedException)
        {
            log("CrossSessionMutexUnavailable", ex.GetType().Name);
        }

        // L'ordre compte : une seconde instance de la MEME session est une relance
        // d'activation Windows et meurt en silence sous MSIX ; une instance d'une AUTRE
        // session est un vrai conflit de fichiers et se dit, packagee ou non.
        if (isNew && !isNewCrossSession) return SingleInstanceOutcome.OtherSession;
        return isNew ? SingleInstanceOutcome.Winner : SingleInstanceOutcome.SecondInstance;
    }

    [STAThread]
    static void Main()
    {
        // Déclarer l'app DPI-aware AVANT toute création de fenêtre. app.manifest le déclare déjà :
        // l'appel échoue alors sans lever (retour BOOL). Plus de repli Windows 8.1 (X-04, A-20).
        Win32.SetProcessDpiAwarenessContext((IntPtr)(-4)); // DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2

        // Langue de l'UI : lue en tout premier, avant tout message affichable (mutex, erreurs fatales).
        // ME-09 (C4.5) : lecture seule. Charger ConfigManager ici mettait config.json de cote avant
        // de savoir si ce lancement gagne ; deux lancements simultanes sur un fichier corrompu se
        // disputaient le renommage. Le gagnant charge et met de cote plus bas (premier acces de
        // TrayApplication), la seconde instance ne touche pas aux fichiers.
        L.Language = ConfigManager.AppLanguageWithoutLoading();

        // Empêcher les instances multiples — Audit sécu 2026-05 SEV-A2-03 :
        // préfixe Local\ explicite + qualif SID pour éviter qu'un autre process
        // user-land squatte le nom et bloque le démarrage (DoS trivial sans
        // préfixe). Local\ scope = current session uniquement, donc safe.
        var sid = System.Security.Principal.WindowsIdentity.GetCurrent().User?.Value;
        var (localMutexName, globalMutexName) = BuildSingleInstanceMutexNames(sid);
        var outcome = AcquireSingleInstance(localMutexName, globalMutexName, CreateNamedMutex,
            ConfigManager.LogCompatEvent, out var localMutex, out var crossSession);
        using var mutex = localMutex;

        if (outcome == SingleInstanceOutcome.OtherSession)
        {
            ConfigManager.LogCompatEvent("SecondSessionRefused", $"packaged={ConfigManager.IsPackaged}");
            ConfigManager.FlushLog();
            Win32.MessageBoxW(IntPtr.Zero,
                L.Startup_AlreadyRunningOtherSession,
                ProductIdentity.DisplayName, 0x40); // MB_ICONINFORMATION
            crossSession?.Dispose();
            return;
        }

        using var crossSessionMutex = crossSession;
        if (outcome == SingleInstanceOutcome.SecondInstance)
        {
            // Diagnostic (sert aussi à préparer l'activateur COM prévu en v1.2.0, cf. TO-DO
            // « Option 2 ») : trace uniquement la forme de l'activation. Les arguments
            // bruts peuvent contenir une URI, un chemin utilisateur ou un token.
            var args = Environment.GetCommandLineArgs();
            ConfigManager.LogCompatEvent("SecondInstance",
                BuildSecondInstanceLogDetails(ConfigManager.IsPackaged, args));

            // En contexte packagé (MSIX), une seconde instance provient quasi toujours d'une
            // activation par Windows : le clic sur le toast d'avis (notre balloon
            // Shell_NotifyIcon rendue en toast), la jump list, un protocole… Faute
            // d'activateur COM (v1.2.0), Windows RELANCE l'exe au lieu de livrer l'événement
            // à l'instance vivante — qui, elle, a déjà reçu NIN_BALLOONUSERCLICK et ouvre la
            // page d'avis. Cette seconde instance doit donc mourir en silence : afficher
            // « déjà en cours » ici est le bug signalé au smoke test (clic sur la
            // sollicitation d'avis J+7). Hors package (dev/test), aucune relance d'activation
            // n'existe → on garde le message pour un vrai double-lancement manuel.
            // Audit 24/09 + audit v1.3.0 A5 : l'activation par Windows meurt toujours en silence,
            // y compris hors paquet. Sur une relance manuelle, on signale d'abord l'instance vivante
            // (RelaunchSignal) ; hors paquet seulement, si la fenêtre n'est pas encore joignable,
            // on affiche la boîte d'information « déjà en cours ».
            if (!RelaunchSignal.IsSystemActivation(args))
            {
                bool signaled = RelaunchSignal.TrySignalLiveInstance();
                ConfigManager.LogCompatEvent("RelaunchSignal", signaled ? "posted" : "not-posted");
                if (!signaled && !ConfigManager.IsPackaged)
                {
                    Win32.MessageBoxW(IntPtr.Zero,
                        L.Startup_AlreadyRunning,
                        ProductIdentity.DisplayName, 0x40); // MB_ICONINFORMATION
                }
            }
            ConfigManager.FlushLog();
            return;
        }

        // Rotation log centralisée : si error.log > 5 Mo, renommer en error.log.old
        ConfigManager.RotateLogIfNeeded();

        // A08-02 (audit final 1.3.0) : relance par Windows après une mise à jour du Store,
        // seulement pour l'instance qui tient le mutex.
        RestartRegistration.Register();

        // Gestion des erreurs fatales (le handler ne peut pas empêcher la terminaison)
        TrayApplication? activeApp = null;
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            // Audit v1.3.0 A8 + v1.3.1 P2 (ARM64) : lecture volatile avant EmergencyUnhook.
            Volatile.Read(ref activeApp)?.EmergencyUnhook();
            try
            {
                // Audit sécu 2026-05 SEV-A1-01 : sanitize au lieu de ex.ToString() complet.
                // Audit des accès concurrents (T5) : sous le verrou du journal, après les lignes
                // encore en file, qui mourraient sinon avec le processus.
                ConfigManager.LogFatal(ConfigManager.SanitizeException(e.ExceptionObject as Exception));
            }
            catch { }
            Win32.MessageBoxW(IntPtr.Zero,
                L.Startup_FatalErrorBody,
                L.Startup_FatalErrorTitle, 0x10); // MB_ICONERROR
        };

        // Polices du site (refonte 1.3.0), privées au processus.
        AppFonts.EnsureLoaded();

        using (var app = new TrayApplication())
        {
            Volatile.Write(ref activeApp, app);
            app.Run();
        }
        Volatile.Write(ref activeApp, null);
        // Après la fermeture des fenêtres, qui libèrent leurs images GDI+ dans leur Dispose.
        GdiPlus.Shutdown();
    }
}
