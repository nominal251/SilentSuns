using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

namespace SilentSuns.Menu.Tests
{
    public partial class TerminalMenuTests
    {
        // The optional 1080p walkthrough encodes every frame after skinning.
        [UnityTest, Category("Surface"), Timeout(480000)]
        public IEnumerator CargoFromPouchWithGamepad()
        {
            yield return LoadSurface("AcidSprings");
            var player = SurfacePlayer();
            var body = player.GetComponent<Rigidbody>();
            var capsule = (CapsuleCollider)ReadMember(player,"playerCollider");
            var station = (Component)Object.FindFirstObjectByType(GameplayType("StorageMinigame"));
            var map = SurfaceMap();
            var view = Camera.main;
            float originalAspect = view.aspect;
            float originalNear = view.nearClipPlane;
            var output = System.Environment.GetEnvironmentVariable("SILENT_SUNS_CARGO_MOVIE");
            bool movie = !string.IsNullOrWhiteSpace(output);
            int oldRate = Time.captureFramerate, frame = 0;
            bool recording = false;
            BinaryWriter audio = null;
            var recorder = new AfterSkinCapture(CaptureGameplay);
            System.Action checkArm = null;
            IEnumerator Frames(int count, GamepadState state = default, string still = null)
            {
                InputSystem.QueueStateEvent(gamepad,state);
                for (int i=0; i<count; ++i)
                {
                    recorder.Queue(i==count-1 ? still : null, output, frame++);
                    yield return null;
                    recorder.CheckFrame();
                    checkArm?.Invoke();
                    if (!recording) continue;
                    using var buf = new Unity.Collections.NativeArray<float>(
                        AudioRenderer.GetSampleCountForCaptureFrame()*2, Unity.Collections.Allocator.Temp);
                    Assert.IsTrue(AudioRenderer.Render(buf));
                    foreach (float sample in buf) audio.Write(sample);
                }
            }
            IEnumerator Tap(GamepadButton button,int gap=9,string shot=null)
            {
                Debug.Log($"CARGO {frame} {button}");
                yield return Frames(3,new GamepadState().WithButton(button));
                yield return Frames(gap,default,shot);
            }
            IEnumerator Trigger()
            {
                Debug.Log($"CARGO {frame} RT");
                yield return Frames(4,new GamepadState{rightTrigger=1});
                yield return Frames(18);
            }
            GamePreferences.BeginEdit();
            try
            {
                GamePreferences.SetOption("PatternCues", 0);
                // Frame the physical station at the same aspect as CaptureGameplay.
                view.aspect = 16f / 9f;
                Time.captureFramerate = 30;
                Vector3 start = station.transform.position - Vector3.forward*9;
                var floor = Physics.RaycastAll(start+Vector3.up*90,Vector3.down,180,~0,QueryTriggerInteraction.Ignore)
                    .Single(h=>h.collider is TerrainCollider);
                start.y = floor.point.y + player.transform.position.y - capsule.bounds.min.y + .01f;
                body.detectCollisions=true;
                player.transform.SetPositionAndRotation(start,Quaternion.identity);
                body.position=start;
                body.rotation=Quaternion.identity;
                TestField(player,"yRotation",0f);
                TestField(player,"cameraXRotation",6f);
                Physics.SyncTransforms();
                body.isKinematic=false;
                if ((bool)ReadMember(map,"Raised")) yield return PressPad(GamepadButton.DpadLeft);
                for(int i=0;i<30;i++) yield return null;
                var air=TerminalGameSession.Manager.Resources;
                air.AddOxygen(air.OxygenCapacity-air.OxygenSeconds);
                air.DrainOxygen(air.OxygenCapacity*.71f);
                Debug.Log($"CARGO initial body {body.position} site {station.transform.position} on={ReadMember(station,"IsRunning")} facing={view.transform.forward}");
                Assert.IsTrue((bool)ReadMember(station,"IsRunning"));
                if (movie)
                {
                    Directory.CreateDirectory(output);
                    recording=AudioRenderer.Start();
                    Assert.IsTrue(recording);
                    audio=new BinaryWriter(File.Create(Path.Combine(output,"stereo.f32")));
                    File.WriteAllText(Path.Combine(output,"sample-rate.txt"),AudioSettings.outputSampleRate.ToString());
                }
                var fixture = station.transform.Find("Field sampler");
                Assert.IsNotNull(fixture, "The scanner must be visible before entering the survey zone.");
                var installedAt = fixture.position;
                var installedFacing = fixture.rotation;
                Assert.IsTrue(fixture.GetComponentInChildren<MeshRenderer>().enabled);
                yield return Frames(12,default,"Approach");
                var stride=new GamepadState{leftStick=Vector2.up};
                float stopAt = station.transform.position.z - 1.77f;
                while (body.position.z < stopAt && frame<190)
                    yield return Frames(1,stride);
                yield return Frames(24,default,"At-tripod");
                Debug.Log($"CARGO {frame} stopped {body.position} facing={view.transform.forward}");
                Assert.Greater(body.position.z-start.z,5f);
                var scan=station.GetComponent(GameplayType("MineralSampler"));
                Assert.IsNotNull(scan);
                string Phase()=>ReadMember(scan,"State").ToString();
                var models=(Transform[])ReadMember(scan,"rocks");
                var bench=(Transform)ReadMember(scan,"bench");
                Assert.AreSame(fixture,bench);
                Assert.Less(Vector3.Distance(installedAt,bench.position),.001f);
                Assert.Less(Quaternion.Angle(installedFacing,bench.rotation),.01f);
                IEnumerator Aim(Vector3 at)
                {
                    for(int n=0;n<64;n++)
                    {
                        var target=Quaternion.LookRotation(at-view.transform.position).eulerAngles;
                        var now=view.transform.eulerAngles;
                        var diff=new Vector2(Mathf.DeltaAngle(now.y,target.y),-Mathf.DeltaAngle(now.x,target.x));
                        if(diff.magnitude<1.8f)break;
                        float speed=Mathf.Lerp(.26f,.78f,Mathf.Clamp01(diff.magnitude/15));
                        yield return Frames(1,new GamepadState{rightStick=diff.normalized*speed});
                    }
                    yield return Frames(7);
                }
                Assert.AreEqual("Stowed",Phase());
                Assert.AreEqual(5,ReadMember(scan,"InPouch"));
                Assert.IsTrue(models.All(m=>!m.gameObject.activeSelf));
                var aim=bench.TransformPoint(0,1.01f,-.31f);
                yield return Aim(aim);
                yield return Frames(15,default,"Empty");
                var suit = player.GetComponent(GameplayType("SurveyLegs"));
                var bag = (Transform)ReadMember(suit,"pouch");
                var lid = (Transform)ReadMember(suit,"lid");
                Assert.IsNotNull(lid);
                Debug.Log($"CARGO {frame} bag {bag.position-view.transform.position} hinge {lid.position-bag.position} forward {bag.forward}");
                var hand=bag.parent.GetComponentsInChildren<Transform>().Single(b=>b.name=="hand_R");
                var targetGrip=bag.Find("Sample grip");
                var knuckle=hand.Find("middle_01_R");
                var index=hand.Find("index_01_R");
                var middleJoint=index.Find("index_02_R");
                var endJoint=middleJoint.Find("index_03_R");
                float FingerBend()=>Vector3.Angle(middleJoint.position-index.position,endJoint.position-middleJoint.position);
                float relaxed=FingerBend();
                void CheckGrip()
                {
                    Assert.Greater(FingerBend(),relaxed+6f,"The index finger stayed open while carrying a sample.");
                }
                checkArm = () =>
                {
                    bool drawing=(bool)ReadMember(suit,"Unloading") && (float)ReadMember(suit,"handWeight")>0f;
                    bool packing=(bool)ReadMember(suit,"packing");
                    if (!drawing && !packing) return;
                    if (drawing && (float)ReadMember(suit,"transit") is > .4f and < .8f) CheckGrip();
                    // Keep enough space at the elbow for the sleeve, even on the
                    // way back from the far corner and during a cancelled grab.
                    var elbow=hand.parent;
                    float folded=Vector3.Angle(elbow.position-elbow.parent.position,hand.position-elbow.position);
                    Assert.Less(folded,121f,"The sleeve folded back on itself at frame "+frame);
                    float bend=Vector3.Angle(hand.position-hand.parent.position,knuckle.position-hand.position);
                    Assert.Less(bend,18f,drawing ? "The wrist folded during a pouch reach." :
                        "The wrist bent sideways during packing.");
                    if (drawing && (float)ReadMember(suit,"handWeight") < 1f) return;
                    Assert.Less(Vector3.Distance(hand.position,targetGrip.position),.001f,
                        "The glove slipped away from its target during the transfer.");
                };
                void CheckReach()
                {
                    float miss=Vector3.Distance(hand.position,targetGrip.position);
                    Assert.That(miss,Is.LessThan(.025f),"The glove stopped before the stone reached the tray.");
                }
                void BeltView(string name)
                {
                    var folder=System.Environment.GetEnvironmentVariable("SILENT_SUNS_MENU_CAPTURES");
                    if(string.IsNullOrEmpty(folder)) return;
                    var external=new GameObject("Belt inspection").AddComponent<Camera>();
                    var proxy=(Renderer)ReadMember(player,"playerBodyRenderer");
                    bool hidden=proxy && proxy.forceRenderingOff;
                    var visor=view.GetComponentInChildren(GameplayType("FlightVisor"),true);
                    var mask=visor.GetComponentsInChildren<Transform>(true);
                    var layers=mask.Select(m=>m.gameObject.layer).ToArray();
                    var rt=RenderTexture.GetTemporary(1440,960,24);
                    var previous=RenderTexture.active;
                    var picture=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
                    try
                    {
                        external.CopyFrom(view);
                        foreach(var m in mask)m.gameObject.layer=31;
                        external.cullingMask &= ~(1 << 31);
                        external.enabled=false;
                        external.nearClipPlane=.02f;
                        external.aspect=1.5f;
                        external.fieldOfView=37;
                        external.useOcclusionCulling=false;
                        external.targetTexture=rt;
                        external.transform.position=bag.position + new Vector3(.68f,.37f,.77f);
                        external.transform.LookAt(bag.position + new Vector3(-.13f,.025f,0));
                        if(proxy) proxy.forceRenderingOff=true;
                        UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(external,
                            new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest {destination=rt});
                        RenderTexture.active=rt;
                        picture.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
                        picture.Apply();
                        File.WriteAllBytes(Path.Combine(folder,name+".png"),picture.EncodeToPNG());
                    }
                    finally
                    {
                        for(int j=0;j<mask.Length;j++) mask[j].gameObject.layer=layers[j];
                        if(proxy)proxy.forceRenderingOff=hidden;
                        RenderTexture.active=previous;
                        external.targetTexture=null;
                        RenderTexture.ReleaseTemporary(rt);
                        Object.Destroy(external.gameObject);
                        Object.Destroy(picture);
                    }
                }
                BeltView("Belt");
                if(!movie)
                {
                    // Unloading must temporarily free the hand even if the map is out.
                    yield return Tap(GamepadButton.DpadLeft, 28);
                    Assert.IsTrue((bool)ReadMember(map,"Raised"));
                    yield return Press(Key.E);
                    yield return Frames(29,default,"Inspect-lid");
                    Assert.IsTrue((bool)ReadMember(map,"onBelt"));
                    BeltView("Belt-open");
                    yield return Frames(14,default,"Inspect-grasp");
                    BeltView("Belt-grasp");
                    yield return Frames(6,default,"Inspect-lift");
                    yield return Frames(5,default,"Inspect-hand");
                    yield return Frames(6,default,"Inspect-arc");
                    yield return Frames(6,default,"Inspect-throw");
                    BeltView("Belt-seat");
                    CheckReach();
                    yield return Frames(17,default,"Partial");
                    Assert.AreEqual(1,ReadMember(scan,"Loaded"));
                    yield return Frames(28,new GamepadState{leftStick=Vector2.down});
                    yield return Frames(20);
                    Debug.Log($"CARGO interrupted {body.position} {Phase()} count {ReadMember(scan,"Loaded")}");
                    Assert.AreEqual("Stowed",Phase());
                    Assert.IsFalse((bool)ReadMember(suit,"Unloading"));
                    Assert.AreEqual(1,models.Count(m=>m.gameObject.activeSelf));
                    Assert.AreEqual(4,ReadMember(scan,"InPouch"));
                    Assert.IsTrue((bool)ReadMember(map,"Raised"));
                    yield return Tap(GamepadButton.DpadLeft, 28);
                    for(int n=0;n<100 && body.position.z<bench.position.z-1.77f;n++)yield return Frames(1,stride);
                    yield return Frames(24);
                    yield return Aim(aim);
                    yield return Frames(1,default,"Return-to-tray");
                    Debug.Log($"CARGO resumed at {bench.InverseTransformPoint(body.position)} {((TMPro.TMP_Text)ReadMember(scan,"strip")).text}");
                    // The short walk back has less momentum than the approach. Follow
                    // the actual instruction instead of assuming identical stopping points.
                    var frontPanel=(TMPro.TMP_Text)ReadMember(scan,"strip");
                    for (int step=0; step<4 && frontPanel.text=="STEP CLOSER"; step++)
                    {
                        yield return Frames(6,stride);
                        yield return Frames(18);
                        yield return Aim(aim);
                    }
                    StringAssert.Contains("TRAY", frontPanel.text);
                    StringAssert.DoesNotContain("POUCH", frontPanel.text);
                }
                yield return Trigger();
                Assert.AreEqual("Loading",Phase());
                yield return Frames(7,default,"Pouch");
                Assert.Greater(Quaternion.Angle(lid.localRotation,Quaternion.identity),75);
                Assert.IsTrue(models[(int)ReadMember(scan,"Loaded")].gameObject.activeSelf,
                    "The open pocket must already contain the next sample.");
                BeltView("Belt-contents");
                yield return Frames(14,default,"Grab");
                BeltView("Belt-pickup");
                yield return Frames(8,default,"Lift");
                BeltView("Belt-lift");
                yield return Frames(5,default,"Throw");
                yield return Frames(6,default,"Catch");
                yield return Frames(9,default,"Contact");
                CheckReach();
                yield return Frames(11,default,"Another");
                while((int)ReadMember(scan,"Loaded")<5 && frame<1300)
                {
                    int current=(int)ReadMember(scan,"Loaded");
                    yield return Frames(1);
                    if ((int)ReadMember(scan,"Loaded")==current) continue;
                    CheckReach();
                    yield return Frames(1,default,"Seat-"+current);
                }
                Assert.AreEqual(5,ReadMember(scan,"Loaded"));
                Assert.AreEqual(0,ReadMember(scan,"InPouch"));
                yield return Frames(13,default,"Loaded");
                yield return Frames(48,default,"Scanning");
                Assert.IsFalse((bool)ReadMember(suit,"Unloading"));
                Assert.Less(Quaternion.Angle(lid.localRotation,Quaternion.identity),.01f);
                Assert.AreEqual("Scanning",Phase());
                if(movie)
                {
                    yield return Frames(43);
                    yield return Frames(7,new GamepadState {leftStick=new Vector2(.7f,.58f)});
                    yield return Frames(11);
                    yield return Aim(bench.TransformPoint(0,1.13f,-.10f));
                    yield return Frames(61,default,"Reader");
                    yield return Aim(bench.TransformPoint(0,1.023f,-.08f));
                    yield return Frames(45);
                    yield return Frames(7,new GamepadState{leftStick=new Vector2(-.78f,-.43f)});
                    yield return Frames(13);
                    yield return Aim(bench.TransformPoint(.16f,1.01f,-.258f));
                }
                if(!movie)
                {
                    yield return Frames(35,new GamepadState{leftStick=Vector2.down});
                    yield return Frames(22);
                    Assert.IsNull(ReadMember(scan,"player"));
                    Assert.AreEqual("Scanning",Phase());
                    TestField(scan,"elapsed",11.82f);
                }
                while(Phase()=="Scanning" && frame<1800)yield return Frames(1);
                Assert.AreEqual("Opening",Phase());
                yield return Aim(bench.TransformPoint(.19f,1.01f,-.30f));
                while(Phase()=="Opening" && frame<2000)yield return Frames(1);
                Assert.AreEqual("Ready",Phase());
                if(!movie)
                {
                    yield return Aim(bench.position+Vector3.up*1.3f);
                    for(int n=0;n<100 && body.position.z<bench.position.z-1.77f;n++)yield return Frames(1,stride);
                    yield return Frames(24);
                    yield return Aim(aim);
                    Assert.IsNotNull(ReadMember(scan,"player"));
                }
                yield return Frames(32,default,"Ready");
                yield return Trigger();
                Assert.AreEqual("Sorting",Phase());
                var board=(GameObject)ReadMember(station,"plane");
                var grid=board.GetComponentInChildren(GameplayType("GridManager"));
                var readout=board.GetComponentInChildren(GameplayType("SurveyAirReadout"));
                Assert.IsNotNull(readout);
                var amount=(TMPro.TMP_Text)ReadMember(readout,"amount");
                var message=(TMPro.TMP_Text)ReadMember(readout,"warning");
                float initialAir=air.OxygenSeconds;
                string initialAmount=amount.text;
                Assert.AreEqual("RETURN TO LANDER",message.text);
                var origin=body.position;
                Vector3 panelView = view.transform.position;
                Debug.Log($"CARGO {frame} entered {initialAmount} pad={ReadMember(grid,"padMode")}");
                yield return Frames(18,default,"Controller");
                Assert.IsTrue((bool)ReadMember(grid,"padMode"));
                var pieces=((System.Array)ReadMember(grid,"pieces")).Cast<Component>().ToArray();
                Assert.AreEqual(5,pieces.Length);
                var caseStatus = (TMPro.TMP_Text)ReadMember(station,"bayStatus");
                void CheckNumbers(int expected)
                {
                    int CountVisible(string field) => pieces.Count(p =>
                        ((UnityEngine.UI.Graphic)ReadMember(p,field)).isActiveAndEnabled);
                    Assert.AreEqual("PACKED   0 / 5",caseStatus.text);
                    Assert.AreEqual(expected,CountVisible("number"));
                    Assert.AreEqual(expected,CountVisible("numberPlate"));
                    var slots=grid.GetComponentsInChildren<TMPro.TMP_Text>(true)
                        .Where(t=>t.transform.parent.name=="Slot guide");
                    Assert.AreEqual(expected,slots.Count(t=>t.isActiveAndEnabled));
                    Assert.Zero(CountVisible("focusLine"),"The tray must not suggest a rock.");
                }
                CheckNumbers(0);
                GamePreferences.SetOption("PatternCues", 1);
                CheckNumbers(5);
                GamePreferences.SetOption("PatternCues", 0);
                CheckNumbers(0);
                Assert.AreEqual("Sample storage",ReadMember(station,"TrackerLabel"));
                Assert.AreEqual(5,models.Select(m=>m.GetComponent<MeshFilter>().sharedMesh).Distinct().Count());
                Assert.IsTrue(models.All(m=>m.gameObject.activeInHierarchy));
                Assert.IsTrue((bool)Call(grid,"CanPlacePiece",pieces[1],ReadMember(pieces[1],"CorrectPosition")),"Any rock can go first.");
                Assert.That(view.WorldToViewportPoint(((TMPro.TMP_Text)ReadMember(readout,"amount")).transform.position).y,
                    Is.GreaterThan(.14f),"Oxygen must clear the helmet console.");
                Component Focus()=>(Component)ReadMember(grid,"focus");
                bool Carrying()=>(bool)ReadMember(grid,"HasSelection");
                IEnumerator BrowseTo(Component target, GamepadButton direction)
                {
                    for (int tries=0; tries<pieces.Length && Focus()!=target; tries++)
                    {
                        yield return Tap(direction, movie ? 16 : 5);
                        Assert.IsNotNull(Focus());
                        Debug.Log($"CARGO {frame} focus {Focus().name} status {caseStatus.text}");
                        Assert.IsFalse(Carrying());
                    }
                    Assert.AreSame(target,Focus(),"Every mineral must be reachable.");
                }
                // A different tiling from the optional guide, with a half-turn on the final piece.
                var layout=new[] { new Vector2Int(0,2), new Vector2Int(3,0), new Vector2Int(3,3),
                    new Vector2Int(1,3), new Vector2Int(2,1) };
                var turns=new[] { 1,0,0,1,2 };
                IEnumerator Fit(int index)
                {
                    for(int turn=0;turn<turns[index];turn++)
                        yield return Tap(GamepadButton.West,12);
                    Vector2Int dest=layout[index];
                    for (int step=0; (Vector2Int)ReadMember(grid,"cursor")!=dest && step<9; step++)
                    {
                        Vector2Int d=dest-(Vector2Int)ReadMember(grid,"cursor");
                        if ((bool)ReadMember(grid,"mirrored")) d.x=-d.x;
                        yield return Tap(d.x>0 ? GamepadButton.DpadRight : d.x<0 ? GamepadButton.DpadLeft :
                            d.y>0 ? GamepadButton.DpadUp : GamepadButton.DpadDown,5);
                    }
                    Assert.AreEqual(dest,ReadMember(grid,"cursor"));
                }
                Assert.IsNull(Focus());
                yield return Tap(GamepadButton.South);
                Assert.IsFalse(Carrying(),"Confirm alone cannot choose for the player.");
                if(movie) air.AddOxygen(air.OxygenCapacity*.04f);
                else
                {
                    // Leave enough air for the additional cancel and pointer checks.
                    air.AddOxygen(air.OxygenCapacity*.11f);
                    yield return Tap(GamepadButton.DpadRight,18);
                    Assert.AreSame(pieces[1],Focus());
                    yield return BrowseTo(pieces[2],GamepadButton.DpadLeft);
                    var home=models[2].position;
                    var rotation=models[2].rotation;
                    yield return Tap(GamepadButton.South,55,"Held");
                    Assert.AreSame(pieces[2],ReadMember(grid,"selected"));
                    CheckGrip();
                    yield return Fit(2);
                    Assert.That(caseStatus.text,Does.Contain("FITS HERE"));
                    yield return Tap(GamepadButton.East,58,"Back-in-tray");
                    Assert.IsFalse(Carrying());
                    Assert.IsFalse((bool)ReadMember(suit,"packing"));
                    Assert.Less(Vector3.Distance(home,models[2].position),.001f);
                    Assert.Less(Quaternion.Angle(rotation,models[2].rotation),.1f);
                    Assert.IsTrue(pieces.All(p => !(bool)ReadMember(p,"isPlaced")));
                    yield return Frames(43,new GamepadState{leftStick=Vector2.down}.WithButton(GamepadButton.RightShoulder));
                    yield return Frames(6);
                    Assert.Less(Vector3.Distance(origin,body.position),.06f);
                    Assert.AreEqual("Sorting",Phase());
                    yield return Tap(GamepadButton.South,30);
                    Assert.IsTrue(Carrying());
                    CheckGrip();
                    yield return Tap(GamepadButton.East,58);
                    Assert.IsFalse((bool)ReadMember(suit,"packing"));
                    Assert.IsFalse(Carrying());
                    Assert.AreEqual("Sorting",Phase());
                    var buttons=board.GetComponentsInChildren<UnityEngine.UI.Button>();
                    void ClickRock(Component rock)
                    {
                        var cell=rock.transform.Find("Grip/PieceCell");
                        var click=InstrumentPointer(view,cell.position);
                        click.eligibleForClick=true;
                        var choices=new System.Collections.Generic.List<RaycastResult>();
                        EventSystem.current.RaycastAll(click,choices);
                        Assert.AreEqual(cell.gameObject,choices.First().gameObject);
                        click.pointerPressRaycast=choices[0];
                        ExecuteEvents.ExecuteHierarchy(cell.gameObject,click,ExecuteEvents.pointerClickHandler);
                        Assert.AreSame(rock,ReadMember(grid,"selected"));
                    }
                    ClickRock(pieces[4]);
                    yield return Frames(34);
                    CheckGrip();
                    var trayStart=models[0].position;
                    ClickRock(pieces[0]);
                    yield return Frames(51);
                    ClickInstrumentKey(buttons.Single(k=>k.name=="Turn sample"),view);
                    Assert.IsTrue((bool)ReadMember(pieces[0],"Aligned"));
                    // A turn changes the projected footprint. The visible mineral
                    // in the tray must still be a usable drag handle.
                    var handle=pieces[0].transform.Find("Grip/PieceCell");
                    Assert.IsNotNull(handle);
                    var point=InstrumentPointer(view,handle.position);
                    var hits=new System.Collections.Generic.List<RaycastResult>();
                    EventSystem.current.RaycastAll(point,hits);
                    Assert.AreEqual(handle.gameObject,hits.FirstOrDefault().gameObject);
                    point.pointerPressRaycast=hits[0];
                    var drag=ExecuteEvents.GetEventHandler<IDragHandler>(handle.gameObject);
                    ExecuteEvents.Execute(drag,point,ExecuteEvents.beginDragHandler);
                    var location=(Vector3)grid.GetType().GetMethod("GetCellWorldPosition",
                        System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
                        .Invoke(grid,new[]{ReadMember(pieces[0],"CorrectPosition")});
                    point.position=view.WorldToScreenPoint(location);
                    ExecuteEvents.Execute(drag,point,ExecuteEvents.dragHandler);
                    ExecuteEvents.Execute(drag,point,ExecuteEvents.endDragHandler);
                    yield return Frames(24,default,"Pointer-lift");
                    Assert.IsFalse((bool)ReadMember(pieces[0],"isPlaced"));
                    yield return Frames(76,default,"Pointer-drop");
                    Assert.IsTrue((bool)ReadMember(pieces[0],"isPlaced"));
                    var fixedPos=models[0].position;
                    var fixedAngle=models[0].rotation;
                    ClickRock(pieces[0]);
                    yield return Frames(29,default,"Pointer-repick");
                    Assert.Greater(models[0].position.y,fixedPos.y+.13f);
                    ClickInstrumentKey(buttons.Single(k=>k.name=="Turn sample"),view);
                    yield return Tap(GamepadButton.East,45);
                    Assert.AreEqual(1,ReadMember(pieces[0],"QuarterTurns"));
                    Assert.Less(Vector3.Distance(models[0].position,fixedPos),.001f);
                    Assert.Less(Quaternion.Angle(models[0].rotation,fixedAngle),.1f);
                    var grab=InstrumentPointer(view,handle.position);
                    grab.pointerPressRaycast=point.pointerPressRaycast;
                    ExecuteEvents.Execute(drag,grab,ExecuteEvents.beginDragHandler);
                    grab.position=view.WorldToScreenPoint(handle.position+bench.right*.082f);
                    ExecuteEvents.Execute(drag,grab,ExecuteEvents.dragHandler);
                    yield return Frames(31);
                    ExecuteEvents.Execute(drag,grab,ExecuteEvents.endDragHandler);
                    yield return Frames(47);
                    Assert.Less(Vector3.Distance(fixedPos+bench.right*.082f,models[0].position),.002f);
                    Assert.AreEqual(4,((System.Array)ReadMember(grid,"occupiedCells")).Cast<Component>().Count(c=>c));
                    ClickRock(pieces[0]);
                    yield return Frames(32);
                    yield return Tap(GamepadButton.North,67);
                    Assert.Less(Vector3.Distance(models[0].position,trayStart),.001f);
                    Assert.AreEqual(0,((System.Array)ReadMember(grid,"occupiedCells")).Cast<Component>().Count(c=>c));
                    ClickInstrumentKey(buttons.Single(k=>k.name=="Reset case"),view);
                    Assert.IsFalse((bool)ReadMember(pieces[0],"isPlaced"));
                    Assert.IsFalse((bool)ReadMember(pieces[0],"Aligned"));
                }
                int count=0;
                foreach(int i in new[]{3,1,2,0,4})
                {
                    if (count>0) Assert.IsNull(Focus(),"Packing must leave the choice to the player.");
                    yield return BrowseTo(pieces[i],i==0 || i==3 ? GamepadButton.DpadLeft : GamepadButton.DpadRight);
                    var piece=Focus();
                    Assert.IsNotNull(piece);
                    Assert.IsFalse((bool)ReadMember(piece,"isPlaced"));
                    var dest=layout[i];
                    Debug.Log($"CARGO {frame} {piece.name} to {dest} from {ReadMember(grid,"cursor")}");
                    var startRock=models[i].position;
                    yield return Tap(GamepadButton.South,9,"Pinch-"+(i+1));
                    Assert.IsTrue(Carrying());
                    Assert.That(Vector3.Distance(models[i].position,startRock),Is.LessThan(.003f));
                    yield return Frames(22,default,"Raised-"+(i+1));
                    Assert.Greater(targetGrip.position.y,startRock.y+.19f);
                    Assert.Greater(models[i].position.y,startRock.y+.08f);
                    CheckGrip();
                    yield return Frames(20,default,"Hover-"+(i+1));
                    if(i==1)
                    {
                        yield return Tap(GamepadButton.South,9);
                        Assert.IsTrue(Carrying(),"A blocked drop must keep the load in hand.");
                    }
                    yield return Fit(i);
                    yield return Frames(19,default,"Aligned-"+(i+1));
                    Assert.That(caseStatus.text,Does.Contain("FITS HERE"));
                    Assert.Greater(targetGrip.position.y,startRock.y+.17f);
                    var at=(Vector3)grid.GetType().GetMethod("GetCellWorldPosition",
                        System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
                        .Invoke(grid,new object[]{dest});
                    var pivot=i==0 ? Vector3.right*.082f : i==3 ? Vector3.forward*.082f : Vector3.zero;
                    var above=at+bench.rotation*Quaternion.Euler(0,90*turns[i],0)*pivot+bench.up*.165f;
                    Assert.Less(Vector3.Distance(models[i].position+bench.rotation*pivot,above),.006f);
                    var initialRock=models[i].rotation;
                    var initialWrist=hand.rotation;
                    yield return Tap(GamepadButton.South,6,"Turning-"+(i+1));
                    Assert.IsFalse((bool)ReadMember(piece,"isPlaced"));
                    Assert.IsTrue((bool)ReadMember(suit,"packing"));
                    CheckGrip();
                    Assert.Less(Quaternion.Angle(initialWrist,hand.rotation),22f);
                    if(turns[i]>0) Assert.Greater(Quaternion.Angle(initialRock,models[i].rotation),10f);
                    yield return Frames(9,default,"Lower-"+(i+1));
                    yield return Frames(28,default,"Cargo-"+(i+1));
                    Assert.IsFalse((bool)ReadMember(suit,"packing"));
                    Assert.IsTrue((bool)ReadMember(piece,"isPlaced"));
                    count++;
                    if (count < pieces.Length) Assert.AreEqual($"PACKED   {count} / 5",caseStatus.text);
                    Assert.That(Vector3.Distance(models[i].position,piece.transform.position),Is.LessThan(.004f));
                    // Occupancy alone cannot detect an undersized or misaligned physical model.
                    var cells=(Vector2Int[])ReadMember(piece,"Shape");
                    var b=models[i].GetComponent<MeshFilter>().sharedMesh.bounds;
                    var extent=new Bounds(Vector3.zero,Vector3.zero);
                    foreach(float x in new[]{b.min.x,b.max.x})
                    foreach(float y in new[]{b.min.y,b.max.y})
                    {
                        var corner=models[i].TransformPoint(x,y,0)-piece.transform.position;
                        extent.Encapsulate(bench.InverseTransformDirection(corner));
                    }
                    Assert.That(extent.min.x,Is.EqualTo((cells.Min(c=>c.x)-.5f)*.082f).Within(.003f));
                    Assert.That(extent.max.x,Is.EqualTo((cells.Max(c=>c.x)+.5f)*.082f).Within(.003f));
                    Assert.That(extent.min.z,Is.EqualTo((cells.Min(c=>c.y)-.5f)*.082f).Within(.003f));
                    Assert.That(extent.max.z,Is.EqualTo((cells.Max(c=>c.y)+.5f)*.082f).Within(.003f));
                    if(count==2)
                    {
                        var pink=pieces[3];
                        var before=models[3].position;
                        var beforeRotation=models[3].rotation;
                        var neighbour=models[1].position;
                        Debug.Log($"CARGO {frame} reposition");
                        yield return BrowseTo(pink,GamepadButton.DpadRight);
                        yield return Frames(10,default,"Case-focus");
                        yield return Tap(GamepadButton.South,9,"Case-grasp");
                        Assert.IsTrue(Carrying());
                        Assert.AreEqual(layout[3],ReadMember(grid,"cursor"));
                        yield return Frames(19,default,"Case-lift");
                        CheckGrip();
                        Assert.Greater(models[3].position.y,before.y+.14f);
                        Assert.Less(Quaternion.Angle(beforeRotation,models[3].rotation),.1f);
                        yield return Tap(GamepadButton.DpadLeft,19,"Case-hover");
                        Assert.That(caseStatus.text,Does.Contain("FITS HERE"));
                        yield return Tap(GamepadButton.South,7,"Case-lower");
                        yield return Frames(34,default,"Case-moved");
                        Assert.IsFalse(Carrying());
                        Assert.IsNull(Focus());
                        Assert.AreEqual(new Vector2Int(0,3),ReadMember(pink,"GridOrigin"));
                        Assert.Less(Vector3.Distance(before-bench.right*.082f,models[3].position),.002f);
                        Assert.Less(Vector3.Distance(neighbour,models[1].position),.001f);
                        var cellsAfter=(System.Array)ReadMember(grid,"occupiedCells");
                        Assert.AreEqual(8,cellsAfter.Cast<Component>().Count(c=>c));
                        Assert.IsNull(cellsAfter.GetValue(3,3));
                        Assert.AreEqual("PACKED   2 / 5",caseStatus.text);
                        Debug.Log($"CARGO {frame} moved");

                        // Fully unpack one piece to make room without disturbing the other.
                        yield return BrowseTo(pieces[1],GamepadButton.DpadRight);
                        yield return Tap(GamepadButton.South,32);
                        yield return Tap(GamepadButton.North,78,"Unpacked");
                        Assert.IsFalse((bool)ReadMember(pieces[1],"isPlaced"));
                        Assert.IsTrue((bool)ReadMember(pink,"isPlaced"));
                        Assert.AreEqual(3,cellsAfter.Cast<Component>().Count(c=>c));
                        Assert.AreEqual("PACKED   1 / 5",caseStatus.text);
                        Debug.Log($"CARGO {frame} unpacked");
                        yield return BrowseTo(pieces[1],GamepadButton.DpadRight);
                        yield return Tap(GamepadButton.South,54);
                        yield return Fit(1);
                        yield return Tap(GamepadButton.South,44);
                        Assert.AreEqual("PACKED   2 / 5",caseStatus.text);
                        Assert.Less(Vector3.Distance(neighbour,models[1].position),.001f);
                    }
                    if(count==1 && !movie)
                    {
                        yield return Tap(GamepadButton.East);
                        Assert.AreEqual("Ready",Phase());
                        yield return Trigger();
                        Assert.AreEqual("Sorting",Phase());
                        Assert.IsTrue((bool)ReadMember(piece,"isPlaced"));
                        Assert.IsNull(Focus());
                    }
                }
                Assert.AreEqual(16, ((System.Array)ReadMember(grid,"occupiedCells")).Cast<Component>().Count(c=>c));
                Assert.IsTrue((bool)ReadMember(station,"IsComplete"));
                Assert.Less(air.OxygenSeconds,initialAir);
                Assert.AreNotEqual(initialAmount,amount.text);
                Assert.Less(Vector3.Distance(origin,body.position),.06f);
                Debug.Log($"CARGO {frame} complete {amount.text} drift={Vector3.Distance(origin,body.position)}");
                yield return Frames(37,default,"Secured");
                Assert.Less(Vector3.Distance(view.transform.position,panelView),.025f,
                    "The latches must be visible until the player leaves.");
                yield return Tap(GamepadButton.East,23,"Back-outside");
                Assert.IsFalse((bool)ReadMember(player,"inMinigame"));
                Assert.IsFalse(board.activeInHierarchy);
                Assert.AreEqual(originalNear,view.nearClipPlane);
                yield return Frames(33,new GamepadState{leftStick=Vector2.down});
                yield return Frames(20,default,"Walk-away");
                Assert.Greater(Vector3.Distance(origin,body.position),1);
                Debug.Log($"CARGO end frame {frame}");
                if (!movie)
                {
                    yield return Press(Key.F1);
                    yield return new WaitForSeconds(.2f);
                    Assert.IsFalse((bool)ReadMember(player,"IsOnFoot"));
                    yield return Press(Key.F1);
                    yield return new WaitForSeconds(.2f);
                    Assert.IsTrue((bool)ReadMember(player,"IsOnFoot"));
                }
            }
            finally
            {
                GamePreferences.EndEdit();
                if (recording) AudioRenderer.Stop();
                audio?.Dispose();
                recorder.Dispose();
                view.aspect = originalAspect;
                Time.captureFramerate = oldRate;
                HoldPlayer(player);
            }
        }
    }
}
