using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SilentSuns.Menu.Tests
{
    public partial class TerminalMenuTests
    {
        [UnityTest]
        public IEnumerator SurfaceBoardsFitFromEitherApproach()
        {
            yield return LoadSurface("AcidSprings");
            var player = SurfacePlayer();
            var cam = Camera.main;
            foreach (string kind in new[] {"StorageMinigame","PHAnalysisMinigame","AirCompMinigame"})
            {
                var station = (Component)Object.FindAnyObjectByType(GameplayType(kind));
                var manager = (Component)ReadMember(station,"minigameManager");
                var board = (RectTransform)station.GetComponentInChildren<Canvas>(true).transform;
                var saved = cam.transform.localPosition;
                foreach (float aspect in new[]{16f/9,4f/3,21f/9})
                {
                    cam.aspect=aspect;
                    Call(manager,"StartMinigame",station);
                    var expected = cam.transform.position;
                    player.transform.position += Vector3.right * 1.3f;
                    yield return null;
                    yield return null;
                    Assert.That(Vector3.Distance(cam.transform.position,expected),Is.LessThan(.02f),kind);
                    var corners=new Vector3[4]; board.GetWorldCorners(corners);
                    foreach (var corner in corners)
                    {
                        var p=cam.WorldToViewportPoint(corner);
                        Assert.That(p.z,Is.Positive,kind);
                        Assert.That(p.x,Is.InRange(.10f,.90f),kind);
                        Assert.That(p.y,Is.InRange(.10f,.90f),kind);
                    }
                    if(aspect==16f/9)
                    {
                        Object.Destroy(CaptureGameplay(kind+"-framed"));
                    }
                    Call(manager,"EndCurrentMinigame");
                    Assert.That(Vector3.Distance(cam.transform.localPosition,saved),Is.LessThan(.002f));
                }
            }
            cam.ResetAspect();
        }

        [UnityTest]
        public IEnumerator CollectAndCarryOnSurface()
        {
            yield return LoadSurface("AcidSprings");
            var sampler=(Component)Object.FindAnyObjectByType(GameplayType("Sampler"));
            Assert.That(ReadMember(sampler,"TrackerTarget"),Is.Null);
            var player=(Behaviour)SurfacePlayer();
            var cam=Camera.main;
            var carrier=player.GetComponent(GameplayType("PhysicsInteractor"));
            var keyboard=InputSystem.AddDevice<Keyboard>();
            player.enabled=false;
            void Aim(Collider col)
            {
                Vector3 eye = col.bounds.center;
                bool exposed = false;
                foreach (var side in new[] {Vector3.right, Vector3.left, Vector3.forward, Vector3.back, Vector3.up})
                {
                    eye = col.bounds.center + side*1.3f + Vector3.up*.4f;
                    var incoming = new Ray(eye,col.bounds.center-eye);
                    if (TerminalToolInput.TryGetPhysicalHit(cam,incoming,2,out var contact) && contact.collider==col)
                    { exposed=true; break; }
                }
                Assert.That(exposed,Is.True,"no exposed pickup face on "+col.name);
                var body=player.GetComponent<Rigidbody>();
                body.interpolation=RigidbodyInterpolation.None;
                body.position=player.transform.position+=eye-cam.transform.position;
                cam.transform.rotation=Quaternion.LookRotation(col.bounds.center-eye,Vector3.up);
                Physics.SyncTransforms();
            }
            try
            {
                var sample=(Component)Object.FindAnyObjectByType(GameplayType("SampleItem"));
                Aim(sample.GetComponentInChildren<Collider>());
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.E)); yield return null; yield return null;
                Assert.That((bool)ReadMember(sample,"IsComplete"),Is.True,"E on sample");
                Assert.That(ReadMember(sampler,"TrackerTarget"),Is.EqualTo(sampler.transform));
                InputSystem.QueueStateEvent(keyboard,new KeyboardState()); yield return null;
                Call(ReadMember(sampler,"analyzeButton"),"Interact",player.gameObject);
                Assert.That(ReadMember(sampler,"TrackerTarget"),Is.Null,"sample loaded");
                var drill=(Component)Object.FindAnyObjectByType(GameplayType("ExcavationDrillObjective"));
                var drillCollider=(Collider)ReadMember(drill,"drillCollider");
                // Park the loose drill before aiming, just as it would rest on the ground.
                var drillBody=(Rigidbody)ReadMember(drill,"drillBody");
                drillBody.linearVelocity=Vector3.zero;
                drillBody.angularVelocity=Vector3.zero;
                drillBody.useGravity=false;
                drillBody.isKinematic=true;
                Aim(drillCollider);
                var ray=new Ray(cam.transform.position,cam.transform.forward);
                Assert.That(TerminalToolInput.TryGetPhysicalHit(cam,ray,2,out var seen),Is.True,"no drill hit");
                Assert.That(seen.collider,Is.EqualTo(drillCollider),seen.collider.name);
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.E)); yield return null; yield return null;
                Assert.That((Object)ReadMember(carrier,"HeldObject"),Is.Not.Null,"E on drill");
                var zone=((Collider[])ReadMember(drill,"placementZones")).First();
                var map=SurfaceMap();
                var guidance=(TMPro.TMP_Text)ReadMember(map,"targetText");
                Assert.That(guidance.text,Is.EqualTo("EXCAVATION"));
                Assert.That(ReadMember(drill,"TrackerTarget"),Is.EqualTo(zone.transform));
                InputSystem.QueueStateEvent(keyboard,new KeyboardState()); yield return null;
                var held=(Object)ReadMember(carrier,"HeldObject");
                Assert.That(held,Is.Not.Null,"key release keeps drill in hand");
                foreach (bool open in new[] {true, false})
                {
                    InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.M)); yield return null;
                    Assert.That(ReadMember(map,"TrackerOpen"),Is.EqualTo(open));
                    Assert.That(ReadMember(carrier,"HeldObject"),Is.SameAs(held),open ? "opening M" : "closing M");
                    InputSystem.QueueStateEvent(keyboard,new KeyboardState()); yield return null;
                    Assert.That(ReadMember(drill,"TrackerTarget"),Is.SameAs(zone.transform));
                }
                Assert.That(guidance.text,Is.EqualTo("EXCAVATION"));
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.E)); yield return null; yield return null;
                Assert.That((Object)ReadMember(carrier,"HeldObject"),Is.Null,"second tap releases");
            }
            finally {player.enabled=true; InputSystem.RemoveDevice(keyboard);}
        }

        [UnityTest]
        public IEnumerator LandedCabinAndDamageCue()
        {
            yield return LoadSurface("AcidSprings");
            var lander=(Component)Object.FindAnyObjectByType(GameplayType("Lander"));
            var sections=(MeshRenderer[])ReadMember(lander,"cabinSections");
            Assert.That(sections.Length,Is.EqualTo(4));
            foreach(var section in sections)
            {
                Assert.That(Call(lander,"Shelters",section.bounds.center),Is.EqualTo(true));
                Assert.That(section.GetComponent<UnityEngine.AI.NavMeshObstacle>().carving,Is.True);
            }
            Assert.That(Call(lander,"Shelters",sections[0].bounds.center+Vector3.right*20),Is.EqualTo(false));
            var suit = SurfacePlayer();
            var body = suit.GetComponent<Rigidbody>();
            body.position = suit.transform.position = sections[0].bounds.center;
            Physics.SyncTransforms();
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/ChaseEnemy.prefab");
            var outside = sections[0].bounds.center + Vector3.right * 6;
            if (UnityEngine.AI.NavMesh.SamplePosition(outside, out var walk, 25, UnityEngine.AI.NavMesh.AllAreas))
                outside = walk.position;
            var chaser = Object.Instantiate(prefab, outside, Quaternion.identity);
            chaser.SetActive(true);
            var brain = chaser.GetComponent(GameplayType("ChaseEnemy"));
            var baseAI = brain.GetType().BaseType;
            var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
            Assert.That(baseAI.GetMethod("PlayerInCabin",flags).Invoke(brain,null), Is.EqualTo(true));
            Assert.That(baseAI.GetMethod("EnemyCanSeePlayer",flags).Invoke(brain,null), Is.EqualTo(false));
            var before = chaser.transform.position;
            var hpBefore = (float)ReadMember(suit.GetComponent(GameplayType("PlayerHealth")),"health");
            yield return new WaitForSeconds(.35f);
            var shift = chaser.transform.position - before;
            Assert.That(new Vector2(shift.x,shift.z).magnitude,Is.LessThan(.2f),"pursuit across the ground");
            Assert.That(chaser.GetComponent<UnityEngine.AI.NavMeshAgent>().hasPath,Is.False);
            Assert.That((float)ReadMember(suit.GetComponent(GameplayType("PlayerHealth")),"health"),Is.EqualTo(hpBefore));
            Object.Destroy(chaser);
            var hp=SurfacePlayer().GetComponent(GameplayType("PlayerHealth"));
            Call(hp,"TakeDamage",3f);
            Assert.That((AudioClip)ReadMember(hp,"damageTick"),Is.Not.Null);
            Assert.That((float)ReadMember(hp,"nextTick"),Is.GreaterThan(Time.unscaledTime));
            var edges=(Component)ReadMember(hp,"suitVignette");
            Assert.IsNotNull(edges,"The live player must have a damage material.");
            GamePreferences.BeginEdit();
            try
            {
                GamePreferences.SetReducedMotion(true);
                Call(hp,"TakeDamage",72f);
                yield return null;
                yield return null;
                Assert.Greater((float)ReadMember(edges,"strength"),0f);
                Assert.Greater((float)ReadMember(edges,"critical"),0f);
                Assert.Zero((float)ReadMember(edges,"impact"));
                Assert.Zero((float)ReadMember(edges,"pulsePhase"));
                Object.Destroy(CaptureGameplay("Steady-vision"));
            }
            finally { GamePreferences.EndEdit(); }
        }
    }
}
