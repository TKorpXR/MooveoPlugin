using System.IO;
using UnityEditor;
using UnityEngine;

namespace Mooveo.Editor
{
    /// <summary>
    /// Inspecteur des exigences du jeu : les champs de l'asset, puis les vérifications CODÉES trouvées dans
    /// le SDK et dans le jeu, chacune avec son choix. Rien à déclarer : écrire la classe suffit.
    /// </summary>
    [CustomEditor(typeof(MooveoGameRequirements))]
    public class MooveoGameRequirementsEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            EditorGUILayout.HelpBox(
                "Mooveo vérifie ces points quand on clique sur « Jouer », et aide à résoudre ce qui manque. " +
                "Un point obligatoire bloque le lancement.", MessageType.Info);

            DrawDefaultInspector();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Codées (SDK et jeu)", EditorStyles.boldLabel);
            var requirements = (MooveoGameRequirements)target;
            foreach (ISystemCheck check in SystemCheckRunner.Discover())
                if (requirements.CanEvaluate(check)) DrawCoded(requirements, check);

            if (GUILayout.Button("Coder une nouvelle vérification…")) CreateCheck();
        }

        private static void DrawCoded(MooveoGameRequirements requirements, ISystemCheck check)
        {
            string type = check.GetType().FullName;
            EditorGUI.BeginChangeCheck();
            var need = (MooveoGameRequirements.Need)EditorGUILayout.EnumPopup(
                new GUIContent(check.Name, $"{type} ({check.Category})"), requirements.NeedOf(check));
            if (!EditorGUI.EndChangeCheck()) return;

            Undo.RecordObject(requirements, "Exigences du jeu");
            requirements.Coded.RemoveAll(e => e.Type == type);
            requirements.Coded.Add(new MooveoGameRequirements.CodedEntry { Type = type, Need = need });
            EditorUtility.SetDirty(requirements);
        }

        private static void CreateCheck()
        {
            string path = EditorUtility.SaveFilePanelInProject("Nouvelle vérification", "MaVerification", "cs",
                "La classe sera trouvée automatiquement, sans rien déclarer.");
            if (string.IsNullOrEmpty(path)) return;

            File.WriteAllText(path, Template.Replace("#NAME#", Path.GetFileNameWithoutExtension(path).Replace(' ', '_')));
            AssetDatabase.ImportAsset(path);
            AssetDatabase.OpenAsset(AssetDatabase.LoadAssetAtPath<MonoScript>(path));
        }

        private const string Template =
@"using System.IO;
using UnityEngine;
using UnityEngine.Scripting;

/// <summary>
/// Évaluée par le jeu quand Mooveo prépare son lancement, SANS scène de jeu ni SteamVR : ne lire que des
/// réglages, des fichiers ou des Resources.
/// </summary>
[Preserve]
public class #NAME# : SyncSystemCheck
{
    public override string Category => CheckCategory.Configuration;
    public override string Name => ""#NAME#"";

    protected override CheckResult Evaluate()
    {
        string folder = Path.Combine(Application.persistentDataPath, ""MonDossier"");
        if (Directory.Exists(folder)) return CheckResult.Ok(folder);

        // With(…) ajoute le bouton « Résoudre » de Mooveo : CreateFolderRepair, MissingFolderRepair,
        // MissingSoftwareRepair, LaunchSoftwareRepair, ou ActionRepair pour n'importe quel code sans question.
        return CheckResult.Warning(""Dossier absent : "" + folder, ""Mooveo peut le créer."")
                          .With(new CreateFolderRepair(""MonDossier"", folder));
    }
}
";
    }
}
