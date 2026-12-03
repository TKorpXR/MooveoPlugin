using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using GlobalSettings.Core;
using Newtonsoft.Json.Linq;
using UnityEngine;

/// <summary>
/// Liste de tout ce qui se règle dans un jeu, écrite par le build à côté de l'exécutable (<see cref="FileName"/>) :
/// l'application Mooveo peut ainsi afficher les réglages dès le téléchargement, sans avoir jamais lancé le jeu.
/// <list type="bullet">
/// <item><c>source: "global"</c> : champ de GlobalSettings, lu et écrit dans GlobalSettings.json au chemin <c>path</c> ;</item>
/// <item><c>source: "game"</c> : réglage déclaré par une classe <see cref="MooveoGameSettings"/>, échangé par
/// <see cref="ValuesFileName"/> (cf. <see cref="MooveoSettingsStore"/>).</item>
/// </list>
/// Les deux fichiers de valeurs sont à la racine de l'application (<c>GlobalSettings.AppRoot</c>).
/// </summary>
public static class MooveoSettingsSchema
{
    public const string FileName = "mooveo-settings.json";
    public const string ValuesFileName = "MooveoSettings.json";
    public const int Schema = 1;

    private const int MaxDepth = 4;
    private const string DefaultGroup = "Général";

    /// <param name="global">GlobalSettings du jeu avec les valeurs de ses scènes ; null s'il n'y en a pas.</param>
    public static JObject Build(GlobalSettings.Core.GlobalSettings global, IEnumerable<MooveoGameSetting> game,
        string product, string version, string sdkVersion)
    {
        var settings = new JArray();
        if (global != null) AddGlobal(settings, global);
        foreach (MooveoGameSetting setting in game ?? Enumerable.Empty<MooveoGameSetting>()) AddGame(settings, setting);

        return new JObject
        {
            ["schema"] = Schema,
            ["product"] = product,
            ["version"] = version,
            ["sdk_version"] = sdkVersion,
            ["settings"] = settings
        };
    }

    private static void AddGame(JArray settings, MooveoGameSetting setting)
    {
        try
        {
            var entry = new JObject
            {
                ["id"] = "game." + setting.Id,
                ["source"] = "game",
                ["path"] = new JArray(setting.Id),
                ["group"] = setting.Group.Length > 0 ? setting.Group : DefaultGroup,
                ["label"] = setting.Label,
                ["help"] = setting.Help,
                ["type"] = setting.Type,
                ["default"] = setting.DefaultValue()
            };
            Bounds(entry, setting.Min, setting.Max, setting.Step);
            if (setting.Unit.Length > 0) entry["unit"] = setting.Unit;
            if (setting.Scale != 1) entry["scale"] = setting.Scale;
            if (setting.Choices != null) entry["choices"] = setting.Choices.DeepClone();
            settings.Add(entry);
        }
        catch (Exception e) { Debug.LogError($"[MooveoSettings] Réglage « {setting.Id} » ignoré : {e.Message}"); }
    }

    private static void AddGlobal(JArray settings, GlobalSettings.Core.GlobalSettings instance)
    {
        JObject saved = JObject.Parse(JsonUtility.ToJson(instance));
        string group = DefaultGroup;
        foreach (FieldInfo field in SerializedFields(instance.GetType(), typeof(MonoBehaviour)))
        {
            var header = field.GetCustomAttribute<HeaderAttribute>();
            if (header != null) group = header.header;

            if (Hidden(field)) continue;

            var path = new JArray(field.Name);
            JObject entry = Describe(field, field.FieldType, saved[field.Name], path, 0);
            if (entry == null)
            {
                Debug.LogWarning($"[MooveoSettings] {instance.GetType().Name}.{field.Name} : type {field.FieldType.Name} " +
                                 "non réglable depuis Mooveo.");
                continue;
            }

            entry.AddFirst(new JProperty("group", group));
            entry.AddFirst(new JProperty("path", path));
            entry.AddFirst(new JProperty("source", "global"));
            entry.AddFirst(new JProperty("id", "global." + field.Name));
            settings.Add(entry);
        }
    }

    private static bool Hidden(FieldInfo field)
        => field.GetCustomAttribute<MooveoHiddenAttribute>() != null
           || field.GetCustomAttribute<MooveoSettingAttribute>() == null && field.GetCustomAttribute<HideInInspector>() != null;

    /// <summary>Champs enregistrés par Unity, ceux de la classe de base d'abord.</summary>
    private static IEnumerable<FieldInfo> SerializedFields(Type type, Type stop)
    {
        var chain = new Stack<Type>();
        for (Type t = type; t != null && t != stop && t != typeof(object) && t != typeof(ValueType); t = t.BaseType) chain.Push(t);
        foreach (Type t in chain)
            foreach (FieldInfo field in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                         .OrderBy(f => f.MetadataToken))
            {
                if (field.IsInitOnly || field.IsNotSerialized) continue;
                if (field.IsPublic || field.GetCustomAttribute<SerializeField>() != null) yield return field;
            }
    }

    /// <summary>
    /// Description d'un champ, ou null si Mooveo ne sait pas le régler. <paramref name="path"/> reçoit les clés
    /// ajoutées par les enveloppes (<c>_value</c>, <c>_list</c>) ; <paramref name="saved"/> est ce que Unity enregistre
    /// pour ce champ, et donne la valeur par défaut sous la forme exacte attendue dans le fichier.
    /// </summary>
    private static JObject Describe(FieldInfo field, Type type, JToken saved, JArray path, int depth)
    {
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ObservableSetting<>))
        {
            path.Add("_value");
            type = type.GetGenericArguments()[0];
            saved = (saved as JObject)?["_value"];
        }
        else if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ObservableList<>))
        {
            path.Add("_list");
            type = typeof(List<>).MakeGenericType(type.GetGenericArguments()[0]);
            saved = (saved as JObject)?["_list"];
        }

        var attribute = field?.GetCustomAttribute<MooveoSettingAttribute>();
        string name = field?.Name ?? "";
        var entry = new JObject
        {
            ["label"] = attribute?.Label ?? Nicify(name),
            ["help"] = attribute?.Help ?? field?.GetCustomAttribute<TooltipAttribute>()?.tooltip ?? ""
        };
        if (attribute != null && attribute.ReadOnly) entry["read_only"] = true;
        if (!string.IsNullOrEmpty(attribute?.Unit)) entry["unit"] = attribute.Unit;

        var range = field?.GetCustomAttribute<RangeAttribute>();
        var minimum = field?.GetCustomAttribute<MinAttribute>();
        double min = attribute != null && !double.IsNaN(attribute.Min) ? attribute.Min
            : range != null ? range.min : minimum != null ? minimum.min : double.NaN;
        double max = attribute != null && !double.IsNaN(attribute.Max) ? attribute.Max : range != null ? range.max : double.NaN;
        double step = attribute != null ? attribute.Step : double.NaN;

        if (type == typeof(bool)) entry["type"] = "bool";
        else if (type.IsEnum && type.GetCustomAttribute<FlagsAttribute>() == null)
        {
            entry["type"] = "enum";
            entry["choices"] = new JArray(type.GetFields(BindingFlags.Public | BindingFlags.Static).OrderBy(f => f.MetadataToken)
                .Select(f => new JObject
                {
                    ["value"] = Convert.ToInt64(f.GetRawConstantValue(), CultureInfo.InvariantCulture),
                    ["label"] = f.GetCustomAttribute<InspectorNameAttribute>()?.displayName ?? Nicify(f.Name)
                }));
        }
        else if (type.IsEnum || type == typeof(int) || type == typeof(long) || type == typeof(short) || type == typeof(byte)
                 || type == typeof(uint) || type == typeof(ushort) || type == typeof(sbyte) || type == typeof(ulong))
        {
            entry["type"] = "int";
            Bounds(entry, min, max, step);
        }
        else if (type == typeof(float) || type == typeof(double))
        {
            entry["type"] = "float";
            Bounds(entry, min, max, step);
        }
        else if (type == typeof(string)) entry["type"] = TextKind(name);
        else if (typeof(UnityEngine.Object).IsAssignableFrom(type) || depth >= MaxDepth) return null;
        else if (ElementType(type) is Type element)
        {
            var itemPath = new JArray();
            JObject item = Describe(null, element, Saved(element), itemPath, depth + 1);
            if (item == null) return null;
            item["path"] = itemPath;
            entry["type"] = "list";
            entry["item"] = item;
        }
        else if (IsRecord(type))
        {
            var template = Saved(type) as JObject;
            var fields = new JArray();
            foreach (FieldInfo sub in SerializedFields(type, typeof(object)))
            {
                if (Hidden(sub)) continue;
                var subPath = new JArray(sub.Name);
                JObject described = Describe(sub, sub.FieldType, template?[sub.Name], subPath, depth + 1);
                if (described == null) continue;
                described["path"] = subPath;
                fields.Add(described);
            }
            if (fields.Count == 0) return null;
            entry["type"] = "object";
            entry["fields"] = fields;
        }
        else return null;

        if (saved != null) entry["default"] = saved.DeepClone();
        return entry;
    }

    private static void Bounds(JObject entry, double min, double max, double step)
    {
        if (!double.IsNaN(min)) entry["min"] = Math.Round(min, 6);
        if (!double.IsNaN(max)) entry["max"] = Math.Round(max, 6);
        if (!double.IsNaN(step) && step > 0) entry["step"] = Math.Round(step, 6);
    }

    private static Type ElementType(Type type)
    {
        if (type.IsArray) return type.GetArrayRank() == 1 ? type.GetElementType() : null;
        return type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>) ? type.GetGenericArguments()[0] : null;
    }

    private static bool IsRecord(Type type)
    {
        if (type == typeof(Vector2) || type == typeof(Vector3) || type == typeof(Vector4) || type == typeof(Color)
            || type == typeof(Vector2Int) || type == typeof(Vector3Int)) return true;
        return !type.IsPrimitive && !type.IsGenericType && !typeof(IEnumerable).IsAssignableFrom(type)
               && type.GetCustomAttribute<SerializableAttribute>() != null;
    }

    /// <summary>Un élément neuf tel que Unity l'enregistre (modèle d'une ligne ajoutée à une liste), ou null.</summary>
    private static JToken Saved(Type type)
    {
        if (type == typeof(string)) return "";
        try
        {
            object value = Activator.CreateInstance(type);
            if (type.IsEnum) return Convert.ToInt64(value, CultureInfo.InvariantCulture);
            return type.IsPrimitive ? JToken.FromObject(value) : JObject.Parse(JsonUtility.ToJson(value));
        }
        catch { return null; }
    }

    /// <summary>« HotFolderEXEPath » désigne un exécutable, « LogsPath » un dossier : Mooveo ouvre le bon explorateur.</summary>
    private static string TextKind(string name)
    {
        if (name.IndexOf("FileName", StringComparison.OrdinalIgnoreCase) >= 0) return "text";
        if (name.EndsWith("ExePath", StringComparison.OrdinalIgnoreCase)) return "exe";
        if (name.EndsWith("FilePath", StringComparison.OrdinalIgnoreCase)) return "file";
        foreach (string suffix in new[] { "Path", "Folder", "Directory", "Dir" })
            if (name.EndsWith(suffix, StringComparison.Ordinal)) return "folder";
        return "text";
    }

    /// <summary>« _maxPlayerCount » → « Max Player Count ».</summary>
    public static string Nicify(string name)
    {
        if (string.IsNullOrEmpty(name)) return "";
        if (name.StartsWith("m_", StringComparison.Ordinal)) name = name.Substring(2);
        var text = new StringBuilder();
        for (int i = 0; i < name.Length; i++)
        {
            char c = name[i];
            bool start = text.Length == 0 || text[text.Length - 1] == ' ';
            if (c == '_') { if (!start) text.Append(' '); continue; }
            bool boundary = i > 0 && char.IsUpper(c) && (!char.IsUpper(name[i - 1]) || i + 1 < name.Length && char.IsLower(name[i + 1]));
            if (boundary && !start) { text.Append(' '); start = true; }
            text.Append(start ? char.ToUpperInvariant(c) : c);
        }
        return text.ToString().Trim();
    }
}
