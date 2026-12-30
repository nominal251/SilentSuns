using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SilentSuns.Menu.Tests
{
    public partial class TerminalMenuTests
    {
        [UnityTest, Category("Menu")]
        public IEnumerator TelescopeOwnsStartupAndReturnsToGameplay()
        {
            var computer = Object.FindFirstObjectByType<MasterComputerDisplay>();
            var intro = Object.FindFirstObjectByType<TerminalShipIntro>();
            var display = terminal.GetComponentInChildren<TerminalDisplay>();
            var telescope = GameObject.Find("Telescope/ProbeLauncherScreen").GetComponent<Renderer>();
            Material native = telescope.sharedMaterial;
            Assert.That(native.name, Is.EqualTo("TelescopeTexture"));
            Assert.That(intro.Screen, Is.SameAs(telescope));
            Assert.That(display.ShipScreen, Is.SameAs(telescope));
            Assert.That(telescope.sharedMaterials, Is.EqualTo(new[] { native, display.EffectMaterial }));
            Assert.That(computer.Screen.sharedMaterials.Length, Is.EqualTo(1));
            Assert.That(computer.Screen.sharedMaterials[0], Is.SameAs(computer.EffectMaterial));
            Assert.That(TerminalGameSession.Manager.Phase, Is.EqualTo(GameManager.GamePhase.Boot));
            Assert.That(TerminalGameSession.RestartScene, Is.EqualTo(TerminalShipIntro.ShipScene));
            Assert.That(TerminalGameSession.Events.Suspended, Is.True);
            Object.Destroy(CaptureGameplay("master-01-wake"));

            yield return ReadyMain();
            yield return new WaitForSecondsRealtime(1.5f);
            Object.Destroy(CaptureGameplay("master-02-menu"));
            var menu = terminal.GetComponent<TerminalMenu>();
            menu.OpenSettings();
            yield return new WaitForSecondsRealtime(.5f);
            AssertScreen("Settings");
            Object.Destroy(CaptureGameplay("master-03-settings"));
            menu.BackToMenu();
            yield return new WaitForSecondsRealtime(.5f);
            AssertScreen("Main Menu");

            Camera camera = Camera.main;
            var scene = SceneManager.GetActiveScene().handle;
            Click("Main Menu/Begin Survey");
            float deadline = Time.realtimeSinceStartup + 20;
            while (TerminalShipIntro.IsActive && Time.realtimeSinceStartup < deadline)
            {
                Assert.That(TerminalPause.BlocksGameplayInput, Is.True);
                yield return null;
            }
            Assert.That(TerminalShipIntro.IsActive, Is.False);
            // The intro deliberately blocks input through the following frame.
            yield return null;
            yield return null;
            Assert.That(Camera.main, Is.SameAs(camera));
            Assert.That(SceneManager.GetActiveScene().handle, Is.EqualTo(scene));
            Assert.That(Time.timeScale, Is.EqualTo(1));
            Assert.That(TerminalGameSession.Manager.Phase, Is.EqualTo(GameManager.GamePhase.SystemExploration));
            Assert.That(TerminalGameSession.Events.Suspended, Is.False);
            Assert.That(computer.Screen.sharedMaterials, Is.EqualTo(new[] { computer.EffectMaterial }));
            Assert.That(telescope.sharedMaterials, Is.EqualTo(new[] { native }));
            Assert.That(Vector3.Dot(camera.transform.forward, (telescope.bounds.center - camera.transform.position).normalized), Is.GreaterThan(.75f));
            Assert.That(computer.UI.Ready || computer.UI.InUse, Is.False);
            Assert.That(computer.UI.Data.PendingLogCount, Is.EqualTo(1));
            var strip = computer.transform.Find("Panel Indicator");
            var lamps = strip.GetComponentsInChildren<Light>(true)
                .OrderBy(l => computer.Screen.transform.InverseTransformPoint(l.transform.parent.position).x).ToArray();
            var names = lamps.Select(l => l.transform.parent.GetComponentInChildren<TMPro.TMP_Text>().text);
            Assert.That(names, Is.EqualTo(new[] { "STATUS", "LOGS", "R&D", "ALERTS" }));
            var centers = lamps.Select(l => computer.Screen.transform.InverseTransformPoint(l.transform.parent.position)).ToArray();
            Assert.That(centers.Average(p => p.x), Is.EqualTo(0).Within(.001f));
            for (int i = 1; i < centers.Length; i++)
            {
                Assert.That(centers[i].y, Is.EqualTo(centers[0].y).Within(.001f));
                Assert.That(centers[i].x - centers[i - 1].x, Is.EqualTo(centers[1].x - centers[0].x).Within(.001f));
            }
            var lamp = lamps.Single(l => l.enabled);
            Assert.That(lamp.transform.parent.name, Is.EqualTo("LOGS"));
            Assert.That(lamp.enabled && lamp.color.g > lamp.color.r, Is.True);
            var lens = lamp.transform.parent.Find("Lens").GetComponent<MeshRenderer>();
            Vector3 bezel = computer.Screen.transform.InverseTransformPoint(lens.bounds.center);
            Assert.That(bezel.y, Is.InRange(.50f, .62f));
            var lensBlock = new MaterialPropertyBlock();
            lens.GetPropertyBlock(lensBlock, 0);
            Assert.That(lensBlock.GetColor("_EmissionColor").g, Is.GreaterThan(.1f));
            var orders = computer.UI.Data.Logs.Single();
            computer.UI.Data.DeliverSurveyOrders();
            Assert.That(computer.UI.Data.PendingLogCount, Is.EqualTo(1));
            Object.Destroy(CaptureGameplay("master-04-handoff"));

            // Move the test player from the telescope to within reach of the master computer.
            var panel = computer.Screen.transform;
            var operatorBody = camera.GetComponentInParent<Rigidbody>();
            operatorBody.position += panel.position - panel.forward * 2.35f - camera.transform.position;
            Physics.SyncTransforms();
            yield return null;
            // The real station must still acquire and release the player's controls.
            var station = Object.FindFirstObjectByType(GameplayType("MasterComputerStation"));
            Call(station, "Interact", camera.gameObject);
            yield return new WaitForSecondsRealtime(.7f);
            Assert.That(computer.UI.InUse, Is.True);
            deadline = Time.realtimeSinceStartup + 25;
            while (!computer.UI.Ready && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(computer.UI.Ready, Is.True, "Interacting should power on the computer normally.");
            Object.Destroy(CaptureGameplay("master-05-live-status"));
            TerminalButton FindButton(string name) => computer.UI.GetComponentsInChildren<TerminalButton>().Single(b => b.name == name);
            FindButton("SURVEY CHECKLIST  >").onClick.Invoke();
            var rows=computer.UI.GetComponentsInChildren<TMPro.TMP_Text>().Where(label=>label.name.StartsWith("Contact " ) && label.name!="Contact header").ToArray();
            Assert.AreEqual(4,rows.Length);
            Assert.IsTrue(rows.All(label=>label.text=="UNLOCATED"));
            var planets=(System.Collections.IList)ReadMember(Object.FindFirstObjectByType(GameplayType("PlanetManager")),"planets");
            var contact=(Component)planets[0];
            contact.gameObject.SetActive(true);
            TestField(contact,"waveformComplete",true);
            yield return new WaitForSecondsRealtime(.5f);
            Assert.AreEqual(3,rows.Count(label=>label.text=="UNLOCATED"));
            var cells=computer.UI.GetComponentsInChildren<TMPro.TMP_Text>().Where(label=>label.name=="Reading").ToArray();
            Assert.AreEqual(1,cells.Count(label=>label.text=="OK"));
            Assert.AreEqual(2,cells.Count(label=>label.text=="DUE"));
            Object.Destroy(CaptureGameplay("master-06-checklist"));
            TestField(contact,"waveformComplete",false);
            contact.gameObject.SetActive(false);
            FindButton("SURVEY CHECKLIST  >").onClick.Invoke();
            FindButton("OPEN PENDING LOGS  >").onClick.Invoke();
            yield return new WaitForSecondsRealtime(1);
            Assert.That((int)computer.UI.Page, Is.EqualTo(1));
            computer.UI.SelectRecord(0);
            Assert.That(computer.UI.Data.PendingLogCount, Is.EqualTo(1));
            Object.Destroy(CaptureGameplay("survey-orders-active"));
            FindButton("MARK AS READ").onClick.Invoke();
            yield return null;
            Assert.That(computer.UI.Data.Logs, Is.Empty);
            Assert.That(computer.UI.Data.ArchivedLogs.Single(), Is.SameAs(orders));
            Assert.That(computer.UI.Data.InsertDisk(orders), Is.False);
            Assert.That(lamp.enabled, Is.False);
            lens.GetPropertyBlock(lensBlock, 0);
            Assert.That(lens.enabled && lensBlock.GetColor("_EmissionColor") == Color.black, Is.True);
            FindButton("ARCHIVED").onClick.Invoke();
            computer.UI.SelectRecord(0);
            Assert.That(computer.UI.GetComponentsInChildren<TMPro.TMP_Text>().Any(t => t.text.Contains("FIRST STOP")), Is.True);
            Object.Destroy(CaptureGameplay("survey-orders-archived"));
            FindButton("MARK AS UNREAD").onClick.Invoke();
            yield return null;
            Assert.That(lamp.enabled, Is.True);
            Assert.That(GameProgress.Orders, Is.EqualTo(GameProgress.SurveyOrders.Pending));
            Assert.That(computer.UI.Data.ArchivedLogs, Is.Empty);
            computer.UI.Data.DeliverSurveyOrders();
            Assert.That(computer.UI.Data.Logs.Single(), Is.SameAs(orders));
            FindButton("ACTIVE").onClick.Invoke();
            computer.UI.SelectRecord(0);
            FindButton("MARK AS READ").onClick.Invoke();
            yield return null;
            Assert.That(lamp.enabled, Is.False);
            Assert.That(TerminalToolInput.TryExitOnEscape(), Is.True);
            yield return new WaitForSecondsRealtime(.7f);
            Assert.That(computer.UI.InUse, Is.False);
            Assert.That(TerminalToolInput.BlocksInput, Is.False);

            var pause = Object.FindFirstObjectByType<TerminalPause>();
            pause.Pause();
            Assert.That(pause.IsPaused, Is.True);
            pause.Resume();
            yield return new WaitForSecondsRealtime(.5f);
            TerminalMenu.PrepareReturn();
            yield return SceneManager.LoadSceneAsync("MainMenu");
            deadline = Time.realtimeSinceStartup + 20;
            while (!TerminalShipIntro.Ready && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(TerminalShipIntro.Ready, Is.True);
            yield return null;
            terminal = GameObject.Find("ARCA Terminal").transform;
            yield return WaitForState(TerminalMenu.PowerState.MainMenu);
            computer = Object.FindFirstObjectByType<MasterComputerDisplay>();
            telescope = GameObject.Find("Telescope/ProbeLauncherScreen").GetComponent<Renderer>();
            Assert.That(terminal.GetComponentInChildren<TerminalDisplay>().ShipScreen, Is.SameAs(telescope));
            Assert.That(TerminalGameSession.Manager.Phase, Is.EqualTo(GameManager.GamePhase.Boot));
            Assert.That(Time.timeScale, Is.Zero);
            yield return new WaitForSecondsRealtime(.35f);
            Click("Main Menu/Begin Survey");
            Assert.That(terminal.Find("Loading").gameObject.activeSelf, Is.True);
            var signal = terminal.GetComponentInChildren<TerminalDisplay>().EffectMaterial;
            bool sawRecovery = false;
            deadline = Time.realtimeSinceStartup + 18;
            while (TerminalShipIntro.IsActive && Time.realtimeSinceStartup < deadline)
            {
                sawRecovery |= signal.GetFloat("_HandoffFault") > .4f;
                Assert.That(computer.UI.Ready || computer.UI.InUse, Is.False);
                yield return null;
            }
            Assert.That(TerminalShipIntro.IsActive, Is.False);
            Assert.That(sawRecovery, Is.True);
            Assert.That(computer.UI.Data.PendingLogCount, Is.Zero);
            Assert.That(computer.UI.Data.ArchivedLogs.Single().id, Is.EqualTo("arcadia-first-survey"));
            Assert.That(TerminalToolInput.BlocksInput, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1));

            var data = computer.UI.Data;
            var report = ScriptableObject.CreateInstance<MasterComputerRecord>();
            report.id = "indicator-test-report";
            report.type = MasterComputerRecord.RecordType.Tool;
            try
            {
                Light[] indicators = computer.transform.Find("Panel Indicator").GetComponentsInChildren<Light>(true);
                string[] LitSections() => indicators.Where(light => light.enabled).Select(light => light.transform.parent.name).ToArray();
                data.RegisterTool(report);
                data.Game.MarkCatalogReady();
                yield return null;
                CollectionAssert.AreEquivalent(new[] { "R&D", "ALERTS", "STATUS" }, LitSections());
                data.ReadReport(0);
                yield return null;
                CollectionAssert.AreEquivalent(new[] { "ALERTS", "STATUS" }, LitSections());
                data.ReadAlert(0);
                yield return null;
                CollectionAssert.AreEquivalent(new[] { "STATUS" }, LitSections());
                data.Game.SubmitCatalog();
                yield return null;
                CollectionAssert.AreEquivalent(new[] { "ALERTS" }, LitSections());
            }
            finally { Object.Destroy(report); }
        }

        [UnityTest, Category("Menu")]
        public IEnumerator DirectShipLoadLeavesComputerAndPlayerAvailable()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null;
            Assert.That(TerminalShipIntro.IsActive, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1));
            var computer = Object.FindFirstObjectByType<MasterComputerDisplay>();
            Assert.That(computer.Screen.sharedMaterials, Is.EqualTo(new[] { computer.EffectMaterial }));
            Assert.That(computer.UI.Initialized, Is.True);
            Assert.That(computer.UI.InUse, Is.False);
            Assert.That(TerminalGameSession.Manager.Phase, Is.EqualTo(GameManager.GamePhase.SystemExploration));
        }
    }
}
