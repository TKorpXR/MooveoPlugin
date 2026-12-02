using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;

/// <summary>
/// Ce que Mooveo doit vérifier AVANT de lancer le jeu, choisi par le développeur du jeu.
///
/// Un seul asset par jeu, dans un dossier <c>Resources</c> (menu « Mooveo/Exigences du jeu… »). Trois
/// façons d'y ajouter une vérification :
/// - activer une vérification FOURNIE par le SDK (SteamVR, calibration, dossier d'export…) ;
/// - DÉCLARER un logiciel ou un dossier dans l'inspecteur, sans code ;
/// - en CODER une : une classe dérivée de <see cref="SyncSystemCheck"/>, trouvée automatiquement.
///
/// Mooveo demande cette liste au jeu au moment du lancement (<see cref="MooveoCheckExport"/>), fait les
/// vérifications, aide à résoudre ce qui manque, puis lance le jeu (<see cref="MooveoSession"/>).
///
/// ⚠ La PRÉSENCE de cet asset fait passer le jeu sous Mooveo : lancé autrement, un build refuse de
/// démarrer (cf. <see cref="MooveoLaunchGuard"/>). Sans lui, le jeu garde son propre écran de
/// vérification et de calibration, comme avec les SDK antérieurs à 1.5.
/// </summary>
public class MooveoGameRequirements : ScriptableObject
{
    public const string ResourceName = "MooveoGameRequirements";

    /// <summary>
    /// Fichier écrit à côté de l'exécutable par le build. Il dit seulement à Mooveo que ce jeu sait
    /// donner la liste de ses vérifications : un jeu plus ancien démarrerait pour de bon.
    /// </summary>
    public const string FileName = "mooveo.json";

    /// <summary>Version du format. À incrémenter seulement si une ancienne application ne saurait plus le lire.</summary>
    public const int Schema = 1;

    /// <summary>Première version de l'application Mooveo qui sait préparer une session.</summary>
    public const string MinLauncherVersion = "1.2.0";

    public enum Need
    {
        [InspectorName("Non utilisé")] No,
        [InspectorName("Facultatif (avertit)")] Optional,
        [InspectorName("Obligatoire (bloque)")] Required
    }

    /// <summary>Logiciel à trouver (et à lancer) avant le jeu, déclaré sans code.</summary>
    [Serializable]
    public class SoftwareEntry
    {
        [Tooltip("Nom affiché, par exemple « OBS Studio ».")]
        public string Name = "";
        public Need Need = Need.Optional;
        [Tooltip("Exécutables acceptés, le premier est celui qu'on lance (« obs64.exe »).")]
        public string[] ExeNames = Array.Empty<string>();
        [Tooltip("Le logiciel doit tourner, pas seulement être installé.")]
        public bool MustRun = true;
        [Tooltip("Dossiers d'installation habituels.")]
        public string[] KnownFolders = Array.Empty<string>();
        [Tooltip("Réglage (texte) de GlobalSettings qui porte le chemin de l'exécutable. Vide = retenu par Mooveo.")]
        public string Setting = "";
        [Tooltip("Page de téléchargement. Vide = pas de choix « Installer ».")]
        public string InstallUrl = "";
    }

    /// <summary>Dossier dont le jeu a besoin, déclaré sans code.</summary>
    [Serializable]
    public class FolderEntry
    {
        [Tooltip("Nom affiché, par exemple « Musiques ».")]
        public string Name = "";
        public Need Need = Need.Optional;
        [Tooltip("Réglage (texte) de GlobalSettings qui porte le chemin du dossier. Obligatoire.")]
        public string Setting = "";
        [Tooltip("Autres noms possibles du dossier, pour le retrouver sur le disque.")]
        public string[] Aliases = Array.Empty<string>();
        [Tooltip("Fichiers attendus dans le dossier (« .mp3 »). Vide = n'importe lesquels.")]
        public string[] Extensions = Array.Empty<string>();
        [Tooltip("Nombre minimal de fichiers attendus."), Min(0)]
        public int MinFiles;
    }

    /// <summary>Choix du développeur pour une vérification codée (par défaut : facultative).</summary>
    [Serializable]
    public class CodedEntry
    {
        public string Type = "";
        public Need Need = Need.Optional;
    }

    [Header("Suivi")]
    [Tooltip("Matériel de suivi choisi dans Mooveo (Vive Trackers ou PICO 4 Enterprise).")]
    public Need Hardware = Need.Optional;

    [Tooltip("SteamVR installé, démarré et prêt.")]
    public Need SteamVR = Need.Required;

    [Tooltip("Réglages de SteamVR adaptés au matériel choisi dans Mooveo.")]
    public Need SteamVRConfiguration = Need.Optional;

    [Tooltip("Casque suivi. Ignoré avec des Vive Trackers.")]
    public Need Headset = Need.Optional;

    [Tooltip("Manettes ou trackers allumés et suivis, selon le matériel choisi dans Mooveo.")]
    public Need Devices = Need.Required;

    [Tooltip("Nombre minimal d'appareils suivis."), Min(1)]
    public int MinDevices = 1;

    [Tooltip("Calibration de l'écran sur lequel le jeu s'affiche.")]
    public Need Calibration = Need.Required;

    [Header("Configuration")]
    [Tooltip("GlobalSettings.json lisible et enregistrable.")]
    public Need SettingsFile = Need.Optional;

    [Tooltip("Dossier d'export présent et accessible en écriture.")]
    public Need ExportFolder = Need.Optional;

    [Tooltip("Place libre sur le disque d'export.")]
    public Need DiskSpace = Need.Optional;

    [Tooltip("Place libre minimale, en Mo."), Min(1)]
    public int MinDiskSpaceMb = 500;

    [Header("Logiciels connus du SDK")]
    [Tooltip("DNP Hot Folder (impression) : logiciel, dossier d'impression, bordures et gabarits.")]
    public Need HotFolderPrint = Need.No;

    [Tooltip("Canon EOS Utility (appareil photo) : logiciel et dossier des prises de vue.")]
    public Need EosUtility = Need.No;

    [Header("Propres au jeu, sans code")]
    public List<SoftwareEntry> Software = new List<SoftwareEntry>();
    public List<FolderEntry> Folders = new List<FolderEntry>();

    // Affichés par l'inspecteur dédié, qui liste les vérifications trouvées dans le code.
    [HideInInspector] public List<CodedEntry> Coded = new List<CodedEntry>();

    /// <summary>Exigences du jeu, ou null s'il n'est pas passé sous Mooveo.</summary>
    public static MooveoGameRequirements Load() => Resources.Load<MooveoGameRequirements>(ResourceName);

    // =========================================================================
    // Vérifications codées : évaluées par le jeu
    // =========================================================================

    /// <summary>Choix fait pour cette vérification codée.</summary>
    public Need NeedOf(ISystemCheck check)
    {
        string type = check.GetType().FullName;
        foreach (CodedEntry entry in Coded)
            if (entry.Type == type) return entry.Need;
        return Need.Optional;
    }

    /// <summary>
    /// Vérification que le jeu peut évaluer pour Mooveo : ni faite par Mooveo lui-même, ni dépendante
    /// d'une scène de jeu, ni liée à un logiciel que le jeu n'utilise pas.
    /// </summary>
    public bool CanEvaluate(ISystemCheck check)
    {
        if (check is ICheckedByMooveo || (check.Scope & CheckScope.Calibration) == 0) return false;
        return !(check is ISoftwareCheck software) || Uses(software.Software);
    }

    public bool Evaluates(ISystemCheck check) => CanEvaluate(check) && NeedOf(check) != Need.No;

    private bool Uses(MooveoSoftware software) =>
        ((software & MooveoSoftware.SteamVR) == 0 || SteamVR != Need.No) &&
        ((software & MooveoSoftware.HotFolderPrint) == 0 || HotFolderPrint != Need.No) &&
        ((software & MooveoSoftware.EosUtility) == 0 || EosUtility != Need.No);

    // =========================================================================
    // Vérifications déclarées : faites par Mooveo
    // =========================================================================

    /// <summary>Contenu de <c>mooveo.json</c>, écrit par le build.</summary>
    public static string BuildJson(string product, string version, string sdkVersion) => new JObject
    {
        ["schema"] = Schema,
        ["product"] = product,
        ["version"] = version,
        ["sdk_version"] = sdkVersion,
        ["min_launcher_version"] = MinLauncherVersion
    }.ToString();

    /// <summary>
    /// Vérifications que MOOVEO fait lui-même. ⚠ <c>id</c> et <c>type</c> sont un CONTRAT avec
    /// l'application : on en ajoute, on n'en renomme pas.
    /// </summary>
    /// <param name="setting">Valeur d'un réglage de GlobalSettings, par son nom.</param>
    public JArray DeclaredChecks(string settingsPath, Func<string, string> setting)
    {
        var list = new JArray();

        JObject Add(Need need, string id, string type, string label, string category)
        {
            var entry = new JObject
            {
                ["id"] = id,
                ["type"] = type,
                ["name"] = label,
                ["category"] = category,
                ["required"] = need == Need.Required
            };
            if (need != Need.No) list.Add(entry);
            return entry;
        }

        void AddSoftware(Need need, string id, SoftwareInfo info, bool mustRun = true)
        {
            JObject entry = Add(need, id, "software", info.Name, CheckCategory.ThirdParty);
            entry["software"] = RepairDescription.Software(info, setting);
            entry["must_run"] = mustRun;
        }

        JObject AddFolder(Need need, string id, string title, string category, string label, string settingName,
                          string[] aliases = null, string[] extensions = null, string[] extraRoots = null)
        {
            JObject entry = Add(need, id, "folder", title, category);
            entry["folder"] = RepairDescription.Folder(label, settingName, setting(settingName), aliases, extensions, extraRoots);
            return entry;
        }

        Add(Hardware, "hardware", "hardware", "Matériel de suivi", CheckCategory.Hardware);
        Add(SteamVR, "steamvr", "steamvr", "SteamVR", CheckCategory.Hardware)["software"] =
            RepairDescription.Software(KnownSoftware.SteamVR, setting);
        Add(SteamVRConfiguration, "steamvr_config", "steamvr_config", "Configuration SteamVR", CheckCategory.Hardware);
        Add(Headset, "headset", "headset", "Casque", CheckCategory.Hardware);
        Add(Devices, "devices", "devices", "Périphériques de jeu", CheckCategory.Hardware)["min"] = Mathf.Max(1, MinDevices);
        Add(Calibration, "calibration", "calibration", "Calibration de l'écran", CheckCategory.Hardware);

        Add(SettingsFile, "settings_file", "settings_file", "Fichier de réglages", CheckCategory.Configuration)["path"] = settingsPath;
        AddFolder(ExportFolder, "export_folder", "Dossier d'export", CheckCategory.Configuration,
                  "d'export", "DefaultExportPath", new[] { "save", "Export" });
        JObject disk = Add(DiskSpace, "disk_space", "disk_space", "Espace disque", CheckCategory.Configuration);
        disk["setting"] = "DefaultExportPath";
        disk["path"] = setting("DefaultExportPath");
        disk["min_mb"] = MinDiskSpaceMb;

        AddSoftware(HotFolderPrint, "hotfolder", KnownSoftware.HotFolderPrint);
        // Le dossier surveillé vit sous l'installation HotFolder : on y cherche d'abord.
        string hotFolder = HotFolderPrint != Need.No ? HotFolderLocator.Resolve().Root : null;
        AddFolder(HotFolderPrint, "print_folder", "Dossier d'impression", CheckCategory.ThirdParty,
                  "d'impression", "DefaultPrintPath", null, null, string.IsNullOrEmpty(hotFolder) ? null : new[] { hotFolder });
        AddSoftware(EosUtility, "eos_utility", KnownSoftware.EosUtility);
        AddFolder(EosUtility, "camera_folder", "Dossier photo", CheckCategory.ThirdParty,
                  "Photos de l'appareil", "CameraPicturesPath", new[] { "Photo", "Photos" }, PathChecks.ImageExtensions);

        foreach (SoftwareEntry s in Software)
        {
            if (string.IsNullOrWhiteSpace(s.Name) || s.ExeNames.Length == 0) continue;
            AddSoftware(s.Need, "software:" + s.Name, new SoftwareInfo
            {
                Name = s.Name,
                Setting = s.Setting,
                ExeNames = s.ExeNames,
                ProcessNames = Array.ConvertAll(s.ExeNames, Path.GetFileNameWithoutExtension),
                RegistryNames = new[] { s.Name },
                KnownFolders = s.KnownFolders,
                InstallUrl = s.InstallUrl
            }, s.MustRun);
        }

        foreach (FolderEntry f in Folders)
        {
            if (string.IsNullOrWhiteSpace(f.Name) || string.IsNullOrWhiteSpace(f.Setting)) continue;
            AddFolder(f.Need, "folder:" + f.Name, f.Name, CheckCategory.Configuration,
                      f.Name, f.Setting, f.Aliases, f.Extensions)["min_files"] = f.MinFiles;
        }

        return list;
    }
}
