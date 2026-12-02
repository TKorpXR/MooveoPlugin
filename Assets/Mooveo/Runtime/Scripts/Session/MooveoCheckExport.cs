using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Management;

/// <summary>
/// Le jeu donne à Mooveo la liste de ce qu'il faut vérifier. Au clic sur « Jouer », Mooveo démarre
/// d'abord le jeu ainsi, sans fenêtre :
/// <code>jeu.exe -batchmode -nographics -mooveo-checks=&lt;fichier à écrire&gt;</code>
/// Le jeu charge ses réglages, évalue ses vérifications CODÉES, écrit le fichier et se ferme. Mooveo fait
/// les autres lui-même, propose de résoudre ce qui manque, puis lance le jeu pour de bon.
///
/// Passer par le jeu, et non par un fichier figé au build, donne les vrais réglages du poste et permet au
/// développeur de coder n'importe quelle vérification.
///
/// Réparation sans question codée par le jeu (<see cref="ActionRepair"/>…) : Mooveo ajoute
/// <c>-mooveo-repair=&lt;nom de la vérification&gt;|&lt;rang&gt;</c>. Le jeu la joue, puis réécrit la liste.
///
/// ⚠ Ni SteamVR ni les scènes du jeu ne doivent démarrer : le chargeur XR est retiré avant son
/// initialisation, et les objets de la première scène sont éteints avant leur <c>Start</c>. Seul
/// GlobalSettings (persistant, prêt dès son <c>Awake</c>) reste actif.
/// </summary>
public class MooveoCheckExport : MonoBehaviour
{
    public const string ChecksArgument = "-mooveo-checks=";
    public const string RepairArgument = "-mooveo-repair=";

    /// <summary>En dessous du délai de Mooveo (60 s), pour lui donner la raison plutôt qu'un silence.</summary>
    private const float GiveUpSeconds = 50f;

    private static string _output;
    private static string _repair;

    /// <summary>Vrai si le jeu n'a été démarré que pour donner sa liste.</summary>
    public static bool Active => !Application.isEditor && Argument(ChecksArgument) != null;

    private static string Argument(string name)
    {
        foreach (string arg in Environment.GetCommandLineArgs())
            if (arg.StartsWith(name, StringComparison.OrdinalIgnoreCase)) return arg.Substring(name.Length).Trim('"');
        return null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void BeforeXR()
    {
        if (!Active) return;
        _output = Argument(ChecksArgument);
        _repair = Argument(RepairArgument);
        // Sans chargeur, XR Management ne s'initialise pas : SteamVR n'est ni démarré ni contacté.
        if (XRGeneralSettings.Instance != null) XRGeneralSettings.Instance.Manager = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AfterFirstScene()
    {
        if (!Active) return;
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects()) root.SetActive(false);

        var host = new GameObject(nameof(MooveoCheckExport));
        DontDestroyOnLoad(host);
        host.AddComponent<MooveoCheckExport>();
    }

    private IEnumerator Start()
    {
        yield return SystemCheckRunner.Guard(Export(), e =>
        {
            Debug.LogException(e);
            Write(new JObject { ["schema"] = MooveoGameRequirements.Schema, ["error"] = e.Message });
        });
        // Pas Application.Quit : rien à enregistrer, et on ne veut pas des fermetures lentes du jeu.
        System.Diagnostics.Process.GetCurrentProcess().Kill();
    }

    /// <summary>Dernier recours : une exception dans une coroutine imbriquée la fige sans passer par le garde.</summary>
    private void Update()
    {
        if (Time.realtimeSinceStartup < GiveUpSeconds) return;
        Write(new JObject { ["schema"] = MooveoGameRequirements.Schema, ["error"] = "le jeu n'a pas terminé ses vérifications à temps" });
        System.Diagnostics.Process.GetCurrentProcess().Kill();
    }

    private static IEnumerator Export()
    {
        MooveoGameRequirements requirements = MooveoGameRequirements.Load();
        if (requirements == null) throw new InvalidOperationException("ce jeu n'a pas d'exigences Mooveo");

        List<ISystemCheck> checks = SystemCheckRunner.Discover().FindAll(requirements.Evaluates);

        string repairError = null;
        if (_repair != null) yield return Repair(checks, _repair, e => repairError = e);

        JArray list = requirements.DeclaredChecks(PathChecks.SettingsFilePath, SettingsAccess.Get);
        foreach (ISystemCheck check in checks)
        {
            var report = new CheckReport { Category = check.Category, Name = check.Name };
            yield return SystemCheckRunner.Execute(check, report);
            list.Add(Describe(check, report.Result, requirements.NeedOf(check)));
        }

        Write(Document(list, repairError));
    }

    /// <summary>Document complet transmis à Mooveo.</summary>
    private static JObject Document(JArray checks, string repairError) => new JObject
    {
        ["schema"] = MooveoGameRequirements.Schema,
        ["product"] = Application.productName,
        ["version"] = Application.version,
        ["app_root"] = GlobalSettings.Core.GlobalSettings.GetAppRootPath(),
        ["settings_file"] = PathChecks.SettingsFilePath,
        ["repair_error"] = repairError,
        ["checks"] = checks
    };

    /// <summary>Vérification évaluée par le jeu : son verdict, et ce que Mooveo peut proposer.</summary>
    public static JObject Describe(ISystemCheck check, CheckResult result, MooveoGameRequirements.Need need)
    {
        var repairs = new JArray();
        for (int i = 0; result.Repairs != null && i < result.Repairs.Count; i++)
        {
            ICheckRepair repair = result.Repairs[i];
            if (repair is IDescribedRepair described) repairs.Add(described.Describe());
            else if (repair.Unattended)
                repairs.Add(new JObject { ["type"] = "game", ["label"] = repair.Label, ["key"] = $"{check.Name}|{i}" });
            else
                Debug.LogWarning($"[MooveoCheckExport] « {repair.Label} » pose des questions : elle doit implémenter " +
                                 $"{nameof(IDescribedRepair)} pour être proposée par Mooveo.");
        }

        return new JObject
        {
            ["id"] = "game:" + check.GetType().FullName,
            ["type"] = "result",
            ["name"] = check.Name,
            ["category"] = check.Category,
            ["required"] = need == MooveoGameRequirements.Need.Required,
            ["ok"] = result.Severity == CheckSeverity.Ok,
            ["message"] = result.Message ?? "",
            ["fix"] = result.Fix ?? "",
            ["repairs"] = repairs
        };
    }

    private static IEnumerator Repair(List<ISystemCheck> checks, string key, Action<string> failed)
    {
        int at = key.LastIndexOf('|');
        ISystemCheck check = at > 0 ? checks.Find(c => c.Name == key.Substring(0, at)) : null;
        if (check == null || !int.TryParse(key.Substring(at + 1), out int index))
        {
            failed($"réparation inconnue : {key}");
            yield break;
        }

        var report = new CheckReport { Category = check.Category, Name = check.Name };
        yield return SystemCheckRunner.Execute(check, report);
        // Réparée entre-temps : rien à faire, la nouvelle évaluation le dira.
        if (report.Result.Repairs == null || index < 0 || index >= report.Result.Repairs.Count) yield break;

        var ctx = new RepairContext(null);
        yield return SystemCheckRunner.Guard(report.Result.Repairs[index].Attempt(ctx), e => ctx.Fail(e.Message));
        if (ctx.Failures.Count > 0) failed(string.Join("\n", ctx.Failures));
    }

    /// <summary>Écrit à côté puis renomme : Mooveo ne doit jamais lire un fichier à moitié écrit.</summary>
    private static void Write(JObject document)
    {
        string partial = _output + ".tmp";
        File.WriteAllText(partial, document.ToString());
        if (File.Exists(_output)) File.Delete(_output);
        File.Move(partial, _output);
        Debug.Log($"[MooveoCheckExport] Liste transmise à Mooveo : {_output}");
    }
}
