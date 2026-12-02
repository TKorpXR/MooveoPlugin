using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Mooveo.Editor
{
    /// <summary>
    /// Écrit <c>mooveo.json</c> à côté de l'exécutable à chaque build Windows d'un jeu passé sous Mooveo
    /// (<see cref="MooveoGameRequirements"/>), et donne accès à cet asset depuis le menu Mooveo.
    /// </summary>
    public class MooveoRequirementsBuild : IPostprocessBuildWithReport
    {
        private const string AssetPath = "Assets/Resources/" + MooveoGameRequirements.ResourceName + ".asset";

        public int callbackOrder => 0;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platformGroup != BuildTargetGroup.Standalone) return;
            Write(Path.GetDirectoryName(report.summary.outputPath));
        }

        /// <summary>Écrit le fichier dans <paramref name="buildDir"/>. Sans exigences, retire un fichier périmé.</summary>
        public static void Write(string buildDir)
        {
            string path = Path.Combine(buildDir, MooveoGameRequirements.FileName);
            MooveoGameRequirements requirements = MooveoGameRequirements.Load();
            if (requirements == null)
            {
                if (File.Exists(path)) File.Delete(path);
                return;
            }

            File.WriteAllText(path, MooveoGameRequirements.BuildJson(Application.productName, Application.version, SdkVersion()),
                new UTF8Encoding(false));
            Debug.Log($"[Mooveo] Exigences du jeu écrites : {path}");
        }

        private static string SdkVersion()
        {
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(MooveoSession).Assembly);
            return package != null ? package.version : "";
        }

        [MenuItem("Mooveo/Exigences du jeu...", priority = 50)]
        private static void SelectOrCreate()
        {
            MooveoGameRequirements asset = MooveoGameRequirements.Load();
            if (asset == null)
            {
                if (!EditorUtility.DisplayDialog("Passer ce jeu sous Mooveo ?",
                        "Les vérifications et la calibration se feront dans l'application Mooveo.\n\n" +
                        "Les builds de ce jeu ne démarreront plus que depuis Mooveo (version " +
                        MooveoGameRequirements.MinLauncherVersion + " ou plus). L'éditeur et les Development " +
                        "Builds gardent l'écran de calibration.",
                        "Créer les exigences", "Annuler")) return;

                Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));
                asset = ScriptableObject.CreateInstance<MooveoGameRequirements>();
                AssetDatabase.CreateAsset(asset, AssetPath);
                AssetDatabase.SaveAssets();
            }
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
        }
    }
}
