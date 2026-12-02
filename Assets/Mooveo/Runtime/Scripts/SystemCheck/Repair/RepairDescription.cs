using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

/// <summary>
/// Réparation que l'application Mooveo sait jouer à la place du jeu : elle se DÉCRIT en JSON. Les
/// autres restent possibles si elles ne posent aucune question : Mooveo les demande au jeu (cf.
/// <see cref="MooveoCheckExport"/>).
/// </summary>
public interface IDescribedRepair
{
    JObject Describe();
}

/// <summary>Formats partagés avec l'application Mooveo.</summary>
public static class RepairDescription
{
    public static JObject Software(SoftwareInfo info, Func<string, string> setting) => new JObject
    {
        ["name"] = info.Name,
        ["setting"] = info.Setting ?? "",
        ["path"] = string.IsNullOrEmpty(info.Setting) ? "" : setting(info.Setting) ?? "",
        ["exe_names"] = List(info.ExeNames),
        ["process_names"] = List(info.ProcessNames),
        ["registry_names"] = List(info.RegistryNames),
        ["known_folders"] = List(info.KnownFolders),
        ["install_url"] = info.InstallUrl ?? ""
    };

    public static JObject Folder(string label, string setting, string path, IEnumerable<string> aliases,
                                 string[] extensions, string[] extraRoots, bool pickOnly = false) => new JObject
    {
        ["label"] = label,
        ["setting"] = setting ?? "",
        ["path"] = path ?? "",
        ["aliases"] = List(aliases),
        ["extensions"] = List(extensions),
        ["extra_roots"] = List(extraRoots),
        ["pick_only"] = pickOnly
    };

    private static JArray List(IEnumerable<string> values)
    {
        var array = new JArray();
        if (values != null)
            foreach (string value in values) array.Add(value);
        return array;
    }
}
