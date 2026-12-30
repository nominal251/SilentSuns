#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace SilentSuns.Menu.Tests
{
    public partial class TerminalMenuTests
    {
        [UnityTest]
        public IEnumerator RippleReachesAngledAndAftWindows()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null; yield return null;
            var cam=Camera.main;
            var player=SurfacePlayer();
            var body=player.GetComponent<Rigidbody>();
            var start=new Vector3(0,1.36f,10.35f);
            body.position=start;
            player.transform.SetPositionAndRotation(start,Quaternion.identity);
            cam.transform.localRotation=Quaternion.identity;
            TerminalGameSession.Events.ClearRunHistory();
            var nav=Object.FindFirstObjectByType(GameplayType("NavScreen"));
            var go=ReadMember(nav,"startButton");
            Call(go,"Interact",player.gameObject);
            yield return null; yield return null;
            Call(go,"StopInteract");
            var encounter=DerelictShipEvent.Active;
            Assert.IsNotNull(encounter);
            try
            {
                yield return new WaitForSeconds(5);
                var ripple=encounter.GetComponent<DerelictRipple>();
                var front=DerelictShipEvent.FindWindow(SceneManager.GetActiveScene()).bounds.center;
                var port=new Vector3(-11.37f,1.35f,-12.32f);
                var poses=new[]{start,new Vector3(1.65f,1.16f,10.81f),new Vector3(-8f,1.4f,-11.8f)};
                var originalAspect=cam.aspect;
                cam.aspect=16f/9f;
                // Freeze the same ripple history and render each pose twice with only
                // the refraction changed. One pose has the front hatch behind the camera.
                ripple.SetAudioHistory(Enumerable.Repeat(new Vector4(.92f,.43f,0,0),96).ToArray());
                for (int i=0;i<poses.Length;i++)
                {
                    var target=i==2?port:front;
                    cam.transform.SetPositionAndRotation(poses[i],Quaternion.LookRotation(target-poses[i]));
                    ripple.Tick(.34f,10,1,-1);
                    var quad=(GameObject)ReadMember(ripple,"surface");
                    Assert.IsTrue(quad.activeSelf);
                    quad.SetActive(false);
                    var before=CaptureGameplay("port-"+i+"-off");
                    quad.SetActive(true);
                    var after=CaptureGameplay("port-"+i+"-on");
                    int changed=0;
                    for(int y=225;y<855;y+=3)
                        for(int x=610;x<1310;x+=3)
                        {
                            var diff=before.GetPixel(x,y)-after.GetPixel(x,y);
                            if(Mathf.Abs(diff.r)+Mathf.Abs(diff.g)+Mathf.Abs(diff.b)>.015f)changed++;
                        }
                    Object.Destroy(before);Object.Destroy(after);
                    Debug.Log($"WINDOW {i} {changed} refracted samples");
                    Assert.Greater(changed,100);
                }
                cam.aspect=originalAspect;
            }
            finally { if(encounter)encounter.Finish(); }
        }

        [UnityTest]
        public IEnumerator BreakerCanMoveAndRotate()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null;yield return null;
            var station=(Component)Object.FindAnyObjectByType(GameplayType("BreakerStation"));
            var prefab=UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Ship/CabinBreaker.prefab");
            var clone=Object.Instantiate(prefab,new Vector3(24,2,4),Quaternion.Euler(0,130,0));
            clone.transform.localScale=Vector3.one*1.3f;
            var panel=clone.GetComponent(station.GetType());
            panel.GetType().GetField("room").SetValue(panel,"Upper Deck");
            panel.GetType().GetField("directionHint").SetValue(panel,"Port side");
            yield return null;yield return null;
            Assert.AreEqual("UPPER DECK / PORT SIDE",clone.GetComponent<BreakerReadout>().Directions);
            Assert.IsNull(ReadMember(panel,"cabinLight"));
            var slots=(Transform[])ReadMember(panel,"cartridges");
            for(int i=0;i<3;i++)
                Assert.Less(Vector3.Distance((Vector3)Call(panel,"Target",i+1),slots[i].position),.04f);
            Object.Destroy(clone);
        }
    }

    public class CabinFuseTests
    {
        [TestCase(0,4)]
        [TestCase(1,5)]
        [TestCase(2,5)]
        public void ReplaceOnlyWithMatchingSpare(int index,int correct)
        {
            var b=new CabinBreaker();
            Assert.IsFalse(b.Use(0));
            Assert.IsTrue(b.Trip(index));
            Assert.IsFalse(b.Use(index+1));
            Assert.IsTrue(b.Use(0));
            Assert.IsTrue(b.Isolated);
            Assert.IsFalse(b.Use(1+(index+1)%3));
            Assert.IsFalse(b.Use(correct));
            Assert.IsTrue(b.Use(index+1));
            Assert.IsFalse(b.Use(9-correct));
            Assert.IsTrue(b.Use(correct));
            Assert.IsFalse(b.Use(0));
            Assert.IsTrue(b.Use(index+1));
            Assert.IsTrue(b.Use(0));
            Assert.IsFalse(b.Tick(.5f));
            Assert.IsTrue(b.Tick(.36f));
            Assert.IsTrue(b.UsedSpare);
            Assert.IsFalse(b.Fault);
            Assert.IsFalse(b.Trip(index));
        }
    }
}
#endif
