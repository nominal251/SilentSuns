using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.EventSystems;
using Object = UnityEngine.Object;
using Key = UnityEngine.UI.Button;
namespace SilentSuns.Menu.Tests {
public partial class TerminalMenuTests {
[UnityTest] public IEnumerator RestoredInstrumentPanelsHandlePointerInput(){
 yield return LoadSurface("AcidSprings"); var player=SurfacePlayer(); HoldPlayer(player);
 ((Behaviour)player).enabled=false;
 var sampler=(Component)Object.FindAnyObjectByType(GameplayType("Sampler"));
 var cam=Camera.main;
 cam.transform.position=new Vector3(-.11f,.16f,-22.74f);cam.transform.LookAt(sampler.transform.Find("ProbeLauncherScreen").GetComponent<Renderer>().bounds.center);yield return null;Object.Destroy(CaptureGameplay("Console"));
 foreach(var data in new[]{("PHAnalysisMinigame","phBar","PH"),("AirCompMinigame","bar","Air"),("StorageMinigame","plane","Storage")}){
 var station=(Component)Object.FindAnyObjectByType(GameplayType(data.Item1));
 var manager=(Component)ReadMember(station,"minigameManager"); Random.InitState(892);
 Call(station,"SetPaused",false);Call(station,"TriggerObjectiveStart");Call(manager,"StartMinigame",station);yield return null;yield return null;
 var root=(GameObject)ReadMember(station,data.Item2);
 var title = data.Item3=="PH"?"SAMPLE ACIDITY":data.Item3=="Air"?"AIR COMPOSITION":"SAMPLE STORAGE";
 if (data.Item3=="Air")
     Assert.IsFalse(root.GetComponentsInChildren<TMPro.TMP_Text>().Any(t=>t.text.StartsWith("AIR   ")));
 Assert.That(root.GetComponentsInChildren<TMPro.TMP_Text>().Any(t=>t.text==title && t.isActiveAndEnabled),title);
 Debug.Log("VIEWROOT "+data.Item3+" "+root.name+" "+root.transform.position+" "+root.GetComponentInParent<Canvas>()?.name);
 Object.Destroy(CaptureGameplay(data.Item3));
 if(data.Item3=="PH"){
 var record=root.GetComponentsInChildren<Key>().Single(k=>k.name=="Record reading");
 var scale=root.GetComponentInChildren<UnityEngine.UI.Slider>();
 MoveTestStrip(scale, 80, cam);
 ClickInstrumentKey(record,cam);yield return null;Object.Destroy(CaptureGameplay(data.Item3+"-action"));
 Assert.That(root.GetComponentsInChildren<TMPro.TMP_Text>().Any(t=>t.text.StartsWith("TRY A ")));
 MoveTestStrip(scale, (int)ReadMember(station,"target"), cam);
 ClickInstrumentKey(record,cam);Assert.AreEqual(true,ReadMember(station,"IsComplete"));
 }
 if(data.Item3=="Air"){
 int index=((System.Collections.Generic.List<int>)ReadMember(station,"correctOrder"))[0];
 var b=station.gameObject.scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Key>()).First(k=>k.name==index.ToString() && k.onClick.GetPersistentEventCount()>0 && k.onClick.GetPersistentTarget(0)==station);
 ClickInstrumentKey(b,cam);yield return null;Object.Destroy(CaptureGameplay(data.Item3+"-action"));
 var keys=root.GetComponentsInChildren<Key>();var order=(System.Collections.Generic.List<int>)ReadMember(station,"correctOrder");
 ClickInstrumentKey(keys.First(k=>k.name==order[2].ToString()),cam);Assert.AreEqual(0,ReadMember(station,"numCorrect"));
 foreach(var each in order.ToArray())ClickInstrumentKey(keys.First(k=>k.name==each.ToString()),cam);
 Assert.AreEqual(true,ReadMember(station,"IsComplete"));
 }
 if(data.Item3=="Storage"){
 var grid=root.GetComponentInChildren(GameplayType("GridManager"));var piece=root.GetComponentsInChildren(GameplayType("StoragePiece")).First(x=>x.name=="Box-Piece");
 var target=(Vector3)grid.GetType().GetMethod("GetCellWorldPosition",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(grid,new object[]{ReadMember(piece,"CorrectPosition")});
 var cell=piece.GetComponentInChildren<UnityEngine.UI.Image>().gameObject;
 var origin=piece.transform.position;
 var pointer=InstrumentPointer(cam,cell.transform.position);
 var hits=new System.Collections.Generic.List<RaycastResult>(); EventSystem.current.RaycastAll(pointer,hits);
 Assert.That(hits.Any(h=>h.gameObject==cell),"cargo face hit");
 var dragObj=ExecuteEvents.GetEventHandler<IDragHandler>(cell);
 pointer.pointerPressRaycast=hits.First(h=>h.gameObject==cell);
 ExecuteEvents.Execute(dragObj,pointer,ExecuteEvents.beginDragHandler);
 pointer.position=cam.WorldToScreenPoint(cell.transform.position+target-origin);
 ExecuteEvents.Execute(dragObj,pointer,ExecuteEvents.dragHandler);ExecuteEvents.Execute(dragObj,pointer,ExecuteEvents.endDragHandler);
 Assert.AreEqual(true,ReadMember(piece,"isPlaced"),"bay accepted drag");
 yield return null;Object.Destroy(CaptureGameplay("Storage-action"));
 ClickInstrumentKey(root.GetComponentsInChildren<Key>().First(k=>k.GetComponentsInChildren<TMPro.TMP_Text>().Any(t=>t.text=="RESET TRAY")),cam);Assert.AreEqual(false,ReadMember(piece,"isPlaced"));
 Assert.Less((piece.transform.position-origin).magnitude,.001f);
 Assert.IsFalse(root.GetComponentsInChildren<TMPro.TMP_Text>().Any(t=>t.text.StartsWith("Drag or click")));
 foreach(var point in new[]{cell.transform.position,target}){
     var click=InstrumentPointer(cam,point);
     click.eligibleForClick=true;
     hits.Clear();
     EventSystem.current.RaycastAll(click,hits);
     Assert.IsNotEmpty(hits,"cargo pointer hit");
     click.pointerPressRaycast=hits[0];
     ExecuteEvents.ExecuteHierarchy(hits[0].gameObject,click,ExecuteEvents.pointerClickHandler);
 }
 Assert.AreEqual(true,ReadMember(piece,"isPlaced"),"bay accepted select then place");
 }
 Call(manager,"EndCurrentMinigame");yield return null;
 }
}
 private static void MoveTestStrip(UnityEngine.UI.Slider scale,int position,Camera cam){
   Canvas.ForceUpdateCanvases();
   var rect=(RectTransform)scale.transform;
   var pointer=InstrumentPointer(cam,scale.handleRect.position);
   var hits=new System.Collections.Generic.List<RaycastResult>();
   EventSystem.current.RaycastAll(pointer,hits);
   Assert.AreEqual(scale.gameObject,hits.FirstOrDefault().gameObject,"Test strip must accept a drag on its cursor");
   pointer.pointerPressRaycast=hits[0];
   ExecuteEvents.Execute(scale.gameObject,pointer,ExecuteEvents.pointerDownHandler);
   pointer.position=cam.WorldToScreenPoint(rect.TransformPoint(Vector3.right*rect.rect.width*((position-1f)/99f-.5f)));
   ExecuteEvents.Execute(scale.gameObject,pointer,ExecuteEvents.dragHandler);
   ExecuteEvents.Execute(scale.gameObject,pointer,ExecuteEvents.pointerUpHandler);
   Assert.AreEqual(position,scale.value);
 }
 private static PointerEventData InstrumentPointer(Camera cam,Vector3 pos) => new PointerEventData(EventSystem.current){position=cam.WorldToScreenPoint(pos),button=PointerEventData.InputButton.Left};
 private static void ClickInstrumentKey(Key key,Camera cam){
 var p=InstrumentPointer(cam,key.transform.position);var hits=new System.Collections.Generic.List<RaycastResult>();EventSystem.current.RaycastAll(p,hits);
 Assert.AreEqual(key.gameObject,hits.FirstOrDefault().gameObject,"Topmost pointer target at "+key.name);
 ExecuteEvents.Execute(key.gameObject,p,ExecuteEvents.pointerDownHandler);ExecuteEvents.Execute(key.gameObject,p,ExecuteEvents.pointerUpHandler);ExecuteEvents.Execute(key.gameObject,p,ExecuteEvents.pointerClickHandler);
 }
}}

