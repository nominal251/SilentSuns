using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using NUnit.Framework;
namespace SilentSuns.Menu.Tests
{
 public partial class TerminalMenuTests
 {
    [UnityTest]
    public IEnumerator CheckStowage()
    {
        yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
        yield return null;yield return null;
        var player=SurfacePlayer();HoldPlayer(player);((Behaviour)player).enabled=false;
        var cam=Camera.main;
        var disks=Object.FindObjectsByType(GameplayType("FloppyDisk")).Cast<Component>().ToArray();
        var display=Object.FindAnyObjectByType<MasterComputerDisplay>();
        display.UI.ConfigureStartup(null,0);
        void Photo(string n,Vector3 p,Vector3 aim){cam.transform.position=p;cam.transform.LookAt(aim);Object.Destroy(CaptureGameplay(n));}
        Photo("Shelf",new Vector3(.72f,1.1f,-1.36f),new Vector3(2.13f,.04f,-2.24f));
        Photo("Stand",new Vector3(1.04f,.49f,-2.44f),new Vector3(2.14f,.11f,-2.39f));
        Photo("Wall",new Vector3(1.23f,1.48f,-5.17f),new Vector3(3,1.28f,-5.53f));
        var slot=Object.FindObjectsByType(GameplayType("SurveyLocker")).Cast<Component>().Single(x=>x.name=="Winch");
        Call(slot,"Interact",player.gameObject);
        yield return new WaitForSeconds(1.8f);
        Assert.IsFalse(slot.transform.GetChild(0).gameObject.activeSelf);
        Call(slot,"Interact",player.gameObject);
        yield return new WaitForSeconds(1.8f);
        Assert.IsTrue(slot.transform.GetChild(0).gameObject.activeSelf);
        Assert.AreEqual(8,disks.Length);
        foreach(var disk in disks){
            var rigid=disk.GetComponent<Rigidbody>();
            Assert.IsTrue(rigid.isKinematic);
            var center=disk.GetComponent<Collider>().bounds.center;
            var eye=new Vector3(1.21f,1.32f,center.z);
            Assert.IsTrue(TerminalToolInput.TryGetPhysicalHit(cam,new Ray(eye,center-eye),2,out var hit));
            Assert.AreEqual(disk.gameObject,hit.collider.gameObject);
            var home=rigid.position;
            var carry=disk.GetComponent(GameplayType("PhysicsInteractable"));
            var grip=new GameObject("Grip");
            grip.transform.position=home-Vector3.right*.63f;
            Call(carry,"Interact",grip);
            yield return new WaitForSeconds(.33f);
            Assert.Less(rigid.position.x,home.x-.43f,disk.name);
            grip.transform.position=home-Vector3.right*.089f;
            yield return new WaitForSeconds(.32f);
            Call(carry,"StopInteract");
            yield return new WaitForSeconds(.18f);
            Assert.IsTrue(rigid.isKinematic,disk.name);
            Assert.Less((home-rigid.position).magnitude,.005f);
            Object.Destroy(grip);
        }
    }

    [UnityTest]
    public IEnumerator PreparedToolTravelsToSpring()
    {
        yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
        yield return null;yield return null;
        var winch=Object.FindObjectsByType(GameplayType("SurveyLocker")).Cast<Component>().Single(x=>x.name=="Winch");
        Call(winch,"Interact",SurfacePlayer().gameObject);
        yield return new WaitForSeconds(1.8f);
        var swap=GameplayType("SceneSwap");
        swap.GetMethod("GoToSurface").Invoke(null,new object[]{"AcidSprings"});
        float timeout=Time.realtimeSinceStartup+20;
        while((bool)swap.GetProperty("IsBusy").GetValue(null)&&Time.realtimeSinceStartup<timeout)yield return null;
        var player=SurfacePlayer();
        var site=Object.FindObjectsByType(GameplayType("FieldWorkstation")).Cast<Component>().Single(x=>x.name=="Spring sampler");
        HoldPlayer(player);
        var body=player.GetComponent<Rigidbody>();
        body.detectCollisions=true;
        body.position=player.transform.position=site.transform.position+Vector3.back*1.7f+Vector3.up*1.15f;
        Physics.SyncTransforms();
        yield return new WaitForSeconds(.68f);
        var socket=Object.FindAnyObjectByType(GameplayType("SurveySocket"));
        Assert.IsNotNull(socket);
        Assert.AreEqual("Winch",ReadMember(socket,"Tool"));
        swap.GetMethod("ReturnToShip").Invoke(null,null);
        yield return null;
        Assert.IsTrue(winch.transform.GetChild(0).gameObject.activeSelf);
        while((bool)swap.GetProperty("IsBusy").GetValue(null)&&Time.realtimeSinceStartup<timeout)yield return null;
    }
 }
}
