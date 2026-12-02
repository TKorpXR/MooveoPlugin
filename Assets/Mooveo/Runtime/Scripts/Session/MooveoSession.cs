using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;

/// <summary>
/// Vérification que l'application Mooveo sait faire ELLE-MÊME (cf.
/// <see cref="MooveoGameRequirements.DeclaredChecks"/>) : le jeu ne l'évalue pas pour elle, et ne la
/// rejoue pas une fois lancé (cf. <see cref="MooveoSoftwareChecks.Allows"/>).
/// </summary>
public interface ICheckedByMooveo { }

/// <summary>
/// Session préparée par l'application Mooveo : elle a vérifié le matériel et les logiciels, calibré
/// l'écran, et transmet le résultat au jeu dans un fichier désigné par
/// <c>-mooveo-session=&lt;chemin&gt;</c>.
///
/// Quand une session est active, le jeu ne vérifie et ne calibre plus rien lui-même :
/// <see cref="HardwareProfiles"/> et <see cref="MooveoConfigManager"/> répondent avec les valeurs
/// reçues, et <see cref="CalibrationManager"/> passe directement à la première scène du jeu.
///
/// Format (schéma 1), positions en mètres dans le repère UNITY (main gauche, sol à y = 0) :
/// <code>
/// { "schema": 1, "launcher_version": "1.2.0", "game_id": "rafting", "hardware": "pico",
///   "display": "\\\\.\\DISPLAY1",
///   "calibration": { "points": [{"x":0,"y":0,"z":0}, …3], "normals": [{…}, …3] } }
/// </code>
/// </summary>
public static class MooveoSession
{
    public const string CommandLineArgument = "-mooveo-session=";
    public const int SupportedSchema = 1;

    private static bool _read;
    private static MooveoConfig _calibration;

    /// <summary>Vrai si le jeu a été lancé et préparé par l'application Mooveo.</summary>
    public static bool Active { get { Read(); return _active; } }
    private static bool _active;

    /// <summary>Matériel de suivi choisi dans Mooveo.</summary>
    public static HardwareProfile Hardware { get { Read(); return _hardware; } }
    private static HardwareProfile _hardware;

    /// <summary>Écran calibré, tel que Windows le nomme (<c>\\.\DISPLAY1</c>). Vide si inconnu.</summary>
    public static string Display { get { Read(); return _display; } }
    private static string _display = "";

    /// <summary>Pourquoi un fichier de session reçu n'a pas pu être utilisé. Null sinon.</summary>
    public static string Error { get { Read(); return _error; } }
    private static string _error;

    public static bool HasCalibration { get { Read(); return _calibration != null; } }

    /// <summary>Copie de la calibration reçue : l'appelant peut la modifier sans toucher à la session.</summary>
    public static MooveoConfig Calibration()
    {
        Read();
        if (_calibration == null) return new MooveoConfig { TrackingHardware = _hardware.ToString() };
        return new MooveoConfig
        {
            Points = new List<Vector3>(_calibration.Points),
            Normals = new List<Vector3>(_calibration.Normals),
            TrackingHardware = _calibration.TrackingHardware
        };
    }

    private static void Read()
    {
        if (_read) return;
        _read = true;

        string path = PathFromCommandLine(Environment.GetCommandLineArgs());
        if (path == null) return;

        try
        {
            Apply(JObject.Parse(File.ReadAllText(path)));
            Debug.Log($"[MooveoSession] Session Mooveo : {_hardware}, écran « {_display} », " +
                      (_calibration != null ? "calibration reçue." : "sans calibration."));
        }
        catch (Exception e)
        {
            Clear();
            _error = e.Message;
            Debug.LogError($"[MooveoSession] Session illisible ({path}) : {e.Message}");
        }
    }

    private static string PathFromCommandLine(string[] args)
    {
        foreach (string arg in args)
            if (arg.StartsWith(CommandLineArgument, StringComparison.OrdinalIgnoreCase))
                return arg.Substring(CommandLineArgument.Length).Trim('"');
        return null;
    }

    private static void Apply(JObject json)
    {
        int schema = (int?)json["schema"] ?? 0;
        if (schema < 1 || schema > SupportedSchema)
            throw new FormatException($"format de session {schema} non pris en charge par ce jeu");

        if (!HardwareProfiles.TryParse((string)json["hardware"], out _hardware))
            throw new FormatException($"matériel inconnu « {(string)json["hardware"]} »");

        _display = (string)json["display"] ?? "";

        if (json["calibration"] is JObject calibration)
        {
            var config = new MooveoConfig
            {
                Points = ReadVectors(calibration["points"]),
                Normals = ReadVectors(calibration["normals"]),
                TrackingHardware = _hardware.ToString()
            };
            if (config.Points.Count != 3 || config.Normals.Count != 3)
                throw new FormatException("calibration incomplète");
            _calibration = config;
        }
        _active = true;
    }

    private static List<Vector3> ReadVectors(JToken token)
    {
        var list = new List<Vector3>();
        if (!(token is JArray array)) return list;
        foreach (JToken v in array)
            list.Add(new Vector3((float)v["x"], (float)v["y"], (float)v["z"]));
        return list;
    }

    private static void Clear()
    {
        _active = false;
        _calibration = null;
        _hardware = default;
        _display = "";
        _error = null;
    }

    /// <summary>Pour les tests : charge une session depuis son texte (null = aucune session).</summary>
    public static void LoadForTests(string json)
    {
        Clear();
        _read = true;
        if (json == null) return;
        try { Apply(JObject.Parse(json)); }
        catch (Exception e) { Clear(); _error = e.Message; }
    }

    // Domaine non rechargé entre deux lectures dans l'éditeur : on repart de la ligne de commande.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        if (!Application.isEditor) return;
        Clear();
        _read = false;
    }
}
