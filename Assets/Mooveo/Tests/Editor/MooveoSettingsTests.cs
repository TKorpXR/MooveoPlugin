using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlobalSettings.Core;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Mooveo.Positioning.Tests
{
    /// <summary>Contrat entre l'application Mooveo et les jeux : liste des réglages et échange des valeurs.</summary>
    public class MooveoSettingsTests
    {
        public enum Mode { Facile, [InspectorName("Très dur")] Dur }

        [Serializable]
        public class Format
        {
            public string Name = "10x15";
            public Vector2Int Size = new Vector2Int(100, 150);
        }

        public class GameGlobals : GlobalSettings.Core.GlobalSettings
        {
            [Header("Jeu")]
            [UnityEngine.Range(1, 8)] public ObservableSetting<int> MaxPlayers = new ObservableSetting<int> { Value = 4 };
            public ObservableSetting<Mode> Difficulty = new ObservableSetting<Mode> { Value = Mode.Dur };
            public ObservableList<Format> Formats = new ObservableList<Format> { ListSetter = new List<Format> { new Format() } };
            [SerializeField] private float _gravityScale = 0.5f;
            [HideInInspector] public int Internal;
            public GameObject Prefab;
            public float Gravity => _gravityScale;
        }

        private static JArray Describe(params MooveoGameSetting[] game)
        {
            var host = new GameObject("reglages");
            host.SetActive(false);
            try
            {
                return (JArray)MooveoSettingsSchema.Build(host.AddComponent<GameGlobals>(), game, "Jeu", "1.0", "1.6.0")["settings"];
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }

        private static JObject Find(JArray settings, string id) => (JObject)settings.Single(s => (string)s["id"] == id);

        [Test]
        public void SystemSettingsAreListedWithTheirExactPlaceInTheFile()
        {
            JArray settings = Describe();
            JObject cursor = Find(settings, "global.CursorFactorScale");
            Assert.AreEqual("Curseur", (string)cursor["group"]);
            Assert.AreEqual("float", (string)cursor["type"]);
            CollectionAssert.AreEqual(new[] { "CursorFactorScale", "_value" }, cursor["path"].Select(p => (string)p));
            Assert.AreEqual(1.4f, (float)cursor["default"], 1e-5f);
            Assert.AreEqual("exe", (string)Find(settings, "global.HotFolderEXEPath")["type"]);
            Assert.AreEqual("folder", (string)Find(settings, "global.LogsPath")["type"]);
            Assert.AreEqual("text", (string)Find(settings, "global.DNPBannerFileName_Portrait")["type"]);
            Assert.IsTrue((bool)Find(settings, "global.DNPBannerPath")["read_only"]);
            // Seuil caché dans l'inspecteur mais bien réglable ; son miroir d'édition et le matériel ne le sont pas.
            Find(settings, "global.LinearityThreshold");
            foreach (string hidden in new[] { "global.LinearityThresholdEditor", "global.TrackingHardware", "global.Internal", "global.Prefab" })
                Assert.IsFalse(settings.Any(s => (string)s["id"] == hidden), hidden);
        }

        [Test]
        public void FieldsAddedByAGameAreListedToo()
        {
            JArray settings = Describe();
            JObject players = Find(settings, "global.MaxPlayers");
            Assert.AreEqual("Jeu", (string)players["group"]);
            Assert.AreEqual("Max Players", (string)players["label"]);
            Assert.AreEqual(8, (int)players["max"]);
            JObject difficulty = Find(settings, "global.Difficulty");
            Assert.AreEqual(1, (int)difficulty["default"]);
            Assert.AreEqual("Très dur", (string)difficulty["choices"][1]["label"]);
            JObject formats = Find(settings, "global.Formats");
            Assert.AreEqual("list", (string)formats["type"]);
            CollectionAssert.AreEqual(new[] { "Formats", "_list" }, formats["path"].Select(p => (string)p));
            Assert.AreEqual("object", (string)formats["item"]["type"]);
            Assert.AreEqual(150, (int)formats["default"][0]["Size"]["y"]);
            Assert.AreEqual("Gravity Scale", (string)Find(settings, "global._gravityScale")["label"]);
        }

        private class Boat : MooveoGameSettings
        {
            public float Speed = 2f;
            public Mode Mode = Mode.Facile;

            public override IEnumerable<MooveoGameSetting> Settings()
            {
                yield return MooveoGameSetting.Number("speed", "Bateau", "Vitesse", () => 1f, () => Speed, v => Speed = v, 0f, 5f, 0.1f);
                yield return MooveoGameSetting.Choice("mode", "", "Mode", Mode.Facile, () => Mode, v => Mode = v,
                    new[] { (Mode.Facile, "Facile"), (Mode.Dur, "Dur") });
            }
        }

        [Test]
        public void DeclaredSettingsKeepTheirDefaultWhateverTheCurrentValue()
        {
            JArray settings = Describe(MooveoGameSettings.Collect(new[] { new Boat() }).ToArray());
            JObject speed = Find(settings, "game.speed");
            Assert.AreEqual("game", (string)speed["source"]);
            Assert.AreEqual(1f, (float)speed["default"]);
            Assert.AreEqual("Général", (string)Find(settings, "game.mode")["group"]);
        }

        [Test]
        public void RequestsAreAppliedOnceAndCurrentValuesWrittenBack()
        {
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");
            try
            {
                File.WriteAllText(path, @"{""schema"":1,""pending"":{""speed"":9,""mode"":1,""inconnu"":true}}");
                var game = new Boat();
                var store = new MooveoSettingsStore(path, MooveoGameSettings.Collect(new[] { game }));
                store.ApplyPending();
                Assert.AreEqual(5f, game.Speed, "ramené dans les bornes");
                Assert.AreEqual(Mode.Dur, game.Mode);
                JObject written = JObject.Parse(File.ReadAllText(path));
                Assert.AreEqual(0, ((JObject)written["pending"]).Count);
                Assert.AreEqual(5f, (float)written["values"]["speed"]);

                game.Speed = 0.3f; // changé dans le menu du jeu
                store.Mirror();
                Assert.AreEqual(0.3f, (float)JObject.Parse(File.ReadAllText(path))["values"]["speed"], 1e-5f);
            }
            finally { File.Delete(path); }
        }
    }
}
