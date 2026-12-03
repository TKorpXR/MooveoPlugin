using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Mooveo.Editor
{
    /// <summary>
    /// Écrit <see cref="MooveoSettingsSchema.FileName"/> à côté de l'exécutable à chaque build Windows : les réglages
    /// voyagent avec le jeu, Mooveo les affiche dès le téléchargement.
    /// </summary>
    public class MooveoSettingsBuild : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        private static JObject _schema;

        public int callbackOrder => 0;

        // Lu AVANT le build : pendant le post-traitement, on n'ouvre plus de scène.
        public void OnPreprocessBuild(BuildReport report)
        {
            _schema = report.summary.platformGroup == BuildTargetGroup.Standalone ? Describe() : null;
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            if (_schema == null) return;
            Write(Path.Combine(Path.GetDirectoryName(report.summary.outputPath), MooveoSettingsSchema.FileName), _schema);
            _schema = null;
        }

        /// <summary>Réglages du jeu tel qu'il est dans le projet.</summary>
        public static JObject Describe()
        {
            foreach (EditorBuildSettingsScene entry in EditorBuildSettings.scenes.Where(s => s.enabled))
            {
                if (!File.Exists(entry.path)) continue;
                Scene scene = EditorSceneManager.OpenPreviewScene(entry.path);
                try
                {
                    // La première scène qui en porte un : c'est celui qui survit en jeu.
                    GlobalSettings.Core.GlobalSettings found = scene.GetRootGameObjects()
                        .Select(root => root.GetComponentInChildren<GlobalSettings.Core.GlobalSettings>(true))
                        .FirstOrDefault(component => component != null);
                    if (found != null) return Build(found);
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }

            // Sinon créé à partir d'un prefab chargé par le jeu.
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.Contains("/Resources/")) continue;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var component = prefab != null ? prefab.GetComponentInChildren<GlobalSettings.Core.GlobalSettings>(true) : null;
                if (component != null) return Build(component);
            }

            Debug.LogWarning("[Mooveo] Aucun GlobalSettings dans les scènes du build : seuls les réglages MooveoGameSettings " +
                             "seront proposés par Mooveo.");
            return Build(null);
        }

        private static JObject Build(GlobalSettings.Core.GlobalSettings global)
            => MooveoSettingsSchema.Build(global, MooveoGameSettings.Collect(), Application.productName, Application.version,
                SdkVersion());

        private static void Write(string path, JObject schema)
        {
            File.WriteAllText(path, schema.ToString(), new UTF8Encoding(false));
            Debug.Log($"[Mooveo] {((JArray)schema["settings"]).Count} réglages exposés à Mooveo : {path}");
        }

        /// <summary>Nombre de réglages d'un build, ou -1 s'il n'en annonce pas.</summary>
        public static int CountIn(string buildDir)
        {
            try
            {
                string path = Path.Combine(buildDir, MooveoSettingsSchema.FileName);
                return File.Exists(path) ? ((JArray)JObject.Parse(File.ReadAllText(path))["settings"]).Count : -1;
            }
            catch { return -1; }
        }

        private static string SdkVersion()
        {
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(MooveoSettingsSchema).Assembly);
            return package != null ? package.version : "";
        }

        [MenuItem("Mooveo/Réglages exposés à Mooveo...", priority = 51)]
        private static void Preview()
        {
            string path = Path.GetFullPath(Path.Combine("Temp", MooveoSettingsSchema.FileName));
            Write(path, Describe());
            EditorUtility.RevealInFinder(path);
        }
    }
}
