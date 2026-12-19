# Changelog — Application AZERTY Global

## Version 1.3.2 — en préparation

**Mises à jour (décision d’Antoine du 19 décembre)**

- Nouvelle entrée « Rechercher les mises à jour » dans le menu de la zone de notification, sous « À propos et aide » : elle ouvre la page « Téléchargements et mises à jour » du Microsoft Store, au clic seulement. Mesuré le 19 décembre dans Partner Center : 70 % des appareils actifs restent en 1.1.0, qui n’a ni le déclencheur d’avis de la 1.3.0 ni aucun code de mise à jour. L’entrée n’existe que sur le canal Store (le paquet AMCF se met à jour par son `.appinstaller`) et tombe avec la stratégie `OutboundLinksEnabled` à 0. Aucune vérification automatique : la promesse « aucun envoi réseau automatique » de la fiche Store, du guide entreprise et de la note RGPD reste vraie. Témoin : `MenuMiseAJourTests`.

## Version 1.3.1

**Clavier virtuel et Recherche de caractères (lot v1.3.1, 13 décembre)**

- Clavier virtuel — touches mortes enchaînées et infobulles : `PaperKeyboard.DeadKeyResult` et `VirtualKeyboard.GetDisplayChar` suivent désormais exactement `CompositionEngine` et `KeyMapper` (31 caractères enchaînés affichés, dont cyrillique puis aigu → « ћ », tout en gardant la garde sur les 87 paires à espace isolé et en alignant les couches verrouillées sur `KeyMapper`) ; infobulles activées sur les touches contextuelles (`Maj`, `Alt Gr`, `Entrée`, `Verr. Maj.`, etc.) sans fuite native `TOOLINFOW`, libellé « APOSTROPHE TYPOGRAPHIQUE » appliqué à `’`, rafraîchissement instantané de l’infobulle survolée au changement d’état (fenêtre visible uniquement) et zone de survol en L mutualisée pour l’Entrée ISO sans empiéter sur `*`.
- Clavier virtuel — couche verrouillée, consultation en pause et opacité : bandeau dédié pour une couche verrouillée (distinct d’une touche morte qui attend la touche suivante) ; consultation autorisée en pause, désactivation ou suspension (menu, double-clic, raccourci hors champ sécurisé) avec bandeau d’état « consultation seule » et libellés de menu mis à jour ; opacité réglable (`100 %` / `80 %` / `60 %`) dans le menu système de la barre de titre (`WS_EX_LAYERED`, persistée dans `config.json`) en conservant W22 (`RoleGraphic`, `WS_EX_NOACTIVATE`, curseur flèche). Témoin : `Finitions131ClavierVirtuelTests`.
- Recherche de caractères — surbrillance par défaut, stabilité 64 bits et ergonomie : la combinaison de touches du premier résultat s’affiche immédiatement sur le clavier virtuel dès qu’une recherche renvoie un ou plusieurs résultats (y compris sur un résultat unique, sans devoir presser une flèche) et se synchronise à l’ouverture du clavier virtuel ; correctif 64 bits `OverflowException` du sous-classement en pause (`BlockedWhilePaused`, `LowInt`, `EditSubclassGuarded`) et `WM_DPICHANGED` 64 bits ; gestion de `Ctrl+A` et `Ctrl+Retour arrière` (hors `Alt Gr`) dans le champ, curseur flèche sur la liste, accumulateur molette à 120 unités pour pavé tactile et refocalisation sur `Toggle()` quand la fenêtre est restée visible hors premier plan après une insertion. Témoins : `RecherchePlantageLecteurEcranTests`, `Finitions131RechercheTests`.
- Recherche de caractères — copie directe, récents en mémoire et recherche tolérante : copie directe au presse-papiers par `Ctrl+Entrée` ou clic droit sur une ligne avec retour visuel « Copié ! » (support des marques combinantes isolées) ; affichage des 5 derniers caractères utilisés de la session lorsque le champ est vide (en RAM uniquement, zéro écriture disque, caractères bloqués exclus) ; normalisation `FormC` sur texte collé préservant `U+037E` (`;`) et protégée contre les surrogates UTF-16 orphelins, reconnaissance des 7 espaces typographiques indexées (`U+00A0`, `U+202F`, `U+2002`, `U+2003`, `U+2007`, `U+2009`, `U+200A`), codes hexadécimaux courts (`U+E9`), synonymes `upper`/`lower` appliqués aux requêtes par langue, `Ctrl+Retour arrière` respectant les marques combinantes NFD, surbrillance coupée en pause et annonce accessible rafraîchie à la réouverture, et purge des 14 méthodes enchaînées fausses dans `src/character-index.json` (`KnownWrongIndexMethods` désormais vide). Témoins : `Finitions131RechercheTests`, `Audit20261125ChainedDeadKeysTests`.

**Correctifs de l’audit du 25 novembre (n° 5 en 1.3.1 : décision d’Antoine du 25 novembre ; n° 2 et 3 : demande du 26 novembre)**

- Après une suspension (jeu protégé par un anti-triche, prise en main à distance, application non reconnue), une touche relâchée pendant la suspension n’est plus avalée à son appui suivant, et Ctrl + Maj + W ouvre de nouveau la Recherche de caractère au lieu de partir à l’application. Témoin : `Audit20261125SuspensionHeldKeyTests`.
- « Désactiver » et les pauses, « Pause jusqu’à demain » comprise, sont gardés après une fermeture de session, un redémarrage ou une mise à jour : l’application redémarre désactivée, avec une bulle « Désactivé », ou reprend la pause jusqu’à la même heure. Une pause finie pendant que l’application était fermée ne reprend pas. Témoin : `Audit20261125PauseRelancementTests`.
- Accueil : « vos lettres restent à leur place » n’est plus dit que si la disposition de Windows a déjà les lettres de l’AZERTY ; sous un clavier QWERTY ou QWERTZ, l’accueil dit « vos lettres passent en AZERTY ». Témoin : `Audit20261125AccueilLettresTests`.

**Anti-spam notifications, onboarding et micro-finitions (décisions d’Antoine du 9 décembre)**

- Anti-spam notifications : une bulle de suspension (Parsec, accès distant, VM, jeu anti-triche, exclusion manuelle, fenêtre non reconnue) n’est plus ré-émise pour la même application avant 5 minutes, et la bulle « À nouveau actif » en sortie de suspension est supprimée (l’icône suffit). Témoin : `ShellHopBalloonTests`.
- Parcours d’accueil : les flèches `←` et `→` naviguent librement entre tous les exercices du parcours ; l’écran final remplace « Continuer les leçons » par « Continuer l’accueil » pour enchaîner sur l’étape 2 (les Leçons restent proposées à l’étape 3). Témoins : `Correctifs131NotificationsOnboardingTests`, `ParcoursAccueilTests`, `Audit0911Lot8Tests`.
- Clavier guidé (parcours et Leçons) : les touches non ciblées sont assombries dès qu’au moins une touche est guidée afin de faire ressortir les touches à frapper. Témoin : `Correctifs131NotificationsOnboardingTests`.
- Micro-finitions (idéation Claude + Codex) : cliquer sur une bulle « Suspendu dans X » (exclusion manuelle) ouvre Paramètres › Applications sur la ligne de X ; la réactivation des Couches verrouillables n’ouvre plus de boîte modale redondante ; `Ctrl+R` recommence l’exercice en cours (hors `Alt Gr + R`) ; la molette du dialogue de pause accumule les petits crans de pavé tactile (120 unités) ; le bilan d’un exercice avec fautes propose un bouton « Retravailler ces caractères » vers une séance ciblée ; les liens de « Mes statistiques » affichent le cadre de focus clavier ; la Recherche de caractère gère `PageHaut`, `PageBas`, `Ctrl+Début` et `Ctrl+Fin`. Témoins : `Correctifs131NotificationsOnboardingTests`, `Audit0911FenetresTests`, `CouchesEcritureDiffereeTests`.

**Correctifs de l’audit critique v1.3.0 (frictions PC et application, 9 décembre)**

- Fenêtres administrateur (UIPI) : le moteur détecte le niveau d’intégrité supérieur de la fenêtre au premier plan (`ProcessIntegrity`) et suspend proprement le remappage au lieu d’avaler les frappes dans le vide ; la Recherche de caractère reste disponible avec repli copie presse-papiers.
- Focus, raccourcis et champ mot de passe : suppression des appels `SetForegroundWindow` sur la fenêtre cachée du tray au démarrage et à la réinstallation du hook ; sur un champ de mot de passe, `Ctrl + Maj + W` et `Ctrl + Maj + Q` sont absorbés (avec bulle explicative pour la Recherche) au lieu de fuir vers le navigateur (`Ctrl + Maj + W` fermait la fenêtre entière) ; impulsion neutre `0xE8` avec reprise sur envoi partiel pour éviter qu’un raccourci global ne déclenche la bascule de langue Windows (`Ctrl + Maj` / `Alt + Maj`).
- Sonde mot de passe et réactivité PC : fin du gel 30 ms par touche quand les fils UIA bloqués atteignent le plafond ou en attente de relance ; mise en cache du résultat tardif `false` (2 s) supprimant toute boucle de re-sondage sur `WM_APP_SECURE_RECHECK` ; traversée DOM relevée à 256 niveaux ; cache de `EnumProcessModulesEx` (durée de vie 5 s sur résultat négatif) et de l’élévation par processus ; suppression des recalculs 1 Hz inutiles sur le Bureau / barre des tâches et des mises à jour `Shell_NotifyIconW` chaque seconde sur les pauses longues (`>= 60 s`, la minuterie d’échéance 1 Hz restant armée) ; sonde des sessions distantes espacée à 15 s (relancée dès la reprise) et coupée en pause/désactivation ; chien de garde du hook inactif quand le hook est arrêté.
- Multilingue, raccourcis `Ctrl + Alt`, AltGr et détection jeux : option opt-in dans Paramètres › Langue pour suspendre automatiquement sur une disposition Windows non française (QWERTY, IME…, mot haut `HKL` et bascule `Alt+Maj` / `Win+Espace` suivis en direct, sonde mot de passe et insertion recherche conservées hors champ sécurisé) ; `Ctrl droit + Alt gauche` accepté pour les raccourcis `Ctrl + Alt` ; `AltGr` sur case vide laisse passer si la disposition Windows ne produit rien ; `KEYEVENTF_EXTENDEDKEY`, scancodes des modificateurs droits en `Alt+0XXX` et libération `RCtrl + LAlt` corrigés en mode jeu ; garde page ANSI Windows-1252 avant `Alt+0XXX` ; `cs2.exe` en correspondance exacte (fin du faux positif `*cs2*`) et ajout de Moonlight, Steam Link, NoMachine, VNC, Virt-Viewer et mRemoteNG ; `Maj + AltGr` ne déclenche plus de fausse vérification de disposition quel que soit l’ordre de relâchement ; détection stricte de la disposition système (fin des faux positifs AFNOR / `fr-oss`).
- Notifications, pauses, indicateur de couche et stabilité : bulle de démarrage « Actif » supprimée (seuls l’état « Désactivé » et la pause restaurée restent annoncés, différés dans `TIMER_STARTUP_BALLOON`), état persisté restauré avant la première détection, respect de `SHQueryUserNotificationState` (`QUNS_NOT_PRESENT`, `QUNS_BUSY`, `QUNS_RUNNING_D3D_FULL_SCREEN`, `QUNS_PRESENTATION_MODE`, `QUNS_QUIET_TIME`) sur les rappels d’entraînement, sollicitations d’avis et annonces uniques de démarrage, cooldown anti-spam de 5 min consommé uniquement si la bulle part, fin de pause différée jusqu’à 15 s en pleine frappe et silencieuse si suspendu, pastille de couche réellement traversante aux clics (`WS_EX_LAYERED | WS_EX_TRANSPARENT` + `SetLayeredWindowAttributes`), bornée dans la zone de travail (y compris sur `WM_DPICHANGED`) et visible sur Chrome/Edge/VS Code/Terminal ; décrochage d’urgence du hook (visibilité mémoire ARM64) avant la boîte d’exception fatale ; repli `%LocalAppData%` unifié hors paquet pour les 4 fichiers si le dossier d’installation est en lecture seule ; distinction de l’Explorateur de fichiers (`CabinetWClass`) face au shell ; nettoyage complet des 15 minuteries sur `Cleanup()`.
- Interface (Accueil, Recherche, Paramètres, Leçons, Clavier virtuel, À propos) : réinitialisation du défilement et focus sur « Suivant » au retour du tutoriel vers l’étape 2, garde `→`/`↓` sur « Précédent », titre final dédié si aucun exercice n’a été complété, suivi `WM_INPUTLANGCHANGE` ; la Recherche reste ouverte pendant l’insertion et repeint « Copié ! », suit l’écran de la fenêtre cible, ignore la piste de défilement et rend le focus au champ ; Paramètres synchronise l’onglet actif (`TCM_SETCURSEL`) dès le clic sur la bulle de suspension (création différée incluse), ajoute un menu des applications ouvertes sur « Ajouter… » (apps Store UWP via `ApplicationFrameHost`, filtrage `DWMWA_CLOAKED`, échappement `&`), le défilement clavier `PageHaut`/`PageBas`/`Début`/`Fin`, la largeur de barre de défilement au DPI réel et la sauvegarde du focus clavier ; Leçons corrige l’impasse de fin de ligne après une faute en mode souple, le sélecteur de leçon en séance composée (clavier + molette 120u), le rafraîchissement immédiat de l’indicateur de pause, le curseur de « Votre texte » après perte de focus, la garde `LessonSummaryVisible` sur « Retravailler ces caractères » et le double-clic ; Clavier virtuel s’ouvre en bas d’écran par défaut, reste consultable après « Désactiver » et applique la garde champ mot de passe au double-clic tray ; À propos adapte le filet et les liens à la hauteur/largeur réelle et à la langue, et `WindowScroll` gère les liens `Static`. Témoins : `Audit131CorrectifsMoteurTests`, `Audit131CorrectifsAppTests`.

## Version 1.3.0 — non soumise (date fixée au gel du candidat)

Préparée dans ce dépôt pour le Microsoft Store. La soumission prévue le 16 octobre a été suspendue le 20 octobre, après l’audit de l’application ; la date de cette version sera fixée au gel du nouveau candidat. La 1.2.0 ne l’a pas été non plus : pour un utilisateur venant de la 1.1.0 servie par le Store, cette version apporte aussi tout ce que liste la 1.2.0 ci-dessous, Défi du jour compris : masqué le 24 septembre, il est réactivé le 7 octobre (voir « Défi du jour et Leçons »). Numérotée 1.3.0 et non 1.2.1 parce qu’une réorganisation de menu est une fonctionnalité, pas un correctif (décision d’Antoine du 2026-09-19).

**Correctifs de l’audit du 3 décembre (décision d’Antoine du 3 décembre)**

- Deux touches mortes à la suite, quand la seconde est l’alphabet cyrillique, le cyrillique étendu ou le latin étendu : la seconde reste armée. Ces trois touches ont l’espace pour signe isolé ; depuis le correctif du 25 novembre, la table de la première y répondait par son propre signe et la seconde était perdue (accent aigu puis cyrillique étendu donnait « ´ », sans rien d’armé). 87 paires sur 900 étaient touchées, dont 67 marchaient avant le 25 novembre. La même touche frappée deux fois garde son comportement. Témoin : `Audit20261203SpaceIsolatedDeadKeyTests` (les 87 paires, sans échantillon).
- Fiche Store : Ù retiré des huit phrases qui le promettaient « en un appui » avec le Verr. Maj. Dans la disposition, Ù demande AltGr en plus ; É, È, Ç et À s’obtiennent bien en un appui.

**Correctif de l’audit du 25 novembre (décision d’Antoine du 25 novembre)**

- Deux touches mortes à la suite : le caractère annoncé par la Recherche de caractère sort enfin (alphabet cyrillique puis accent aigu donne « ћ », au lieu de « ´ »). La table de la première touche morte s’applique au signe de la seconde, comme le fait le pilote Windows ; l’ordre était inversé. 42 méthodes de l’index redeviennent justes, dont celles de ћ, Ђ, Џ et ∨, qui n’en avaient aucune. Il en reste 14 fausses, aucune recommandée, pour · ˌ ъ ь … ∙ ӊ : elles viennent de l’index lui-même et sont listées dans le test. Témoin : `Audit20261125ChainedDeadKeysTests`.

**Correctifs de l’audit des chemins d’erreur (décisions d’Antoine des 16 et 17 novembre)**

- Moteur de frappe : quand une partie de l’application lève une erreur pendant une frappe (fenêtre des Leçons en cours de fermeture, par exemple), la touche n’est plus doublée ni laissée enfoncée pour Windows, et Verr. Maj. n’est plus transmise pendant le raccourci de bascule ; un changement de fenêtre au premier plan n’est plus remplacé par l’état de repli. Témoins : `CheminsErreurHookTests`, `CheminsErreurMoniteurTests`, `AbonnesDuMoteurTests`.
- Fichiers tenus un instant par un antivirus ou une sauvegarde : les réglages, les statistiques et la progression des Leçons sont relus quelques fois (350 ms au plus) au lieu de démarrer avec les valeurs par défaut ; la langue de l’interface suit le fichier. Si le fichier reste tenu plus longtemps, il n’est jamais écrasé et il est relu au prochain accès : un réglage changé entre-temps l’emporte, les statistiques de la session s’ajoutent à celles du fichier, et la progression déjà affichée n’est plus effacée. Témoins : `CheminsErreurDonneesTests`, `RelectureApresPanneTests`.
- Quand Windows refuse un message ou une minuterie : l’icône de la zone de notification et le lecteur d’écran des Leçons continuent de suivre l’état ; une pause que Windows ne peut pas programmer n’est pas commencée, et une bulle « Pause impossible » le dit, au lieu d’une pause sans fin ; la demande d’avis retente sa minuterie toutes les 5 minutes. Témoins : `CheminsErreurMessagesTests`.
- Fermeture : les statistiques de la session sont réessayées quelques fois (750 ms au plus) quand un antivirus ou une sauvegarde tient le fichier, comme les réglages, au lieu d’être perdues. Une réussite de leçon dont l’écriture est refusée reste affichée et part avec l’écriture suivante. Témoins : `CheminsErreurDonneesTests`.
- Démarrage : un autre programme qui occupe le nom réservé à l’instance unique n’empêche plus l’application de démarrer. Témoins : `CheminsErreurDemarrageTests`.
- Dessin, quand Windows refuse une opération graphique (fenêtre en cours de fermeture, ressources graphiques épuisées) : un caractère d’un autre alphabet n’est plus mémorisé à tort comme couvert par la police (carré vide jusqu’au redémarrage), une hauteur ou une largeur de texte n’est plus gardée à 0 pour la session, et un pinceau n’est plus perdu à chaque changement de fond. Témoins : `CheminsErreurPaperTextTests`, `CheminsErreurClassBackgroundTests`.
- Journal local : le plafond de 5 Mo d’`error.log` vaut aussi pendant une session, plus seulement au démarrage ; une erreur répétée ne remplit plus le disque. Témoin : `CheminsErreurJournalTests`.
- Disposition : une touche morte mal formée dans le fichier de disposition est signalée par son nom au lieu d’une erreur générique. Témoin : `CheminsErreurLayoutTests`.

**Correctifs de l’audit de régression (décisions d’Antoine du 10 novembre)**

- Mise à jour depuis une version antérieure : les exercices déjà réussis le restent, même ceux dont le texte a changé depuis (Prise en main, majuscules accentuées) ; leurs scores repartent de zéro.
- Le journal local n’écrit plus le nom de l’outil de prise en main à distance, seulement l’état actif ou inactif ; la note destinée aux établissements le dit.
- Leçons en pause : Tab, Entrée ou Espace sur un bouton et Échap fonctionnent de nouveau ; la frappe reste bloquée.
- Lecteur d’écran : le bilan de fin d’exercice est lu, et chaque faute de frappe est annoncée sans déplacer le focus (« Faute : é au lieu de e. Tapez le bon caractère. »).
- Écran des usages : Entrée ou Espace sans Tab lancent « Continuer » au lieu de cocher une case sans repère.
- « Séance du jour déjà comptée » ne s’affiche plus à tort, tient sur la ligne d’état et est lue par le lecteur d’écran.
- Changer de langue met à jour le titre de la fenêtre des Leçons et la séance en cours.
- Le parcours de l’accueil porte un seul nom, « Prise en main » (“Getting started”) ; la séance d’introduction du Défi s’appelle “Introduction” en anglais.
- Explications « Pourquoi ici » relues : « Verr. Maj. » partout, anglais américain, un seul mot par chose. L’espace fine insécable précède « ; ! ? » dans tous les textes français de l’interface ; les consignes des exercices ne sont pas concernées.
- Une couche grecque armée pour une seule lettre est abandonnée par un raccourci (Ctrl+C, par exemple), comme une touche morte ; la couche verrouillée ne change pas.
- Paramètres : le bouton « Réinitialiser les raccourcis » gagne 1 px de large pour ne plus rogner sa dernière lettre à 125 % d’affichage.
- Textes coupés : la mesure de troncature couvre aussi les lignes sans « … », les boutons, cases et liens natifs, à 125, 150 et 200 %, et les messages de refus.
- L’exécutable ne porte plus le chemin des sources de la machine qui le compile.
- Presse-papiers occupé : l’application réessaie quelques fois avant d’abandonner ; si la copie échoue, la recherche de caractère (quand rien ne peut être inséré) et « Copier mon résultat » du Défi le disent au lieu de rester muets.
- Série de jours, rappel et Défi du jour : les dates enregistrées se relisent de la même façon quel que soit le format régional de Windows (calendrier thaï bouddhiste, par exemple) ; la série ne retombe plus et le Défi ne se recompte plus le même jour.
- Horloge ou fuseau qui recule d’un jour : la série, le Défi du jour et les rappels ne recomptent plus un jour déjà compté et ne repartent plus de zéro.
- Leçons : une entrée mal formée dans le fichier de progression (modifié à la main) est ignorée au lieu d’empêcher la fenêtre de s’ouvrir.
- Lancement automatique : quand Windows le refuse (Gestionnaire des tâches, Paramètres Windows, stratégie d’entreprise), la case des Paramètres et de l’accueil reste décochée, l’activation le dit et renvoie vers Paramètres Windows → Applications → Démarrage, et la proposition unique « Lancer au démarrage ? » n’est plus faite ni consommée. Témoin : `MachinesEtatsLot4Tests`.
- Accueil : un double clic sur « Suivant » ne saute plus l’étape 3 et ne valide plus l’accueil à votre place ; la case « Ne plus afficher » s’ouvre cochée si vous l’aviez déjà cochée, et « C’est parti ! » ne défait plus ce choix.
- Petits états périmés corrigés : la fenêtre Statistiques se redimensionne quand vous cochez ou décochez l’entraînement pendant qu’elle est ouverte ; « Réinitialiser la progression » depuis le Défi n’enregistre plus le Défi comme point de reprise ; la recherche de caractère rouverte n’affiche plus un « Copié » resté de l’ouverture précédente ; l’indicateur de couche ne repeint plus tout le bureau si sa fenêtre n’a pas pu être créée. Témoins : `MachinesEtatsLot5Tests`, `MachinesEtatsLot6Tests`, `MachinesEtatsLot8Tests`, `MachinesEtatsLot1Tests`.
- Demande d’avis : elle ne part plus pendant que l’accueil, rouvert depuis le menu, est à l’écran ; si vous coupez les notifications puis les rallumez dans les Paramètres, la demande n’attend plus le prochain lancement. Témoin : `MachinesEtatsLot7Tests`.
- Instance unique et fermeture : relancer l’application en mode normal alors qu’une instance lancée en administrateur tourne ne plante plus au démarrage (la seconde instance sort, comme d’habitude) ; une écriture des réglages refusée au moment de quitter (antivirus, sauvegarde) est réessayée quelques fois (750 ms au plus) avant d’abandonner, et l’abandon est journalisé ; deux lancements simultanés sur un `config.json` illisible ne se disputent plus sa mise de côté (seule l’instance qui démarre vraiment le touche). Témoin : `MachinesEtatsLot4Tests`.
- Couches : après une saisie de couche avec Maj tenu, la lettre suivante ne sort plus en majuscule (« a » et non « A ») tant que Maj reste enfoncé ; si vous relâchez Maj en gardant le déclencheur enfoncé, la répétition automatique de celui-ci n’écrit plus d’étoile parasite. Témoin : `MachinesEtatsLot1Tests`.
- Leçons : sous une couche, l’exercice attend désormais le caractère que le moteur écrit réellement (accord tenu, Maj d’activation encore enfoncé) et plus rien quand une touche n’écrit rien (second appui du déclencheur, touche morte sur une couche d’un coup), au lieu d’un caractère faux ou décalé. Témoin : `MachinesEtatsLot1Tests`.
- Couches : après un appui bref sur le déclencheur d’une couche (grec d’une seule lettre, par exemple), toute touche qui n’écrit pas de caractère (Entrée, Tab, flèches, Début, Fin, Page précédente et suivante, Inser, Suppr, touches de fonction, pavé numérique (le chiffre s’écrit normalement), Applications, Impr. écran, Pause, Windows, volume…) annule l’attente et la lettre suivante sort en français ; frapper une touche morte (accent aigu, tréma…) l’annule aussi, et la lettre suivante est alors une lettre française accentuée. Maj, Ctrl, Alt, AltGr, Verr. maj et Verr. num seuls n’annulent rien : la majuscule de l’autre alphabet reste possible. La couche verrouillée (double appui) n’est pas touchée. L’indicateur de couche disparaît avec l’attente. Témoin : `MachinesEtatsLot1Tests`.
- Saisie sécurisée : quand une application figée bloque la détection des champs mot de passe, les autres applications ne restent plus privées de la recherche et du clavier virtuel indéfiniment : la détection bloquée est abandonnée au bout de 2 s et repart (« sécurisé » reste le verdict tant qu’elle n’a pas répondu). Témoin : `MachinesEtatsLot2Tests`.
- Leçons : fermer la fenêtre (croix, Échap, « Terminer » ou « Passer pour l’instant ») pendant le parcours de prise en main, sur le bilan d’une étape, ne fait plus avancer le catalogue à l’exercice suivant ; hors parcours, fermer sur un bilan passe toujours à l’exercice suivant. Témoin : `MachinesEtatsLot6Tests`.
- Changement de fenêtre : quand le focus change pendant la vérification du champ mot de passe (Alt+Tab puis clic dans un champ, par exemple), l’app ne revient plus à l’ancienne fenêtre en mémoire ; elle n’interrompt donc plus la frappe remappée pendant un quart de seconde et n’affiche plus de bulle de suspension ou de reprise à tort. Témoin : `ForegroundMonitorReentreeTests`.
- Écritures sur le disque : verrouiller la session pendant une écriture des statistiques déjà en cours enregistre désormais aussi les dernières frappes, au lieu d’attendre le minuteur de 5 minutes ; un réglage changé pendant une écriture de `config.json` qui échoue est écrit au délai normal (0,4 s) et non plus après le délai de reprise (1 s). Témoin : `AccesConcurrentsEcrituresTests`.
- Journal `error.log` : une ligne de diagnostic écrite par le fil de l’interface (changement de mode au premier plan, par exemple) n’attend plus qu’une écriture du journal en cours se termine, ce qui pouvait geler la frappe sur un disque lent. Les lignes arrivent dans le fichier dans l’ordre où elles ont été journalisées. Une ligne critique, la fin de l’application et la ligne d’une erreur fatale écrivent d’abord tout ce qui attendait. Une ligne n’est plus perdue quand un autre programme lit le fichier au même moment, et une ligne en échec ne bloque plus les suivantes. Témoin : `AccesConcurrentsEcrituresTests`.

**Retouches de l’avis global (10 novembre, avant le Store)**

- Le sélecteur de leçon n’écrit plus deux fois le même nom : « Prise en main » (“Getting started”) et « Majuscules accentuées » s’affichent une fois, sur le bouton du sélecteur, la carte « Reprendre » de l’accueil et les noms lus par le lecteur d’écran. Les titres et la progression ne changent pas.
- « Verr. Maj. » s’écrit en clair dans les gestes des Leçons, de la Recherche et de la révision du jour, à la place du sigle « VM » ; le sigle ne reste que sur la touche du mini-clavier, trop étroite, et dans la bande de révision quand le nom en clair ferait disparaître des caractères à revoir.
- La carte « Révision du jour » n’affiche plus « MONTRÉAL,, sœur » : la ponctuation collée aux mots d’exemple n’est plus doublée par le séparateur. Témoins : `AvisGlobal130Tests`, `AvisGlobal130RevisionTests`.
- Fiche Store : « en un appui » dit « avec le Verr. Maj. » dans la description courte, et les limites connues citent l’écran de verrouillage, le mot de passe Windows, l’UAC et BitLocker (français et anglais). Elle annonce aussi « 5 changements » comme l’accueil, et non plus « 12 caractères changent de touche ».
- Note RGPD des établissements : l’application n’effectue aucun envoi réseau ; seuls « Signaler un bug » et « Donner mon avis » ouvrent le navigateur, à l’initiative de l’utilisateur, avec la version de l’application, celle de Windows et le point de départ du lien. L’emplacement de `usage-stats.json` suit le code : dossier du paquet MSIX (`…\Packages\<nom de famille>\LocalCache\Local\AZERTY Global\`), à côté de l’exécutable hors paquet ; les libellés ADML (français, anglais) et `politiques-exemple.reg` disent la même chose. Le renvoi vers `LISEZMOI-DSI.md`, absent du dossier, est remplacé par les commentaires du `.reg`.
- Ce journal cite maintenant les libellés en vigueur (« Séance du jour déjà comptée. », « Prise en main » à la place d’« Initiation »), et la règle de l’espace fine insécable devant « ; ! ? » ne vise que les textes de l’interface, pas les consignes des exercices.

**Noms et libellés (audit UX du 9 novembre, décisions d’Antoine du 9 et du 10 novembre ; correctifs du candidat du 6 novembre)**

- **« Alt Gr » partout (lot 7, décision du 9 novembre).** La touche s’écrit « Alt Gr », avec une espace insécable, en français comme en anglais : touche dessinée, infobulles, lignes de geste et de Tablature, Recherche, parcours, Couches verrouillables, accueil, bandeau du Clavier virtuel. Les gestes se joignent par « + » : « Maj + Alt Gr + U ». Dans les textes du Défi du jour, qui se tapent, l’espace est ordinaire. Aucune progression perdue : les consignes des leçons portent `{ALTGR}`, formaté à l’affichage, et l’ancienne consigne reste reconnue. L’identifiant interne reste `AltGr`. Témoin : `AltGrLabelTests` (aucune chaîne de l’app, des leçons ou du Défi ne dit l’ancien nom, en français et en anglais ; `La_progression_d_avant_reste_reconnue`).
- **Un nom par chose (L14, W23, décision du 10 novembre).** « Écriture libre » remplace « Mode libre » (titre de la page, « Statistiques de l’écriture libre », « Effacer les stats de l’écriture libre »). Le réglage « Clavier visuel » des Leçons prend le libellé des Paramètres, « Clavier sous le texte ». La ligne de statut ne dit plus « Mode initiation » mais « Pas de retour arrière : retapez le bon caractère pour corriger. ». Les cinq premières séances du Défi s’appellent « Découverte k/5 » : « Prise en main » reste le nom du parcours de l’accueil. « Accueil » remplace « fenêtre de bienvenue » et « cet écran » (« Ne plus afficher l’accueil au démarrage ») ; en anglais, « welcome screen » partout. Le sous-menu « Couches » de la zone de notification prend le nom de sa fenêtre, « Couches verrouillables ». Le nom du produit n’est plus écrit en dur dans deux libellés du menu. Témoin : `Audit0911Lot8Tests` (`Un_seul_nom_par_chose`, `Les_noms_partages_sont_la_meme_chaine`).
- **« Recommencer » pendant la frappe, « Rejouer » au bilan (L14).** Un mot par moment : le lien « Recommencer » de l’en-tête des Leçons disparaît au bilan, où « Rejouer » fait le même geste. Témoin : `Audit0911Lot8Tests.Recommencer_pendant_la_frappe_Rejouer_au_bilan`.
- **« Mode jeu » (correctifs du candidat T2 à T4, 6 novembre).** « Forcer la compatibilité jeu » devient « Mode jeu : saisie par combinaisons de touches » (menu et Paramètres), « mode jeu » dans la liste, « Mode jeu retiré » dans la notification. « Comprendre la compatibilité… » devient « Pourquoi AZERTY Global se suspend… », et l’infobulle dit « Suspendu : cette application ne supporte pas la saisie d’AZERTY Global ». L’aide précise que Citrix est un logiciel de bureau à distance d’entreprise.
- **La touche morte s’explique (T2 à T4).** L’accueil ne dit plus « la touche ù » mais « la touche à droite du M », et ajoute : « Une touche morte ne tape rien seule : elle attend la lettre suivante et l’accentue. » L’infobulle de l’icône dit « Touche morte ´ : attend la lettre suivante », le Clavier virtuel « (attend la lettre suivante) ». Dans les Leçons, cette touche se nomme par son signe, « ´ », et non plus par l’apostrophe. Le titre de la fenêtre Couches verrouillables dit ce qu’est une couche (« un autre jeu de caractères : grec, cyrillique, scientifique »), et le dialogue de conflit ce qu’est une disposition de clavier (« agencement des caractères sur les touches »).
- **Anglais américain (audit du 30 octobre, B9).** « organization » et « practice » dans toutes les chaînes anglaises.

**Défi du jour (audit UX du 9 novembre, décisions d’Antoine du 9 et du 10 novembre)**

- **La fin du Défi a ses boutons (L2, L3).** À la fin du Défi, « Suivant » restait dessiné et ne faisait rien. Le bilan propose « Terminer », qui mène à Aujourd’hui, et « Rejouer ». Le dernier exercice du catalogue ne fait plus entrer dans le Défi sans prévenir : précédent et suivant ne franchissent jamais la frontière du Défi. « Partager » paraît au-delà des cinq séances de Découverte, pas avant. Témoin : `SummaryButtonsInvariantTests` (chaque cible dessinée au bilan change l’état, fin du Défi avec et sans « Partager »).
- **Un record pour tous les Défis (L10).** Le record de l’extrait repartait de zéro chaque matin. Il vaut maintenant pour tous les jours, extraits d’avant la 1.3.0 compris ; l’échauffement n’a pas de record. Une séance déjà comptée le dit avant la frappe : « Séance du jour déjà comptée. » Le compteur « x/N exercices » de la liste ne compte plus les deux exercices du Défi, qui le faisaient baisser le lendemain. Témoin : `DefiRecordTests`.
- **Défi et parcours, Défi et minuit (L16, L17).** Ouvrir le Défi pendant le parcours de l’accueil clôt le parcours : son en-tête, son bilan sans chiffres et sa frappe hors statistiques ne restent plus sur le Défi. Un Défi fini après minuit dans une fenêtre restée ouverte compte pour la veille, pas à la place du Défi du nouveau jour. Témoins : `Audit0911Lot8Tests.Le_Defi_demande_pendant_le_parcours_clot_le_parcours`, `Audit0911Lot8Tests.Le_Defi_de_la_veille_fini_apres_minuit_compte_pour_la_veille`.
- **Texte à partager et titre anglais (L14, W24).** Si la langue change pendant le bilan, le texte à copier est refait dans la nouvelle langue. En anglais, le titre s’écrit au mois abrégé, « Challenge for Sep 10, 2026 » : la date longue perdait le jour dans l’en-tête. Le titre français ne change pas. Témoins : `Audit0911Lot8Tests.Le_texte_a_partager_suit_la_langue`, `Audit0911Lot8Tests.Le_titre_du_Defi_garde_le_jour_en_entier`.
- **Partager ne demande plus d’avis (correctif du candidat C1, 6 novembre).** Copier le résultat d’un Défi, ou ses statistiques, n’ouvre plus la notation du Store à la fermeture. Voir « Noter l’application » dans le bloc des fenêtres.

**Leçons (audit du 30 octobre, audit UX du 9 novembre)**

- **Ctrl, Alt et Win ne tapent plus de lettre (E1, E2, E3, E11, E12).** Dans un exercice comme en Écriture libre, Ctrl+A tapait « a » (une faute en leçon), et Ctrl+chiffre ou Win+touche décalait les lettres suivantes pendant une seconde. Rien n’est attendu quand Ctrl, Alt ou Win est tenu, hors Alt Gr (que Windows signale comme Ctrl+Alt), et un caractère de contrôle reçu (Retour arrière, Entrée, Tab) n’est jamais remplacé par une lettre. Alt+Espace ouvre le menu système de la fenêtre. Le « / » du pavé numérique n’est plus pris pour « ! ». Témoin : `UxInvariantsTests` (aucune combinaison Ctrl, Alt ou Win, sur aucune touche de la disposition, n’attend de texte ; Alt Gr attend toujours le sien).
- **La progression ne dépend plus de la langue (L1).** Passer l’application en anglais faisait paraître chaque exercice comme neuf : son empreinte incluait la consigne traduite. Elle ne tient plus qu’au type et au texte de l’exercice. Les réussites enregistrées dans l’une ou l’autre langue sont reprises et fusionnées (réussi si l’un l’est, meilleurs scores, tentatives additionnées) ; un texte modifié invalide la réussite, comme avant. Témoin : `UxInvariantsTests` (mêmes clés en français et en anglais sur tout le catalogue et le Défi, fichier hérité fusionné).
- **Plus de bouton mort au bilan (L8, L9, L11, L12, E4).** En bout de catalogue ou de séance composée, « Terminer » mène à Aujourd’hui et « Rejouer » relance l’exercice. « › » est masqué en bout de parcours, « ‹ » sans exercice précédent, et « ‹ » franchit désormais les modules. « Indice » n’est dessiné que face à un texte à taper ; son infobulle dit ce que fait le double-clic : « Montre la touche à taper (double-clic : indices automatiques) ». Au bilan, Entrée et Espace valent « Suivant » ou « Terminer ». L’Espace qui active un bouton n’est plus tapé comme premier caractère de la séance suivante. Témoin : `SummaryButtonsInvariantTests`.
- **Focus et états d’un écran à l’autre (L4, L5, L6, L7, E5).** Un écran qui change repart sans bouton focalisé : Entrée n’active plus une cible de l’écran d’avant (elle pouvait ouvrir les Paramètres ou recommencer l’exercice). Fermer pendant un bilan vaut « Suivant » ; fermer sur le Défi rend sa place au catalogue, et « Reprendre » n’y renvoie plus. Rouvrir sur un exercice demandé (Défi, parcours) sort de l’Écriture libre, de la liste et des Paramètres. Liste des leçons ouverte, la frappe n’atteint plus l’exercice caché derrière. Témoin : `FocusAndStateTests`.
- **Paramètres ouverts, progression effacée (L13).** Paramètres ouverts, l’en-tête n’a plus ni liste ni « ‹ › », qui changeaient l’exercice caché. La confirmation de « Réinitialiser la progression » dit ce qui part : exercices réussis, records et suivi des caractères de « Votre carte » ; le record du Défi est remis à zéro avec eux. Témoins : `DefiRecordTests.Parametres_ouverts_l_en_tete_n_a_ni_liste_ni_chevrons`, `DefiRecordTests.La_confirmation_dit_que_les_records_et_la_carte_sont_effaces`.
- **Rouvrir les Leçons, Ctrl+Tab (W2, E24, E21).** Un menu de la zone de notification qui rouvre les Leçons déjà visibles les ramène devant (aussi si elles sont réduites), sans les recentrer, sans revenir à Aujourd’hui et sans éteindre Verr. Maj. Ctrl+Tab passe à l’onglet suivant de l’accueil des Leçons (Aujourd’hui, Votre carte, Toutes les leçons), Ctrl+Maj+Tab au précédent ; il valait Tab. Témoin : `FocusAndStateTests` (`Ctrl_tab_cycles_the_home_tabs`).
- **Couche verrouillée, émoji, clic (E14, E16, E23).** Avec une couche grecque ou cyrillique verrouillée, l’exercice attend ce que le moteur écrit (« α ») et ne le remplace plus par le latin. Un émoji tapé dans un exercice occupe une case et compte une faute ; Retour arrière l’efface en entier. Un bouton ne part qu’enfoncé puis relâché sur lui : un relâchement venu d’ailleurs ne déclenche rien. Témoins : `Audit0911Lot8bTests`, `LessonCoreTests`, `FocusAndStateTests`.
- **Le clavier montre la couche active (avis d’Antoine du 7 novembre, retouches 7 à 9).** Le clavier des Leçons montre la couche active dès que Maj ou Alt Gr est tenue ou que Verr. Maj. est allumée. Sur un exercice en Verr. Maj., la capitale se guide par Verr. Maj. + lettre, plus par Maj. L’anneau de focus n’apparaît qu’après Tab. Témoins : `LeconsSurfaceTests.Le_clavier_montre_la_couche_active_des_qu_un_modificateur_agit`, `GuidageTests.Exercice_en_Verr_Maj_une_capitale_se_guide_par_Verr_Maj`, `ParcoursAccueilTests.L_anneau_de_focus_n_apparait_qu_apres_Tab`.
- **Le texte garde l’échelle de Windows (audit du 30 octobre, M2).** Sur un écran trop petit, la fenêtre réduisait sa mise en page sous l’échelle choisie dans Windows : 119 % au lieu de 150 % en 1920 × 1080, 85 % en 1366 × 768. L’échelle ne descend plus sous celle de Windows : la fenêtre défile sur l’axe qui ne tient pas (barres, molette, Maj + molette), et le contrôle focalisé est ramené dans la vue. Les chevrons « ‹ › » passent de 22 à 26 px de large (correctif du candidat A9). Témoins : `LessonsWindowScaleTests` (100, 150, 200 % et 1366 × 768), `PauseTests.ChevronsDesLeçons_FontAuMoins24Px`.
- **Texte pâle lisible (audit du 30 octobre, B7).** L’extrait de l’accueil des Leçons et les touches éteintes du mini-clavier passent au texte pâle à 4,5:1 au moins.

**Écriture libre et « Votre texte » (audit UX du 9 novembre, décision d’Antoine du 9 novembre)**

- **Un vrai champ de texte (E6, E7, E8).** L’Écriture libre se comporte comme un champ Windows : sélection au clavier (Maj+flèches) et à la souris (clic, Maj+clic, glisser, double-clic sur un mot), Ctrl+A, C, X, V, Z et Y, saut par mot (Ctrl+flèches), Entrée, annulation par mot. Le plafond muet de 220 caractères passe à 20 000, avec un message quand le champ est plein. Échap et la fermeture gardent le texte, en mémoire seulement : « Le texte reste tant que l’application tourne, sans être enregistré. » Un collage ne compte pas dans la vitesse. La sélection est dessinée et lue par l’UI Automation. Témoins : `TextEditBufferTests`, `FreeModeFieldTests`.
- **Effacer les statistiques garde le texte (L13).** « Effacer les stats de l’écriture libre » n’efface plus ce qui est écrit. Témoin : `FreeModeFieldTests`.
- **« Votre texte » : le même champ (E21, E22).** Sélection au clavier et à la souris, Ctrl+A, C, X, V, Z et Y ; Ctrl+Retour arrière efface un mot ; Haut, Bas, Origine et Fin suivent les lignes affichées. Un collage au-delà de 4 000 caractères est coupé et le pied du champ le dit (« Champ plein »), au lieu de couper en silence. Témoin : `HomeTextFieldTests`.

**Moteur de frappe (correctif du candidat du 6 novembre, audit UX du 9 novembre)**

- **Une touche morte s’abandonne (S3, E15).** Entrée (principale ou du pavé numérique), Tab, Échap ou un raccourci (Ctrl, Alt ou Win + touche) abandonnent la touche morte armée, sans rien écrire ; la touche fait ensuite son effet habituel. Avant, l’accent restait en attente et s’accolait à la lettre suivante : au premier caractère de la ligne ou du champ suivant après Entrée ou Tab, à la lettre tapée après « ^ » puis Ctrl+X. Changement de frappe dans toutes les applications. Témoin : `DeadKeyAndSmartCapsTests` (`ProcessKey_EnterOrTab_CancelsActiveDeadKeyAndPassesThrough`, cas Échap et Ctrl+X).
- **En pause, rien n’est pris (E26).** Le moteur laissait déjà tout passer en pause ; des témoins le verrouillent (Échap, Tab, Entrée, Retour arrière, Espace, touche morte gardée). Le défaut était dans la Recherche, voir le bloc des fenêtres. Témoin : `PauseToucheNonIntercepteeTests`.

**Fenêtres et zone de notification (atelier du 3 novembre, correctifs du candidat du 6 novembre, audit UX du 9 novembre)**

- **Mettre en pause : des pastilles (atelier du 3 novembre, variante G2).** Quatre pastilles, 5 min, 15 min, 30 min et 1 h, donnent les durées courantes ; « Autre durée » garde les champs d’heures et de minutes, et la pastille cochée suit les champs. L’heure de reprise passe en gras au-dessus des boutons. Témoin : `PauseTests` (`Pastilles_PortentLesDuréesCourantes`, `Pastilles_UnClicRemplitLesChampsEtCocheLaPastille`).
- **Mettre en pause : clavier, flèches, collage (N3, A9 du candidat, E28, W12).** Entrée sur « Annuler » annule au lieu de confirmer. Les flèches des champs font 24 px de large au lieu de 18. Un collage ne laisse que des chiffres, deux au plus (« 12 mn » entrait tel quel). Un seul dialogue de durée à la fois, et son résultat n’écrase pas une pause lancée entre-temps. Témoins : `PauseTests` (`Entrée_SurAnnuler_Annule_Ailleurs_Confirme`, `Flèches_FontAuMoins24PxDeLarge`), `Audit0911Lot8bTests`, `Audit0911FenetresTests`.
- **Paramètres (W1, W5, E25, W13, W18, W19).** Démarrage avec Windows, Notifications et Accueil s’écrivent au clic : quitter depuis la zone de notification sans fermer la fenêtre ne les perd plus. Le champ de raccourci laisse Alt+F4 fermer la fenêtre (il enregistrait F4), refuse Ctrl+lettre avec un message, et Retour arrière ou Suppr rétablissent la touche d’origine ; Échap après une capture réussie quitte le champ sans fermer la fenêtre. Ajouter une application déjà listée dit son mode avant et après. « Notifications » coupe aussi l’indicateur de Ctrl + Maj + Verr. Maj., et son aide ne parle plus du coin de l’écran. Témoin : `Audit0911FenetresTests`.
- **Couches verrouillables (atelier du 3 novembre ; W1, W4, W7, W20, W21, E28).** Chaque case s’écrit au clic. Une couche basculée depuis la zone de notification se reflète dans la fenêtre ouverte, qui ne réécrit plus l’ancien état à sa fermeture. Les textes suivent un changement de langue. Le délai n’accepte que des chiffres et, hors de 150 à 1 000 ms, dit ce qui a été retenu (« Trop court : ramené à 150 ms. »). L’explication dit ce que sont « · 1 » et « · verrou » sur l’indicateur. Interrupteur général décoché, les trois libellés grisés restent lisibles (contraste de 2,5:1 à 6,5:1). Témoin : `Audit0911FenetresTests`.
- **Zone de notification (W2, W3, W14, W15).** Un menu ramène devant une fenêtre déjà ouverte (Paramètres, Couches verrouillables, accueil) sans la remettre à zéro. En pause, Paramètres et accueil restent utilisables. Le menu porte en tête une ligne d’état qui dit pourquoi ses entrées sont grisées (« En pause : clavier virtuel et recherche indisponibles »), une bulle dit pourquoi l’outil ne répond pas, et l’entrée devient « Désactiver (met fin à la pause) ». Témoin : `Audit0911FenetresTests`.
- **Recherche de caractère (W9, W10, E26).** Alt+F4 masque la fenêtre au lieu de la détruire : la recherche ne meurt plus jusqu’au redémarrage. Entrée sur un champ vide ou sans résultat le dit, à l’écran et au lecteur d’écran (« Aucun résultat à insérer : essayez un autre mot. »). En pause, le champ refuse la saisie mais plus la navigation : Échap ferme, Tab sort du champ. Témoins : `Audit0911RechercheTests`, `Audit0911Lot8bTests`.
- **Mes statistiques (A1 et C1 du candidat ; W8, W11, E29).** À 200 % ou 300 %, les paragraphes passaient sous les boutons : les rangées du bas suivent le texte mesuré, la fenêtre grandit et, au-delà de la zone de travail, défile. Sur le canal Store, liens externes permis, un bouton « Noter l’application » ouvre la notation du Store ; c’est le seul geste de la fenêtre qui la demande. La fenêtre suit un changement de langue, « Copier mes statistiques » dit « Copie impossible » quand le presse-papiers refuse, et Ctrl+C copie les statistiques (Alt Gr + C n’est pas une copie). Témoins : `UsageStatsRowsTests`, `StatsPolicyHintTests`, `PolicyTests.BoutonNoter_LiensExternesEteints_Masque`, `Audit0911AccueilAProposTests`.
- **À propos (audit du 30 octobre, M9 ; W8, E30).** Une ligne crédite les polices : « Polices : Source (Adobe), Literata, Noto, licence SIL OFL 1.1. » ; les textes de licence partent dans le paquet. La fenêtre suit un changement de langue, et ses liens n’affichent leur cadre de focus qu’après un usage du clavier. Témoins : `Audit0911AccueilAProposTests`, `Audit0911Lot8bTests`.
- **Clavier virtuel (A2 du candidat, W22).** La fenêtre s’ouvre à sa taille par défaut à l’échelle de l’écran, calée dans la zone de travail ; elle naissait à 854 × 368 px sans échelle. Elle se présente comme un affichage : pour un lecteur d’écran, un graphique nommé « Clavier virtuel », décrit « Affichage seul : le clavier montre ce que chaque touche tape, il ne se clique pas. », et le pointeur y reste une flèche. Témoin : `Audit0911Lot8bTests` (W22).
- **Aucun libellé coupé (W24).** Un test parcourt les écrans à la taille par défaut, en français et en anglais, et échoue sur tout libellé d’interface coupé. Limite connue : 96 DPI seulement, textes rognés sans « … » et profil non neuf non couverts. Témoin : `TroncatureLibellesTests`.

**Accueil (atelier du 3 novembre, avis d’Antoine du 7 novembre, audit UX du 9 novembre)**

- **Trois étapes (décision d’Antoine du 11 novembre).** L’étape « Écrire le peul, le wolof, le bambara » et son champ d’essai sont retirés : l’écran des usages de la Prise en main propose déjà « Une langue d’Afrique » et en fait l’exercice. L’accueil compte trois étapes : les 5 changements, « Comment utiliser », les ressources. Celles-ci gagnent un lien « Écrire le peul, le wolof, le bambara » vers la page du site. Témoins : `AccueilTroisEtapesTests`, `OnboardingPaperTests`.
- **« Comment utiliser » : des losanges (atelier du 3 novembre, variante F3).** Les numéros sortent des cartes : des losanges à gauche, à mi-hauteur de chaque carte, reliés par un fil en pointillés.
- **Étape 1 : le clavier (avis du 7 novembre).** Les cadres bleus des caractères sont plus ronds et lissés. L’accent seul de la touche morte s’écrit en trait fin. La note de programmation se rattache à la touche G, le trait du point descend droit du milieu de sa touche, et la note des accents se pose sous le bout de son trait. « Essayer maintenant » porte l’accent, à droite ; « Suivant » est secondaire, à sa gauche. Témoin : `OnboardingPaperTests.Tant_que_le_parcours_n_est_pas_fini_Essayer_porte_l_accent_a_droite`.
- **Le texte garde l’échelle de Windows (audit du 30 octobre, M2).** L’accueil ne réduit plus son échelle pour tenir en hauteur : il défile. L’échelle ne baisse que si la largeur ne tient pas. Témoins : `AccueilPlafondTests`, `FenetresDefilantesTests`.
- **Issue après un refus, cases, raccourcis (W1, W6, W16, W17, W24).** Qui refuse l’activation à l’étape 1 voit « Suivant » : il n’y avait d’issue que fermer. « Lancer au démarrage » et « Ne plus afficher l’accueil au démarrage » s’écrivent au clic, dès que l’étape 3 est vue et l’activation acceptée. Les flèches ↓ et → suivent « Suivant » quand il a le focus, au lieu de lancer le parcours. L’accueil écrit les raccourcis réglés, plus « Ctrl + Maj + Q / W » en dur. La grille de liens ne réserve plus la place de Discord quand le lien est éteint, et l’aide de la case « Accueil » des Paramètres dit qu’elle n’a plus d’effet une fois les trois premiers exercices faits. Témoin : `Audit0911AccueilAProposTests`.
- **Focus (E30).** Le bouton drapeau et les liens n’affichent leur cadre de focus qu’après un usage du clavier. Témoins : `Audit0911AccueilAProposTests`, `Audit0911Lot8bTests`.

**Parcours de l’accueil dans les Leçons (avis d’Antoine du 7 novembre, audit UX du 9 novembre)**

- **Un parcours isolé (remontée n° 6).** Pendant le parcours, l’en-tête des Leçons disparaît : ni onglets, ni réglages, ni liste, ni chevrons. Restent le titre « Prise en main », les jalons du parcours, sans clic, et « Indice ». La barre de titre dit « AZERTY Global — Prise en main ». On n’en sort que par « Passer pour l’instant », Échap, la fermeture ou l’écran final. Témoin : `ParcoursAccueilTests.Pendant_le_parcours_rien_ne_fait_quitter_l_accueil`.
- **Écran des usages en deux colonnes (remontée n° 7).** À gauche, chaque case dit ce que son exercice fait taper (« Guillemets, œ, tiret long »). À droite, le panneau « Prise en main : N exercices » suit les cases cochées, dans l’ordre où les exercices seront joués. Fenêtre trop étroite : les cases seules. Témoins : `ParcoursAccueilTests`, `TutorialStepsTests`.
- **Clavier du parcours (retouches 10 et 13b).** Le clavier montre toutes les couches, la couche active en bleu d’action et les autres pâles ; la lettre passe en capitale sous Maj ou Verr. Maj. Il est entier et prend toute la largeur : il n’est plus coupé en bas. Témoins : `LeconsSurfaceTests.La_carte_de_l_onboarding_fonce_la_couche_active`, `ParcoursAccueilTests.Dans_le_parcours_le_clavier_est_entier_et_prend_la_largeur`.
- **Un bilan qui encourage (retouche 12).** Le bilan d’un exercice du parcours ne montre plus ni vitesse, ni précision, ni fautes : « Exercice réussi » et « Bien joué. Prenez votre temps : la vitesse viendra d’elle-même. ». Les Leçons gardent le bilan complet. Témoin : `ParcoursAccueilTests.Le_bilan_du_parcours_encourage_sans_chiffres_celui_des_Lecons_garde_les_mesures`.
- **« Pourquoi ici » (retouche 13b, décision du 7 novembre).** Au bilan, et seulement là, une explication dit pourquoi un caractère déplacé ou nouveau est à cette place : une par texte différent, en onglets, les touches de l’onglet ouvert encadrées sur le clavier. Textes français et anglais validés par Antoine. Témoins : `ParcoursAccueilTests.Le_bilan_du_parcours_donne_une_explication_par_texte_different`, `FrenchTypographyTests`.
- **Rejouer, revenir (retouche 13a ; L15, L7).** La barre du parcours porte « ‹ Précédent » et « Recommencer », le bilan « Rejouer » à côté de « Suivant » ; « Précédent » reste dans le parcours. « Passer cet exercice » disparaît au bilan, où « Suivant » fait déjà avancer. L’écran final permet de revenir à la dernière étape (« ‹ Précédent »), et son bouton s’appelle « Fermer » : il ferme la fenêtre, alors que « Terminer » mène ailleurs à Aujourd’hui. Après l’écran final, l’exercice repart de zéro au lieu de rester fini et muet. Témoins : `ParcoursAccueilTests.Le_parcours_permet_de_rejouer_une_etape_et_de_revenir_a_la_precedente`, `Audit0911Lot8Tests` (`Passer_cet_exercice_disparait_au_bilan`, `L_ecran_final_permet_de_revenir_et_dit_Fermer`), `FocusAndStateTests`.

**Clavier virtuel : taille des pictogrammes (signalé par Antoine le 12 novembre)**

- **Les pictogrammes de la touche morte Symboles divers tiennent dans leur touche.** ✈ et ★ sortaient de la police embarquée « AG Symboles », dont les glyphes sont dessinés bien plus grands que les lettres (✈ 83 × 80 px, ★ 59 × 55 px pour une touche de 50) ; ℹ ☮ ♻ ☎ ⚡ ☠ ✉ ⚠ ✅ venaient de Segoe UI Emoji à pleine taille d’em, en gras synthétique. Les pictogrammes (ℹ et U+2300–U+27BF) passent maintenant par Segoe UI Emoji, puis Segoe UI Symbol (★ ☽ ☞), en graisse normale et à 0,7 (1,0 pour Symbol) de la hauteur du texte : 17 à 19 px pour une touche de 50, comme les flèches voisines. Les flèches, formes géométriques et symboles mathématiques ne changent pas. Témoin : `PictographFitTests` (encre de chaque sortie de touche morte mesurée à 32, 50 et 80 px : dans la touche, entre un quart et une demi-touche) ; le banc `PaperBench.ClavierSymbolesDivers` rend la touche morte.

**Menu de la zone de notification (signalé par Antoine le 12 novembre)**

- **« Rechercher un caractère » ne reste plus grisé après une recherche fermée.** La sonde du champ mot de passe répond « sécurisé » quand aucun contrôle n’a le focus, état de la barre des tâches (mesuré : `GetGUIThreadInfo` rend un focus nul), d’où s’ouvre le menu, et de tout premier plan sans fenêtre. Fermer la recherche pouvait laisser l’application sur un tel premier plan, et l’entrée restait grisée tant qu’on n’avait pas cliqué dans une application. La décision ne s’y fie plus quand le premier plan n’est pas une application (barre des tâches, bureau, aucune fenêtre, nos fenêtres) ; l’insertion revérifie la cible réelle. Cause déduite de la lecture du code et de cette mesure, non reproduite pas à pas. Témoins : `ForegroundIsApplicationTests` (dont la vraie sonde sur la vraie barre des tâches).
- **Même entrée grisée dans une application marquée « désactivée ».** Ctrl+Maj+W y ouvrait la recherche (R3), l’entrée du menu et son clic non. Le raccourci, l’entrée et son clic suivent la même décision. Elle reste grisée en pause, suspension imposée (anti-triche, accès distant, premier plan inconnu) et dans un vrai champ de mot de passe. Témoin : `SearchWhileSuspendedTests.LeMenuLeClicEtLeRaccourciOntLaMemeDecision`.

**Jeux protégés par un anti-triche (décision d’Antoine du 24 octobre)**

- **44 jeux de plus suspendent l’application, dont GTA V.** 23 parce que l’éditeur y déclare un anti-triche noyau (fiches Steam, pages des éditeurs), 21 par précaution (anti-triche nommé, niveau noyau non sourcé). Les noms courts (`bf1.exe`, `aces.exe`, `TL.exe`…) se comparent en entier ; `TL.exe` et `Client-Win64-Shipping.exe` ne comptent que dans le dossier de leur jeu. Limite connue : FiveM Enhanced lance le même `GTA5_Enhanced.exe`, sans BattlEye, et l’app s’y suspend aussi. Prévus pour la 1.3.1, avancés en 1.3.0. Témoins : `GameRegistryTests` (`Ajouts130`, faux positifs compris).

**Paramètres et canaux de distribution (recette du 22 octobre, décisions d’Antoine du 24 octobre)**

- **Un refus se montre en entier (R64c).** Sur un écran court (vu au banc de captures : 1024×768 à 125 %), la fenêtre Paramètres est plafonnée à la zone de travail : le refus du « Mode jeu » sur le Bureau à distance perdait sa dernière ligne, « Windows prend le relais. », sous le bord de la fenêtre. Un refus ou l’invite de raccourci fait maintenant défiler la fenêtre juste assez pour les montrer, le bouton qui les a produits restant en vue. Le pied de confirmation ne défile pas, pour ne pas sortir de la vue le contrôle qui a le focus. Témoin : `SettingsMessageRevealTests` (zone de travail réduite, rouge sans le correctif).
- **À propos selon le canal (décisions S1-1 et S1-2 du 2 septembre).** Le lien vers la page HelloAsso de l’association suit les liens externes : absent du paquet AMCF, et de toute installation où la politique `ExternalLinksEnabled` vaut 0 ; le nom de l’association reste écrit, sans lien ni arrêt de tabulation. Site, code source et licence restent partout. Le canal suit la version : « Version 1.3.0 · Microsoft Store », « · AMCF » ou « · hors paquet » (« · unpackaged » en anglais). Témoin : `AboutChannelTests` (liste des liens par canal et politique, fenêtre réelle, ligne de version).
- **Statistiques sur le paquet AMCF (décision S1-3 du 2 septembre).** Collecte éteinte par le seul défaut du canal : sous « Rien n’est écrit sur le disque, rien n’est transmis. », la ligne « Votre organisation peut activer la collecte locale par une stratégie de groupe. » (« Your organisation can turn local collection on through a group policy. »). Absente quand une politique a tranché, dans un sens ou dans l’autre. La fenêtre réserve sa place, comme pour le Défi. Témoin : `StatsPolicyHintTests`. Le banc de captures rend aussi `a-propos-amcf` et `statistiques-amcf`.
- **La notation Store suit le canal Store (F6 de la décision S1).** La cible de la sollicitation d’avis et la boîte de notation intégrée se décidaient sur « l’application est packagée », vrai aussi pour le paquet AMCF, qui n’a pas de fiche à noter. Elles se décident sur le canal Store. Sans effet visible aujourd’hui : les sollicitations sont éteintes sur le canal sobre. Les toasts restent liés au paquet, AMCF compris. Témoins : `StoreReviewChannelTests`, `SollicitationAvisCaracterisationTests.Essai1_sur_le_canal_Store_la_bulle_vise_la_fiche_Store` (rouge avec l’ancien critère).
- **Trois stratégies de groupe de plus (décisions d’Antoine du 17 novembre, segmentation Store / MSIX entreprise).** `OutboundLinksEnabled` à 0 (« Masquer tous les liens vers Internet ») masque tout lien qui ouvre le navigateur ou le Store, sollicitation d’avis comprise ; à 1 ou absente, elle ne rallume pas les liens de soutien coupés par le canal sobre ou par `ExternalLinksEnabled`. `AutoStartEnabled` (« Lancement à l’ouverture de session ») active ou coupe le lancement au démarrage de Windows et grise la case des Paramètres, « Géré par votre organisation » ; l’effet ne vient qu’après un premier lancement par chaque utilisateur, et un refus exprimé dans Windows reste respecté. `LessonsEnabled` à 0 (« Masquer Leçons et Défi du jour ») masque Leçons et Défi du jour ; « Revoir l’accueil » reste. Valeurs lues une fois au démarrage, sur tous les canaux, Store compris ; modèle d’administration en révision 1.1.
- **L’exécutable hors paquet devient sobre, comme le MSIX entreprise.** Il ne sollicite plus d’avis, ne propose plus la notation Store, n’affiche plus de lien de soutien (HelloAsso, Discord, « Soutenir le projet ») et garde les statistiques locales éteintes par défaut. Seul le canal Microsoft Store conserve ces défauts. Le canal hors paquet gardait jusqu’ici le comportement de la 1.1.0.

**Accueil et exercices (audit du 20 octobre, décisions d’Antoine du 20 octobre)**

- **« Activer et essayer » ouvre les Leçons, en papier (B2, voie b).** La fenêtre d’exercices sombre (`LearningModule`) est supprimée : le parcours se joue dans Leçons › Prise en main, avec les mêmes huit exercices, les consignes et le clavier des Leçons. Disparus avec elle : sa palette sombre, son clavier à part, ses consignes et messages de faute, le bouton « Quitter les exercices ».
- **Le parcours.** Écran des usages (cinq usages, cochés comme au dernier passage) et « Continuer » ; puis le tronc commun (exercices 1 à 3 : « É », « ÇA GÈLE À MONTRÉAL, PAS À ABIDJAN ! », « contact@exemple.com »), l’exercice de l’usage le plus particulier, et les autres usages cochés en bonus. Aucun usage coché : l’exercice Documents.
- **Sous la consigne** : « Exercice N sur M » (« (bonus) » pour un bonus), « Passer cet exercice » sur un bonus, et « Passer pour l’instant », qui ferme les exercices : l’accueil les repropose, à reprendre où l’on en était. Après le dernier : « Bravo ! » et « Terminer », qui rend la main à l’accueil.
- **Reprise (A1).** Le parcours saute les exercices déjà réussis (plus de retour à « É »). Un exercice de Prise en main réussi dans les Leçons compte aussi pour l’accueil : après le tronc commun, l’accueil ne se rouvre plus au démarrage. À l’étape 1, « Suivant » est visible dès que le parcours a été ouvert une fois. Témoin : `ParcoursAccueilTests`.
- **Frappe et Verr. Maj.** La frappe du parcours ne compte pas dans les statistiques d’usage, comme dans l’ancienne fenêtre. Verr. Maj. est éteinte à la fermeture des Leçons (A3).
- **Tolérance typographique (B1, A24, A25).** Dans les Leçons, pour le module Prise en main, le Défi du jour (échauffement compris) et « Votre texte » seulement : là où une espace insécable (U+00A0) ou fine insécable (U+202F) est attendue, l’espace ordinaire, U+00A0 et U+202F s’acceptent l’une pour l’autre ; l’apostrophe droite est acceptée pour ’, pas l’inverse. Une frappe tolérée compte juste pour la précision, mais comme une faute pour le geste attendu, qui revient dans la Révision du jour. La ligne de statut le dit : « Une espace ordinaire et l’apostrophe droite sont acceptées. » Les autres modules, la Révision et les séances composées restent stricts. Les textes et consignes des exercices ne changent pas : ils entrent dans l’empreinte qui garde les réussites.
- **« Votre texte » (A25).** U+200B, U+00AD, U+2060 et U+FEFF d’un texte collé sont retirés en silence : rien ne les montre, ils ne sont plus exigés à la frappe.
- **Témoins.** `TypingToleranceTests`, `FrenchTypographyTests.ExerciseTexts_KeepFrenchTypography` (typographie des huit textes) et `ParcoursAccueilTests`. Les tests de l’ancienne fenêtre sont retirés avec elle ; le banc `KeyboardContextBench.Tutoriel` est réécrit sur les Leçons.

**Accueil, fenêtres, zone de notification, moteur et dépôt (audit du 20 octobre, suite)**

- **Accueil (A7, P4, A8).** Les étapes 2 et 3 prennent les polices et les composants de l’étape 1 : AG Titre et AG Texte, cases dessinées, cadres arrondis, un seul bleu. Les titres des trois étapes partagent la même marge. Au clavier, les cases passent avant « C’est parti ! » ; chaque étape se résume au lecteur d’écran, et le changement d’étape est annoncé. En contraste élevé, l’accueil prend les couleurs du système. Témoins : `OnboardingPaperTests`.
- **Fenêtres (A9, A12 à A18).** À propos, Statistiques, Durée de pause, Couches et Conflit passent au papier : palette, polices AG, boutons, cases et liens dessinés. La barre de titre prend la couleur du papier (Windows 11), un contour papier remplace le rectangle de focus pointillé, et le texte pâle passe à #6F685A (4,7:1 au moins). Paramètres et Leçons suivent le contraste élevé ; la liste Applications des Paramètres a une barre de défilement papier. La Recherche perd son cadre système, et le Narrateur annonce le résultat choisi. Témoins : `Fenetres130Tests`.
- **Recherche (A31).** 100 caractères de l’index, nommés jusqu’ici « U+XXXX », reçoivent un nom français. Témoin : `CharacterIndexNamesTests`. Ces noms sont encore à reporter dans l’index du site : d’ici là, `check-layout-provenance.py` signale l’écart.
- **Zone de notification (A10, A11, A19).** La bulle de bascule et l’indicateur de couche passent au papier, et le toast porte le logo. L’icône devient le logo d’AZERTY Global, avec ses marques d’état (désactivé, Verr. Maj., suspendu). Dans les Leçons, le point final ne part plus seul à la ligne : `PaperText` ne coupe plus qu’aux espaces. Témoins : `TrayIconTests`, `PaperTextWrapTests`.
- **Défi du jour (A23).** « Recommencer » la finale ne consomme plus d’étape et ne gonfle plus « Défis terminés » : une séance compte une fois par étape jouée, le défi commun une fois par jour. Le partage reprend l’étape et la date jouées. Le menu, l’annonce et le rappel ouvrent le Défi même sans les rappels d’entraînement cochés. Témoins : `DefiRejouableTests`.
- **Écriture libre (P5).** L’aperçu s’écrit en AG Texte, avec des polices de secours (cyrillique, alphabet phonétique).
- **Champs de mot de passe (A20, A21).** Rien de la frappe ne s’y dessine : le clavier virtuel, les Leçons et l’infobulle ne montrent ni modificateur ni touche morte, et ce qui y est tapé n’entre pas dans les statistiques d’usage. La sonde du champ de mot de passe vient après la décision de suspension : aucune requête UI Automation vers un jeu anti-triche ou un client de bureau à distance. Témoins : `Audit130MoteurTests`, `SaisieSecuriseeStatsTests`.
- **Démarrage (A22).** Le hook clavier est posé une seule fois, juste avant la boucle de messages, après la construction de l’application et avec l’accord. Témoin : `HookAEntreeDeBoucleTests`.
- **Textes (A26, A30, A27).** L’aide sur la compatibilité cite les consoles de machines virtuelles et Citrix, et dit que l’application n’agit pas dans une fenêtre lancée en administrateur. L’interface anglaise prend partout l’apostrophe et les guillemets courbes (témoin : `EnglishTypographyTests`). « Confidentialité et sécurité » ouvre `/confidentialite#application` au lieu du renvoi de `/mentions-legales`.
- **CI (A33).** Actions épinglées par SHA, `jsonschema` et ses dépendances installés par hash (`scripts/requirements-ci.txt`), permissions accordées job par job.
- **Tests et paquet (S3, P51).** Les tests du curseur simulé lisent la position sous le contexte DPI de l’isolation ; les deux avertissements CS8604 du menu Compatibilité sont levés. Le bundle signé AMCF se construit depuis le bundle de la CI, avec un smoke-test en Windows Sandbox.

**Lot 5 avant la soumission (14 octobre)**

- **Pause.** « Personnaliser… » sélectionne les minutes à l’ouverture : « 30 » tapé puis Entrée donne 30 min. Les minutes vont de 0 à 59 ; au-delà, « Choisissez entre 1 min et 23 h 59. ». Témoins : `PauseTests.Duree_BorneeDe1minA23h59`, `PauseTests.Personnaliser_LesMinutesSontSelectionneesALOuverture`.
- **Relance après une mise à jour.** L’application s’inscrit auprès de Windows (`RegisterApplicationRestart`, argument `--apres-maj`) : fermée par une mise à jour du Store, elle se relance seule. Cela vaut pour les mises à jour qui suivront la 1.3.0 : la 1.1.0 ne s’inscrit pas, et sa mise à jour vers la 1.3.0 demande de rouvrir l’application. Témoin : `RelaunchSignalTests.Relance_apres_mise_a_jour_seulement`.
- **Recherche.** Pour un caractère fait d’une touche morte puis d’Alt Gr ou de Maj (« ∉ », « ѓ », « Ǣ »), la partition dit Alt Gr et Maj au second temps. Témoin : `RechercheSecondeToucheTests`.
- **Liens vers le nouveau site.** « Donner mon avis » et « Signaler un bug » ouvrent `/contact?source=…`, l’aide-mémoire `/assets/aide-memoire-azerty-global.pdf` et « Cartes du clavier » `/guide#aide-memoire`, sans redirection. Le menu Ressources dit « Aide-mémoire imprimable » (“Printable cheat sheet”). Témoin : `DiagnosticUrlTests`.
- **Leçons.** Une faute large, attendue ou tapée, élargit sa colonne au lieu de chevaucher ses voisines ; l’attendu s’écrit en petit et pâle en haut de la colonne. Témoin : `LeconsSurfaceTests.Une_faute_large_sur_une_espace_elargit_sa_colonne_sans_chevaucher`.

**Défi du jour et Leçons (décisions d’Antoine du 7 et du 8 octobre)**

- Le Défi du jour revient dès la 1.3.0 : entrée dans « Apprendre ▸ », module des Leçons, annonce unique, rappel d’entraînement, cases d’opt-in de l’accueil et des Paramètres, section de « Mes statistiques ». `DailyChallenge.Enabled` passe à vrai ; les données gardées depuis la 1.2.0 (opt-in, séquence, records) reprennent effet. Témoins : `DefiDuJourMasqueTests`.
- Les exercices réussis du tutoriel d’accueil nourrissent la progression par geste des Leçons ; le compteur du tutoriel ne change pas. Depuis le 20 octobre, le parcours de l’accueil se joue dans les Leçons et saute les exercices déjà réussis, Prise en main comprise (voir « Accueil et exercices »).
- Nouveau texte de l’Édition spéciale, « Un tour d’Afrique » : €, ɓ, ŋ, Ŋ et ɔ dans une phrase française.
- Leçon « Point-virgule » : la touche se nomme par son capuchon, « Maj + ; », comme sur le site. Les leçons de l’app restent celles du site, plus « Un tour d’Afrique » ; `check-layout-provenance.py` les compare ainsi (décision d’Antoine du 12 octobre).

**Accueil des Leçons : « Votre texte » (maquette lecons-innov-b-texte, 12 octobre)**

- **Une leçon faite de vos mots.** « Coller un texte », sur la carte « Votre texte » d’Aujourd’hui, ouvre une page à champ : on y colle (Ctrl+V) ou tape un nom, une adresse, une phrase. Les caractères à geste sont soulignés, ceux que la disposition ne tape pas encadrés en tirets. À droite, « Ce que vous allez taper » : passages, nouveau, à revoir et boîte de chaque caractère, puis les sautés ; dessous, la première ligne en Tablature. « Taper ce texte » lance la séance. Le texte est oublié à la fermeture des Leçons.
- **Retour à Aujourd’hui.** L’en-tête des exercices porte un lien « Aujourd’hui ». Une séance de révision, de touche ou de texte se termine par « Terminer » ; « Reprendre » rouvre ensuite l’exercice de la leçon en cours au lieu du récapitulatif de la séance finie.
- **Paramètres.** La version quitte la bande d’onglets pour le pied de l’onglet « Langue » (décision d’Antoine du 11 octobre).
- Témoins : `LessonsHomeWindowTests` (« Votre texte », Espace et Entrée sur un bouton, Reprendre) ; banc `KeyboardContextBench`, sujet `lecons-texte`.

**Notation des touches à taper (décisions d’Antoine du 11 octobre)**

- **Mots sous le caractère courant.** La ligne à taper n’a plus de portée à trois lignes : le geste du seul caractère à taper s’écrit dessous, Maj et Alt Gr en pavés pleins au-dessus de la touche frappée, cernée, « puis » entre deux temps. Rien ne s’affiche pour une lettre qui se tape sur sa propre touche ; « U » montre Maj + U.
- **Verr. Maj. dit quand l’éteindre.** Avant une minuscule, É se lit « Verr. Maj. (allume) puis é puis Verr. Maj. (éteint) ». Un temps déjà fait (Verr. Maj. allumée, touche morte armée) passe en pâle.
- **Une notation par état du clavier, au choix.** Avec le clavier : Mots, Recette écrite (« ù, puis Maj + Z ») ou Grand clavier numéroté. Sans le clavier : Mots, Recette écrite, Mini-clavier sous le caractère ou Une vignette par temps. Mots par défaut. Réglage dans la page Réglages des Leçons et dans un nouvel onglet « Leçons » des Paramètres ; la fenêtre ouverte suit.
- **Gestes maîtrisés masqués.** Un caractère en boîte 4 ou 5, pas à revoir, ne montre plus son geste ni ses touches sur le clavier ; Indice le remontre, une faute dans l’exercice le fait réapparaître. Case « Masquer le geste des caractères maîtrisés », cochée par défaut.
- **Même notation partout.** La partition de la recherche et le bandeau du clavier virtuel prennent les Mots ; les lignes de résultats l’avaient déjà.
- Témoins : `KeyNotationTests`, `NotationConfigTests`, `MiniKeyboardRendererTests` ; bancs `PaperBench.LeconsNotation` et `PaperBench.LeconsMini`.

**Recherche par langue (décisions d’Antoine du 27 septembre et du 7 octobre)**

- Taper le nom d’une langue fait remonter ses caractères : « pulaar », « fulfulde », « peul », « fula », « wolof », « bambara », « malinké », « soussou », « lingala », « éwé », « yoruba »… en français, en anglais ou dans la langue, avec ou sans accents. 119 langues d’Afrique à alphabet latin, celles du référentiel de la page /afrique du site. Langue et lettre se combinent : « pulaar b » trouve ɓ.
- « ton », « tone », « ton haut », « low tone »… trouvent les accents combinants des tons ; « grave combinant » trouve l’accent grave combinant en tête.
- Les lettres trouvées par la langue passent après celles que leur nom ou leurs alias trouvaient déjà : le classement des autres requêtes ne change pas. Un nom de langue ne répond qu’à partir de trois lettres tapées.
- Le champ dit « Caractère, nom ou langue… » (“Character, name or language…”).
- Table `src/language-search.json`, générée par `scripts/build-language-search.py` depuis `data/afrique/*.json` du site (révision inscrite dans la table) ; `character-index.json` n’est pas touché. Témoin : `LanguageSearchTests`.

**Disposition 2026.1 (décision d’Antoine du 4 octobre)**

- L’application embarque la 2026.1 au lieu de la 2026 : 1 100 caractères au lieu de 1 005, 30 touches mortes au lieu de 29. Rien ne change de place : la 2026.1 ne fait qu’ajouter.
- Nouvelle touche morte « Cyrillique étendu » sur Alt Gr + Maj + * : ө, ү, ғ, ң… pour le kazakh, le mongol, le tatar, le bachkir et le tadjik. Elle ne se verrouille pas, comme sur le site.
- Ajouts dans des touches mortes existantes : ʾ ʿ, saltillo ꞌ Ꞌ, cinq espaces (fine, ultrafine, demi-cadratin, cadratin, chiffre) et l’espace sans chasse dans la ponctuation ; ɂ Ɂ et ĸ dans le latin étendu ; ʣ et ʦ dans l’alphabet phonétique.
- La recherche de caractères connaît les ajouts (index du site régénéré).
- Le clavier virtuel, les Leçons et les bulles nomment ces espaces (« esp. fine », « thin sp. »…). Le clavier virtuel nomme aussi les espaces insécables, qu’il laissait en blanc.

**Textes de l’interface (inventaire du 29 septembre, décisions d’Antoine du 4 octobre)**

- **Mêmes mots que le site.** Les cinq changements de l’accueil prennent les titres du site, en français et en anglais (« Symboles de programmation sur la rangée de repos », « Accents internationaux sur la touche ù »…), sous « 5 changements, 99 % des frappes préservées ». L’application se présente partout comme un « AZERTY amélioré », « gratuit et libre ». Depuis la refonte de l’accueil du 15 octobre, l’étape 1 montre le clavier et cinq notes au trait sous ce titre : les titres des cinq changements n’y sont plus affichés.
- **Notation des raccourcis.** Espacée dans les phrases (« Ctrl + Maj + Verr. Maj. »), collée seulement dans la colonne des raccourcis des menus.
- **Typographie.** Espaces insécables (U+00A0) devant les signes doubles et dans « 99 % », « 1 min », « 23 h 59 ».
- **Textes des exercices du tutoriel (décision d’Antoine du 6 octobre).** Les exercices 2 à 6 prennent les textes choisis le 29 septembre : « ÇA GÈLE À MONTRÉAL, PAS À ABIDJAN ! », « contact@exemple.com », « « Un chef-d’œuvre ! » — Maman », `if (a || b) { t[0] = "\n"; }` et « María et Niccolò arrivent à São Paulo. ». Depuis le 20 octobre, ces textes se tapent dans Leçons › Prise en main, avec les consignes et le clavier des Leçons ; l’espace ordinaire et l’apostrophe droite y sont acceptées (voir « Accueil et exercices »). Changer un texte efface la réussite déjà enregistrée de cet exercice dans la Prise en main des Leçons ; l’accueil, qui compte par rang, ne se rouvre pas.
- **Reste de l’inventaire.** Menu, bulles, Paramètres, clavier virtuel, recherche, démarrage, statistiques, Leçons et tutoriel reformulés ; boutons des Paramètres qui disent ce qu’ils réinitialisent ; message d’erreur fatale qui dit que l’application se ferme et où le détail est enregistré ; titre des Couches « Taper plusieurs caractères d’une autre couche ».
- **Mise en page.** Le titre d’une carte de l’accueil passe à la ligne au lieu d’être coupé, et l’accueil gagne 27 px de haut. Les boutons d’effacement des statistiques des Leçons prennent la largeur de leur texte. Les textes colorés de l’accueil et des Paramètres ne coupent plus une ligne sur une espace insécable : « mortes. » restait seul. Témoin `ColoredRunsWrapTests`. Depuis la refonte du 15 octobre, l’accueil mesure 720 × 540 à 100 %.
- **Outillage.** Les tests et les bancs de capture n’affichent plus leurs fenêtres à l’écran (rendu identique au pixel), et `AZERTY_CAPTURE_ONLY` limite un banc aux fenêtres demandées.

**Leçons : une seule surface de frappe (audit visuel du 28 septembre, décisions d’Antoine des 28 et 29 septembre)**

- **La ligne à taper se colore à mesure de la frappe.** Le modèle et la zone de saisie ne font plus qu’une ligne, en Segoe UI Variable demi-gras (Segoe UI sur Windows 10), en espacement naturel. Une faute s’écrit en rouge, soulignée, avec le caractère attendu rappelé dessous. Aucune barre de curseur : la lettre à taper est soulignée, sur 6 px au moins pour i, l ou l’apostrophe. Le mode Libre prend la même police (Consolas retirée).
- **Clavier.** Tab parcourt la ligne, puis les boutons, puis revient à la ligne ; une lettre, un retour arrière ou un clic y ramènent le focus, et un cadre accent montre quand elle l’a. Dans les Paramètres et le récapitulatif, Tab ne parcourt que les boutons, comme avant.
- **Loupe, Narrateur, NVDA.** La fenêtre expose la ligne à l’UI Automation : un champ « Texte à taper » (« Écriture libre » en mode Libre) avec son texte, son curseur et la place de chaque caractère (TextPattern et TextPattern2), et des événements à chaque frappe ; il donne en aide le titre de la leçon et la consigne. Un caret système caché suit aussi la lettre à taper. Les boutons, les modules et leçons de la barre latérale et les interrupteurs des Paramètres deviennent des éléments nommés, activables, que le focus suit à Tab : Narrateur les annonçait vides. Témoins : `LeconsSurfaceTests`, `LeconsAutomationTests` (dont des clients UIA réels), 46 mutations, 46 rouges.

**Correctifs de l’audit du 25 septembre (suite)**

Les lots de simplicité de l’audit du 25 septembre (rapport `docs/audit-2026-09-25-v1.3.0-simplicite/rapport.md`), tous faits dans la 1.3.0 sur décision d’Antoine des 25 et 26 septembre, et deux correctifs des Paramètres décidés le 26.

- **Paramètres : un refus s’affiche en rouge (décision d’Antoine du 2026-09-26).** La couleur de la ligne de validation ne suivait que la validité des deux raccourcis : « Mode jeu » refusé sortait en vert, et un raccourci resté invalide teintait en rouge le message d’un autre geste. Elle ne dépend plus que du message : rouge pour les trois refus (raccourci réservé, raccourci déjà pris, Mode jeu refusé), vert sinon. Témoin `SettingsValidationColorTests`, 3 mutations, 3 rouges.
- **Paramètres : un message long passe à la ligne (décision d’Antoine du 2026-09-26).** La ligne de validation n’avait qu’une ligne de haut : en français, le refus du Mode jeu s’arrêtait sur « …ou de connexion à ». Sa hauteur est mesurée sur le texte affiché, pour l’onglet affiché seulement ; la taille de la fenêtre reste calculée sur une ligne. Témoin `ValidationNeedsRelayout`, 2 mutations, 2 rouges.
- **Paramètres : les messages des onglets Applications et Langue s’affichent.** App ajoutée, retirée ou refusée, fenêtre réinitialisée : ces messages ne s’affichaient jamais. Un message s’efface désormais quand on change d’onglet. L’audit du 24 septembre avait reporté ce point en 1.3.1 ; il est fait ici.
- **Durée de pause : un fond clair.** La fenêtre s’ouvrait sur un fond noir, sous des étiquettes grises (vu par Antoine le 2026-09-26) : sa classe n’avait aucun pinceau et elle ne peignait pas son fond. Elle prend le fond des autres fenêtres à contrôles (#DDDDDD, `LightTheme.Background`), et ses étiquettes s’y posent en transparence, comme dans les Couches. Le banc de capture noircit désormais la zone cliente avant de photographier, pour qu’un fond non effacé se voie.
- **Leçons.** Les frappes tapées juste après la fin d’une ligne ne sont plus perdues, et la pause de 300 ms disparaît. En frappe très rapide, deux touches sont validées dans l’ordre (report de `1911581` depuis `main`). Une frappe tapée ailleurs n’est plus prise pour la première de l’exercice, et le repeint ne reconstruit plus 62 infobulles.
- **Recherche.** Comparaison ordinale, environ 8 fois plus rapide, classement inchangé sur 1 105 requêtes (`SearchRankingTests`). La fenêtre reste sur l’écran où elle s’est ouverte.
- **Réglages.** `config.json` s’écrit une fois par geste, en arrière-plan : une écriture au lieu de 3 à 31, et aucune pendant le redimensionnement du clavier virtuel.
- **Fichier de réglages ou de progression illisible.** Il est mis de côté en `.illisible-<date>`, l’application repart de zéro et le signale une seule fois. C’est la quarantaine que proposait l’audit du 24 septembre, qui avait reporté en 1.3.1 le blocage sur un `config.json` illisible.
- **Zone de notification.** L’infobulle n’est renvoyée que si son texte change.
- **Moteur.** Le rappel du hook n’alloue presque plus : de 680–2 128 à 72–248 octets par frappe (banc NativeAOT), comportement inchangé.
- **Sollicitation d’avis, sans changement de comportement (lot 7, A-02 et A-13).** L’état persistant se lit d’un bloc (`ReviewState.Load`, mêmes clés, mêmes écritures) et la décision de la notification devient une seule fonction pure, `ReviewPromptGate.ShouldShowNotification`. Le plafond de deux essais, les seuils et le silence de 48 h après une erreur n’ont plus qu’une source ; `ReviewSharePrompt` les emprunte au lieu de lire `TrayApplication`. Gardes, cible, séances de Leçons et Défi masqué sont inchangés. Les commentaires décrochés de leur membre ou périmés sont recollés et corrigés (« l’avis J+7 » devient l’avis du jour). 37 témoins de caractérisation posés avant le regroupement, 8 témoins purs de plus ; 30 mutations, 30 rouges.
- **Socle de fenêtre commun (lot 8, X-01, F-01, F-10, F-14, F-15, V-16).** Les 14 fenêtres passent par `NativeWindow` (classe, placement, DPI) ; À propos, Statistiques et Accueil partagent `LinkBehavior`, six fenêtres partagent `PaintBuffer` (`EndPaint` passe même si le dessin lève), et la palette claire se déclare une fois, dans `LightTheme`. Une seule fabrique d’icône du logo, et les doublons d’interop avec le moteur disparaissent (M-08, X-02, A-19). Au total, −154 lignes nettes de produit. `RegisterClassExW` est vérifié : sur l’erreur 1410 (classe déjà enregistrée), la classe est désenregistrée puis enregistrée de nouveau ; si Windows refuse encore, l’échec est journalisé et la fenêtre ne s’ouvre pas, au lieu de repartir sur l’ancienne procédure. Rendu inchangé : 184 images identiques au banc. Seul écart de placement : une fenêtre plus grande que la zone de travail part de son coin au lieu d’avoir sa barre de titre hors de l’écran. 32 mutations, 32 rouges.
- **Exercices : le bouton reste dans la fenêtre (lot 9).** Sur un écran dont l’échelle diffère de celle de Windows, « Quitter les exercices » sortait du bord : la branche DPI du tutoriel ne replaçait pas ses contrôles ; corrigé alors. Sans objet depuis le 20 octobre : la fenêtre d’exercices et son bouton sont supprimés (« Passer pour l’instant » et « Terminer » sont ceux des Leçons, voir « Accueil et exercices »).
- **Exercices : un seul rendu du clavier (lot 9, L-01, L-02, L-04, L-09, L-12).** Le tutoriel dessinait son clavier par `KeyboardRenderer` (profil de l’accueil, surlignages `KeyHighlight` aux couleurs actuelles) au lieu de sa propre copie. Le guidage vers la touche suivante et la saisie positionnelle ne sont plus écrits qu’une fois pour le tutoriel et les Leçons, la page affichée devient un état nommé, et les six exercices n’existent plus qu’en un exemplaire, avec les mêmes clés de progression. −761 lignes nettes de produit. Deux écarts visibles validés sur images par Antoine le 2026-09-26 : le cadre des touches suit celui du moteur (1 px au plus, et la forme d’Entrée) ; quand une touche morte est armée, le clavier montre ce que donne chaque touche avec les touches tenues, Alt Gr compris, comme dans les Leçons. Le « ◌ » barré de l’exercice 6 est conservé. Témoins et mutations : 32 sur 32 rouges. Depuis le 20 octobre, la fenêtre d’exercices et son clavier sont supprimés : le parcours se joue dans les Leçons, avec leur clavier papier (voir « Accueil et exercices »).
- **Interne.** Environ 470 lignes de code mort retirées, avec les replis « Windows 8.1 » inatteignables. `character-index.json` n’est plus lu qu’une fois par session, par un index partagé (`CharacterIndex`) ; la recherche ne le charge plus au démarrage. Paramètres : mise en page par onglet, contrôles déclarés une seule fois, mesures de texte gardées.
- **Outillage.** Banc de capture des fenêtres, comparateur `scripts/compare-captures.py` et workflow « Captures des fenêtres », lancé à la main sur un commit, une branche ou un tag.

**Correctifs de l’audit du 25 septembre (décisions d’Antoine, rapport `docs/audit-2026-09-25-v1.3.0-simplicite/rapport.md`)**

- Accueil : Échap ferme aussi l’accueil quand un lien de l’étape 3 a le focus. Il ne faisait rien, alors qu’À propos et Mes statistiques le faisaient déjà. Même sortie que la croix, avec la même règle pour les cases de l’étape 3.
- Recherche : un clic dans le bas d’une ligne de résultat insère bien le caractère de cette ligne. Le calcul du clic ignorait les séparateurs de 1 px, si bien que les derniers pixels de chaque ligne visaient la suivante. Témoin : `SearchResultListTests`.
- Recherche : quand plus de 20 caractères correspondent, le pied de liste dit « 20 sur 98 résultats » au lieu de « 20 résultats ».
- Recherche, en anglais : dans la méthode de saisie, « Shift » et « then » prennent les couleurs de « Maj » et « puis » en français. Elles étaient peintes comme des touches.
- Statistiques : un `usage-stats.json` présent mais illisible au lancement (verrou d’un antivirus ou d’une sauvegarde, droits) n’est plus écrasé par des compteurs repartis de zéro ; le lancement suivant le relit. Un fichier corrompu repart de zéro, comme avant. Témoin : `UsageStatsReadFailureTests`.

**Correctifs de l’audit du 24 septembre (décisions d’Antoine, rapport `docs/audit-2026-09-24-v1.3.0-bugs/rapport.md`)**

- Frappe : un caractère Unicode envoyé par un autre logiciel (VK_PACKET : Espanso, AutoHotkey `SendText`, gestionnaire de mots de passe, dictée, session RDP) n’est plus jamais remappé. Depuis `ade118f`, sur un PC où tourne un service de prise en main à distance, « (3) » sortait « ´.@ ». Témoin : `UnicodePacketTests`.
- Accueil : fermer par la croix, Échap ou Alt+F4 à l’étape 3 n’applique plus la case « Lancer au démarrage de Windows » cochée par défaut ; seul le bouton final l’applique, ou une case que l’utilisateur a lui-même modifiée. Même règle pour « Ne plus afficher ». Témoin : `OnboardingCloseDecisionTests`.
- Relancer AZERTY Global depuis le menu Démarrer quand il tourne déjà rouvre l’accueil s’il n’est pas activé, sinon affiche la bulle d’état. Une activation de notification reste silencieuse.
- Sollicitation d’avis : le premier essai ne part plus jamais du démarrage ni de la fermeture de l’accueil, seulement après une vraie frappe suivie de 15 s de silence. Une installation qui migre avec des statistiques existantes attend en plus le lendemain du premier lancement de cette version. Témoins : `ReviewPromptFirstAttemptTests`.
- Avant tout accord, l’app n’annonce plus de suspension de compatibilité (ni bulle, ni icône « suspendu », ni ligne dans error.log) ; le suivi continue, pour qu’une activation dans un jeu anti-triche reste suspendue.
- Recherche ouverte depuis le menu de l’icône : la barre des tâches n’est plus prise pour cible ; sans application valide, le caractère est copié avec notification.
- Leçons : à 150 et 175 % sur un écran 1080p, la fenêtre plafonnée à l’écran réduit aussi son contenu ; le clavier dessiné ne recouvre plus la ligne à taper ni la saisie (confirmé par le calcul, à vérifier à l’écran).
- Exercices : un Tab accidentel suivi d’une espace ne ferme plus le tutoriel ; un caractère tapé sur un bouton d’en-tête revient à l’exercice, Entrée reste l’activation clavier. Sans objet depuis le 20 octobre : la fenêtre d’exercices est supprimée.
- Fenêtre Pause : « Quitter » pendant qu’elle est ouverte ferme bien l’application (le WM_QUIT est retransmis).
- Textes : « Couches maintenables » devient « Couches verrouillables » (“Lockable layers”) ; l’erreur de démarrage renvoie vers contact@azerty.global et non vers la page de dons ; la recherche « insère » ; vouvoiement du Défi ; « anti-triche », « mots/min », « 12 s », « avant l’ouverture de session », « Verr. Maj. » harmonisé, boutons des Leçons en français.
- Fiche Store : Nouveautés ramenées sous 1 500 caractères, notes de certification réécrites en anglais avec une procédure de test, description alignée FR/EN.
- Défi du jour masqué jusqu’en 1.4.0, où il reviendra revu (décision d’Antoine du 2026-09-24 ; réactivé dès la 1.3.0 le 7 octobre, voir « Défi du jour et Leçons ») : plus d’entrée dans « Apprendre ▸ », qui garde Leçons et Revoir l’accueil ; plus de module dans les Leçons ; plus d’annonce unique ni de rappel d’entraînement, ce rappel n’ouvrant que le Défi ; plus de case d’opt-in dans l’accueil ni dans les Paramètres ; plus de section dans « Mes statistiques ». Un seul interrupteur, `DailyChallenge.Enabled`. Le code reste ; les données enregistrées (records, séquence, opt-in, annonce) ne sont ni effacées ni migrées. Témoins : `DefiDuJourMasqueTests`.
- Sollicitation d’avis : jamais pendant une séance de Leçons ou le tutoriel de l’accueil, ni dans les 10 minutes qui suivent sa fermeture (décision d’Antoine du 2026-09-24). Ensuite, il faut une frappe hors exercice suivie des 15 s de silence. Les frappes des Leçons comptent toujours dans les statistiques et peuvent armer le seuil des 20 caractères enrichis, mais ne suffisent plus à déclencher la demande. La même garde vaut pour le partage d’un résultat. Témoins : `AvisApresSeanceTests`.
- Consoles de machines virtuelles et bureaux à distance : l’app se suspend aussi quand l’une d’elles est au premier plan, comme pour une connexion à distance. Sont concernés Hyper-V (`vmconnect.exe`), Windows Sandbox, VMware Workstation et Player, la fenêtre d’une VM VirtualBox, Citrix Workspace et Desktop Viewer, VMware Horizon. Ces consoles transmettent des scan codes à l’invité, qui a sa propre disposition ; un caractère injecté y devenait la touche de même code (« . » reçu comme C, mesuré dans Windows Sandbox). Les gestionnaires (VirtualBox, `vmware-vmx.exe`, `vmms.exe`) restent remappés. Témoins : `GameRegistryTests`.
- Reportés en 1.3.1 : `config.json` illisible qui bloque toute sauvegarde, Verr. Maj. tenu, raccourci Ctrl+Maj+Verr. Maj. exécuté dans le hook, consoles de VM absentes des hôtes distants, messages des onglets Applications et Langue, manifeste sans texte anglais. Faits depuis dans la 1.3.0 : `config.json` illisible (lot 4), messages des onglets (lot 6), voir la suite de l’audit du 25 septembre, et consoles de VM (12 octobre, puce précédente).

**Correctifs de la recette du 23 et du 24 septembre (décisions d’Antoine)**

- Accueil : « Lancer au démarrage de Windows » est proposée **cochée** à l’étape 3. Elle n’est appliquée qu’à la validation de cette étape, après activation. Un refus dans les paramètres Windows la laisse décochée. Décocher la case proposée compte comme un choix et éteint la relance.
- Clavier affiché (Leçons, exercices, clavier virtuel) : en anglais, les touches se lisent « Enter », « Caps Lock », « Shift » et « Space ». Le clavier virtuel se redessine au changement de langue.
- Zone de notification : l’icône est grise tant que l’app n’est pas activée, dès le démarrage. Elle était bleue alors que l’infobulle disait « Désactivé ».
- Paramètres : la fenêtre garde la taille de l’onglet Général, quel que soit l’onglet affiché.
- Prise en main à distance : sur un PC piloté à distance par Parsec, TeamViewer ou Bureau à distance Chrome, AZERTY Global remappe de nouveau les frappes reçues, une seule fois, et les exercices les reçoivent. Côté machine qui se connecte, l’app reste suspendue quand le logiciel distant est au premier plan. Depuis AG130-07 (21/09), ces frappes injectées étaient ignorées. Depuis l’audit du 30 octobre (M1, décision d’Antoine), il faut une session ouverte : un service installé qui tourne seul (TeamViewer, AnyDesk, Parsec, Chrome) ne suffit plus, et l’auto-saisie de KeePass ou Bitwarden sort intacte. Signaux : `TeamViewer_Desktop.exe`, `remoting_desktop.exe` et, faute de signal de session connu pour Parsec, `parsecd.exe` dans la session de l’utilisateur. Limites connues : tant que l’app Parsec est ouverte, l’auto-saisie, le clavier visuel et AutoHotkey sont aussi remappés ; AnyDesk et RustDesk n’ont aucun signal de session, leurs frappes distantes ne sont plus remappées ; la session est vue en 5 s au plus. Témoins : `GameRegistryTests` (`FindActiveRemoteSession`), `ForeignInjectionTests` (service seul, session ouverte).

**Menu de la zone de notification — cinq blocs puis douze lignes (décisions du 2026-09-02 et du 2026-09-19)**

- Portage de la décision S2 : le menu est réordonné, et l’entrée unique à suffixe ✓ des couches maintenables devient un sous-menu « Couches ▸ » de trois entrées cochables — grec, cyrillique, scientifique.
- Les blocs séparés par un trait sont **cinq** : état, outils, apprendre, réglages et infos, puis un dernier qui porte la langue et « Quitter ». Cette ligne en annonçait quatre jusqu’au 2026-09-22 — c’est le compte de la décision S2, pas celui du menu construit (R17 de la revue de code du 2026-09-21, relevé dans `TrayApplication.ShowContextMenu`). Le menu n’a pas bougé ; seule sa description était fausse.
- Cocher une couche alors que l’interrupteur principal `maintainableLayersEnabled` est éteint l’allume ; décocher la dernière couche active l’éteint. Sans cette règle, un clic sur une couche ne produit rien de visible sur une installation neuve, puisque l’interrupteur vaut `false` par défaut. La décision S2-3 ne tranchait pas ce point.
- Le menu S2 mesurait dix-huit lignes, jugées encore trop longues en VM. « Apprendre ▸ » replie Leçons, Défi du jour et Revoir l’accueil ; « À propos et aide ▸ » replie Confidentialité et sécurité, Ressources, Retours et soutien, Noter sur le Store et À propos. Dix-huit lignes deviennent douze, **rien n’est retiré**. Le Défi du jour perd la visibilité immédiate que lui donnait la décision du 2026-08-16 : arbitrage assumé. Défi masqué en 1.3.0 : le sous-menu livré garde Leçons et Revoir l’accueil (voir « Correctifs de l’audit du 24 septembre »). Depuis la réactivation du 7 octobre, le Défi du jour y revient (voir « Défi du jour et Leçons »).
- ⚠️ Aucun test ne verrouille la structure du menu — `ShowContextMenu` appelle Win32 directement. La vérification est visuelle, en VM. Depuis le 2026-09-24, seules les entrées de « Apprendre ▸ » suivent une liste testée (`LearnMenuEntries`).

**Sollicitation d’avis — rattrapage de la base 1.1.0 (décision d’Antoine du 2026-09-20)**

- Le drapeau hérité `reviewPromptDone` ne vaut plus une sollicitation consommée. Une installation qui migre depuis la 1.1.0 repart avec ses **deux essais entiers**, au lieu d’un seul comme le prévoyait la règle de migration de la 1.2.0.
- Motif mesuré : la sollicitation de la 1.1.0 vivait dans le `else` du test d’affichage de l’accueil, donc une partie des installations n’a **jamais** été sollicitée ; et quand elle l’était, le tirage 50/50 l’envoyait une fois sur deux vers la page de feedback privée au lieu de la fiche Store. Un `reviewPromptDone` à true ne prouve donc pas qu’une note ait été demandée. Snapshot Store du 2026-09-02 : **0 notation sur 394 utilisateurs actifs** en juillet 2026, et 3 notes uniques hors celle de l’auteur depuis mars.
- ⚠️ Contrepartie assumée : l’utilisateur de la 1.1.0 qui a cliqué sa sollicitation et déposé sa note est **indistinguable** de celui qui l’a ignorée — la 1.1.0 n’écrit pas `reviewPromptClicked`, ce champ naît en 1.2.0. Il sera re-sollicité une fois. Les garde-fous ordinaires tiennent : plafond de deux essais sur la vie de l’installation, planchers de 3 puis 10 jours d’usage distincts, une sollicitation par jour au plus, silence de 48 heures après une erreur journalisée.
- Témoin : `ReviewPromptCount_LegacyDoneFlagNoLongerConsumesAnAttempt` attend 0 là où l’ancienne ligne rendait 1 — remettre le repli rougit ce test et lui seul. Un second test prouve que `reviewPromptClicked` reste lu.
- La priorité de la sollicitation sur le rappel du Défi du jour **survit désormais au redémarrage** : le champ en mémoire qui la portait est mort, l’état se relit sur disque. Sans ce correctif, un redémarrage laissait le rappel d’entraînement passer devant la sollicitation le même soir. Garde inerte tant que le Défi et son rappel étaient masqués (voir « Correctifs de l’audit du 24 septembre ») ; active depuis la réactivation du 7 octobre.
- Le premier essai ne se déclenche plus sur un plancher de jours d’usage mais sur l’usage réel de la disposition (décision d’Antoine du 2026-09-21) : vingt caractères qu’un AZERTY traditionnel ne donne pas, puis quinze secondes sans frappe, pour ne pas couper une phrase en cours. Le second essai garde ses planchers de 10 jours d’usage et de 7 jours d’écart, et le chemin du partage est inchangé. Onze témoins, chaque cas négatif doublé de sa réciproque.

**Correctifs isolés repris de `main`**

- `RepositoryUrl` pointait encore le compte personnel `AZERTYGlobal` au lieu de `AMCF-asso` ; la constante part dans le binaire Store.
- `src/lessons.json` reprend le module « course aux 30 millions » du site. Cela répare le job CI `provenance`, qui échouait parce que la copie embarquée avait dérivé de son original canonique `tester/lessons.json` — vérifié : `check-layout-provenance.py` rend 0, les 3 copies sont identiques.
- ⛔ Le reste de l’écart avec `main` n’est **pas** portable : 95 fichiers et ~17 800 insertions, qui sont la refonte graphique CH0-CH4b, c’est-à-dire la 2.0.0. Les quick wins QW-3 et QW-5 n’existent nulle part — le chantier CH5 n’a jamais été ouvert.

**Compatibilité — fin d’une suspension déclenchée par le shell Windows**

- Ouvrir la zone de notification ou cliquer la barre des tâches suffisait à suspendre le remapping, avec une bulle « suspendu par précaution » qui recouvrait l’icône de l’application — donc le seul geste prévu pour quitter. Six occurrences journalisées en trois minutes dans la VM le 2026-09-19.
- Cause établie : `explorer.exe` passe au premier plan, la fenêtre bascule vers le volet `ShellExperienceHost` entre les deux `GetForegroundWindow()` d’un même `Recompute`, et la branche de course fabriquait une identité inconnue. Faux positif sur le shell Windows, au geste le plus banal qui soit.
- Seul un suivi réellement indisponible (`IsTrackingAvailable` faux) suspend désormais. La sécurité de frappe est inchangée : `GetEmitContext()` recontrôle la fenêtre à chaque émission et refuse d’émettre dès qu’elle a bougé — c’est cette garde qui compte, pas la suspension.
- Deux tests neufs dans `src/TypingEngine.Windows.Tests/ShellRaceSuspensionTests.cs`, témoin de mutation passé : l’ancienne ligne remise, un seul rouge et le bon.
- Trace de compatibilité enrichie : mode, motif, `hasFg`, `pid` et `tracking`, émise aussi quand seul le motif change.

**Compatibilité et fenêtres — les trois écarts relevés en VM le 2026-09-19**

- Écart 7 — après un Alt+Tab, la fenêtre d’arrivée n’émet pas toujours `EVENT_SYSTEM_FOREGROUND` : l’instantané restait figé sur le sélecteur de tâches et toute émission était refusée, donc la frappe sortait en AZERTY traditionnel. Ajout des événements `SWITCHSTART` et `SWITCHEND`, d’une propriété `IsSnapshotStale` et d’un chien de garde de 250 ms côté hôte, qui ne recalcule que sur un instantané réellement périmé. Trois témoins neufs, vérifiés par mutation.
- Écart 8 — une application marquée « désactivée par l’utilisateur » tombait dans l’inertie totale prévue pour l’anti-cheat : Ctrl+Maj+W atteignait l’application, qui y lisait Ctrl+W et fermait sa fenêtre. Les raccourcis sont réarmés pour le seul motif `UserOverride` ; le remapping reste éteint, et l’inertie totale tient toujours pour l’anti-cheat, l’accès distant et le premier plan inconnu.
- Écart 8, complément du 2026-09-21 (AG130-06) — le correctif ci-dessus n’avait que deux branches, celle qui entre en suspension et celle qui en sort. Passer **directement** d’une application désactivée par l’utilisateur à un jeu anti-cheat, ou l’inverse, ne rappelait donc rien : les raccourcis gardaient l’état de l’application précédente, et Ctrl+Maj+W pouvait ouvrir une fenêtre sous anti-cheat. La transition se classe désormais sur le **motif** de suspension et pas seulement sur le mode ; `ClassifySuspensionTransition` et `ShouldDetectShortcutsWhileBlocked` sont des fonctions pures, 24 témoins.
- Écart 4 — la fenêtre Paramètres se dimensionnait sur deux constantes et dépassait la zone de travail en 1366×768 à 150 %, rendant le troisième bouton radio inatteignable. Elle mesure désormais son contenu, se plafonne à la zone de travail et défile.

**Accueil — le chiffre public porte sur les frappes**

- « 99 % de vos habitudes préservées » devient « 99 % de vos frappes préservées », en français comme en anglais (`habits` → `keystrokes`). Relevé par Antoine en VM sur le paquet 1.3.0.0 : la mesure porte sur les frappes, « habitudes » promettait plus large que ce qui est mesuré.

**Les cinq constats mineurs de la revue de code (R13 à R17, 2026-09-22)**

Le tableau de la revue du 2026-09-21 est soldé : R1 à R5 et R8 à R12 étaient corrigés, R6 reformulé et R7 reporté en 1.3.1. Ces cinq-là fermaient la liste.

- **Touche morte abandonnée au changement d’application (R13).** L’arbitrage écrit en 1.3.0 ne couvrait que les suspensions imposées — anti-triche, accès distant, premier plan inconnu. Un Alt+Tab d’un traitement de texte vers un navigateur ne suspend rien : la touche morte en attente survivait, et l’accent surgissait sur une lettre tapée bien plus tard, dans une autre application. Même symptôme que l’écart 5, cible ordinaire. ⛔ Ce qui décide est l’identité de la dernière **application**, jamais celle du premier plan courant : un clic sur la barre des tâches, le sélecteur Alt+Tab et nos propres fenêtres changent le premier plan sans changer d’application, et ne détruisent rien. Quinze témoins, mutation jouée — la décision neutralisée fait rougir quatre tests, et eux seuls.
- **Plus de rafale de bulles au passage par le shell (R15).** Le sélecteur de tâches appartient à `explorer.exe` et se résout en `Default` : un Alt+Tab entre deux applications suspendues produisait une sortie de suspension puis une entrée, soit deux bulles par bascule — dont une qui ignore le réglage des notifications. Un aller-retour par la barre des tâches, sans changer d’application du tout, en produisait autant. Deux règles dans une seule fonction pure : rien ne s’annonce tant que le premier plan est une surface éphémère du shell, et une fois le premier plan posé, l’annonce ne part que si elle dit autre chose que la précédente. Ce qui est dû reste dû — sortir vraiment d’un jeu annonce toujours la reprise. ⛔ Seules les bulles passent par là : le hook, l’icône, l’infobulle et les raccourcis suivent le premier plan réel sans délai. Sept témoins.
- **« Donner mon avis » emporte la version, comme « Signaler un bug » (R16).** Les quatre entrées de retour — menu du tray, sollicitation d’avis, fenêtre de statistiques, accueil — ouvraient un `/feedback` nu. Un retour sans version ne se rattache à aucun binaire, alors que la 1.1.0, la 1.2.0 et la 1.3.0 coexistent dans le parc. Un seul corps désormais pour les cinq liens, pour que l’oubli ne puisse plus porter sur une branche ; le paramètre `source=app-notification` de la sollicitation est conservé tel quel, le site le lit depuis la 1.2.0. Cinq témoins.
- **R14 — rien à corriger, une attente de recette à réécrire.** Le geste 8 supposait qu’une fenêtre élevée se classe en « premier plan inconnu ». Elle ne s’y classe pas : `OpenProcess(QUERY_LIMITED_INFORMATION)` réussit à travers l’élévation, le nom du processus est lu, le mode vaut `Default`. C’est le comportement voulu — VM-13 du 19/09 a mesuré que le remappage traverse une fenêtre élevée, et suspendre y casserait la frappe dans un terminal administrateur. Seul `EnumProcessModules` échoue en silence, ce qui prive la détection automatique de jeu de sa voie « modules » sur un processus élevé ; la détection par nom tient. L’attente du geste 8 est corrigée dans la recette.
- **R17 — le menu compte cinq blocs, pas quatre.** Le menu n’a pas bougé ; c’est cette page qui reprenait le compte de la décision S2 au lieu de celui du menu construit. Corrigé ci-dessus.

**Deux témoins creux réparés (§ 3.3 et § 3.4 de la revue)**

- `MockWin32Api.ToUnicodeEx` rendait 1 en toutes circonstances : `IsDeadKeyOnLayout` ne pouvait **jamais** valoir vrai sous test, et le repli Alt+code des touches mortes natives — « ^ », « ¨ », « ~ », « ` » sur un AZERTY traditionnel, geste 19 — n’avait aucune couverture dans sa branche utile. Le mock sait désormais déclarer des touches mortes natives ; quatre témoins jouent les deux côtés de la décision, cache compris.
- ⚠️ Les deux témoins de pause volontaire de `DeadKeyWhileSuspendedTests` éprouvent une branche que la production n’atteint pas : une pause met `KeyboardHook.PassThroughAll` à vrai, et le hook est le seul appelant de `ProcessKey`. La garde reste, défensive, mais elle ne décrit pas ce que vit l’utilisateur ; la limite est désormais écrite dans le fichier, avec le pointeur vers `PauseResumeDeadKeyTests`, qui tient la vraie couture depuis R4.

**Correctifs de l’audit du 2026-09-20**

L’audit complet du candidat 1.3.0 a rendu 52 constats, dont 4 bloquants (`docs/audit-2026-09-20-v1.3.0/rapport.md`). Onze sont corrigés dans cette version, chacun avec des témoins prouvés par mutation ; les autres sont mineurs ou reportés en 1.3.1.

- **Mode jeu, caractères perdus (écart 5, AG130-08).** Alt Gr était détecté comme RAlt+LCtrl mais émis comme un `VK_RMENU` nu, sans bit étendu ni scan code : la table `ModifierScanCode` couvre les six modificateurs et les douze émissions passent par elle. Et une touche morte en attente n’est plus perdue quand le contexte d’émission devient indisponible : elle est relâchée sur une pause volontaire, abandonnée sur une suspension de premier plan, puisque l’utilisateur a changé d’application.
- **Perte silencieuse à l’émission (AG130-09).** `SendInput` est déclaré avec `SetLastError`, et un lot refusé en entier n’est plus perdu sans trace alors que la touche physique a déjà été bloquée. `KeyMapper.SendInputs` devient le point de passage unique des sept sites d’émission, compte les refus et les journalise, le premier d’une série puis un sur cinquante.
- **Limite du diagnostic UIPI.** Un retour nul de `SendInput` est compté comme un refus. La valeur de retour et `GetLastError` ne permettent toutefois pas d’en attribuer la cause à UIPI : le journal indique un échec d’émission, sans prétendre identifier ce mécanisme. Un envoi accepté ne garantit pas davantage que l’application cible l’ait traité. La reprise des frappes refusées reste reportée en 1.3.1. Référence : [documentation Microsoft de SendInput](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput#return-value).
- **Hook décroché (AG130-10).** Windows retire silencieusement un hook bas niveau dont le rappel dépasse `LowLevelHooksTimeout`, et l’application réinstallait à l’aveugle toutes les 60 s, sans rien dire. Le dernier rappel est horodaté et une sonde de 2 s le compare aux frappes réellement vues : détection en 4 s environ, avec une ligne de journal.
- **Frappes injectées par un tiers (AG130-07).** `LLKHF_INJECTED` est lu : ce qu’injecte un autre programme — outil d’automatisation, clavier visuel de Windows, outil d’accessibilité — passe sans être remappé. Un programme qui injecte du texte connaît déjà le caractère qu’il envoie, et le clavier visuel affiche la disposition native : remapper son clic ferait mentir ses propres étiquettes.
- **Configuration (AG130-11).** Les clés inconnues gardent leur forme au lieu d’être réécrites en chaîne ; le fichier temporaire de sauvegarde porte le PID ; le mutex d’instance unique devient global. Conséquence assumée : une seconde session du même compte, bureau à distance et console ouverts en même temps, refuse de démarrer et le dit, au lieu d’écrire dans les mêmes fichiers avec le dernier écrivain gagnant.
- **Navigation clavier (AG130-40).** La boucle de messages n’appelait ni `IsDialogMessageW` ni `TranslateAcceleratorW` : les `WS_TABSTOP` étaient inertes et Entrée n’activait pas le bouton par défaut. Cinq fenêtres à contrôles s’inscrivent désormais explicitement. Les surfaces de frappe — Leçons, module d’apprentissage — en restent dehors, Tab et Entrée y étant des caractères à taper.
- **Navigation clavier, suite (revue de code du 2026-09-21, R1, R2, R5).** Trois défauts que la relecture statique du code a trouvés derrière AG130-40, aucun test de fenêtre ne pouvant les voir. La bande d’onglets de Paramètres portait `TCS_FOCUSNEVER` : au clavier seul, « Applications » et « Langue » étaient hors d’atteinte, donc la liste d’apps suspendues, les trois modes de compatibilité et le choix de langue aussi ; elle est désormais un arrêt de tabulation ordinaire, les flèches changent d’onglet. Les liens d’À propos et de Statistiques répondaient `DLGC_WANTALLKEYS` sans exception, ce qui vaut `DLGC_WANTMESSAGE` : une fois le focus sur un lien, Tab et Maj+Tab n’en sortaient plus (piège clavier, WCAG 2.1.2) ; Tab est rendu à `IsDialogMessageW`, comme les cases de raccourci le faisaient déjà. Enfin `IsDialogMessageW` convertit Échap et Entrée en `WM_COMMAND(IDCANCEL | IDOK)` sans jamais les dispatcher : les gestionnaires `WM_KEYDOWN` d’Échap des trois fenêtres étaient morts. Échap ferme à nouveau Paramètres, À propos et Statistiques ; Entrée presse le bouton focalisé dans Paramètres et Statistiques, ferme ailleurs. Décisions pures dans `DialogNavigation`, 11 témoins (`DialogNavigationKeyboardTrapTests`), mutation vérifiée : sans l’exception Tab, deux rougissent. Rapport : `docs/audit-2026-09-20-v1.3.0/revue-code-2026-09-21-sans-vm.md`.
- **Suspension choisie, touche morte et saisie sécurisée (revue de code du 2026-09-21, R3, R4, R11).** Trois contradictions de plus entre ce que la 1.3.0 annonce et ce que le code fait. L’écart 8 n’était corrigé qu’à moitié : Ctrl+Maj+W était bien avalé sous « forcer la désactivation » — plus de Ctrl+W destructeur — mais la recherche de caractères ne s’ouvrait pas pour autant, `WM_APP_SEARCH` exigeant un hook actif et répondant « Désactivé » ; le drapeau `ShortcutsWhilePassThrough` était juste, son consommateur l’ignorait. La touche morte en attente, elle, était détruite à la reprise d’une pause volontaire : `StopPause` resynchronise l’état et cette resynchronisation annulait la composition, contre la doctrine écrite dans le moteur. Enfin le raccourci du clavier virtuel n’avait pas la garde « saisie sécurisée » que la recherche portait : Ctrl+Maj+Q s’affichait au-dessus d’un champ mot de passe ; les deux raccourcis partagent désormais un seul prédicat. Décisions rendues pures et testées : `SearchWhileSuspendedTests`, `PauseResumeDeadKeyTests`, `SecureInputShortcutTests`. Rapport : `docs/audit-2026-09-20-v1.3.0/revue-code-2026-09-21-sans-vm.md`.
- **Sollicitation d’avis : un refus provisoire ne brûle plus le franchissement, et le tutoriel ne peut plus arrêter le comptage (revue de code du 2026-09-21, R8, R9).** Le déclencheur du premier essai — vingt caractères enrichis puis quinze secondes de silence — désarmait son signal avant même de demander l’affichage. Franchir le seuil à neuf minutes d’usage actif suffisait donc à perdre la sollicitation pour toute la durée du processus : le plancher des dix minutes refusait, le franchissement ne se reproduisait plus, et il fallait redémarrer l’application alors qu’il aurait suffi d’attendre une minute. Le signal n’est désormais consommé que si la sollicitation est partie, ou si plus aucune n’est possible ; tout autre refus le laisse armé pour le prochain silence. Par ailleurs, le module d’apprentissage ouvre une plage de frappe non comptée pour toute sa durée de vie, refermée à sa fermeture : si son constructeur échouait après cette ouverture — création de fenêtre, fontes, contrôles — personne ne tenait l’instance, donc personne ne refermait la plage, et **plus une seule frappe n’était comptée jusqu’au redémarrage** (statistiques, séries, sollicitation d’avis). Le constructeur referme désormais la plage avant de relancer. Six témoins neufs (`ReviewSignalConsumptionTests`, `ExcludedTypingLifetimeTests`). Rapport : `docs/audit-2026-09-20-v1.3.0/revue-code-2026-09-21-sans-vm.md`. Le module d’apprentissage et `ExcludedTypingLifetimeTests` sont supprimés le 20 octobre ; la frappe du parcours reste hors statistiques (voir « Accueil et exercices »).
- **Paramètres : les onglets se traduisent, et le message de validation ne déborde plus (revue de code du 2026-09-21, R10, R12).** Changer la langue retraduisait toute la fenêtre **sauf sa bande d’onglets** : « Général / Applications / Langue » restaient en français sur une fenêtre entièrement anglaise, et réciproquement. Les libellés d’un contrôle onglet ne sont pas des textes de fenêtre : ils ne se réécrivent qu’avec un message dédié, que la fonction de retraduction n’envoyait nulle part. Dans la même fenêtre, un message de validation long — par exemple après une réinitialisation — grandissait le contenu sans que la fenêtre soit remesurée : le message débordait, le défilement ne s’armait pas, et le bas du contenu devenait inatteignable. Les deux chemins passent désormais par la même remesure que le changement de langue. ⚠️ Aucun test de fenêtre n’existe dans la suite : vérification en recette VM. Rapport : `docs/audit-2026-09-20-v1.3.0/revue-code-2026-09-21-sans-vm.md`.

- **Fenêtre Leçons (AG130-42).** Elle lisait son DPI sur le moniteur principal et ne traitait pas `WM_DPICHANGED`, seule des dix fenêtres : à 175 % sur un 1920×1080 elle demandait plus de place que l’écran n’en a. Elle suit désormais `GetDpiForWindow` et `WM_DPICHANGED`, et se plafonne à 90 % de la zone de travail.
- **Documents publics (AG130-12).** Le `README` annonçait « version 1.2.0 » et « aucun package n’a encore été produit ni soumis », trois assertions fausses ; la formule interdite « 99 % des habitudes » survivait dans trois fichiers. Le `README` entre dans le périmètre de `check-doc-versions.py`.
- **Versions des documents de parc (AG130-02).** Les sept documents surveillés déclaraient encore `version-app: 1.2.0`, ce qui faisait sortir `check-doc-versions.py` en erreur et bloquait la CI avant même de compiler. La 1.2.0 est déclarée historique.

**Accessibilité — correctifs rapides (décision d’Antoine du 2026-09-22)**

La case « testé pour l’accessibilité » de Partner Center reste décochée pour cette version. Ce lot corrige ce qui tenait en une session ; l’exposition à UI Automation des surfaces dessinées et le contraste élevé partent en 1.3.1. Détail et état : `docs/audit-2026-09-22-v1.3.0/feu-vert/accessibilite-1.3.0.md`.

- **Clavier.** La fenêtre des couches maintenables et celle du conflit de disposition répondent à Tab, Entrée et Échap ; « Passer cet exercice » s’atteint par Tab ; les boutons-icônes des Leçons montrent leur infobulle au focus clavier ; le drapeau de langue de l’accueil se tabule et s’active par Entrée ou Espace. Le focus se voit : cadre de focus sur les boutons dessinés des exercices, sur les liens de l’accueil et d’À propos, et sur le drapeau.
- **Noms lus par le Narrateur.** Le champ des heures de la Pause s’annonçait « Minutes » et celui des minutes n’avait aucun nom (mesuré) ; les champs de raccourci et la liste des apps suspendues des Paramètres, comme le champ de la Recherche, n’en avaient pas non plus. Les boutons ▲▼ de la Pause s’annoncent « Augmenter les heures », etc., en français et en anglais.
- **Mise à l’échelle.** La Pause, les couches verrouillables et l’indicateur de couche suivent le DPI de l’écran. La taille minimale des Leçons dépassait l’écran dès 175 % sur un 1920×1080 : Windows l’impose jusqu’à la création de la fenêtre (mesuré), ce qui annulait le plafond d’AG130-42. Elle est bornée à la zone de travail.
- 34 cas de test neufs sur les décisions pures, prouvés par mutation ; le reste se recette, lignes B6 à B13 de `docs/audit-2026-09-22-v1.3.0/feu-vert/recette.md`.

**Vérifié**

- Corrigé et vérifié en VM le 2026-09-19 à 13:44 : explorateur, Edge et zone de notification ouverts, `error.log` n’existe pas.
- Paquet reconstruit le 2026-09-21 à 19:17 depuis le commit `63e58e2`, sur un publish x64 et ARM64 refait le jour même : le bundle du 2026-09-20 à 17:27, auquel 28 fichiers de production étaient postérieurs, est archivé et ne doit pas être installé. Les trois suites .NET en Release rendaient alors **618 tests, 0 échec, 0 ignoré** — le chiffre de 501 qui circulait datait de l’audit et était périmé de treize commits.
- Comptage à jour au commit `4918757` (lot R13-R17 inclus), mesuré en CI le 2026-09-22 à 10:19 UTC sur la branche `ci/verif` : **695 tests, 0 échec, 0 ignoré** — 18 pour `TypingEngine.Core.Tests`, 226 pour `TypingEngine.Windows.Tests`, 451 pour `AZERTYGlobal.Tests`. ⛔ Ce comptage n’a pas pu être refait sur le poste d’Antoine : Smart App Control (`VerifiedAndReputablePolicyState = 1`) refuse de charger `AZERTY Global.dll`, **y compris en Debug**, avec `0x800711C7` — les 451 tests de la suite application y échouent tous au chargement, jamais sur une assertion. Ce n’est pas nouveau : la mesure du 2026-09-07 (CH4b) avait déjà établi que les deux configurations sont murées sur ce poste, 341 échecs sur 349 de cause unique `0x800711C7`. Seul le constat du 2026-09-02, limité à la sortie Release du composant `windows-installer`, disait moins. Ce que cette version ajoute, c’est que le blocage tient toujours au 2026-09-22. ⚠️ Il est **intermittent** : le commit `4918757` note quatre refus de suite puis une acceptation sans qu’aucune entrée n’ait changé — un run local vert ne prouve donc pas qu’il ait cessé, et un run rouge ne dit rien du code. La CI est la seule preuve stable tant que ce poste est muré.
- État au 2026-09-22 à 22:40, commit `bd33c9d` (contenu de `9350947` sur `ci/verif`), [run 35779820283](https://github.com/AMCF-asso/azerty-global-app/actions/runs/35779820283) vert : **726 tests C#** (18 / 235 / 473) et **147 tests Python**, 0 échec. Bundle attesté SHA-256 `768f13fbe9e79e98cc56009e34496916ca352f84dbf31c1350c4be6506c4250c`. BinSkim est désormais complet et bloquant ; ses alertes ont été traitées ainsi :
  - **Durcissement CET (shadow stack) sur x64** : `/CETCOMPAT` passé au linker, que le SDK NativeAOT 8 n’ajoutait pas. Mesuré dans Windows Sandbox : l’app packagée tourne avec shadow stack et CFG actifs, et rattrape normalement une exception de configuration.
  - **Quatre alertes dérogées nominativement** (Spectre, SDL, SourceLink, LTCG), seulement quand leur condition est vérifiée sur le binaire : tous les objets C/C++ concernés sont ceux, précompilés, du runtime NativeAOT et du CRT Microsoft. Détail et preuves : `docs/audit-2026-09-22-v1.3.0/feu-vert/`.
- État au 2026-09-26 à 17:48, commit `4b2ff31` (lots 1 à 8 de l’audit du 25 septembre inclus), [run 36253007288](https://github.com/AMCF-asso/azerty-global-app/actions/runs/36253007288) vert : **1 078 tests C#** (18 / 267 / 793) et **158 tests Python** (1 ignoré, faute de bundle signé), 0 échec. Aucun littéral d’identité hors `ProductIdentity`.
- ⚠️ L’étape `BinSkim hardening check` sort en 1 depuis au moins le run du 2026-09-22 à 08:30 : elle n’est pas bloquante (le job reste vert) et ce n’est **pas** une régression du lot R13-R17.
- `Verify-Release.ps1` code de sortie 0, et **WACK `OVERALL_RESULT=PASS`** sur `AZERTYGlobal-1.3.0.0.msixbundle`, rapport généré à 19:20:59. Vingt-trois tests passent ; le seul échec est `Blocked executables`, test **optionnel**, en échec pour les mêmes raisons connues qu’en 1.0.0 et 0.12.0.
- ⚠️ Ce qui n’est toujours pas fait : la recette VM des 55 gestes, la signature AMCF, et les trois points hors chemin d’empaquetage (AG130-04, AG130-34, AG130-50). Le paquet n’est **pas signé** et ne se diffuse à personne.

## Version 1.2.0 — 17 août 2026

Préparée et vérifiée dans ce dépôt ; **non encore soumise au Microsoft Store**. Remplacer cette ligne par la révision Store le jour de l'acceptation. Source réconciliée le 2026-08-15.

- Report de la base interne 1.1.2 et des fonctions 1.2.0 en développement dans le dépôt public canonique : interface bilingue, statistiques locales, défi quotidien facultatif, rappels d'entraînement et activation des notifications Store.
- Extraction du modèle de disposition, du parseur JSON et de la composition des touches mortes dans `TypingEngine.Core`, projet portable partagé et couvert par sa propre suite de tests.
- Extraction du remapping, du hook clavier, de l'injection Win32 et de la compatibilité jeux dans `TypingEngine.Windows`. L'application fournit désormais sa configuration, ses journaux et ses statistiques via `IWindowsTypingHost`.
**Sollicitation d'avis — refonte (décision du 2026-08-16)**

- La sollicitation n'est plus subordonnée à l'absence de fenêtre d'accueil : elle vivait dans le `else` du test d'affichage de l'accueil, si bien qu'une partie des utilisateurs n'était **jamais** sollicitée. La condition exacte était `showOnboardingAtStartup` **et** moins de trois étapes du module d'apprentissage terminées : garder l'accueil au démarrage ne suffisait pas, il fallait aussi ne l'avoir jamais dépassé. Elle est désormais différée à la fermeture de l'accueil, via un nouveau callback `OnboardingWindow.OnClosed`.
- Déclenchement sur les jours d'usage réels au lieu du calendrier : essai 1 à 3 jours d'usage distincts (plancher de 3 jours depuis la première frappe remappée), essai 2 à 10 jours d'usage distincts (plancher de 7 jours après l'essai 1). Le J+7 calendaire de la v1.1 sollicitait de la même façon celui qui tape tous les jours et celui qui avait installé puis oublié l'application.
- Deux essais au maximum sur toute la vie de l'installation, contre un seul auparavant. Le second est abandonné si le premier a été cliqué, ou si l'application n'a plus servi depuis plus de trois jours.
- Fin du tirage 50/50 entre la fiche Store et la page feedback : en packagé la cible est toujours le Store. Une sollicitation sur deux partait vers un canal privé alors que la note publique est le seul levier qui manque à la fiche. La page feedback ne sert plus qu'aux installations hors Store, qui n'ont pas de fiche à noter.
- Aucune sollicitation dans les 48 heures qui suivent une erreur journalisée.
- `reviewPromptDone` cède la place à `reviewPromptCount` (plafonné à deux), `reviewPromptLastShown` et `reviewPromptClicked`. Migration des installations v1.1 : un `reviewPromptDone` à true vaut un essai déjà consommé, sinon la v1.2.0 enverrait deux notifications supplémentaires à quelqu'un qui a déjà été sollicité.
- Textes distincts pour chaque essai, sans aucun chiffre d'usage : les statistiques restent affaire de la fenêtre « Mes statistiques ». Le second essai ajoute le cadre associatif que le premier laisse de côté. Aucun des deux n'annonce sa propre fin : la formule « c'est la dernière fois qu'on vous le demande », prévue le 16 août pour lever la crainte du harcèlement, a été retirée le 18 août au premier smoke test — annoncer un plafond fait peser la demande au lieu de l'alléger. Les deux notifications décrivent ce que le clic ouvre au lieu de l'ordonner.

**Défi du jour — sortie de l'ombre et partage (décisions du 2026-08-16)**

- L'entrée « Défi du jour » du menu de la zone de notification est désormais **toujours visible**. Elle était conditionnée à `trainingEnabled`, qui vaut `false` par défaut : sur une installation neuve la fonction n'existait donc pas visuellement, alors que le défi commun est le seul contenu identique pour tous les utilisateurs. L'opt-in ne gouverne plus que les rappels d'entraînement, qui sont des notifications et relèvent d'un consentement distinct.
- Nouveau bouton **« Copier mon résultat »** sur le récapitulatif de fin de séance, présent uniquement après le défi commun : les cinq séances de prise en main dépendent de la progression individuelle, deux personnes n'y tapent pas le même extrait et il n'y a rien à y comparer.
- Le texte copié porte la date, la vitesse, la précision, la durée, les caractères qui ont posé problème, l'attribution de l'extrait quand il en a une, et le lien du site. Format texte et non image : il se colle dans une conversation sans capture d'écran ni téléversement. Aucune statistique d'usage n'y figure — elles restent dans « Mes statistiques ».
- Le record personnel, stocké dans `lessons-progress.json` depuis la v1.0 mais jamais affiché, est enfin lu : une séance qui bat le meilleur score antérieur est signalée comme telle.
- L'annonce unique du Défi du jour aux utilisateurs existants ouvre maintenant la séance du jour au lieu des Paramètres, et son texte a été reformulé en conséquence.

**Notation intégrée au Store (décision du 2026-08-16)**

- La sollicitation d'avis et l'entrée « Noter sur le Microsoft Store » passent par la boîte de notation **intégrée** de Windows (`StoreContext.RequestRateAndReviewAppAsync`) : la note se dépose sans quitter AZERTY Global. Le lien profond `ms-windows-store://review/` imposait une bascule vers l'application Store et l'attente de son chargement ; il reste le repli automatique hors package ou en cas d'échec de l'API.
- L'API exige Windows 10 1809, soit exactement le `MinVersion` déclaré dans le manifeste. La couche WinRT est celle qui pilote déjà `StartupTask` depuis la v1.0, et la publication AOT x64 la compile et la lie sans avertissement.
- Nouveau déclencheur : copier son résultat de défi puis refermer la fenêtre présente la boîte de notation. Le partage est le signal de promotion le plus net dont dispose l'application, et c'est le seul chemin de sollicitation qui atteigne aussi ceux qui ont coupé les notifications Windows. Les garde-fous existants restent en vigueur — deux essais au maximum sur la vie de l'installation, aucun après une réponse, aucun dans les 48 heures qui suivent une erreur journalisée, un seul par jour.

**Identité produit — moitié non localisée (décision du 2026-08-17)**

- Nouvelle classe `ProductIdentity`. 78 sites qui nommaient le produit en dur passent par une source unique : les 20 URL du site, le lien Discord, le dépôt GitHub, l'identifiant Store, le nom du binaire, le raccourci de démarrage, le dossier de configuration, la ressource du logo, les 12 noms de classes fenêtre, le mutex d'instance unique et 31 titres affichés. 77 lignes remplacées pour 77 ajoutées : substitution ligne pour ligne, aucun changement de comportement.
- Deux formes distinguées là où le code n'en avait qu'une : `DisplayName` « AZERTY Global », ce que l'utilisateur lit, et `Namespace` « AZERTYGlobal », qui est déjà le `RootNamespace` du csproj, l'`Identity Name` du MSIX et l'`Application Id`. `ConfigFolderName` reste un littéral distinct à dessein : renommer le produit ne doit pas déplacer la configuration et la progression de tout le monde.
- Le `TaskId` du `StartupTask` reste lui aussi un littéral hors de `ProductIdentity` : `AutoStart.cs` garde `"AZERTYGlobalStartup"` en dur, à l'identique du manifeste de la 1.1.0.0 servie par le Store. C'était le seul point de cette refonte capable de casser quelque chose — un `TaskId` dérivé du `Namespace` mais différent de celui qu'a enregistré la v1.1 rend la tâche orpheline à la mise à jour, et le lancement automatique cesse sans rien dire.
- `WindowClass(suffixe)` supprime une paire de littéraux que sept fenêtres dupliquaient entre `RegisterClassEx` et `UnregisterClass` — About, CharSearch, Onboarding, Settings, ToggleNotif, UsageStats et VK répétaient leur nom de classe à deux endroits, et n'en renommer qu'un laissait la classe enregistrée.
- Vérifié avant d'y toucher : rien ne dépendait de ces chaînes. Aucun appel à `FindWindow` dans le code, et les clés de position de fenêtre sont des constantes propres (`lessonsWindowBounds`, `VirtualKeyboardBoundsKey`), pas les noms de classe.
- Hors périmètre, différé après la soumission Store : les ~65 occurrences du nom enchâssées dans les phrases traduites de `Localization/`, ainsi que l'`AssemblyDescription`. Elles réécrivent du texte visible en français et en anglais.

**Sollicitation d'avis — arbitrages du 2026-08-17**

- Le partage d'un résultat n'incrémente plus que le compteur d'essais : il ne pose plus `reviewPromptClicked`. Windows ne dit jamais si l'utilisateur a déposé sa note, si bien qu'un partage suivi d'une boîte refermée aussitôt sans rien noter éteignait toute sollicitation ultérieure — le second essai était perdu pour quelqu'un qui n'avait rien donné. Le plafond de deux essais, la limite d'une sollicitation par jour et le silence de 48 heures après une erreur journalisée restent en vigueur.
- L'entrée « Noter sur le Microsoft Store » du menu de la zone de notification pose désormais `reviewPromptClicked` : y aller de soi-même est le signal d'intention le plus net dont dispose l'application, et relancer quelqu'un qui vient de jouer le jeu serait le pire des cas. Elle ne consomme pas d'essai pour autant — ce n'est pas une sollicitation que l'application s'est accordée, c'est une action de l'utilisateur.
- Le bouton de copie de « Mes statistiques », présent depuis la v1.1 sans avoir jamais rien armé, déclenche la même sollicitation différée que le partage d'un résultat de défi : même geste de promotion, mêmes garde-fous, et tir à la fermeture de la fenêtre plutôt qu'au clic, pour ne pas couper le geste en deux.

**Lancement automatique — rattrapage hors accueil (décision du 2026-08-17)**

- Nouvelle entrée « Lancer au démarrage de Windows » au premier niveau du menu de la zone de notification, cochée quand la tâche est réellement enregistrée. Hors Paramètres, le lancement automatique n'avait aucune affordance permanente.
- Relance unique lorsque l'application a servi deux jours distincts sans démarrage automatique. Deux jours d'usage sans autostart signifient que l'utilisateur l'a relancée lui-même : l'intention est déjà démontrée, on ne lui épargne que le geste. Une seule proposition sur la vie de l'installation, jamais réémise, et rien ne s'active sans un clic.
- Motif : le manifeste déclare le `StartupTask` à `Enabled="false"`, et `OnboardingWindow.Close()` ne persistait la case pré-cochée que si l'utilisateur avait atteint l'étape 3, c'est-à-dire après deux clics sur « Suivant ». Qui refermait l'accueil plus tôt — croix, Échap, « Quitter » — n'obtenait jamais le lancement automatique et ne revoyait pas l'application au démarrage suivant.
- La décision de la v0.9.7.1 reste intacte : aucune case jamais vue n'est persistée en silence. Un choix fait à la main dans le menu éteint la relance, dans un sens comme dans l'autre.
- La règle de déclenchement vit dans `AutoStartNudge`, pure et testable sans fenêtre, sur le modèle de `TrainingReminders.ShouldRemind`.

**Correctifs de l'audit de release (2026-08-18)**

- Sollicitation d'avis après un partage : la limite d'une par jour se lisait sur un champ en mémoire, remis à zéro à chaque démarrage du processus. Elle ne valait donc qu'une par session — partager un résultat, redémarrer l'application, repartager le même jour consommait les deux essais de la vie de l'installation en quelques minutes. La garde s'appuie désormais sur la date persistée.
- Le partage exige à son tour un plancher d'usage : une première frappe remappée et deux jours d'usage distincts. Ce chemin n'appliquait aucun seuil, si bien qu'un utilisateur du jour 1 qui terminait le Défi du jour et copiait son résultat recevait la boîte de notation dans l'heure. Les seuils de 3 et 10 jours de la notification ne s'y appliquent toujours pas — un partage est un geste volontaire, pas une interruption — mais l'application doit avoir servi.
- La date du dernier essai est écrite en heure locale, comme toutes ses comparaisons. En UTC, elle enregistrait la veille pour toute sollicitation affichée entre minuit et 2 heures locales, et le plancher de 7 jours du second essai s'ouvrait un jour trop tôt. Elle est maintenant fournie par l'appelant, qui a déjà calculé sa date.
- La relance du lancement automatique s'éteint aussi depuis Paramètres et depuis l'accueil, et plus seulement depuis le menu de la zone de notification. Activer puis désactiver le lancement automatique ailleurs que dans le menu laissait la relance armée, et l'application proposait deux jours plus tard d'activer ce que l'utilisateur venait de couper. Seul un changement réel de la case compte : refermer Paramètres sans y toucher n'est pas un choix.
- Le manifeste de packaging déclare enfin l'activateur COM de toast — `com:ComServer` et `windows.toastNotificationActivation` — que `ToastActivation.cs` exigeait en commentaire depuis sa création sans qu'aucune déclaration n'existe. Sans elle, Windows relance l'exécutable au clic sur un toast au lieu de livrer l'activation au processus vivant.
- Le test censé garantir cette déclaration comparait deux chaînes codées en dur sans jamais ouvrir le manifeste : il est resté vert pendant toute l'absence. Il lit désormais le fichier livré au packaging, et deux témoins prouvent qu'il échoue sur un manifeste sans déclaration comme sur un CLSID divergent.
- La règle de décision du chemin partage vit dans `ReviewSharePrompt`, pure et testable sans fenêtre, sur le modèle d'`AutoStartNudge`.

**Déployabilité en parc — lots A à F (décisions des 2026-08-19 et 2026-08-20)**

- Détection du canal d'installation : `AppChannel` distingue le canal Microsoft Store, le canal AMCF hors Store et l'exécution hors package, en lisant l'identité du paquet. Une identité illisible retombe sur le canal hors package et jamais sur le Store — se tromper dans ce sens n'active rien.
- Le canal AMCF ne demande plus rien : ni sollicitation d'avis, ni « Soutenir le projet », ni lien Discord, ni « Noter sur le Microsoft Store ». Le prédicat canonique est `AppChannel.IsSober(channel) => channel == DistributionChannel.Amcf`, et non « tout ce qui n'est pas le Store » : le canal hors package garde exactement le comportement de la 1.1.0, décision D8, qui reste à trancher.
- Le canal AMCF n'écrit plus aucune statistique sur le disque — `usage-stats.json` n'est pas créé — et la fenêtre « Mes statistiques » le dit au lieu d'afficher des zéros.
- Couche de politiques d'entreprise sous `HKEY_LOCAL_MACHINE\SOFTWARE\Policies\AZERTYGlobal`, cinq valeurs : `Language`, `NotificationsEnabled`, `UsageStatsEnabled`, `ExternalLinksEnabled` et `ShowOnboarding`. Précédence politique, puis réglage utilisateur, puis défaut du canal. Un réglage imposé apparaît grisé, avec la mention qu'il est géré par l'organisation. `ShowOnboarding` à 1 autorise sans imposer : seul 0 contraint, pour ne pas retirer à l'utilisateur une case qu'il avait cochée.
- Modèle d'administration livré dans `entreprise/` : `AZERTYGlobal.admx`, ses libellés `fr-FR` et `en-US`, et `politiques-exemple.reg`. Un test refuse tout écart entre les cinq clés du modèle et celles que lit `PolicyManager`. Le `.reg` est en UTF-16 LE avec BOM, seul fichier du dépôt dans ce cas, parce que c'est ce que `regedit` attend.
- Le `.appinstaller` du canal AMCF est désormais généré depuis le manifeste du bundle signé par `scripts/gen-appinstaller.py`, et vérifiable contre un bundle. L'identité n'est jamais recopiée à la main, l'URL du bundle est stable et sans numéro de version, et la vérification de mise à jour est fixée à 24 heures.
- Note RGPD pour les établissements scolaires et les structures publiques, dans `entreprise/` : ce qui est écrit sur le poste, où, comment l'éteindre, et le fait que l'établissement reste responsable de traitement. Les noms de logiciels du journal de compatibilité y sont documentés comme anonymisés par HMAC-SHA256 à sel local.
- Les documents de parc perdent la prétention qu'une stratégie de groupe installe un MSIX : elle ne l'installe pas, elle lance le script qui l'installe. `Pilotes/Note informatique.md` conserve la mention exacte, précisée. Leurs liens de téléchargement passent aux URL stables du lot E.
- Nouveau `scripts/check-doc-versions.py` : les documents de parc portent un bloc de suivi machine-lisible, et le scanner refuse une version déclarée périmée, une version inconnue dans le corps, une empreinte non déclarée ou une URL de téléchargement versionnée. C'est l'absence d'un tel garde qui avait laissé la note DSI en 1.1.0 pendant six semaines. 33 tests, et dix mutations rouges dans `docs/audit-v1.2.0/witness-lot-f-versions.py`.

**Couches maintenables — grec, cyrillique, scientifique (décision du 2026-08-05, portée le 2026-08-24)**

Fonctionnalité développée et validée le 2026-08-05 dans la copie de travail Codex (163/163 tests),
restée dans un commit local jamais poussé, hors de la réconciliation du 2026-08-15. Portée dans ce
dépôt le 2026-08-24 sur l'architecture extraite : machine d'état et détection sécurisée dans
`TypingEngine.Windows`, fenêtres et service d'insertion dans l'application, chaînes bilingues dans
`Localization/L.Layers.cs`. Désactivée par défaut, activation volontaire depuis le menu, entièrement hors ligne.

- Les trois touches mortes `dk_greek` (Maj + *), `dk_cyrillic` (AltGr + *) et `dk_scientific` (AltGr + =)
  gagnent deux modes sans changer leurs tables ni leurs emplacements : appui simple = touche morte
  ponctuelle actuelle, double appui = verrouillage dans l'application active. Un déclencheur maintenu
  pendant une autre frappe vaut un appui simple — le mode « maintien » du développement initial a été
  retiré au smoke test du 2026-08-24, tenir le déclencheur en tapant du reste des doigts étant intenable.
- Le verrouillage est associé à l'instance exacte du processus (PID + instant de création) : il survit
  aux allers-retours entre applications, disparaît à la fermeture du processus et n'est jamais hérité
  par un PID réutilisé. Déverrouillage par le même déclencheur ou par un premier Échap (absorbé) ; une
  autre couche peut transformer la frappe suivante par-dessus la couche verrouillée, son double appui
  remplace le verrou.
- Le Shift ou AltGr d'activation est consommé tant qu'il reste enfoncé ; un nouveau Shift ou le
  Verr. Maj. produit les majuscules. Espace reste une espace normale en verrouillage ;
  une touche non définie dans la couche produit son caractère AZERTY Global ordinaire ; les 26 autres
  touches mortes sont inchangées. Ctrl, Alt et Windows conservent leurs raccourcis pendant une couche active.
- Nouvel indicateur discret près du curseur (couche active et mode), masqué dans les champs sécurisés
  et quand le remapping est suspendu (jeux, pause).
- Champs de mot de passe : le remapping ordinaire est conservé mais les couches, la recherche et
  l'indicateur sont suspendus. Détection native `ES_PASSWORD` complétée par UI Automation pour les
  navigateurs, exécutée sur un thread MTA dédié à attente bornée (30 ms) pour ne jamais ralentir le
  hook clavier ; seul le booléen IsPassword est consulté, jamais le contenu du champ.
- Recherche de caractères : `Entrée` insère désormais le caractère directement dans la fenêtre
  d'origine (y compris à l'ouverture depuis le menu tray), et la fenêtre de recherche reste
  ouverte comme en 1.1.0 pour enchaîner les insertions (retour du smoke test du 2026-08-24 —
  la fermeture au premier caractère surprenait) ; en cas d'échec, repli sur la copie avec
  notification explicite.
- Réglages persistants (couches actives, délai du double appui 150-1000 ms, indicateur) via la
  nouvelle fenêtre « Couches maintenables » ; les configurations existantes migrent avec la
  fonctionnalité désactivée. La case « export volontaire de diagnostics » de la version Codex
  n'est pas reprise : aucun code ne consommait ce consentement (audit du 2026-08-24).
- Les mises à jour d'icône tray, d'infobulle et d'indicateur déclenchées depuis le hook clavier partent
  désormais en différé coalescé sur la boucle de messages — plus aucun appel bloquant dans `WH_KEYBOARD_LL`.
- Adaptations de portage vs la version Codex : le moteur ne lit aucune configuration (l'application
  pousse ses réglages par `ApplyMaintainableLayerSettings`), les textes passent par `L.Layers.cs`
  (FR/EN), le nom de classe fenêtre par `ProductIdentity.WindowClass`, et la garde Win s'appuie sur
  l'état déjà suivi par `TrackModifiers`. Les trois suites passent à **18 + 107 + 287 = 412 tests**
  (376 avant le portage, incluant les 21 tests de notifications du 2026-08-23).

**Revue de release 1.2.0**

- Version applicative portée de `1.1.2` à `1.2.0`, manifeste de packaging de `1.0.0.0` à `1.2.0.0` (le Store sert `1.1.0.0`). `Program.cs` et `AssemblyInfo.cs` étaient restés en `1.1.2` : l'infobulle du tray et les rapports de bug se seraient annoncés en 1.1.2, et `Verify-Release.ps1` bloquait dessus.
- 422 tests xUnit passent sur les trois suites — 296 applicatifs, 108 moteur Windows, 18 moteur portable (mesure du 2026-08-27, suites Debug locales). Le chiffre de 250 annoncé le 17 août avait été figé avant huit tests ajoutés le même jour au parseur de disposition ; l'audit de release et ses correctifs l'ont porté à 282, puis les lots de déployabilité en parc, la refonte des notifications et le portage des couches maintenables à 412, et les correctifs de l'audit final du 24 août à 421, puis le smoke des 24-27 août — retrait du mode « maintien », correctif des bulles d'état — à 422. Build Release : 0 avertissement, 0 erreur.
- Quatre tests comparent `Program.Version` aux attributs d'assembly à chaque exécution de la suite. La dérive qui a bloqué les portes de release ce jour-là ne se voyait que dans `Verify-Release.ps1`, une levée à la fois et au moment du packaging ; elle apparaît désormais en CI, avant. Le csproj et `AppxManifest.xml` restent couverts par le script, hors de portée d'un test qui ne connaît que l'assembly compilé.
- Le package n'embarque plus les visuels de la fiche Store : `Pack-MSIX.ps1` copie désormais une liste blanche — les quatre logos que le manifeste référence et leurs variantes `.scale-200` — au lieu du dossier `Assets/` entier. Chaque `.msix` perd 3,4 Mo de captures, posters et gabarits internes (audit du 2026-08-24).
- La fenêtre « Mes statistiques » ne réserve plus les 130 pixels de la section « Défi du jour » quand celle-ci ne se dessine pas (rappels inactifs et aucun défi complété) : la hauteur suit le même prédicat que le rendu et se recalcule à chaque ouverture. Constaté par Antoine au premier lancement du smoke test du 2026-08-24.
- Les bulles d'état (« Actif » au démarrage, pause, fin de pause, reprise après suspension) s'affichent désormais réellement : `Shell_NotifyIconW` les rejetait en silence sur tout écran à échelle non-100 %, `NIIF_LARGE_ICON` exigeant une icône exactement à `SM_CXICON` — 40 px à 125 % — là où `CreateTextIcon` la produisait en 32 px codés en dur. L'icône balloon est désormais le logo du produit (favicon embarqué), rendue à la taille système du moment et recréée à chaque émission, avec repli sur l'icône texte si le chargement échoue ; les bulles de sécurité (`NIIF_WARNING`, sans icône custom) n'ont jamais été touchées. Le timer one-shot de 1,5 s posé le 24/08 sur la bulle « Actif » (diagnostic `NIM_ADD`, invalidé depuis) reste en place comme garde d'état. Cause isolée par builds diagnostics et compteurs shell pendant le smoke test du 2026-08-27.
- La fenêtre « Couches maintenables » efface son fond : sa classe n'avait pas de brosse (`hbrBackground` nul) et, au-dessus d'un jeu plein écran, elle laissait voir la scène et dessinait ses contrôles en double. Brosse de classe alignée sur les autres fenêtres, statics et cases posés dessus en transparence (constaté sous Trackmania, smoke test du 2026-08-24).
- Artefacts du 2026-08-27 : bundle `AZERTYGlobal-1.2.0.0.msixbundle` reconstruit pendant le smoke test avec le correctif des bulles d'état (commit `146a93e`), vérifié par `Verify-Release.ps1` — empreinte `97B2E5A1…`, 6 738 046 octets. Remplace le bundle final du 2026-08-24 (`A69ACB8F…`, 6 736 787 octets), qui portait les sept commits de l'audit final, les trois premiers correctifs du smoke et le retrait du mode « maintien » ; celui-ci remplaçait le bundle du matin (`C7621B01…`, 6 735 511 octets), packé sur des publications antérieures aux commits de l'audit. Le bundle **n'est pas signé** : ni WACK, ni signature AMCF, ni soumission Partner Center à cette date, et la validation manuelle §7 du cahier des charges reste due avant tout envoi.
- ⚠️ Trois vérifications de `Verify-Release.ps1` se sautent en silence dans ce dépôt — TO-DO, contexte app et contexte projet, tous hors dépôt. Un avertissement, pas un échec : le script ne garantit donc que ce qu'il a réellement lu.

## Version 1.1.0 — 23 juillet 2026

Publiée sur le Microsoft Store en `1.1.0.0` (révision Store `2026-07-23T22:11:18Z`). Le package a été produit hors de ce dépôt : aucun tag ni commit de release ne lui correspond ici, et le code n'a rejoint la branche canonique qu'avec le commit `452aab0` du 2026-08-15. Entrée reconstituée le 2026-08-16 à partir des notes de version publiées (FR et EN), du code réconcilié et de l'inspection de l'application installée depuis le Store, pas d'un diff de release.

**Interface bilingue**

- Interface complète en anglais, en plus du français.
- Changement de langue à chaud depuis la fenêtre de bienvenue, le menu de la zone de notification ou les Paramètres.

**Statistiques locales**

- Nouvelle fenêtre « Mes statistiques » : jours d'utilisation, séries, temps de frappe actif et caractères spéciaux produits avec AZERTY Global.
- Calcul et stockage exclusivement sur l'appareil, sans télémétrie réseau. Aucune frappe ni aucun texte n'est enregistré ni transmis.
- Bouton de copie volontaire d'un résumé lisible des statistiques dans le presse-papiers.

**Avis et retours**

- Accès direct aux avis, aux retours et à la communauté depuis l'application.
- Sollicitation d'avis unique 7 jours après le premier lancement (`MaybeShowReviewPrompt`), cible tirée à 50/50 entre le volet d'avis du Store et la page feedback du site, marquée comme faite dès l'affichage. Vérifié sur une installation Store 1.1.0.0 : `firstRunTimestamp` et `reviewPromptDone` sont écrits dans `config.json`.

**Recherche de caractères**

- Prise en charge des noms anglais et de nombreux alias supplémentaires liés aux langues.

**Fiabilité**

- Comportement fiabilisé après une mise en veille ou une session de bureau à distance.
- Messages d'erreur plus clairs et correctifs d'interface divers.

## Version 1.0.0 — 29 juin 2026

Version stable de lancement Microsoft Store. Cette version reprend la RC interne `0.12.0`, validée le 2026-06-26, puis reconstruite et publiée en `1.0.0` le 2026-06-29. Le MSIX hors Store signé AMCF reste un livrable séparé.

**Module Leçons**

- Ajout d'une fenêtre `Leçons` accessible depuis le tray, avec catalogue embarqué `lessons.json`, progression locale et mode libre non persistant.
- Ajout d'un renderer clavier commun utilisé par le clavier virtuel, l'onboarding et les leçons.
- Ajout du moteur `LessonTypingSession`, du chargement de catalogue, des indices et du stockage `lessons-progress.json`.

**Correctifs pré-test manuel**

- Les leçons reprennent la gestion `WM_SYSCHAR` / `WM_SYSKEYDOWN` et la résolution positionnelle déjà utilisée par l'onboarding pour les dispositions sous-jacentes non-AZERTY.
- Le pass-through des lettres identiques reste actif même avec Verr. Maj. afin de préserver les raccourcis applicatifs comme `K` sur YouTube.
- Les échecs de sauvegarde de `config.json` sont maintenant journalisés.

**Validation Store 1.0.0**

- Bundle Store 1.0.0.0 reconstruit le 2026-06-29 (`msix/AZERTYGlobal-1.0.0.0.msixbundle`) pour x64 + ARM64.
- `scripts/Verify-Release.ps1` PASS : hashes des exécutables publiés identiques aux exécutables embarqués dans le bundle.
- WACK 1.0.0 PASS ; `DPIAwarenessValidation` PASS, optional `Blocked executables` non bloquant conservé.
- Package accepté et publié par Microsoft le 2026-06-29.
- SHA-256 du bundle Store : `E6BC370052CDFF26F8F3C6BD2526C338A749B67A2F48BE24B175C71C672C9855`.

## Version 0.11.2 — 3 juin 2026

**Exercice de typographie**

- Phrase de l'exercice 4 remplacée par : `Lætitia demande « d'où vient ce chef-d'œuvre… » — elle l'approuve à 100 %.`

**Correctifs pré-publication Store**

- Mode compatibilité jeux : les combos natives utilisent désormais de vrais événements scancode (`KEYEVENTF_SCANCODE`) pour les applications qui bindent les touches physiquement.
- Désactivation anti-cheat : la notification de sécurité reste affichée même si les notifications standard sont désactivées.
- Journaux locaux : anonymisation du nom de process dans le log debug compat et suppression du chemin complet `learning-tweaks.json`.

## Version 0.11.1 — 28 mai 2026

**Correctif dispositions système non-AZERTY**

- Correction du pass-through clavier quand la fenêtre cible utilise une disposition système non-AZERTY, notamment QWERTY US.
- Les touches physiques restent pilotées par scancode : `D01` produit bien `a` au lieu de laisser passer `q`, et `E01` produit bien `&` au lieu de laisser passer `1`.
- Le pass-through reste conservé quand la disposition de la fenêtre cible produit déjà le bon caractère.
- Correction associée pour les raccourcis `Ctrl+touche` : `Ctrl+D01` sous QWERTY envoie bien `Ctrl+A`, pas `Ctrl+Q`.

## Version 0.11.0 — 20 mai 2026

**Synchronisation avec la disposition actuelle**

- Ressources embarquées synchronisées avec la disposition actuelle : `AZERTY Global 2026.json` et `character-index.json`.
- Mise à jour des raccourcis : `#` en alternative développeur sur AltGr + :, `^` sur AltGr + I, backtick vif sur AltGr + L, Latin étendu sur AltGr + 6, tiret insécable sur Maj + AltGr + 6.
- Espaces insécables alignées : espace fine insécable sur AltGr + Espace, espace insécable sur Maj + AltGr + Espace.
- Recherche de caractères mise à jour avec 1034 entrées d'index, dont 1005 caractères Unicode et 29 touches mortes.
- Ajout d'un script durable de synchronisation des ressources depuis le site, avec validation des raccourcis critiques.

## Version 0.10.0 — 8 mai 2026

**Audit sécurité indépendant**

- Hardening binaire : Control Flow Guard (CFG) activé sur les binaires AOT x64 et ARM64. Build déterministe explicite.
- Robustesse renforcée : gestion d'erreurs défensive sur le hook clavier (try/catch sur le callback bas niveau) et les allocations mémoire natives (try/finally sur 5 sites `Marshal.AllocHGlobal`).
- Privacy : logs locaux désormais limités (pas de stack traces complètes ni de paths utilisateur dans `error.log`) et noms de process anonymisés via HMAC-SHA256 dans les events critiques de compatibilité.
- Isolation hook : marker d'injection randomisé au démarrage (au lieu d'une valeur fixe), mutex d'instance unique préfixé `Local\` + suffixé SID utilisateur (anti-squat).
- CI GitHub Actions ajoutée (build reproductible x64+ARM64 + tests + Pack-MSIX + Verify-Release + BinSkim hardening + attestation SLSA L1).
- Hygiène repo : suppression d'un fichier doublon `OnboardingWindow (# Name clash...)` issu d'un conflit de sync Proton Drive.

Aucun changement fonctionnel utilisateur visible. Audit complet : `Archives/audits/2026-05/reports/AUDIT-SECURITY-v0.10.0.md`.

## Version 0.9.8 — 5 mai 2026

**Menu tray — entrée « Exercices »**

- Nouvelle entrée `Exercices` dans le menu de la zone de notification (entre `Rechercher un caractère` et le séparateur). Ouvre le `LearningModule` en mode replay : démarre toujours à l'exercice 1, parcourt les 4 exercices normaux puis la page de choix avant les 2 exercices bonus, comme l'onboarding initial.
- Mode replay sans side-effect sur la progression : la valeur `learningMaxStepCompleted` du fichier de configuration n'est jamais modifiée par cette voie. La progression sauvegardée reste celle du premier passage onboarding.
- Garde-fou : si la fenêtre d'onboarding est en cours d'utilisation OU si une autre instance de `LearningModule` est déjà ouverte, le clic est ignoré (no-op) — pas de doublon d'instance.

**Notification toggle — suppression du doublon**

- Suppression de la balloon Windows (zone de notification, en bas à droite) lors des bascules `Ctrl+Maj+Verr.Maj` : elle faisait doublon avec la mini-fenêtre flottante en haut à droite (`ToggleNotification`, ajoutée en v0.9.7) qui était déjà plus visible et plus lisible. Reste désormais seule la fenêtre flottante.
- La balloon de démarrage de l'app (rappel du raccourci `Ctrl+Maj+Verr.Maj` au lancement) est conservée — elle a un rôle pédagogique différent.

## Version 0.9.7 — Avril-Mai 2026

**Caps Lock — refonte complète (smoke test in-game, mai 2026)**

- **Désynchronisation entre l'état Caps Lock interne et Windows** corrigée : la frappe `Caps Lock + lettre` puis lancement d'un exercice produisait des majuscules permanentes à cause d'un état désynchros. `_capsLockState` est désormais resynchronisé avec `GetKeyState(0x14)` à chaque frappe non-modifier (`KeyMapper.ProcessKey`), et `RequestCapsLockOff` vérifie l'état Windows réel avant de toggler.
- **Modificateurs Shift/Ctrl/Alt résiduels** corrigés : si l'application est lancée pendant qu'un jeu tient des touches (ex. Maj pour sprinter), le keydown initial était manqué et des frappes ultérieures sortaient en majuscule. `SyncState` appelle désormais `CleanupStaleModifiers()` ; `SyncState` lui-même est invoqué au démarrage de l'app et au retour de focus du LearningModule.
- **Suppression du toggle Caps Lock physique** dans `BuildVkComboInputs` (mode NativeCombo) : auparavant chaque frappe en Caps Lock ON injectait `VK_CAPITAL down/up` deux fois, ce qui spammait la notification Windows « Verr. Maj. activé/désactivé » dans Minecraft, Trackmania, etc. Désormais on inverse logiquement `needsShift` (Caps Lock + Shift s'annulent côté Windows) — sans toucher physiquement à Caps Lock.
- **Détection dynamique « Caps Lock affecte ce VK ? »** via `ToUnicodeEx` (avec/sans état Caps Lock simulé, flags=1 sans consommer le dead-key state). Cache par `(vk, hkl)`. Couvre exactement les touches affectées (lettres A-Z, rangée numérique, ponctuation OEM en AZERTY) et exclut celles qui ne le sont pas (VK_OEM_102 `<>`). Bug `<` qui devenait `>` en Caps Lock corrigé.

**Touches mortes natives — fallback Alt+code**

- Les caractères qui sont eux-mêmes des dead keys sur le layout natif (`^` `¨` `~` `` ` `` en AZERTY traditionnel) faisaient entrer Windows en mode dead-key lors de l'injection en mode NativeCombo, ce qui consommait le caractère sans l'afficher (workaround Tab nécessaire dans Trackmania). `BuildNativeComboInputs` détecte désormais via `IsDeadKeyOnLayout` (`ToUnicodeEx` renvoie -1) et fait fallback automatique sur Alt+code, qui bypass complètement le système dead-key Windows.

**Compatibilité — détection foreground**

- `ForegroundMonitor.Recompute` ignore désormais les transitions vers `explorer.exe`, `SearchHost.exe`, `StartMenuExperienceHost.exe`, `ShellExperienceHost.exe`, `TextInputHost.exe` — effets de bord du clic sur l'icône tray ou de la touche Windows. Sans ce filtre, le sous-menu « Compatibilité » affichait `SearchHost.exe` ou `explorer.exe` au lieu du jeu réel.
- Le PID de notre propre application n'est plus ignoré : quand la fenêtre du LearningModule prend le focus, le mode redevient correctement `Default` (au lieu d'hériter d'un `NativeCombo` parasite d'un jeu antérieur), ce qui empêche l'AltGr+N (`~`) d'être consommé en mode dead-key dans nos exercices.
- Sous-menu « Compatibilité » dans le menu tray filtré quand le foreground est notre propre app (plus d'item « Compatibilité — AZERTY Global.exe »).

**Retour visuel pendant les jeux fullscreen — `ToggleNotification`**

- Nouvelle mini-fenêtre TOPMOST en haut à droite (240×56 px logiques, opacité ~94 %, auto-fermeture 2 s) qui affiche « AZERTY Global activé » (vert) ou « AZERTY Global désactivé » (gris) à chaque toggle via `Ctrl+Maj+Verr.Maj`. Permet de voir l'état du remapping en borderless windowed quand l'icône de la zone de notification est cachée par le jeu. Angle mort accepté en exclusive fullscreen.
- **Garde anti-cheat** : la fenêtre TOPMOST ne s'affiche **jamais** quand un process protégé par anti-cheat kernel-level est au foreground (Valorant, Fortnite, CoD, etc.). Évite tout risque qu'un anti-cheat scanne l'overlay et le flagge comme cheat tiers.

**LearningModule — finitions**

- Le module force `RequestCapsLockOff()` à l'ouverture : tous les exercices commencent désormais avec Caps Lock désactivé, peu importe l'état hérité du contexte extérieur. Empêche que l'utilisateur arrive sur l'exo 1 « Activez Verr. Maj. » avec Verr. Maj. déjà actif.
- Suffixe « (Bonus) » en doré-orangé (`#E29400`) à la suite du titre des exercices facultatifs (ex5, ex6) — remplace l'ancienne pill orange peu lisible. La couleur dorée évite la confusion avec le vert utilisé pour la progression.
- Page de choix fin d'exercice : navigation par flèches (`←` / `↑` = Recommencer ; `→` / `↓` = Suivant ; `Esc` = Quitter).
- Écran final « Bravo ! » : flèches `→` / `↓` + `Esc` ferment la fenêtre (équivalent au bouton Terminer). Bouton Terminer repositionné — aligné à droite (largeur 140 px), juste au-dessus du clavier, pour ne plus chevaucher le sous-titre « Vous maîtrisez les bases d'AZERTY Global. ».
- Tooltip de la touche Backspace désactivée passé sur 2 lignes pour la lisibilité.
- Masquage des caractères secondaires peu utilisés sur le clavier virtuel des exercices (point en chef, point souscrit, double aigu, double grave, corne, crochet, brève, brève inversée, barre oblique/horizontale, macron, latin étendu, cédille, virgule souscrite, alphabet phonétique, rond en chef, symboles scientifiques, caron, ogonek, alphabet cyrillique, symboles divers `→`, guillemet-apostrophe ouvrant, soft hyphen, arobase alternatif sur AltGr+E10, guillemets doubles `“ ”`). Ces caractères restent visibles dans le **tooltip de chaque touche** au survol.
- Tooltips uniformisés : tous les noms de caractères et de touches mortes sont en MAJUSCULES (cohérence visuelle). Format des dead keys : `TOUCHE MORTE + nom` (ex. « TOUCHE MORTE SYMBOLES DIVERS » au lieu de « FLÈCHE VERS LA DROITE »). Override pour `’` qui s'affiche désormais comme « APOSTROPHE TYPOGRAPHIQUE » (au lieu du nom Unicode officiel « GUILLEMET-APOSTROPHE FERMANT »).

**Wizard d'accueil — finitions UX**

- Étape 1 : libellé du bandeau passé de « Version bêta » à « **Phase de tests** » + point ajouté après « donnez votre avis ». Espacement entre le titre « Votre clavier est maintenant amélioré » et la barre de progression réduit (24→12 px).
- Étape 1 : la phrase rassurante « Cette application améliore votre clavier. Aucune frappe n'est enregistrée ni transmise. » est désormais sur une seule ligne avec une fonte dédiée à scaling proportionnel calibré (`-(int)Math.Round(17 * dpiScale / 1.75)` — 10 px à 100 % DPI, 17 px à 175 % DPI).
- Hauteur de la fenêtre wizard réduite de 810 → 770 px (compacité).
- Étape 3 : checkboxes « Lancer au démarrage de Windows » et « Ne plus afficher cet écran au démarrage » désormais cochées par défaut à chaque ouverture (recommandation). Lien « Donner son avis sur la bêta » renommé « Donner son avis sur AZERTY Global » (cohérence avec le menu tray).
- Navigation par flèches sur les 3 étapes (sous-classe `ButtonArrowSubclassProc` sur les boutons Next/Prev/Try) : `↓` / `→` = bouton principal de l'étape (Essayer maintenant / Suivant / C'est parti) ; `↑` / `←` = bouton Précédent (étapes 2 et 3) ; `Esc` = fermer.

**AboutWindow — refonte**

- Hauteur réduite de 320 → 230 px, largeur passée de 420 → 500 px pour faire tenir les liens.
- Description simplifiée : « Disposition clavier améliorée pour les francophones. »
- Ligne « Édité par l'AMCF » + ligne secondaire fusionnées en une seule : « Édité par l'**Association pour la Modernisation du Clavier Français (AMCF)** » avec le nom complet en lien cliquable vers la page HelloAsso de l'association.
- Lien « azerty.global » renommé « Site web ». Lien « Licence EUPL 1.2 » enrichi en « Licence EUPL 1.2 (open source) » — la mention « Licence : EUPL 1.2 (open source) » au-dessus est supprimée (redondance).

**LayoutConflictWindow — wording**

- Mention de la suppression de la disposition système reformulée pour être indépendante de la langue de Windows : « Enlève AZERTY Global de la liste des dispositions chargées dans les options de langue (Paramètres Windows → Heure et langue → Langue → Options de la langue concernée). » (au lieu de « désinstalle le pack « Français — AZERTY Global » »).

**Tutoiement / vouvoiement — stratégie**

- L'OnboardingWindow et le LearningModule (sas d'accueil) **vouvoient** l'utilisateur, en cohérence avec le site web public.
- Toutes les autres fenêtres et messages (LayoutConflictWindow, SettingsWindow, TrayApplication notifications, AutoStart erreurs) **tutoient** l'utilisateur.

**Settings — libellés**

- « Notifications (activé / désactivé) » → « Notifications ».
- « Lancer au démarrage de Windows (recommandé) » → « Lancer au démarrage de Windows ».
- « Afficher la fenêtre de bienvenue au démarrage » → « Fenêtre de bienvenue au démarrage ».
- MessageBox de confirmation « Réinitialiser raccourcis » réécrite sur 2 lignes pour rendre la boîte plus compacte.

**Menu tray — corrections**

- L'item « Donner son avis sur AZERTY Global » pointe désormais vers `https://azerty.global/beta` (au lieu de `/feedback`) tant que la phase de retours est en cours.

**Tests automatisés**

- Le test `BuildVkComboInputs_CapsLockActive_AndShiftCombo_TogglesCapsAround` qui validait l'ancien comportement (toggle Caps Lock physique) a été remplacé par `BuildVkComboInputs_CapsLockActive_NoPhysicalToggle` qui valide l'absence d'event `VK_CAPITAL` injecté.
- 77/77 tests xUnit passent. Build Release AOT x64 + ARM64 : 0 warning, 0 error.

---

**Wizard d'accueil — affichage conditionnel et choix utilisateur**

- Le wizard d'accueil ne s'affiche plus systématiquement à chaque démarrage : il reste affiché tant que les 3 premiers exercices n'ont pas tous été complétés. Une fois ces 3 exercices validés, l'application démarre directement en arrière-plan avec une bulle de notification discrète.
- Nouvelle option dans Paramètres : « Afficher la fenêtre de bienvenue au démarrage » — permet à l'utilisateur de désactiver manuellement le wizard à tout moment, même si les exercices ne sont pas terminés.
- État de progression persisté dans la configuration utilisateur (`learningMaxStepCompleted`) pour traverser les redémarrages.
- L'étape 1 du wizard reste au premier plan (`topmost`) pour maximiser la visibilité des 5 améliorations. Les étapes 2 et 3 ne le sont plus, pour permettre de consulter les ressources mentionnées (guide, Discord, bêta) en parallèle d'un navigateur.

**Menu de la zone de notification — réorganisation**

- Nouvelle entrée « À propos » en dessous des Paramètres : ouvre une mini-fenêtre custom avec version, licence EUPL 1.2, mention de l'AMCF, et 3 liens cliquables (site, code source GitHub, licence).
- Sous-menu « Compatibilité « process » » déplacé sous « À propos ». Le séparateur qui le suivait n'apparaît plus quand aucun process foreground n'est détecté (plus de séparateur orphelin).
- Libellé « Signaler un bug » enrichi en « Signaler un bug (version + OS) » pour clarifier les données techniques transmises au support.

**Conflit avec disposition système AZERTY Global — popup éclairée**

- Si l'application détecte qu'une disposition système AZERTY Global est déjà installée, elle ouvre désormais une mini-fenêtre custom (au lieu d'une `MessageBox` standard) qui présente le trade-off entre les deux solutions :
  1. Garder la disposition système (nécessaire pour taper avec AZERTY Global avant le login Windows : mot de passe, écran de verrouillage, UAC, BitLocker)
  2. Garder l'application (clavier virtuel et recherche de caractère, plus user-friendly post-login)
- Si la fenêtre de bienvenue devait s'afficher au démarrage, son ouverture est différée jusqu'à ce que l'utilisateur ait choisi « Garder l'application ». Évite que le wizard recouvre la mini-fenêtre d'explication.

**Refonte du mini-onboarding**

- Bouton « Essayer maintenant » : largeur dimensionnée dynamiquement selon le texte (corrige la troncature visible « ssayer maintenar »).
- Instruction des exercices : passage à un gris foncé `#404040` (contraste ~9:1) pour une lisibilité nette sur fond clair.
- Mention de confidentialité ajoutée à l'étape 1 : « Cette application améliore votre clavier. Aucune frappe n'est enregistrée ni transmise. »
- Comportement « Essayer maintenant » revu : on reste sur l'étape 1 ; le bouton se transforme en « Suivant » à la sortie des exercices (au lieu d'avancer silencieusement à l'étape 2).
- Fenêtre wizard agrandie de 750 → 810 px de hauteur pour absorber la nouvelle mention.

**Module d'apprentissage**

- Renommage « Étape 1/6 » → « Exercice 1/6 » pour distinguer du wizard d'accueil 3 étapes.
- Exercices 5 et 6 (facultatifs) : pill « Bonus » à côté du titre pour signaler qu'ils sont skippables.
- Renommage du bouton « Passer cette étape » → « Passer cet exercice ».
- Page de fin enrichie : titre « Bravo ! » en grande police orange + sous-titre « Vous maîtrisez les bases d'AZERTY Global. ».
- Légende du clavier en bas : « Maj. — Verr. Maj. — AltGr — Touche morte » avec leurs codes couleur respectifs.
- Caractères AltGr du clavier des exercices désormais en bleu accent (cohérence avec le testeur du site web).
- Reformulation des instructions des exercices 1 et 2 pour être plus explicites :
  - Exercice 1 : « Activez Verr. Maj. puis tapez sur la lettre é »
  - Exercice 2 : « Gardez le Verrouillage Majuscule activé pour taper cette phrase »
- La touche Backspace est désormais grisée pendant les exercices avec un tooltip dédié au survol : « Désactivé pendant les exercices — continue de taper, l'erreur se corrige toute seule ». Évite la confusion quand l'utilisateur appuie par réflexe sur Retour arrière après une erreur.

**Wizard d'accueil — étape 3 simplifiée**

- Retrait du lien « S'entraîner avec les leçons de frappe » (doublon avec les exercices intégrés).
- Retrait de la note d'avertissement « Le testeur en ligne nécessite de désactiver temporairement l'application. » (jugée disruptive).
- Conservation des liens Guide, Bêta et Discord.

**Bugs corrigés**

- Couleur des touches mortes (`CLR_DK_RESULT`) : corrigée d'une valeur hex à 9 chiffres invalide vers le vert intentionné `#339900`.

**Compatibilité jeux**

Refonte majeure de la couche d'injection pour résoudre les problèmes de compatibilité avec les jeux qui filtrent les frappes synthétiques (Minecraft Java, mods comme JEI, jeux Unity, SDL, GLFW…).

- **Saut impossible en sprint** (Maj+Z+Espace dans Minecraft) : la barre d'espace est désormais en pass-through même quand Shift est maintenu, puisque sa sortie ne dépend pas du Shift. Le jeu reçoit un vrai `WM_KEYDOWN VK_SPACE`.
- **« Touche fantôme »** après usage du raccourci `Ctrl+Maj+Verr.Maj` pendant qu'une touche était maintenue (personnage continuant à avancer ou aller à gauche dans les jeux) : un keyup synthétique est désormais émis pour chaque touche en pass-through avant de purger l'état interne, évitant que l'app cible ne perçoive la touche comme toujours enfoncée.
- **`Ctrl + lettre` dans les jeux qui bindent par position physique** (Minecraft via GLFW, SDL, DirectInput) : si la touche physique correspond déjà au bon VK natif, on laisse passer la frappe d'origine au lieu d'injecter une touche synthétique. Corrige `Ctrl+A` (drop d'item dans l'inventaire Minecraft).
- **Combo native pour les caractères injectés en jeu** : quand un jeu compatible (Minecraft, Trackmania, jeux Unity, SDL, etc.) est au premier plan, les caractères AZERTY Global (`@`, `#`, accents, guillemets typo) sont désormais injectés via une combinaison de touches natives du clavier sous-jacent. Marche dans les chats et tous les champs de saisie modés (notamment la recherche d'items JEI dans Minecraft, qui était cassée auparavant).
- **Alt+code automatique pour les caractères inaccessibles** sur le layout natif (`É`, `«»`, `–`, `œ`, etc.) : injection via la séquence `Alt+0XXX` du Numpad pour permettre la frappe en jeu sans perdre la fonctionnalité Smart Caps Lock ni les guillemets typographiques.
- **Désactivation automatique sur jeux protégés par anti-cheat kernel-level** (Valorant, League of Legends, Fortnite, Apex Legends, Call of Duty, R6 Siege, PUBG, Tarkov, Genshin Impact, Honkai Star Rail, Roblox, FACEIT, Battlefield 2042, The Finals, Counter-Strike 2, Marvel Rivals, Helldivers 2, etc.) : AZERTY Global se met automatiquement en pause à l'ouverture du jeu pour éviter tout risque de bannissement, avec une bulle d'information ; réactivation automatique à la fermeture.
- **Le raccourci `Ctrl+Maj+Verr.Maj` est désormais refusé pendant la désactivation auto anti-cheat** : tant qu'un jeu protégé est au premier plan, l'utilisateur ne peut pas réactiver AZERTY Global, même via raccourci. Une bulle de sécurité explique le refus. Évite les bannissements accidentels.
- **Sous-menu de compatibilité par application** dans le menu de la zone de notification : permet de forcer la compatibilité jeu, ou la désactivation totale, pour une application précise détectée au premier plan. La désactivation utilisateur sur un process protégé par anti-cheat est refusée par sécurité.
- **Fonctionnement correct en RDP, VPN et applications qui simulent AltGr via `Ctrl+Alt`** : la séquence Alt+code utilisée pour injecter les caractères inaccessibles (`É`, `«»`, `–`, `œ`…) relâche désormais correctement les modificateurs physiques tenus dans ce mode. Auparavant l'application cible recevait `Ctrl+Alt+0XXX` au lieu de `Alt+0XXX`, ce qui pouvait déclencher des raccourcis au lieu de produire le caractère.

**Architecture interne**

- Refonte modulaire : nouvelle couche `IWin32Api` permettant l'injection de dépendances et facilitant la maintenance future.
- Suite de tests automatisés (~70 tests xUnit) couvrant la liste anti-cheat, la persistance des overrides utilisateur, la détection de mode, et la construction des séquences d'injection (combo native, Alt+code, fallback Unicode).
- Rotation automatique du journal d'erreurs à 5 Mo (au lieu de la troncature à 1 Mo précédente).

**Outils internes (build DEBUG uniquement)**

- Nouvelle entrée dans le menu tray « 🛠 Réinitialiser onboarding » pour faciliter les tests visuels du parcours.

## Version 0.9.6 — Avril 2026

**Consolidation**
- Audit complet de l'architecture et du code (16 fichiers, ~7 500 lignes).
- Aucun bug bloquant identifié — version de consolidation sans changement fonctionnel.

## Version 0.9.5 — Avril 2026

**Fiabilité de la publication Store**
- Alignement des métadonnées de release sur `0.9.5` côté application et `0.9.5.0` côté package Store.
- Ajout d'un contrôle de cohérence pour la chaîne `publish -> msix -> documentation`.

**Lancement automatique plus fiable**
- Les fenêtres de paramètres et d'accueil relisent désormais l'état réel de Windows au lieu d'un cache local.
- Les messages d'erreur distinguent correctement le mode MSIX du mode non packagé.

**Recherche de caractère**
- La copie dans le presse-papiers ne signale plus un succès sans validation réelle de `SetClipboardData`.
- La fenêtre gère maintenant les changements de DPI en recalculant polices, layout et taille.

**Robustesse interne**
- Le hook clavier peut être réinstallé sans fenêtre de coupure visible.
- Les composants auxiliaires (`CharacterSearch`, `VirtualKeyboard`) n'empêchent plus le remapping de démarrer s'ils échouent isolément.
- Nettoyage des `JsonDocument` temporaires et protection du log fatal contre les erreurs d'écriture.

## Version 0.9 — Mars 2026

**Démarrage automatique avec Windows**
- AZERTY Global peut maintenant se lancer automatiquement au démarrage de Windows, sans droits administrateur et sans modifier le registre.

**Raccourcis clavier personnalisables**
- Les raccourcis pour ouvrir le clavier virtuel et la recherche de caractère sont désormais configurables pour éviter les conflits avec vos autres applications.

**Meilleure compatibilité**
- Correction d'un problème où certaines touches mortes de l'AZERTY traditionnel pouvaient interférer avec la saisie.
- Les touches de modification (Maj, AltGr) ne restent plus « bloquées » dans de rares cas.

**Préparation Microsoft Store**
- AZERTY Global sera bientôt disponible sur le Microsoft Store pour une installation encore plus simple.

---

## Version 0.8 — Mars 2026

**Recherche de caractère**
- Nouveau : trouvez n'importe quel caractère en tapant son nom en français (« e accent aigu », « euro », « tiret cadratin »…) ou en collant directement le caractère recherché.
- Le résultat indique clairement la combinaison de touches à utiliser (ex : AltGr + E → €).
- La recherche surligne automatiquement les touches correspondantes sur le clavier virtuel.

---

## Version 0.7 — Mars 2026

**Clavier virtuel**
- Nouveau : un clavier virtuel affiche en temps réel les caractères disponibles selon les touches enfoncées (Maj, AltGr, Verrouillage Majuscule).
- Le clavier s'adapte quand vous appuyez sur une touche morte pour montrer les caractères accentués possibles.
- Fenêtre redimensionnable, repositionnable et toujours visible si vous le souhaitez.

**Écran d'accueil**
- Au premier lancement, un écran d'accueil explique les bases : AZERTY Global est actif, l'icône est dans la barre des tâches, et un raccourci clavier ouvre le clavier virtuel.

**Menu amélioré**
- L'icône dans la barre des tâches donne accès au clavier virtuel, à la recherche de caractère et au site azerty.global.

---

## Version 0.6 — Mars 2026

**Premier exécutable autonome**
- AZERTY Global est désormais un fichier unique qui fonctionne sans installation ni dépendance.

---

## Version 0.5 — Mars 2026

**Première version**
- Prise en charge complète de la disposition AZERTY Global 2026 avec ses 8 couches de caractères.
- Verrouillage Majuscule intelligent : n'affecte que les lettres, pas les chiffres ni les symboles.
- Icône dans la barre des tâches pour activer ou quitter le programme.
- Une seule instance peut tourner à la fois.

---

*Dernière mise à jour : 2026-09-26*
