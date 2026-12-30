#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SilentSuns.Menu.Tests
{
    public class MasterComputerCorruptionTests
    {
        private Scene scene, previous;
        private GameManager game;
        private EventManager events;
        private MasterComputerData data;
        private MasterComputerDisplay display;
        private GameEventDefinition definition;
        private int oldMotion;
        private bool hadMotion;

        private static void Set(object target, string field, object value) => target.GetType()
            .GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        [UnitySetUp]
        public IEnumerator OpenComputer()
        {
            previous = SceneManager.GetActiveScene();
            scene = SceneManager.CreateScene("Corruption tests");
            SceneManager.SetActiveScene(scene);
            hadMotion = PlayerPrefs.HasKey("SilentSuns.Menu.ReduceMotion");
            oldMotion = PlayerPrefs.GetInt("SilentSuns.Menu.ReduceMotion");
            PlayerPrefs.SetInt("SilentSuns.Menu.ReduceMotion", 0);
            var manager = new GameObject("Run manager");
            game = manager.AddComponent<GameManager>();
            events = manager.AddComponent<EventManager>();
            game.StartNewRun();
            game.NotifySystemLoaded();
            data = MasterComputerData.For(game);
            var screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
            screen.SetActive(false);
            screen.name = "Computer monitor";
            display = screen.AddComponent<MasterComputerDisplay>();
            display.Configure(screen.GetComponent<Renderer>());
            display.ConfigureStartup(null);
            screen.SetActive(true);
            // The additive test scene may already have the ship's listener.
            if (!Object.FindObjectsByType<AudioListener>().Any(l => l.isActiveAndEnabled))
            {
                var listener = new GameObject("Audio listener", typeof(AudioListener));
                listener.transform.position = Vector3.back;
            }
            yield return null;
            yield return null;
            Assert.AreEqual(1, Object.FindObjectsByType<AudioListener>().Count(l => l.isActiveAndEnabled));
            display.UI.Bind(data);
            display.UI.SetInUse(true);
            float deadline = Time.realtimeSinceStartup + 15;
            while (!display.UI.Ready && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(display.UI.Ready, Is.True);
            display.UI.SelectPage(1);
            while (display.UI.Transitioning) yield return null;
            definition = AssetDatabase.LoadAssetAtPath<GameEventDefinition>("Assets/GameData/Hazards/Events/DataCorruption.asset");
            Assert.That(definition, Is.Not.Null);
        }

        [UnityTearDown]
        public IEnumerator CloseComputer()
        {
            Time.timeScale = 1;
            if (hadMotion) PlayerPrefs.SetInt("SilentSuns.Menu.ReduceMotion", oldMotion);
            else PlayerPrefs.DeleteKey("SilentSuns.Menu.ReduceMotion");
            foreach (var sequence in Object.FindObjectsByType<MasterComputerCorruption>(FindObjectsSortMode.None)) sequence.Finish();
            SceneManager.SetActiveScene(previous);
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        private MasterComputerCorruption Trigger()
        {
            Assert.That(events.TryPlaySpecific(definition, MasterComputerCorruption.TriggerId), Is.True);
            var sequence = Object.FindFirstObjectByType<MasterComputerCorruption>();
            Assert.That(sequence, Is.Not.Null);
            Assert.That(sequence.Active, Is.True);
            return sequence;
        }

        [UnityTest]
        public IEnumerator CorruptionVisualsFollowThePlayingSamplesIncludingSilence()
        {
            var clip = AudioClip.Create("Sync test", 64000, 1, 32000, false);
            var samples = new float[64000];
            for (int i = 16000; i < 40000; i++) samples[i] = .1f * Mathf.Sin(i * .1f);
            clip.SetData(samples, 0);
            var sequence = new GameObject("Sample synchronization").AddComponent<MasterComputerCorruption>();
            Set(sequence, "sounds", new[] { clip });
            sequence.Begin(new GameEventContext(MasterComputerCorruption.TriggerId, null));
            yield return new WaitForSeconds(.2f);
            Assert.That(data.CorruptionSignal, Is.LessThan(.01f));
            Assert.That(data.Logs, Is.Empty, "Silent lead-in should not reveal files before the sound.");
            yield return new WaitForSeconds(.65f);
            Assert.That(data.CorruptionSignal, Is.GreaterThan(.5f));
            Assert.That(data.Logs, Is.Not.Empty);
            yield return new WaitForSeconds(.95f);
            Assert.That(data.CorruptionSignal, Is.LessThan(.06f));
            sequence.Finish();
            Object.Destroy(clip);
        }

        [UnityTest]
        public IEnumerator CorruptionUsesEventManagerAndClearsOnlyItsOwnRecords()
        {
            var real = ScriptableObject.CreateInstance<MasterComputerRecord>();
            real.id = "engineering"; real.title = "Engineering log"; real.body = "Real log remains readable.";
            data.InsertDisk(real);
            var sequence = Trigger();
            Set(sequence, "duration", 3f);
            Set(sequence, "dropoutDuration", 1f);
            yield return new WaitForSeconds(1.5f);
            Assert.That(data.Logs.Any(data.IsCorrupted), Is.True);
            int denied = data.Logs.ToList().FindIndex(data.IsCorrupted);
            display.UI.SelectRecord(denied);
            yield return null;
            Assert.That(display.UI.GetComponentsInChildren<TMP_Text>().Any(t => t.text == "FILE DAMAGED\nSOME TEXT COULD NOT BE RECOVERED."), Is.True);
            Capture("corrupted-log");
            yield return new WaitForSeconds(3f);
            Assert.That(data.CorruptionActive, Is.False);
            Assert.That(data.Logs.Count, Is.EqualTo(1));
            Assert.That(display.UI.GetComponentsInChildren<TMP_Text>().Any(t => t.name == "Final archive message"), Is.False);
            Assert.That(data.Logs[0], Is.SameAs(real));
            Assert.That(data.CorruptionSignal, Is.Zero);
            display.UI.SelectRecord(0);
            yield return null;
            Assert.That(display.UI.GetComponentsInChildren<TMP_Text>().Any(t => t.text == real.body.ToUpperInvariant()), Is.True);
            Capture("archive-restored");
            Object.Destroy(real);
        }

        [UnityTest]
        public IEnumerator CorruptionClicksDoNotStackOrRestartAudioAndPauseKeepsSync()
        {
            var sequence = Trigger();
            yield return new WaitForSeconds(.45f);
            var source = sequence.GetComponent<AudioSource>();
            Assert.That(source.isPlaying, Is.True);
            Assert.That(source.outputAudioMixerGroup, Is.Not.Null);
            Assert.That(source.volume, Is.LessThanOrEqualTo(.32f));
            data.RevealCorruptedLog(sequence);
            int index = data.Logs.ToList().FindIndex(data.IsCorrupted);
            int cursor = source.timeSamples;
            var clip = source.clip;
            for (int i = 0; i < 20; i++) display.UI.SelectRecord(index);
            Assert.That(sequence.GetComponents<AudioSource>().Length, Is.EqualTo(1));
            Assert.That(source.clip, Is.SameAs(clip));
            Assert.That(source.timeSamples, Is.GreaterThanOrEqualTo(cursor));
            Time.timeScale = 0;
            yield return null;
            cursor = source.timeSamples;
            yield return new WaitForSecondsRealtime(.3f);
            Assert.That(source.timeSamples, Is.EqualTo(cursor));
            Assert.That(data.CorruptionSignal, Is.Zero);
            Time.timeScale = 1;
            yield return new WaitForSeconds(.1f);
            Assert.That(source.timeSamples, Is.GreaterThan(cursor));
            sequence.Finish();
            yield return null;
            Assert.That(data.CorruptionActive, Is.False);
        }

        [UnityTest]
        public IEnumerator CorruptionStopsOnRunExitAndReducedMotionSuppressesDistortion()
        {
            var sequence = Trigger();
            yield return new WaitForSeconds(.6f);
            PlayerPrefs.SetInt("SilentSuns.Menu.ReduceMotion", 1);
            yield return null;
            yield return null;
            Assert.That(display.EffectMaterial.GetFloat("_HandoffFault"), Is.Zero);
            Assert.That(display.EffectMaterial.GetFloat("_Disturbance"), Is.Zero);
            Assert.That(display.EffectMaterial.GetFloat("_ArchiveFault"), Is.Zero);
            Assert.That(display.EffectMaterial.GetFloat("_ArchiveCollapse"), Is.Zero);
            Assert.That(data.CorruptionActive, Is.True);
            game.ReturnToBoot();
            yield return null;
            Assert.That(data.Logs, Is.Empty);
            Assert.That(data.CorruptionActive, Is.False);
            Assert.That(sequence == null, Is.True);
        }

        [UnityTest]
        public IEnumerator CorruptionRejectsOverlapAndUnloadedMonitorLeavesNoRecords()
        {
            var first = Trigger();
            var second = Object.Instantiate(definition.eventPrefab).GetComponent<MasterComputerCorruption>();
            second.Begin(new GameEventContext(MasterComputerCorruption.TriggerId, null));
            yield return null;
            Assert.That(second == null, Is.True);
            Assert.That(first.Active, Is.True);
            data.RevealCorruptedLog(first);
            Object.Destroy(display.gameObject);
            yield return null;
            yield return null;
            Assert.That(data.CorruptionActive, Is.False);
            Assert.That(data.Logs, Is.Empty);
        }

        [Test]
        public void CorruptionPoolContainsAllTenProcessedSoundsAndRegisteredEvent()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Ship/MasterComputer/DataCorruption.prefab");
            var serialized = new SerializedObject(prefab.GetComponent<MasterComputerCorruption>());
            var clips = serialized.FindProperty("sounds");
            Assert.That(clips.arraySize, Is.EqualTo(10));
            for (int i = 0; i < clips.arraySize; i++)
            {
                var clip = (AudioClip)clips.GetArrayElementAtIndex(i).objectReferenceValue;
                Assert.That(clip, Is.Not.Null);
                Assert.That(clip.length, Is.LessThanOrEqualTo(8.01f));
                var samples = new float[clip.samples * clip.channels];
                Assert.That(clip.GetData(samples, 0), Is.True);
                Assert.That(samples.Max(Mathf.Abs), Is.LessThanOrEqualTo(.502f));
            }
            var systems = Resources.Load<GameObject>("SurveySystems").GetComponent<EventManager>();
            Assert.That(systems.EventDefinitions.Any(d => d != null && d.eventId == "Data_Corruption"), Is.True);
        }

        [UnityTest]
        public IEnumerator CorruptionBandsKeepFlowingQuietlyAndRespectReducedMotion()
        {
            var real = ScriptableObject.CreateInstance<MasterComputerRecord>();
            real.id = "return-log"; real.title = "Maintenance record"; real.body = "Normal archive entry.";
            data.InsertDisk(real);
            yield return null;
            display.UI.SelectRecord(0);
            var sequence = Trigger();
            data.RevealCorruptedLog(sequence);
            yield return null;
            display.UI.SelectRecord(1);
            sequence.GetComponent<AudioSource>().Stop();
            var flow = typeof(MasterComputerUI).GetField("redactionFlow", BindingFlags.Instance | BindingFlags.NonPublic);
            float before = (float)flow.GetValue(display.UI);
            yield return new WaitForSeconds(.25f);
            Assert.That((float)flow.GetValue(display.UI), Is.GreaterThan(before), "Quiet gaps should retain the carrier flow.");
            PlayerPrefs.SetInt("SilentSuns.Menu.ReduceMotion", 1);
            yield return null;
            before = (float)flow.GetValue(display.UI);
            yield return new WaitForSeconds(.2f);
            Assert.That((float)flow.GetValue(display.UI), Is.EqualTo(before));
            sequence.Finish();
            yield return null;
            yield return null;
            Assert.That(display.UI.ReadingCorruptedLog, Is.False);
            Assert.That(display.UI.GetComponentsInChildren<TMP_Text>().Any(t => t.name == "Record title" && t.text == "MAINTENANCE RECORD"), Is.True);
            Object.Destroy(real);
        }

        [UnityTest]
        public IEnumerator RedactedFilesHaveDistinctStableVisualProfiles()
        {
            var sequence = Trigger();
            for (int i = 0; i < 4; i++) data.RevealCorruptedLog(sequence);
            yield return null;
            var records = data.Logs.Where(data.IsCorrupted).ToArray();
            var contents = new System.Collections.Generic.HashSet<string>();
            var bytes = new System.Collections.Generic.HashSet<string>();
            PlayerPrefs.SetInt("SilentSuns.Menu.ReduceMotion", 1);
            for (int i = 0; i < records.Length; i++)
            {
                int index = data.Logs.ToList().IndexOf(records[i]);
                display.UI.SelectRecord(index);
                yield return null;
                yield return null;
                Assert.That(display.UI.CorruptionVariant, Is.EqualTo(i));
                Assert.That(display.EffectMaterial.GetFloat("_ArchiveMode"), Is.EqualTo(i));
                var texts = display.UI.GetComponentsInChildren<TMP_Text>();
                contents.Add(texts.First(t => t.name == "Record body").text);
                var band = texts.First(t => t.name == (i == 3 ? "Intrusion character field" : "Unreadable bytes 0"));
                bytes.Add(band.text);
                Assert.That(band.font, Is.SameAs(i == 2 ? Resources.Load<TMP_FontAsset>("CorruptionAlienFont") : TerminalUIAssets.Current.font));
                Assert.That(band.font, Is.Not.Null);
                foreach (char glyph in band.text)
                    if (!char.IsWhiteSpace(glyph)) Assert.That(band.font.HasCharacter(glyph), Is.True);
            }
            Assert.That(contents.Count, Is.EqualTo(4));
            Assert.That(bytes.Count, Is.EqualTo(4));
            display.UI.SelectRecord(data.Logs.ToList().IndexOf(records[0]));
            yield return null;
            Assert.That(data.CorruptionVariant(records[0]), Is.Zero);
            Assert.That(display.UI.GetComponentsInChildren<TMP_Text>().First(t => t.name == "Unreadable bytes 0").font,
                Is.SameAs(TerminalUIAssets.Current.font), "Leaving the alien file should restore the terminal font.");
            sequence.Finish();
            yield return null;
            yield return null;
            Assert.That(display.UI.CorruptionVariant, Is.EqualTo(-1));
            Assert.That(data.CorruptionVariant(records[0]), Is.EqualTo(-1));
        }

        [UnityTest]
        public IEnumerator AlienMessageKeepsWarningsReadableAndRestoresInterruptedLabels()
        {
            var real = ScriptableObject.CreateInstance<MasterComputerRecord>();
            real.id = "unaltered-log"; real.title = "Engineering log"; real.body = "Original message.";
            data.InsertDisk(real);
            var sequence = Trigger();
            for (int i = 0; i < 4; i++) data.RevealCorruptedLog(sequence);
            yield return null;
            display.UI.SelectRecord(3);
            yield return null;
            var update = typeof(MasterComputerUI).GetMethod("UpdateCorruption", BindingFlags.Instance | BindingFlags.NonPublic);
            data.SetCorruptionSignal(sequence, .8f, 1.1f);
            update.Invoke(display.UI, null);
            var texts = display.UI.GetComponentsInChildren<TMP_Text>();
            var title = texts.First(t => t.name == "Record title");
            var body = texts.First(t => t.name == "Record body");
            var interrupt = typeof(MasterComputerUI).GetMethod("SetAlienInterference", BindingFlags.Instance | BindingFlags.NonPublic);
            Set(display.UI, "interferenceRandom", new System.Random(8127));
            var variations = new System.Collections.Generic.HashSet<string>();
            var positions = new System.Collections.Generic.HashSet<string>();
            const string original = "[REDACTED]";
            var randomBefore = Random.state;
            for (int sample = 0; sample < 400; sample++)
            {
                interrupt.Invoke(display.UI, new object[] { title, original, .8f, 7, .05f });
                if (title.text == original) continue;
                string visible = System.Text.RegularExpressions.Regex.Replace(title.text, "<[^>]+>", "");
                Assert.That(visible.Length, Is.EqualTo(original.Length));
                string changed = "";
                for (int c = 0; c < original.Length; c++)
                {
                    if (original[c] < 'A' || original[c] > 'Z') Assert.That(visible[c], Is.EqualTo(original[c]));
                    if (visible[c] != original[c]) changed += c + ",";
                }
                variations.Add(visible);
                positions.Add(changed);
                if (positions.Count >= 5 && variations.Count >= 5) break;
            }
            Assert.That(variations.Count, Is.GreaterThanOrEqualTo(5), "Replaying a sound must not repeat one substitution.");
            Assert.That(positions.Count, Is.GreaterThanOrEqualTo(5), "Bursts should move between different letter positions.");
            Assert.That(Random.state, Is.EqualTo(randomBefore), "Visual randomness must not change gameplay rolls.");
            Assert.That(title.text, Does.Contain("<font=\"CorruptionAlienFont\">"));
            title.ForceMeshUpdate();
            Assert.That(title.textInfo.characterInfo.Take(title.textInfo.characterCount).Any(c => c.fontAsset == Resources.Load<TMP_FontAsset>("CorruptionAlienFont")), Is.True);
            Assert.That(body.text, Is.EqualTo("UNRECOGNIZED CHARACTER SET\nTRANSLATION TABLE UNAVAILABLE."));
            Assert.That(texts.Count(t => t.name == "Unreadable bytes 0"), Is.EqualTo(3));
            Assert.That(texts.First(t => t.name == "Unreadable bytes 0").fontSize, Is.EqualTo(30));
            data.SetCorruptionSignal(sequence, 0, 1.1f);
            update.Invoke(display.UI, null);
            Assert.That(title.text, Is.EqualTo("[REDACTED]"));
            PlayerPrefs.SetInt("SilentSuns.Menu.ReduceMotion", 1);
            data.SetCorruptionSignal(sequence, .8f, 1.1f);
            update.Invoke(display.UI, null);
            Assert.That(title.text, Does.Not.Contain("<font="));
            Assert.That(real.title, Is.EqualTo("Engineering log"));
            Assert.That(real.body, Is.EqualTo("Original message."));
            sequence.Finish();
            yield return null;
            yield return null;
            Assert.That(display.UI.GetComponentsInChildren<TMP_Text>().Any(t => t.text.Contains("<font=\"CorruptionAlienFont\">")), Is.False);
            Object.Destroy(real);
        }

        [UnityTest]
        public IEnumerator PossessedRecordRestoresPaletteAndHonorsReducedMotion()
        {
            var sequence = Trigger();
            for (int i = 0; i < 4; i++) data.RevealCorruptedLog(sequence);
            yield return null;
            display.UI.SelectRecord(3);
            yield return null;
            yield return null;
            Assert.That(display.UI.ArchivePossessed, Is.True);
            Assert.That(display.EffectMaterial.GetFloat("_ArchivePossession"), Is.EqualTo(1));
            Assert.That(display.UI.GetComponentsInChildren<TMP_Text>().Any(t => t.name == "Intrusion character field" && t.text.Length > 1800), Is.True);
            var takeover = display.UI.GetComponentInChildren<MasterComputerCorruptionText>();
            var bounds = (RectTransform)takeover.transform;
            Vector2 initialMin = bounds.anchorMin, initialMax = bounds.anchorMax;
            Assert.That(takeover.GetComponent<UnityEngine.UI.Image>(), Is.Null, "Only lettering may cover the terminal; no backing panel.");
            Assert.That(takeover.GetComponent<UnityEngine.UI.RectMask2D>(), Is.Null, "The intrusion must have no moving clipping rectangle.");
            var symbol = takeover.GetComponentsInChildren<TMP_Text>().First(t => t.name == "Intrusion symbol group 0");
            float initialSize = symbol.fontSize;
            Vector2 initialPosition = symbol.rectTransform.anchorMin;
            Set(display.UI, "possessionAge", 11f);
            yield return null;
            Assert.That(bounds.anchorMin, Is.EqualTo(Vector2.zero));
            Assert.That(bounds.anchorMax, Is.EqualTo(Vector2.one));
            Assert.That(symbol.fontSize, Is.EqualTo(initialSize));
            Assert.That(symbol.rectTransform.anchorMin, Is.EqualTo(initialPosition));
            PlayerPrefs.SetInt("SilentSuns.Menu.ReduceMotion", 1);
            yield return null;
            Assert.That(Vector2.Distance(bounds.anchorMin, initialMin), Is.LessThan(.001f));
            Assert.That(Vector2.Distance(bounds.anchorMax, initialMax), Is.LessThan(.001f));
            Assert.That(symbol.fontSize, Is.EqualTo(initialSize).Within(.001f));
            Assert.That(Vector2.Distance(initialPosition, symbol.rectTransform.anchorMin), Is.LessThan(.001f));
            var intrusionText = display.UI.GetComponentsInChildren<TMP_Text>().First(t => t.name == "Intrusion character field");
            string frozen = intrusionText.text;
            Color tint = display.UI.PossessionTint;
            yield return new WaitForSeconds(.3f);
            Assert.That(intrusionText.text, Is.EqualTo(frozen));
            Assert.That(display.UI.PossessionTint, Is.EqualTo(tint));
            Assert.That(tint.r, Is.GreaterThan(tint.g * 2));
            display.UI.SelectRecord(2);
            yield return null;
            yield return null;
            Assert.That(display.EffectMaterial.GetFloat("_ArchivePossession"), Is.Zero);
            Assert.That(display.UI.GetComponentsInChildren<MasterComputerCorruptionText>(), Is.Empty);
            sequence.Finish();
            yield return null;
            yield return null;
            Assert.That(display.EffectMaterial.GetFloat("_ArchivePossession"), Is.Zero);
        }

        [UnityTest]
        public IEnumerator NaturalEndingClearsFilesOnlyWhileScreenIsBlack()
        {
            var real = ScriptableObject.CreateInstance<MasterComputerRecord>();
            real.id = "dropout-normal"; real.title = "Normal log";
            data.InsertDisk(real);
            yield return null;
            display.UI.SelectRecord(0);
            var sequence = Trigger();
            Set(sequence, "duration", 1f);
            Set(sequence, "dropoutDuration", 1.3f);
            for (int i = 0; i < 4; i++) data.RevealCorruptedLog(sequence);
            yield return null;
            display.UI.SelectRecord(4);
            Assert.That(data.MarkLogRead(data.Logs[4]), Is.False);
            Assert.That(data.PendingLogCount, Is.EqualTo(1));
            Assert.That(data.ArchivedLogs, Is.Empty);
            while (!data.CorruptionEnding) yield return null;
            while (!data.CorruptionExitMessage && data.CorruptionActive) yield return null;
            Assert.That(data.CorruptionExitMessage, Is.True);
            Assert.That(data.CorruptionBlackout, Is.LessThan(.25f));
            yield return null;
            Assert.That(display.UI.GetComponentsInChildren<TMP_Text>().Any(t => t.name == "Final archive message" && t.text == "I SEE YOU"), Is.True);
            while (data.CorruptionBlackout < .999f) yield return null;
            Assert.That(data.CorruptionBlackout, Is.EqualTo(1).Within(.001f));
            Assert.That(data.Logs.Count, Is.EqualTo(5));
            while (data.Logs.Count == 5) yield return null;
            Assert.That(data.Logs.Count, Is.EqualTo(1));
            Assert.That(data.CorruptionBlackout, Is.EqualTo(1).Within(.001f));
            Assert.That(display.EffectMaterial.GetFloat("_Power"), Is.LessThan(.01f));
            Assert.That(display.UI.GetComponentsInChildren<TMP_Text>().Any(t => t.text.Contains("ERASING") || t.text.Contains("PURGING")), Is.False);
            Time.timeScale = 0;
            yield return null;
            float blackout = data.CorruptionBlackout;
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(data.CorruptionBlackout, Is.EqualTo(blackout));
            Time.timeScale = 1;
            yield return new WaitForSeconds(1f);
            Assert.That(data.CorruptionActive, Is.False);
            Assert.That(data.CorruptionEnding, Is.False);
            Assert.That(data.CorruptionExitMessage, Is.False);
            Assert.That(data.CorruptionBlackout, Is.Zero);
            Assert.That(data.CorruptionExitCollapse, Is.Zero);
            Assert.That(display.UI.GetComponentsInChildren<TMP_Text>().Any(t => t.name == "Final archive message"), Is.False);
            Assert.That(data.Logs[0], Is.SameAs(real));
            Assert.That(display.UI.GetComponentsInChildren<TMP_Text>().Any(t => t.name == "Record title" && t.text == "NORMAL LOG"), Is.True);
            Object.Destroy(real);
        }

        private void Capture(string name)
        {
            string folder = System.Environment.GetEnvironmentVariable("SILENT_SUNS_CORRUPTION_CAPTURES");
            if (string.IsNullOrWhiteSpace(folder)) return;
            Directory.CreateDirectory(folder);
            display.SourceCamera.Render();
            var previousTarget = RenderTexture.active;
            RenderTexture.active = display.Texture;
            var image = new Texture2D(display.Texture.width, display.Texture.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG());
            RenderTexture.active = previousTarget;
            Object.Destroy(image);
        }
    }
}
#endif
