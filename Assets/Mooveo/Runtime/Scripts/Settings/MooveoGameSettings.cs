using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Scripting;

/// <summary>
/// Réglages d'un jeu rangés AILLEURS que dans GlobalSettings (PlayerPrefs, fichier maison…) et réglables depuis
/// l'application Mooveo. Écrire une classe dérivée suffit, elle est trouvée automatiquement :
/// <code>
/// public class MesReglages : MooveoGameSettings
/// {
///     public override IEnumerable&lt;MooveoGameSetting&gt; Settings()
///     {
///         yield return MooveoGameSetting.Toggle("bloom", "Graphismes", "Halo lumineux", true,
///             () => Graphismes.Bloom, v => Graphismes.Bloom = v);
///     }
/// }
/// </code>
/// ⚠ Les valeurs par défaut sont lues dans l'ÉDITEUR au moment du build : elles ne doivent pas dépendre de ce qui
/// est enregistré sur le poste du développeur (donner la valeur du code, pas la valeur en vigueur).
/// Les champs d'une classe dérivée de <see cref="GlobalSettings.Core.GlobalSettings"/> n'ont rien à déclarer.
/// </summary>
[RequireDerived]
public abstract class MooveoGameSettings
{
    /// <summary>Ordre des classes entre elles ; à l'intérieur, l'ordre de <see cref="Settings"/>.</summary>
    public virtual int Order => 0;

    public abstract IEnumerable<MooveoGameSetting> Settings();

    /// <summary>Tous les réglages déclarés par le jeu, dans l'ordre. Un identifiant en double est ignoré.</summary>
    public static List<MooveoGameSetting> Collect()
    {
        var providers = new List<MooveoGameSettings>();
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            // Les classes d'essai des tests ne sont pas des réglages du jeu.
            if (assembly.GetName().Name.EndsWith("Tests", StringComparison.Ordinal)) continue;
            Type[] types;
            try { types = assembly.GetTypes(); }
            catch (System.Reflection.ReflectionTypeLoadException e) { types = e.Types.Where(t => t != null).ToArray(); }

            foreach (Type type in types)
            {
                if (type.IsAbstract || !typeof(MooveoGameSettings).IsAssignableFrom(type)) continue;
                try { providers.Add((MooveoGameSettings)Activator.CreateInstance(type)); }
                catch (Exception e) { Debug.LogError($"[MooveoGameSettings] {type.Name} n'a pas pu être créée : {e.Message}"); }
            }
        }
        return Collect(providers);
    }

    public static List<MooveoGameSetting> Collect(IEnumerable<MooveoGameSettings> providers)
    {
        var list = new List<MooveoGameSetting>();
        var ids = new HashSet<string>();
        foreach (MooveoGameSettings provider in providers.OrderBy(p => p.Order).ThenBy(p => p.GetType().FullName, StringComparer.Ordinal))
        {
            try
            {
                foreach (MooveoGameSetting setting in provider.Settings())
                {
                    if (setting == null) continue;
                    if (ids.Add(setting.Id)) list.Add(setting);
                    else Debug.LogError($"[MooveoGameSettings] Identifiant « {setting.Id} » déclaré deux fois ({provider.GetType().Name}).");
                }
            }
            catch (Exception e) { Debug.LogError($"[MooveoGameSettings] {provider.GetType().Name} : {e}"); }
        }
        return list;
    }
}

/// <summary>Un réglage déclaré par un jeu : sa présentation dans Mooveo, et comment le lire et l'écrire.</summary>
public sealed class MooveoGameSetting
{
    public string Id { get; private set; }
    public string Group { get; private set; }
    public string Label { get; private set; }
    public string Help { get; private set; }
    /// <summary>bool, float, text ou enum.</summary>
    public string Type { get; private set; }
    public double Min { get; private set; } = double.NaN;
    public double Max { get; private set; } = double.NaN;
    public double Step { get; private set; } = double.NaN;
    /// <summary>Unité affichée, et facteur d'affichage (0,8 avec « % » et 100 s'affiche « 80 % »).</summary>
    public string Unit { get; private set; } = "";
    public double Scale { get; private set; } = 1;
    /// <summary>Valeurs proposées (<c>{value, label}</c>), pour un choix.</summary>
    public JArray Choices { get; private set; }

    /// <summary>Appliqué après les autres quand Mooveo en demande plusieurs.</summary>
    public bool Last { get; private set; }

    /// <summary>Pour un réglage qui en remplace d'autres (préréglage graphique…) : il doit avoir le dernier mot.</summary>
    public MooveoGameSetting AppliedLast()
    {
        Last = true;
        return this;
    }

    private Func<JToken> _default, _get;
    private Action<JToken> _set;

    public JToken DefaultValue() => _default();
    public JToken Value() => _get();
    public void Apply(JToken value) => _set(value);

    private static MooveoGameSetting Create(string id, string group, string label, string help, string type,
        Func<JToken> defaultValue, Func<JToken> get, Action<JToken> set)
    {
        if (string.IsNullOrEmpty(id)) throw new ArgumentException("identifiant de réglage vide");
        return new MooveoGameSetting
        {
            Id = id, Group = group ?? "", Label = label ?? id, Help = help ?? "", Type = type,
            _default = defaultValue, _get = get, _set = set
        };
    }

    public static MooveoGameSetting Toggle(string id, string group, string label, bool defaultValue,
        Func<bool> get, Action<bool> set, string help = "")
        => Create(id, group, label, help, "bool", () => defaultValue, () => get(), v => set((bool)v));

    /// <param name="defaultValue">Évaluée au build : peut lire un prefab.</param>
    public static MooveoGameSetting Number(string id, string group, string label, Func<float> defaultValue,
        Func<float> get, Action<float> set, float min, float max, float step, string help = "", string unit = "", float scale = 1f)
    {
        MooveoGameSetting setting = Create(id, group, label, help, "float", () => Round(defaultValue()), () => Round(get()),
            v => set(Mathf.Clamp((float)v, min, max)));
        setting.Min = Round(min);
        setting.Max = Round(max);
        setting.Step = Round(step);
        setting.Unit = unit ?? "";
        setting.Scale = Round(scale);
        return setting;
    }

    public static MooveoGameSetting Text(string id, string group, string label, string defaultValue,
        Func<string> get, Action<string> set, string help = "")
        => Create(id, group, label, help, "text", () => defaultValue ?? "", () => get() ?? "", v => set((string)v));

    /// <summary>Choix dans une liste : un enum, un nombre ou un texte.</summary>
    public static MooveoGameSetting Choice<T>(string id, string group, string label, T defaultValue,
        Func<T> get, Action<T> set, IEnumerable<(T value, string label)> choices, string help = "")
    {
        MooveoGameSetting setting = Create(id, group, label, help, "enum", () => Token(defaultValue), () => Token(get()),
            v => set(typeof(T).IsEnum ? (T)Enum.ToObject(typeof(T), (long)v) : v.ToObject<T>()));
        setting.Choices = new JArray(choices.Select(c => new JObject { ["value"] = Token(c.value), ["label"] = c.label }));
        return setting;
    }

    private static JToken Token(object value)
    {
        if (value is Enum) return new JValue(Convert.ToInt64(value));
        if (value is float f) return new JValue(Round(f));
        return JToken.FromObject(value);
    }

    // 0,1f vaut 0,100000001490116 en double : on garde ce que le développeur a écrit.
    private static double Round(float value) => Math.Round((double)value, 6);
}
