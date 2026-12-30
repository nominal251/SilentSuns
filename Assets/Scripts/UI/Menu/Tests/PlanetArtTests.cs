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
        [UnityTest]
        public IEnumerator ShipVoidAndSurfaceAtmosphere()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null;
            Assert.IsNull(RenderSettings.skybox);
            Assert.IsFalse(RenderSettings.fog);
            Assert.That(Camera.main.backgroundColor.maxColorComponent, Is.LessThan(.001f));

            var ship = SceneManager.GetActiveScene();
            yield return SceneManager.LoadSceneAsync("IceScene", LoadSceneMode.Additive);
            var ice = SceneManager.GetSceneByName("IceScene");
            SceneManager.SetActiveScene(ice);
            yield return null;
            Assert.That(RenderSettings.fog, Is.True);
            var wind = ice.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<MonoBehaviour>())
                .Single(x => x && x.GetType().Name == "WeatherIntensityDriver");
            var origin = wind.transform.position;
            var particles = ice.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<ParticleSystem>())
                .Where(p => p.transform.parent && p.transform.parent.name == "Particles_Environment").ToArray();
            Assert.AreEqual(2, particles.Length);
            var cam = Camera.main;
            var start = cam.transform.position;
            try
            {
                cam.transform.position = origin + Vector3.up;
                wind.SendMessage("LateUpdate");
                float near = RenderSettings.fogDensity;
                var rates = particles.Select(p => p.emission.rateOverTimeMultiplier).ToArray();
                cam.transform.position += Vector3.forward * 100;
                wind.SendMessage("LateUpdate");
                Assert.Greater(RenderSettings.fogDensity, near);
                for (int i = 0; i < particles.Length; i++)
                    Assert.Greater(particles[i].emission.rateOverTimeMultiplier, rates[i]);
                cam.transform.position = origin + Vector3.up;
                wind.SendMessage("LateUpdate");
                Assert.AreEqual(near, RenderSettings.fogDensity, .0001f);
                for (int i = 0; i < particles.Length; i++)
                    Assert.AreEqual(rates[i], particles[i].emission.rateOverTimeMultiplier, .0001f);
            }
            finally
            {
                cam.transform.position = start;
                SceneManager.SetActiveScene(ship);
            }
            yield return SceneManager.UnloadSceneAsync(ice);
            Assert.IsFalse(RenderSettings.fog);
            Assert.IsNull(RenderSettings.skybox);

            yield return LoadSurface("AcidSprings");
            Assert.IsTrue(RenderSettings.fog);
            Assert.IsNotNull(RenderSettings.skybox);
            var pool = (Component)Object.FindAnyObjectByType(GameplayType("WaterPoolDamageZone"));
            var water = pool.GetComponent<Renderer>().sharedMaterial;
            var tint = water.GetColor("_Base_Color");
            Assert.That(tint.g, Is.GreaterThan(tint.r));
            Assert.That(tint.b, Is.GreaterThan(tint.r));
            Assert.That(water.GetFloat("_Opacity"), Is.GreaterThan(.6f));
        }
    }
}
