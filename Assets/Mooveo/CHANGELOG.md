# Changelog — Mooveo SDK

## [1.6.0] — 2026-12-03

### Ajouté
- **Réglages des jeux dans l'application Mooveo** (`Runtime/Scripts/Settings`). Chaque build écrit à côté de
  l'exécutable `mooveo-settings.json`, la liste de tout ce qui se règle : Mooveo l'affiche dès le téléchargement.
  - **GlobalSettings et ses classes dérivées** : rien à déclarer. Titre du `[Header]`, aide du `[Tooltip]`, bornes du
    `[Range]` ; `[MooveoSetting]` précise libellé, bornes ou lecture seule, `[MooveoHidden]` cache un champ.
    Types : booléen, nombre, enum, texte, dossier, fichier, exécutable, objet et liste.
  - **Réglages rangés ailleurs** (PlayerPrefs, fichier maison) : une classe dérivée de `MooveoGameSettings`, trouvée
    automatiquement. Mooveo demande une valeur par `MooveoSettings.json` ; le jeu l'applique au lancement et y tient
    à jour les valeurs en vigueur.
- Menu **Mooveo/Réglages exposés à Mooveo…** ; Mooveo Publisher indique combien de réglages porte le build.
- Un build plus ancien reste jouable, sans écran de réglages.

## [1.5.0] — 2026-12-02

### Ajouté
- **Vérifications et calibration dans l'application Mooveo** (`Runtime/Scripts/Session`), au lieu de l'écran de départ de
  chaque jeu. Opt-in : un jeu y passe en créant ses exigences, menu **Mooveo/Exigences du jeu…**
  (`MooveoGameRequirements`, dans un dossier `Resources`). Chaque vérification y est obligatoire (bloque), facultative
  (avertit) ou non utilisée :
  - **fournies** : matériel, SteamVR et sa configuration, casque, périphériques, calibration, fichier de réglages, dossier
    d'export, espace disque, HotFolderPrint, EOS Utility ;
  - **déclarées sans code** : un logiciel ou un dossier, dans l'inspecteur ;
  - **codées** : une classe dérivée de `SyncSystemCheck`, trouvée automatiquement (bouton « Coder une nouvelle
    vérification… »). Le jeu l'évalue et transmet son verdict.
- **Liste donnée au lancement** (`MooveoCheckExport`) : Mooveo démarre d'abord le jeu avec
  `-batchmode -nographics -mooveo-checks=<fichier>`. Il écrit la liste en JSON, avec les vrais réglages du poste, et se ferme,
  sans SteamVR ni scène de jeu. `mooveo.json`, écrit par le build à côté de l'exécutable, dit que le jeu sait le faire.
- **« Résoudre » dans Mooveo** : les réparations implémentent `IDescribedRepair` (dossier, logiciel, lancement, création) et
  Mooveo les joue ; celles qui ne posent aucune question (`ActionRepair`) sont jouées par le jeu, à la demande de Mooveo
  (`-mooveo-repair=`). Une réparation maison qui pose des questions doit implémenter `IDescribedRepair`.
- Mooveo lance ensuite le jeu avec `-mooveo-session=<fichier>` (`MooveoSession`) : matériel, écran et calibration.
  `HardwareProfiles.Current` et `MooveoConfigManager.Load` / `Exists` répondent avec ces valeurs : rien à changer dans le jeu.
  `CalibrationManager` charge directement la scène du jeu. Seules les vérifications de portée `CheckScope.Game` restent jouées
  dans le jeu.
- Lancé sans Mooveo, un build refuse de démarrer, avant SteamVR (`MooveoLaunchGuard`). L'éditeur et les Development Builds
  gardent l'écran de calibration.
- Mooveo Publisher annonce la version minimale de Mooveo pour ces jeux.

### Migration
- Sans exigences, rien ne change. Avec : distribuer Mooveo 1.2.0 AVANT le jeu.
- La scène de calibration reste la première du build : elle porte les objets persistants (`GlobalSettings`).

## [1.4.1] — 2026-12-02

### Corrigé
- **Mooveo Publisher : les jeux écrasaient les réglages des autres.** Le jeu est désormais rangé dans un sous-dossier
  `build/` du paquet (`GamePackage`). `GlobalSettings.json`, `Import/` et `Export/` étant placés un niveau au-dessus de
  l'exécutable (`GlobalSettings.AppRoot`), ils tombaient dans le dossier `Games/` commun : lancer un jeu y effaçait les
  réglages des autres. Un package qui contient déjà `build/` (GraffWall) est repris tel quel.
- **Mooveo Publisher : « Archive corrompue » à l'installation** avec le launcher 1.1.7. L'empreinte du ZIP est écrite en
  hexadécimal seul, sans préfixe `sha256:`.

### Migration
- Republier les jeux publiés avec une version antérieure : leur paquet garde l'ancienne disposition.

## [1.4.0] — 2026-11-23

### Ajouté
- **Positions des joueurs** (`Runtime/Positioning`, assembly `Mooveo.Positioning`, namespace `Mooveo.Positioning`), repris
  de Mooveo Rafting : chaque joueur se place, tient sa manette ou son tracker immobile et valide à la gâchette.
  - Données : `PlayAreaSpace` (repère de l'écran calibré), sources `TrackedPointerSource` / `DelegatePointerSource` /
    `SimulatedPointerSource`, `CaptureSettings` + `PositionCapture` (validation, refus si l'appareil bouge, validation
    automatique en option), `PositionSession` + `Participant`, `LateralOrdering` (classement gauche → droite).
  - Aperçu 3D des manettes : `PlayAreaPreview` (studio rendu dans une texture, sur un calque dédié caché aux autres
    caméras ; chaque appareil à sa pose réelle avec rayon, impact sur l'écran et anneau au sol), apparence
    `PlayAreaPreviewStyle` (modèle par profil matériel : prefab ou modèles intégrés manette PICO / tracker Vive).
  - Interface UI Toolkit `PlayAreaPreviewElement` (feuille par défaut `Resources/MooveoPositioning/PlayAreaPreview.uss`,
    classes `.mooveo-positions__*`) et écran prêt à l'emploi `PositionFlow` (`Open` / `Close`, marche aussi en pause).
  - Tests : `Mooveo.Positioning.Tests` (EditMode, 18) et `Mooveo.Positioning.PlayModeTests` (3) ; pour les lancer
    depuis un jeu, ajouter `"testables": ["com.bl0bli.mooveo"]` à son manifest.
- URP facultatif : sans `com.unity.render-pipelines.universal`, la caméra de l'aperçu n'est simplement pas réglée pour
  URP (define `MOOVEO_URP`) et le calque est masqué via `Camera.onPreCull`.

### Corrigé
- **Lancement de SteamVR en IL2CPP** : `AppLauncher.LaunchProcess` démarre le processus sans shell
  (`UseShellExecute = false`). En IL2CPP, `ShellExecute` échouait (exception « Success ») : SteamVR, HotFolderPrint et
  EOS Utility ne se lançaient pas, et la vérification « SteamVR » restait en échec. Les builds Mono n'étaient pas touchés.
- Doc de `SteamVR_Standalone.PublishCurrentPoses` : ne plus conseiller de couper l'affichage XR en headless (SteamVR
  n'identifie alors plus le jeu dans le casque) ; retirer plutôt le miroir de la fenêtre (`XRSettings.gameViewRenderMode`).

### Migration (jeu qui avait sa copie du module, comme Rafting)
- Supprimer la copie locale (`Scripts/Mooveo/Positioning/`) en même temps que la montée de version : mêmes noms de
  classes, mêmes GUID de scripts — les assets de style existants pointent alors sur ceux du SDK sans retouche.

## [1.3.0] — 2026-10-19

Ajouts demandés par Mooveo Rafting : ce que le jeu faisait par réflexion ou recopiait du SDK.

### Ajouté
- **Projection d'un rayon sur l'écran calibré** : `CalibrationManagerBase.TryProjectRay(origin, direction, out viewport)`,
  plus `PlayAreaRight`, `HasPlayArea` et `LoadSaved()` (charge la calibration enregistrée sans scène de calibration).
- **`MooveoPlayArea`** : zone de jeu calibrée sans effet de bord (aucune calibration appliquée), pour les menus et
  les jeux qui ne font que viser l'écran.
- **Publication des poses OpenVR** : `SteamVR_Standalone.PublishPoses(poses)` et `PublishCurrentPoses(origin)`,
  pour diffuser les poses aux `SteamVR_Tracker` quand l'affichage XR est coupé (headless), sans réflexion.
- **Routage des manettes** (`MooveoDeviceRouting`) : `IsHeadless`, `TryGetHand` (main gauche / droite ou raison du
  refus), `ConfigureTracking`, `EnsureOpenVRPoseSource`.
- **Suivi des arrivées / départs** (`MooveoDeviceWatcher`) : événements `Joined(device, isLeft)`, `Left(device)`,
  `Rejected(device, raison)`, filtrés par profil matériel.

### Modifié
- `MooveoDeviceManager` ignore les périphériques que le profil matériel rejette (`HardwareDeviceRouting.Rejects`).
- `SteamVR_Standalone` publie ses poses sur `RenderPipelineManager.beginContextRendering` (API non obsolète).

### Corrigé
- `ToolInputdDebugger.uxml` et `VisionOS.uss` référençaient des chemins absolus d'un autre projet
  (erreur d'import dans les jeux).

### Migration depuis 1.2.1
- Une calibration dégénérée (gauche et droite confondues) fait désormais échouer `CalculatePlayAreaMaths`
  (`HasPlayArea` reste faux) au lieu de produire une zone nulle.

## [1.2.1] — 2026-10-16

### Modifié
- **Vérifications de logiciels tiers en opt-in** (`MooveoSoftwareChecks`). Aucune n'est active
  par défaut : un jeu déclare au démarrage les logiciels qu'il utilise —
  `MooveoSoftwareChecks.Enable(MooveoSoftware.SteamVR | MooveoSoftware.EosUtility)`.
  Logiciels fournis : SteamVR (présence + configuration), HotFolderPrint (installation, bordures,
  gabarits, dossier d'impression), EOS Utility (installation, lancement, dossier photo).
- HotFolderPrint désactivé : plus de détection ni d'écriture de gabarits au démarrage de la
  calibration.
- Logiciel propre au jeu : écrire sa propre vérification (`SyncSystemCheck`) dans le jeu,
  découverte et active d'office ; « Résoudre » via `SoftwareInfo` + `MissingSoftwareRepair` /
  `LaunchSoftwareRepair`.

### Migration depuis 1.2.0
- Un jeu qui comptait sur ces vérifications doit les activer (`RuntimeInitializeLoadType.BeforeSceneLoad`).
  Les lignes natives de la liste de calibration (types SteamVR, HotFolder…) restent pilotées par la scène.

## [1.2.0] — 2026-10-16

Synchronisation avec le système de GraffWall V3 : tout ce qui relève du système (calibration,
tracking, profils matériel / SteamVR, vérifications de démarrage, réparations, notifications,
popups) fait désormais partie du SDK.

### Ajouté
- **Profil matériel** (`Hardware/`) : Vive Trackers ou PICO 4 Enterprise, choisi au premier
  lancement, mémorisé par poste, modifiable en calibration (bouton « Matériel ») et en jeu.
  Point d'accès unique : `HardwareProfiles.Current`.
- **Configuration SteamVR automatique** selon le profil (`SteamVRConfig`, `SteamVRBootstrap`,
  `SteamVRChaperoneGuard`), avec sauvegarde préalable. Script équivalent : `Tools~/steamvr`.
- **Vérifications de démarrage** (`SystemCheck/`) : périphériques, calibration, profil matériel,
  SteamVR, HotFolderPrint, EOS Utility, dossiers, disque, build. Une vérification = une classe
  implémentant `ISystemCheck` : celles déclarées par le JEU sont découvertes automatiquement.
- **Réparations** (« Résoudre ») : localisation de logiciels, création de dossiers, réécriture de
  configuration SteamVR.
- **Notifications globales** (`NotificationCenter`), journal d'erreurs persistant, popups de choix
  (`ChoicePopup`) et guides illustrés (`GuidePopup`).
- **Pointage UI** : souris sur tous les panneaux (`MouseUIBridge`), panneaux d'écran
  (`ScreenSpaceUI`), défilement tactile.
- **`MooveoGameHooks`** : points d'extension du SDK vers le jeu (hôte des popups, curseurs
  redessinés sur les notifications, panneaux de joueur, modales du jeu, surface de jeu, nom de
  l'application). Rien n'est obligatoire : sans branchement, le comportement est celui d'une
  scène de calibration.
- Éditeur : fenêtre **Mooveo/Matériel…** et hook de build qui cuit le profil choisi.

### Modifié
- `GlobalSettings` : réglages **système** uniquement, fichier `GlobalSettings.json` à la racine de
  l'application (éditeur et build), chargement « Smart Merge » (le fichier est complété puis
  réécrit à chaque lancement). Nouveaux réglages : `TrackingHardware`, `LogsPath`,
  `CameraPicturesPath`, `DefaultPrintPath`, `DNPBanner*`. Extensible par héritage
  (`ApplyDefaultPaths`, `RequiredDirectories`, `ForceNotifyAll`, `LoadSettings` virtuels).
- Écran de calibration : bouton « Commencer » (test souris en mode Admin), liste des
  vérifications défilante, textes en français, nouvelle feuille de style.
- `DefaultController` : un `ControllerShortcutHandler` non renseigné n'est plus une erreur.

### Corrigé
- Les seuils de linéarité / symétrie réglés à l'inspecteur sont enfin appliqués.
- Calibration affinée (9 points) persistée en 3 points moyennés par colonne.

### Migration depuis 1.1.x
- ⚠ **Emplacement des réglages** : `StreamingAssets/global_settings.json` n'est plus lu. Les
  réglages vivent dans `GlobalSettings.json` à la racine du projet (éditeur) ou deux niveaux
  au-dessus de `<Jeu>_Data` (build). Recopier ses valeurs si besoin ; le fichier est créé au
  premier lancement.
- `GlobalSettings` détruit désormais le GameObject en double et passe en `DontDestroyOnLoad`.
- Ligne de commande : `-mooveo-hardware=vive|pico` force le profil matériel.
- Unity **6000.0** minimum.
- API utilisées par les jeux existants (`DefaultController`, `InputReader.SetInputConfig`,
  `MooveoDeviceManager.SetupPlayer/RemovePlayer`, `CalibrationManagerBase.ApplyCalibration`) :
  inchangées.

## [1.1.0] — 2026-06-15
- Alignement sur le dossier Mooveo de GraffWall V3 (mai–juin 2026) : mode Admin, verrouillage
  rotation / taille du curseur, feedback d'erreurs de calibration, `VirtualMouseDriver`, `UIToast`.
