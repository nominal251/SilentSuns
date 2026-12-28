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
