using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

/// <summary>
/// Échange des réglages <see cref="MooveoGameSettings"/> avec Mooveo, par
/// <see cref="MooveoSettingsSchema.ValuesFileName"/> :
/// <code>{ "schema": 1, "values": { id: valeur en vigueur }, "pending": { id: valeur demandée par Mooveo } }</code>
/// Le jeu reste seul maître de ses réglages : il applique <c>pending</c> au lancement, le vide, puis tient
/// <c>values</c> à jour — y compris quand un réglage change dans son propre menu.
/// </summary>
public sealed class MooveoSettingsStore
{
    private readonly string _path;
    private readonly List<MooveoGameSetting> _settings;
    private JObject _written;

    public MooveoSettingsStore(string path, List<MooveoGameSetting> settings)
    {
        _path = path;
        _settings = settings;
    }

    /// <summary>
    /// Applique ce que Mooveo a demandé, dans l'ordre de déclaration (<see cref="MooveoGameSetting.AppliedLast"/> à la
    /// fin), puis écrit les valeurs en vigueur.
    /// </summary>
    public void ApplyPending()
    {
        var consumed = new List<string>();
        if (Read()?["pending"] is JObject pending)
        {
            foreach (MooveoGameSetting setting in _settings.OrderBy(s => s.Last))
            {
                JToken value = pending[setting.Id];
                if (value == null) continue;
                try { setting.Apply(value); }
                catch (Exception e) { Debug.LogError($"[MooveoSettings] « {setting.Id} » = {value} refusé : {e.Message}"); }
            }
            foreach (JProperty property in pending.Properties()) consumed.Add(property.Name);
        }
        _written = null;
        Mirror(consumed);
    }

    /// <summary>Réécrit le fichier si une valeur a changé depuis la dernière écriture.</summary>
    public void Mirror() => Mirror(null);

    private void Mirror(List<string> consumed)
    {
        var values = new JObject();
        foreach (MooveoGameSetting setting in _settings)
        {
            try { values[setting.Id] = setting.Value(); }
            catch (Exception e) { Debug.LogWarning($"[MooveoSettings] « {setting.Id} » illisible : {e.Message}"); }
        }
        if (_written != null && JToken.DeepEquals(values, _written)) return;

        // Relu juste avant d'écrire : Mooveo a pu demander autre chose pendant la partie.
        JObject waiting = Read()?["pending"] as JObject ?? new JObject();
        if (consumed != null)
            foreach (string id in consumed) waiting.Remove(id);

        var document = new JObject { ["schema"] = MooveoSettingsSchema.Schema, ["values"] = values, ["pending"] = waiting };
        _written = values; // même en cas d'échec : une seule alerte par changement
        try
        {
            string partial = _path + ".tmp";
            File.WriteAllText(partial, document.ToString());
            if (File.Exists(_path)) File.Delete(_path);
            File.Move(partial, _path);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[MooveoSettings] Écriture impossible ({_path}) : {e.Message}");
        }
    }

    private JObject Read()
    {
        try { return File.Exists(_path) ? JObject.Parse(File.ReadAllText(_path)) : null; }
        catch (Exception e)
        {
            Debug.LogWarning($"[MooveoSettings] Fichier illisible ({_path}) : {e.Message}");
            return null;
        }
    }
}
