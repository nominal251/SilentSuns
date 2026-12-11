using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SilentSuns.Menu.Tests
{
    public partial class TerminalMenuTests
    {
        [UnityTest]
        public IEnumerator ConsoleKeyfacesFromOperatingPosition()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null;
            var player = SurfacePlayer();
            HoldPlayer(player);
            var consoles = Object.FindObjectsByType(GameplayType("ShipInstrumentStation"), FindObjectsSortMode.None).Cast<Component>().ToArray();
            var center = new Vector2(Screen.width * .5f, Screen.height * .5f);
            foreach (var feed in new[] { "NavRenderTexture", "WaveformRenderTexture", "CompScannerTexture" })
            {
                var console = consoles.Single(c => c.GetComponent<Renderer>().sharedMaterial.name == feed);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = center });
                yield return null;
                Call(console, "Interact", player.gameObject);
                yield return new WaitForSecondsRealtime(.9f);
                Assert.That(TerminalToolInput.CurrentTool, Is.SameAs(console));
                Object.Destroy(CaptureGameplay("Seated-" + feed));
                if (feed == "WaveformRenderTexture")
                {
                    var tuner = (Component)Object.FindFirstObjectByType(GameplayType("SineUpdater"));
                    var key = (Component)ReadMember(tuner,"magUpButton");
                    var point = (Vector2)Camera.main.WorldToScreenPoint(key.GetComponent<Collider>().bounds.center);
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = point }.WithButton(MouseButton.Left));
                    yield return null; yield return null;
                    var lit = CaptureGameplay("Waveform-pressed");
                    Call(key, "SetConsoleLampPower", false);
                    var unlit = CaptureGameplay(null);
                    int litPixels = 0;
                    for (int y = 160; y < 365; y += 2)
                        for (int x = 600; x < 1250; x += 2)
                            if (lit.GetPixel(x,y).grayscale - unlit.GetPixel(x,y).grayscale > .025f)
                                litPixels++;
                    Call(key, "SetConsoleLampPower", true);
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
                    yield return null; yield return null;
                    Object.Destroy(lit);
                    Object.Destroy(unlit);
                    Assert.That(litPixels, Is.GreaterThan(25), "The casing light must be visible in the rendered player view.");
                }
                if (feed == "NavRenderTexture")
                {
                    var nav = (Component)Object.FindFirstObjectByType(GameplayType("NavScreen"));
                    var key = (Component)ReadMember(nav,"leftButton");
                    var collider = key.GetComponent<Collider>();
                    var print = key.GetComponentInChildren<TMPro.TMP_Text>();
                    Assert.That(print.font, Is.SameAs(TerminalUIAssets.Current.font));
                    Assert.That(print.fontSharedMaterial.mainTexture, Is.SameAs(print.font.atlasTexture));
                    Assert.That(print.fontSharedMaterial.GetTexture("_FaceTex"), Is.SameAs(Resources.Load<Texture2D>("ConsolePrintedInk")));
                    Assert.That(print.fontSharedMaterial.IsKeywordEnabled("UNDERLAY_ON"), Is.False);
                    var surface = new MaterialPropertyBlock();
                    key.GetComponent<Renderer>().GetPropertyBlock(surface);
                    Assert.That(surface.GetTexture("_BaseMap"), Is.Not.Null);
                    Assert.That(surface.GetTexture("_EmissionMap"), Is.SameAs(Resources.Load<Texture2D>("ConsoleKeySeam")));
                    Assert.That(surface.GetColor("_EmissionColor").maxColorComponent, Is.Zero);
                    var previousBounds = collider.bounds;
                    var point = (Vector2)Camera.main.WorldToScreenPoint(collider.bounds.center);
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = point }.WithButton(MouseButton.Left));
                    yield return null; yield return null;
                    Assert.That(ReadMember(key,"activated"), Is.True);
                    key.GetComponent<Renderer>().GetPropertyBlock(surface);
                    Assert.That(surface.GetColor("_EmissionColor").maxColorComponent, Is.Positive);
                    Assert.That(collider.bounds, Is.EqualTo(previousBounds));
                    Object.Destroy(CaptureGameplay("Seated-steering"));
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
                    yield return null; yield return null;
                    Assert.That(ReadMember(key,"activated"), Is.False);
                    key.GetComponent<Renderer>().GetPropertyBlock(surface);
                    Assert.That(surface.GetColor("_EmissionColor").maxColorComponent, Is.Zero);
                }
                Assert.That(TerminalToolInput.TryExitOnEscape(), Is.True);
                yield return new WaitForSecondsRealtime(.7f);
            }
        }
    }
}