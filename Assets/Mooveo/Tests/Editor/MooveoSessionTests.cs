using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Mooveo.Positioning.Tests
{
    /// <summary>Contrat entre l'application Mooveo et les jeux : fichier de session et mooveo.json.</summary>
    public class MooveoSessionTests
    {
        private const string Valid = @"{
            ""schema"": 1, ""launcher_version"": ""1.2.0"", ""game_id"": ""rafting"", ""hardware"": ""pico"",
            ""display"": ""\\\\.\\DISPLAY1"",
            ""calibration"": {
                ""points"":  [{""x"":-0.12,""y"":0.9,""z"":0.35},{""x"":-0.02,""y"":0.9,""z"":0.35},{""x"":0.08,""y"":0.91,""z"":0.35}],
                ""normals"": [{""x"":0,""y"":0.4,""z"":0.9},{""x"":0,""y"":0.4,""z"":0.9},{""x"":0,""y"":0.4,""z"":0.9}]
            }}";

        [TearDown]
        public void NoSession() => MooveoSession.LoadForTests(null);

        [Test]
        public void SessionGivesHardwareAndCalibration()
        {
            MooveoSession.LoadForTests(Valid);

            Assert.IsTrue(MooveoSession.Active);
            Assert.IsNull(MooveoSession.Error);
            Assert.AreEqual(HardwareProfile.Pico4Enterprise, MooveoSession.Hardware);
            Assert.AreEqual(@"\\.\DISPLAY1", MooveoSession.Display);
            Assert.IsTrue(MooveoConfigManager.Exists());

            MooveoConfig config = MooveoConfigManager.Load();
            Assert.AreEqual(3, config.Points.Count);
            Assert.AreEqual(new Vector3(-0.12f, 0.9f, 0.35f), config.Points[0]);
            Assert.AreEqual(HardwareProfile.Pico4Enterprise, config.RecordedHardware);
        }

        [Test]
        public void LoadedCalibrationIsACopy()
        {
            MooveoSession.LoadForTests(Valid);
            MooveoConfigManager.Load().Points.Clear();
            Assert.AreEqual(3, MooveoConfigManager.Load().Points.Count);
        }

        [Test]
        public void ChecksDoneByMooveoAreNotReplayed()
        {
            MooveoSession.LoadForTests(null);
            Assert.IsTrue(MooveoSoftwareChecks.Allows(new CalibrationCheck()));
            Assert.IsTrue(MooveoSoftwareChecks.Allows(new DevicesCheck()));

            MooveoSession.LoadForTests(Valid);
            Assert.IsFalse(MooveoSoftwareChecks.Allows(new CalibrationCheck()));
            Assert.IsFalse(MooveoSoftwareChecks.Allows(new DevicesCheck()));
            Assert.IsFalse(MooveoSoftwareChecks.Allows(new UiIconsCheck()), "déjà évaluée pour Mooveo");
            Assert.IsTrue(MooveoSoftwareChecks.Allows(new SceneRigCheck()), "celles qui ont besoin d'une scène restent");
        }

        [TestCase(@"{ ""schema"": 99, ""hardware"": ""pico"" }")]
        [TestCase(@"{ ""schema"": 1, ""hardware"": ""inconnu"" }")]
        [TestCase(@"{ ""schema"": 1, ""hardware"": ""vive"", ""calibration"": { ""points"": [], ""normals"": [] } }")]
        [TestCase("pas du json")]
        public void InvalidSessionIsRefusedWithAReason(string json)
        {
            MooveoSession.LoadForTests(json);
            Assert.IsFalse(MooveoSession.Active);
            Assert.IsNotEmpty(MooveoSession.Error);
        }

        [Test]
        public void SessionWithoutCalibrationIsAllowed()
        {
            MooveoSession.LoadForTests(@"{ ""schema"": 1, ""hardware"": ""vive"" }");
            Assert.IsTrue(MooveoSession.Active);
            Assert.IsFalse(MooveoConfigManager.Exists());
        }

        private static MooveoGameRequirements Requirements() => ScriptableObject.CreateInstance<MooveoGameRequirements>();

        private static string Setting(string name) => @"C:\reglages\" + name;

        [Test]
        public void DeclaredChecksListOnlyWhatTheGameUses()
        {
            MooveoGameRequirements requirements = Requirements();
            requirements.MinDevices = 2;
            requirements.DiskSpace = MooveoGameRequirements.Need.No;
            JArray checks = requirements.DeclaredChecks(@"C:\jeu\GlobalSettings.json", Setting);

            Assert.AreEqual("hardware,steamvr,steamvr_config,headset,devices,calibration,settings_file,export_folder",
                string.Join(",", checks.Select(c => (string)c["id"])));
            JToken devices = checks.First(c => (string)c["id"] == "devices");
            Assert.AreEqual(2, (int)devices["min"]);
            Assert.IsTrue((bool)devices["required"]);
            JToken export = checks.First(c => (string)c["id"] == "export_folder");
            Assert.IsFalse((bool)export["required"]);
            Assert.AreEqual("DefaultExportPath", (string)export["folder"]["setting"]);
            Assert.AreEqual(@"C:\reglages\DefaultExportPath", (string)export["folder"]["path"]);
            Assert.AreEqual("vrstartup.exe", (string)checks[1]["software"]["exe_names"][0]);
            Object.DestroyImmediate(requirements);
        }

        [Test]
        public void DeveloperDeclaresSoftwareAndFoldersWithoutCode()
        {
            MooveoGameRequirements requirements = Requirements();
            requirements.Software.Add(new MooveoGameRequirements.SoftwareEntry
                { Name = "OBS", ExeNames = new[] { "obs64.exe" }, Need = MooveoGameRequirements.Need.Required, MustRun = false });
            requirements.Software.Add(new MooveoGameRequirements.SoftwareEntry { Name = "sans exécutable" });
            requirements.Folders.Add(new MooveoGameRequirements.FolderEntry { Name = "Musiques", Setting = "MusicPath", MinFiles = 3 });
            JArray checks = requirements.DeclaredChecks("", Setting);

            JToken obs = checks.First(c => (string)c["id"] == "software:OBS");
            Assert.IsTrue((bool)obs["required"]);
            Assert.IsFalse((bool)obs["must_run"]);
            Assert.AreEqual("obs64", (string)obs["software"]["process_names"][0]);
            Assert.IsFalse(checks.Any(c => (string)c["name"] == "sans exécutable"), "incomplète : ignorée");
            JToken music = checks.First(c => (string)c["id"] == "folder:Musiques");
            Assert.AreEqual(3, (int)music["min_files"]);
            Assert.AreEqual("MusicPath", (string)music["folder"]["setting"]);
            Object.DestroyImmediate(requirements);
        }

        [Test]
        public void GameEvaluatesOnlyItsCodedChecks()
        {
            MooveoGameRequirements requirements = Requirements();
            Assert.IsTrue(requirements.Evaluates(new UiIconsCheck()));
            Assert.IsFalse(requirements.Evaluates(new DiskSpaceCheck()), "faite par Mooveo");
            Assert.IsFalse(requirements.Evaluates(new SceneRigCheck()), "a besoin d'une scène de jeu");
            Assert.IsFalse(requirements.Evaluates(new HotFolderBannerCheck()), "logiciel non utilisé");

            requirements.HotFolderPrint = MooveoGameRequirements.Need.Optional;
            Assert.IsTrue(requirements.Evaluates(new HotFolderBannerCheck()));

            requirements.Coded.Add(new MooveoGameRequirements.CodedEntry
                { Type = typeof(UiIconsCheck).FullName, Need = MooveoGameRequirements.Need.No });
            Assert.IsFalse(requirements.Evaluates(new UiIconsCheck()), "désactivée par le développeur");
            Object.DestroyImmediate(requirements);
        }

        [Test]
        public void CodedCheckIsSentWithItsRepairs()
        {
            CheckResult result = CheckResult.Warning("absent", "à corriger")
                .With(new CreateFolderRepair("X", @"C:\x"), new ActionRepair("Réécrire", () => null),
                      new MissingFolderRepair("Stickers", "StickersPath", @"D:\s\Stickers", new[] { "Autocollants" }),
                      new MissingSoftwareRepair(KnownSoftware.SteamVR, "SteamVR"));
            JObject json = MooveoCheckExport.Describe(new UiIconsCheck(), result, MooveoGameRequirements.Need.Required);

            Assert.AreEqual("result", (string)json["type"]);
            Assert.AreEqual("game:UiIconsCheck", (string)json["id"]);
            Assert.IsFalse((bool)json["ok"]);
            Assert.IsTrue((bool)json["required"]);
            Assert.AreEqual("create_folder,game,folder,software", string.Join(",", json["repairs"].Select(r => (string)r["type"])));
            Assert.AreEqual("Icônes de l'interface|1", (string)json["repairs"][1]["key"]);
            Assert.AreEqual("Stickers,Autocollants", string.Join(",", json["repairs"][2]["folder"]["aliases"].Select(a => (string)a)));
        }
    }
}
