#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Unity.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.Rendering.Universal;

namespace SilentSuns.Menu.Tests
{
 public class DerelictShipEventTests
 {
  private Camera camera;
  private Renderer window;
  private GameManager game;
  private EventManager events;
  private bool oldIgnore;

  [UnitySetUp] public IEnumerator OpenShip()
  {
   oldIgnore=LogAssert.ignoreFailingMessages;
   // The ship scene has pre-existing missing components unrelated to this event.
   LogAssert.ignoreFailingMessages=true;
   yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
   yield return null;
   yield return null;
   camera=Camera.main;
   window=DerelictShipEvent.FindWindow(SceneManager.GetActiveScene());
   Assert.That(window,Is.Not.Null);
   foreach(var b in camera.transform.root.GetComponentsInChildren<MonoBehaviour>())
    if(b.GetType().Name=="PlayerMovement" || b.GetType().Name=="InteractOrigin") b.enabled=false;
   var body=camera.GetComponentInParent<Rigidbody>();
   if(body!=null) body.isKinematic=true;
   float standingHeight=camera.transform.position.y;
   camera.transform.SetParent(null,true);
   camera.transform.SetPositionAndRotation(new Vector3(.35f,standingHeight,9.0f),Quaternion.identity);
   camera.nearClipPlane=.05f;
   game=TerminalGameSession.Manager;
   events=TerminalGameSession.Events;
   events.ClearRunHistory();
   yield return null;
   LogAssert.ignoreFailingMessages=oldIgnore;
  }
  [UnityTearDown] public IEnumerator CloseShip()
  {
   if(DerelictShipEvent.Active!=null) DerelictShipEvent.Active.Finish();
   Time.timeScale=1;
   Time.captureFramerate=0;
   LogAssert.ignoreFailingMessages=oldIgnore;
   yield return null;
  }
  [UnityTest] public IEnumerator ShipTestKeysStartTheSelectedEventBeforeInteraction()
  {
   var settings = InputSystem.settings;
   var background = settings.backgroundBehavior;
   var editorInput = settings.editorInputBehaviorInPlayMode;
   settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
   settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
   var keyboard = InputSystem.AddDevice<Keyboard>();
   var display = Object.FindFirstObjectByType<MasterComputerDisplay>();
   try
   {
    Assert.That(display.UI.InUse, Is.False);
    Assert.That(display.UI.Data, Is.Not.Null);
    Assert.That(events.Suspended, Is.False);
    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Digit1));
    yield return null;
    yield return null;
    Assert.That(display.UI.Data.CorruptionActive, Is.True);
    Assert.That(display.UI.InUse, Is.False);
    var corruption = Object.FindFirstObjectByType<MasterComputerCorruption>();
    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Digit2));
    yield return null;
    yield return null;
    Assert.That(DerelictShipEvent.Active, Is.Null);
    corruption.Finish();
    for (int attempt = 0; attempt < 2; attempt++)
    {
     InputSystem.QueueStateEvent(keyboard, new KeyboardState());
     yield return null;
     InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Digit2));
     yield return null;
     yield return null;
     Assert.That(DerelictShipEvent.PowerInterrupted, Is.True);
     DerelictShipEvent.Active.Finish();
    }
   }
   finally
   {
    InputSystem.RemoveDevice(keyboard);
    settings.backgroundBehavior = background;
    settings.editorInputBehaviorInPlayMode = editorInput;
    var corruption = Object.FindFirstObjectByType<MasterComputerCorruption>();
    if (corruption != null) corruption.Finish();
   }
  }

  [UnityTest] public IEnumerator ShipPanelsClickAndOnlySustainedSteeringPlaysTheMotor()
  {
   var components = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
   var nav = components.First(b => b.GetType().Name == "NavScreen");
   var scanner = components.First(b => b.GetType().Name == "CompScanner");
   var scan = (MonoBehaviour)scanner.GetType().GetField("startButton").GetValue(scanner);
   var right = (MonoBehaviour)nav.GetType().GetField("rightButton").GetValue(nav);
   var motor = ((MonoBehaviour)nav.GetType().GetField("upButton").GetValue(nav))
       .GetComponents<AudioSource>().Single(s => s.loop && s.clip != null && s.clip.name == "NavigationTrim");
   scan.SendMessage("Interact", camera.gameObject);
   Assert.That(scan.GetComponents<AudioSource>().Any(s => s.isPlaying && s.spatialBlend == 1f), Is.True);
   scan.SendMessage("StopInteract");
   right.SendMessage("Interact", camera.gameObject);
   right.SendMessage("StopInteract");
   yield return null;
   Assert.That(motor.isPlaying, Is.False);
   right.SendMessage("Interact", camera.gameObject);
   yield return new WaitForSeconds(.6f);
   Assert.That(motor.isPlaying, Is.True);
   Assert.That(motor.volume, Is.EqualTo(.048f).Within(.001f));
   right.SendMessage("StopInteract");
   yield return new WaitForSeconds(.25f);
   Assert.That(motor.isPlaying, Is.False);
   Assert.That(motor.volume, Is.Zero);
  }

  private static Canvas ShipVitals()
  {
   return Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
       .Single(b => b && b.GetType().Name == "HelmetVitals").GetComponent<Canvas>();
  }

  [UnityTest] public IEnumerator EmpCoversInstrumentFramesAndRestoresTheDisplays()
  {
   var components = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
   var emp = components.First(b => b && b.GetType().Name == "LightsOutEvent");
   var displays = components.Where(b => b && b.GetType().Name == "ShipInstrumentStation").Select(b => b.GetComponent<Renderer>())
       .Append(GameObject.Find("WideFieldReadout").GetComponent<Renderer>())
       .Append(GameObject.Find("SpectrogramScreen").GetComponent<Renderer>()).ToArray();
   Assert.That(displays.Length, Is.EqualTo(9));
   var materials = displays.Select(r => r.sharedMaterial).ToArray();
   float Pattern(Renderer glass)
   {
    var props = new MaterialPropertyBlock();
    glass.GetPropertyBlock(props, 0);
    Assert.That(props.HasFloat("_GlassTile"), Is.True, glass.name);
    return props.GetFloat("_GlassTile");
   }
   var glassPatterns = displays.Select(Pattern).ToArray();
   Assert.That(glassPatterns.Select(Mathf.FloorToInt).Distinct().Count(), Is.EqualTo(displays.Length));
   emp.SendMessage("StartTimedevent");
   for (int i = 0; i < displays.Length; i++)
   {
    var effect = displays[i].sharedMaterial;
    Assert.That(effect.shader.name, Is.EqualTo("Silent Suns/Screen EMP"));
    Assert.That(effect.GetFloat("_LegendRow"), Is.EqualTo(materials[i].GetFloat("_LegendRow")));
    Assert.That(effect.GetTexture("_LegendAtlas"), Is.SameAs(materials[i].GetTexture("_LegendAtlas")));
    Assert.That(effect.GetTexture("_GlassWear"), Is.SameAs(materials[i].GetTexture("_GlassWear")));
    Assert.That(Pattern(displays[i]), Is.EqualTo(glassPatterns[i]));
   }
   yield return null;
   yield return null;
   Assert.That(ShipVitals().enabled, Is.False);
   emp.enabled = false;
   yield return new WaitForSecondsRealtime(.25f);
   Assert.That(ShipVitals().enabled, Is.False);
   CollectionAssert.AreEqual(materials, displays.Select(r => r.sharedMaterial).ToArray());
   CollectionAssert.AreEqual(glassPatterns, displays.Select(Pattern).ToArray());
  }

  [UnityTest] public IEnumerator VitalsStayHiddenInOrbitDuringShipInterference()
  {
   var hud = ShipVitals();
   Assert.That(hud.enabled, Is.False);
   Assert.That(DerelictShipEvent.TryStartNavigation(camera.transform), Is.True);
   yield return new WaitForSeconds(.85f);
   Assert.That(hud.enabled, Is.False);
   DerelictShipEvent.Active.Finish();
   yield return null;
   Assert.That(hud.enabled, Is.False);
  }

  [UnityTest] public IEnumerator NavigationStartsOnceAndRestoresOnInterruption()
  {
   var cameraData=camera.GetUniversalAdditionalCameraData();
   var originalColor=cameraData.requiresColorOption;
   var originalDepth=cameraData.requiresDepthOption;
   // The breaker, radiator and exam lights ease into their idle level after loading.
   // Compare against the settled cabin, just as it appears when the player reaches GO.
   yield return new WaitForSeconds(.6f);
   var lamps=Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l=>l.gameObject.scene==window.gameObject.scene).ToArray();
   var intensities=lamps.Select(l=>l.intensity).ToArray();
   var animatedLamps=lamps.Where(l=>l.name=="Lamp" && l.transform.parent?.parent?.name=="Panel Indicator").ToArray();
   Assert.That(animatedLamps.Length, Is.GreaterThanOrEqualTo(4));
   var nav=Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).First(b=>b.GetType().Name=="NavScreen");
   var button=nav.GetType().GetField("startButton").GetValue(nav);
   button.GetType().GetMethod("Interact").Invoke(button,new object[]{camera.gameObject});
   yield return null;
   yield return null;
   Assert.That(DerelictShipEvent.Active,Is.Not.Null,"The navigation button must trigger the actual event.");
   button.GetType().GetMethod("StopInteract").Invoke(button,null);
   var encounter=DerelictShipEvent.Active;
   Assert.That(encounter.GetComponent<DerelictResonance>().PeakCount,Is.EqualTo(5),"The encounter needs five distinct sound-driven roars.");
   yield return new WaitForSeconds(.85f);
   Assert.That(encounter.PowerLevel,Is.Zero);
   Assert.That(events.Suspended,Is.True);
   foreach(var lamp in lamps) Assert.That(lamp.intensity,Is.Zero,"The ship lamps must stay off.");
   yield return new WaitForSeconds(1.2f);
   var windowEffects=encounter.GetComponent<DerelictWindowEffects>();
   Assert.That(windowEffects.Strength,Is.GreaterThan(.5f),"Only the external light should illuminate the blackout.");
   float illumination=windowEffects.Strength;
   Vector3 cubePosition=encounter.Cube.position;
   Time.timeScale=0;
   float level=encounter.PowerLevel;
   yield return new WaitForSecondsRealtime(.2f);
   Assert.That(encounter.PowerLevel,Is.EqualTo(level));
   Assert.That(windowEffects.Strength,Is.EqualTo(illumination));
   Assert.That(encounter.Cube.position,Is.EqualTo(cubePosition));
   Time.timeScale=1;
   encounter.Finish();
   yield return null;
   for(int i=0;i<lamps.Length;i++)
    if(!animatedLamps.Contains(lamps[i])) Assert.That(lamps[i].intensity,Is.EqualTo(intensities[i]).Within(.001f),lamps[i].name);
   foreach(var lamp in animatedLamps)
    if(lamp.enabled) Assert.That(lamp.intensity,Is.InRange(.29f,.96f));
    else Assert.That(lamp.intensity,Is.Zero);
   Assert.That(Object.FindObjectsByType<DerelictWindowEffects>(FindObjectsSortMode.None),Is.Empty);
   Assert.That(DerelictShipEvent.PowerInterrupted,Is.False);
   Assert.That(Object.FindObjectsByType<DerelictRipple>(FindObjectsSortMode.None),Is.Empty);
   Assert.That(cameraData.requiresColorOption,Is.EqualTo(originalColor));
   Assert.That(cameraData.requiresDepthOption,Is.EqualTo(originalDepth));
   Assert.That(DerelictShipEvent.TryStartNavigation(nav.transform),Is.False,"Once per run includes interrupted encounters.");
  }
  [UnityTest] public IEnumerator DerelictRestoresButtonSeamPower()
  {
   Assert.That(DerelictShipEvent.TryStartNavigation(camera.transform), Is.True);
   yield return new WaitForSeconds(2f);
   var nav = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).First(b => b.GetType().Name == "NavScreen");
   var key = (Component)nav.GetType().GetField("leftButton").GetValue(nav);
   var keySurface = new MaterialPropertyBlock();
   key.GetComponent<Renderer>().GetPropertyBlock(keySurface, 0);
   Assert.That(keySurface.GetColor("_EmissionColor").maxColorComponent, Is.Zero);
   DerelictShipEvent.Active.Finish();
   yield return null;
   key.GetComponent<Renderer>().GetPropertyBlock(keySurface);
   Assert.That(keySurface.GetColor("_EmissionColor").maxColorComponent, Is.Zero);
   key.SendMessage("Interact",camera.gameObject);
   key.GetComponent<Renderer>().GetPropertyBlock(keySurface);
   Assert.That(keySurface.GetColor("_EmissionColor").maxColorComponent, Is.Positive);
   key.SendMessage("StopInteract");
  }

  [UnityTest] public IEnumerator BreakerCutsLocalFansAndLeavesPumpRunning()
  {
   var cabin = Object.FindFirstObjectByType<ShipAmbience>();
   yield return new WaitForSeconds(2);
   var fan = cabin.transform.Find("Quarters fans").GetComponent<AudioSource>();
   var pump = cabin.transform.Find("Return pump").GetComponent<AudioSource>();
   Assert.IsTrue(fan.isPlaying && pump.isPlaying);
   Assert.Greater(fan.volume,0);
   Assert.Greater(pump.volume,0);
   Assert.Greater(Vector3.Distance(fan.transform.position,pump.transform.position),1);
   var grille = Object.FindFirstObjectByType<BreakerReadout>().GetComponentsInChildren<MeshRenderer>()
       .First(r => r.name.StartsWith("Vent louver")).sharedMaterial;
   Assert.AreEqual("Silent Suns/Cabinet fan",grille.shader.name);
   var breaker = game.Resources.Breaker;
   Assert.IsTrue(breaker.Trip(1));
   try
   {
    yield return new WaitForSeconds(1);
    Assert.AreEqual(0,fan.volume);
    Assert.Greater(pump.volume,0);
    foreach (var step in new[] { 0, 2, 5, 2, 0 }) Assert.IsTrue(breaker.Use(step));
    yield return new WaitForSeconds(2.1f);
    Assert.Greater(fan.volume,0);
   }
   finally { game.Resources.ResetForNewRun(); }
  }

  [UnityTest] public IEnumerator CabinAmbienceTracksPowerAndStaysOnTheShip()
  {
   var cabin = Object.FindFirstObjectByType<ShipAmbience>();
   var fan = cabin.transform.Find("Cabin ventilation").GetComponent<AudioSource>();
   var console = cabin.transform.Find("Console machinery").GetComponent<AudioSource>();
   var hull = cabin.transform.Find("Distant hull").GetComponent<AudioSource>();
   var drive = cabin.transform.Find("Drive vibration").GetComponent<AudioSource>();
   var field = cabin.transform.Find("Orbital resonance").GetComponent<AudioSource>();
   var signal = cabin.transform.Find("Window signal").GetComponent<AudioSource>();
   yield return new WaitForSeconds(1.6f);
   Assert.That(fan.clip.name, Is.EqualTo("CabinVent"));
   Assert.That(console.clip.name, Is.EqualTo("ConsoleFans"));
   Assert.That(console.spatialBlend, Is.EqualTo(1f));
   Assert.That(fan.outputAudioMixerGroup.name, Is.EqualTo("FX"));
   Assert.That(hull.outputAudioMixerGroup, Is.EqualTo(console.outputAudioMixerGroup));
   Assert.That(hull.isPlaying, Is.False);
   Assert.That(fan.volume, Is.GreaterThan(console.volume));
   Assert.That(console.volume, Is.Positive);
   foreach (var layer in new[] { drive, field, signal })
   {
    Assert.That(layer.clip, Is.Not.Null);
    Assert.That(layer.loop && layer.isPlaying, Is.True);
    Assert.That(layer.outputAudioMixerGroup, Is.EqualTo(console.outputAudioMixerGroup));
   }
   float normalField = field.volume;
   float normalSignal = signal.volume;
   Assert.That(Vector3.Distance(signal.transform.position, window.bounds.center), Is.LessThan(.05f));
   Assert.That(DerelictShipEvent.TryStartNavigation(camera.transform), Is.True);
   yield return new WaitForSeconds(2f);
   Assert.That(fan.volume, Is.Zero);
   Assert.That(console.volume, Is.Zero);
   Assert.That(drive.volume, Is.Zero);
   Assert.That(field.volume, Is.GreaterThan(0).And.LessThan(normalField));
   Assert.That(signal.volume, Is.GreaterThan(0).And.LessThan(normalSignal));
   DerelictShipEvent.Active.Finish();
   yield return new WaitForSeconds(1.6f);
   Assert.That(fan.volume, Is.Positive);
   Assert.That(console.volume, Is.Positive);
   game.EnterPlanetaryExploration();
   yield return new WaitForSeconds(.85f);
   Assert.That(fan.isPlaying || console.isPlaying || hull.isPlaying, Is.False);
   Assert.That(drive.isPlaying || field.isPlaying || signal.isPlaying, Is.False);
  }

  [UnityTest] public IEnumerator LeavingOrbitRestoresPowerAndRemovesCube()
  {
   Assert.That(DerelictShipEvent.TryStartNavigation(camera.transform),Is.True);
   var encounter=DerelictShipEvent.Active;
   yield return new WaitForSeconds(1.6f);
   Assert.That(encounter.Cube.gameObject.activeSelf,Is.True);
   game.ReturnToBoot();
   yield return null;
   Assert.That(DerelictShipEvent.Active,Is.Null);
   Assert.That(Object.FindObjectsByType<DerelictShipEvent>(FindObjectsSortMode.None),Is.Empty);
  }
  [UnityTest] public IEnumerator RecordShipEncounter()
  {
   string folder=System.Environment.GetEnvironmentVariable("SILENT_SUNS_DERELICT_VIDEO");
   if(string.IsNullOrEmpty(folder)) Assert.Ignore("Set the capture folder to record a preview.");
   Directory.CreateDirectory(folder);
   var target=new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32);
   target.Create();
   var pixels=new Texture2D(1280,720,TextureFormat.RGB24,false);
   camera.targetTexture=target;
   var original=AudioSettings.GetConfiguration();
   var stereo=original; stereo.speakerMode=AudioSpeakerMode.Stereo;
   AudioSettings.Reset(stereo);
   yield return null;
   Time.captureFramerate=30;
   Assert.That(AudioRenderer.Start(),Is.True);
   File.WriteAllText(Path.Combine(folder,"audio-rate.txt"),AudioSettings.outputSampleRate.ToString());
   Vector3 fixedPosition=camera.transform.position;
   Quaternion fixedRotation=camera.transform.rotation;
   var nav=Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).First(b=>b.GetType().Name=="NavScreen");
   var startButton=(MonoBehaviour)nav.GetType().GetField("startButton").GetValue(nav);
   var controlRenderer=startButton.GetComponentInChildren<Renderer>();
   var controlText=startButton.GetComponentInChildren<TMPro.TextMeshPro>();
   var originalTextMaterial=controlText.fontSharedMaterial;
   var controlSaved=new MaterialPropertyBlock(); controlRenderer.GetPropertyBlock(controlSaved,0);
   var controlBlock=new MaterialPropertyBlock();
   Color controlOff=Color.black; bool controlSurged=false;
   float firstRoarGain=0, firstBassGain=0; bool finalRoarChecked=false, departureChecked=false;
   bool signalChecked=false;
   var quietRoars=new System.Collections.Generic.Dictionary<int,Vector2>();
   var swelledRoars=new System.Collections.Generic.HashSet<int>();
   Debug.Log("Navigation standing camera="+fixedPosition+" FOV="+camera.fieldOfView+" GO button="+startButton.transform.position);
   Assert.That(Vector3.Distance(fixedPosition,startButton.transform.position),Is.LessThanOrEqualTo(3f),"Preview must stand within the player's normal interaction reach.");
   var timeline=new System.Text.StringBuilder("frame,stage,power,red,peaks,cubeX\n");
   try {
    using(var writer=new BinaryWriter(File.Open(Path.Combine(folder,"audio.f32"),FileMode.Create))) {
     for(int frame=0;frame<1500;frame++) {
      if(frame==75) Assert.That(DerelictShipEvent.TryStartNavigation(camera.transform),Is.True);
      yield return null;
      Assert.That(camera.transform.position,Is.EqualTo(fixedPosition));
      Assert.That(camera.transform.rotation,Is.EqualTo(fixedRotation));
      var active=DerelictShipEvent.Active;
      var resonance=Object.FindFirstObjectByType<DerelictResonance>();
      if(resonance!=null && active!=null && active.Stage!="Departure" && resonance.PeaksPlayed>0)
      {
          int pass=resonance.PeaksPlayed;
          var sources=active.GetComponentsInChildren<AudioSource>();
          var roar=sources.First(s=>s.name=="Hull resonance");
          var bass=sources.First(s=>s.name=="Hull vibration");
          if(resonance.WaveAge<.14f && !quietRoars.ContainsKey(pass)) quietRoars[pass]=new Vector2(roar.volume,bass.volume);
          if(resonance.WaveAge>1.3f && resonance.WaveAge<1.5f && quietRoars.TryGetValue(pass,out var quiet))
          {
              Assert.That(roar.volume,Is.GreaterThan(quiet.x*2),"Each approaching roar should grow from its quiet onset.");
              Assert.That(bass.volume,Is.GreaterThan(quiet.y*2),"Each bass swell should arrive with the roar.");
              swelledRoars.Add(pass);
          }
      }
      if(frame==157) Assert.That(resonance.WaveAge,Is.LessThan(.25f),"The first wave must start with the roar, before its peak.");
      if(frame==140) { controlRenderer.GetPropertyBlock(controlBlock,0); controlOff=controlBlock.GetColor("_BaseColor"); Assert.That(controlOff.maxColorComponent,Is.LessThan(.4f),"Navigation buttons must dim during the blackout."); }
      if(frame>170 && frame<330) { controlRenderer.GetPropertyBlock(controlBlock,0); controlSurged|=controlBlock.GetColor("_BaseColor").maxColorComponent>controlOff.maxColorComponent*1.5f; }
      if(frame==220)
      {
          Assert.That(controlText.fontSharedMaterial,Is.SameAs(originalTextMaterial),"Refraction must not replace TMP font ownership.");
          var sources=active.GetComponentsInChildren<AudioSource>();
          var roar=sources.First(s=>s.name=="Hull resonance");
          var bass=sources.First(s=>s.name=="Hull vibration");
          firstRoarGain=roar.volume; firstBassGain=bass.volume;
          Assert.That(bass.isPlaying,Is.True);
          Assert.That(bass.pitch,Is.EqualTo(roar.pitch));
          Assert.That(bass.time,Is.EqualTo(roar.time).Within(.04f),"Bass and roar must follow the same source timing.");
      }
      if(frame==220) Assert.That(resonance.RedPulse,Is.GreaterThan(.15f),"The lighting must follow the sustained roar after its initial wave.");
      if(frame==340) Assert.That(resonance.RedPulse,Is.LessThan(.12f),"The lighting must settle in the quiet gap between roars.");
      if(resonance!=null && resonance.PeaksPlayed==4 && resonance.WaveAge>1.5f && resonance.WaveAge<1.7f)
      {
          var messages=Resources.FindObjectsOfTypeAll<Material>().Where(m=>m.name=="Derelict monitor interference" && m.GetFloat("_Message")>.5f).ToArray();
          Assert.That(messages.Length,Is.EqualTo(1),"The hidden message belongs to exactly one monitor.");
          Assert.That(messages[0].GetTexture("_MessageTex"),Is.Not.Null);
          if (!signalChecked)
          {
              var signal=(RenderTexture)messages[0].GetTexture("_MessageTex");
              var prior=RenderTexture.active; RenderTexture.active=signal;
              var raster=new Texture2D(signal.width,signal.height,TextureFormat.RGB24,false);
              raster.ReadPixels(new Rect(0,0,signal.width,signal.height),0,0); raster.Apply(); RenderTexture.active=prior;
              File.WriteAllBytes(Path.Combine(folder,"signal-font.png"),raster.EncodeToPNG());
              Object.Destroy(raster);
          }
          signalChecked=true;
      }
      if(frame==1120)
      {
          Assert.That(resonance.PeaksPlayed,Is.EqualTo(5),"All five roars must play before departure.");
          var sources=active.GetComponentsInChildren<AudioSource>();
          var roar=sources.First(s=>s.name=="Hull resonance");
          var bass=sources.First(s=>s.name=="Hull vibration");
          Assert.That(roar.isPlaying,Is.True,"The final roar must still be playing immediately before launch.");
          Assert.That(roar.volume,Is.GreaterThan(firstRoarGain*2));
          Assert.That(bass.volume,Is.GreaterThan(firstBassGain*2));
          Assert.That(sources.First(s=>s.name=="Departure engine").isPlaying,Is.True);
          finalRoarChecked=true;
      }
      if(frame==1205)
      {
          var engine=active.GetComponentsInChildren<AudioSource>().First(s=>s.name=="Departure engine");
          Assert.That(engine.volume,Is.LessThan(.01f),"The engine tail should settle before the restart attempts.");
          Assert.That(active.PowerLevel,Is.Zero,"The ship must remain powerless after the cube leaves.");
          departureChecked=true;
      }
      timeline.AppendLine(System.FormattableString.Invariant($"{frame},{active?.Stage},{active?.PowerLevel},{resonance?.RedPulse},{resonance?.PeaksPlayed},{active?.Cube.position.x}"));
      bool letteringCaptured=false;
      System.Action<UnityEngine.Rendering.ScriptableRenderContext,Camera> checkLettering=(context,renderCamera)=>
      {
          if(renderCamera==camera) letteringCaptured=controlText.GetComponent<Renderer>().sharedMaterial.renderQueue<=2500;
      };
      if(frame==220) UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering+=checkLettering;
      camera.Render();
      if(frame==220)
      {
          UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering-=checkLettering;
          Assert.That(letteringCaptured,Is.True,"Button lettering must draw in the same refracted scene copy as its surface.");
      }
      var previous=RenderTexture.active; RenderTexture.active=target;
      pixels.ReadPixels(new Rect(0,0,1280,720),0,0); pixels.Apply(false); RenderTexture.active=previous;
      File.WriteAllBytes(Path.Combine(folder,$"frame-{frame:0000}.jpg"),pixels.EncodeToJPG(90));
      int count=AudioRenderer.GetSampleCountForCaptureFrame();
      using(var buffer=new NativeArray<float>(count*2,Allocator.Temp)) {
       Assert.That(AudioRenderer.Render(buffer),Is.True);
       for(int i=0;i<buffer.Length;i++) writer.Write(buffer[i]);
      }
      if(frame%90==0) Debug.Log("Derelict capture "+frame+" stage="+DerelictShipEvent.Active?.Stage+" peaks="+Object.FindFirstObjectByType<DerelictResonance>()?.PeaksPlayed+" red="+Object.FindFirstObjectByType<DerelictResonance>()?.RedPulse);
     }
    }
    File.WriteAllText(Path.Combine(folder,"timeline.csv"),timeline.ToString());
    Assert.That(controlText.fontSharedMaterial,Is.SameAs(originalTextMaterial),"Restore the button lettering material after the encounter.");
    Assert.That(swelledRoars.Count,Is.EqualTo(5),"All five roars must have their own quiet approach and louder arrival.");
    Assert.That(finalRoarChecked && departureChecked && signalChecked,Is.True);
    Assert.That(Resources.FindObjectsOfTypeAll<RenderTexture>().Any(t=>t.name=="Derelict terminal message"),Is.False,"Release the message texture after the event.");
    Assert.That(controlSurged,Is.True,"Navigation controls must react to the traveling wave.");
    controlRenderer.GetPropertyBlock(controlBlock,0);
    Assert.That(controlBlock.isEmpty,Is.EqualTo(controlSaved.isEmpty));
    Assert.That(controlBlock.GetColor("_BaseColor"),Is.EqualTo(controlSaved.GetColor("_BaseColor")),"Restore navigation control colors after power recovery.");
    Assert.That(Object.FindObjectsByType<DerelictResonance>(FindObjectsSortMode.None),Is.Empty);
    Assert.That(DerelictShipEvent.Active,Is.Null);
    Assert.That(DerelictShipEvent.TryStartNavigation(camera.transform),Is.False);
   } finally {
    AudioRenderer.Stop(); AudioSettings.Reset(original); Time.captureFramerate=0;
    camera.targetTexture=null; target.Release(); Object.Destroy(target); Object.Destroy(pixels);
   }
  }
 }
}
#endif
