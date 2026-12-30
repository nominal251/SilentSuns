using System.IO;
using UnityEditor;
using UnityEngine;
namespace SilentSuns.Menu.Editor
{
 public static class DerelictBuilder
 {
  [MenuItem("Silent Suns/Events/Prepare derelict encounter")]
  public static void Prepare()
  {
   Directory.CreateDirectory("Assets/Art/Materials/Events");
   Directory.CreateDirectory("Assets/Prefabs/Environment/Events");
   Directory.CreateDirectory("Assets/GameData/Hazards/Events/Resources");
   AssetDatabase.Refresh();
   var hull=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Events/DerelictHull.mat");
   if(hull==null) { hull=new Material(Shader.Find("Silent Suns/Derelict Hull")); AssetDatabase.CreateAsset(hull,"Assets/Art/Materials/Events/DerelictHull.mat"); }
   var haze=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Events/DerelictHaze.mat");
   if(haze==null) { haze=new Material(Shader.Find("Silent Suns/Window Haze")); AssetDatabase.CreateAsset(haze,"Assets/Art/Materials/Events/DerelictHaze.mat"); }
   var ripple=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Events/DerelictRipple.mat");
   if(ripple==null) { ripple=new Material(Shader.Find("Silent Suns/Derelict Ripple")); AssetDatabase.CreateAsset(ripple,"Assets/Art/Materials/Events/DerelictRipple.mat"); }
   var emp=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Events/DerelictScreenEMP.mat");
   if(emp==null) { emp=new Material(Shader.Find("Silent Suns/Screen EMP")); AssetDatabase.CreateAsset(emp,"Assets/Art/Materials/Events/DerelictScreenEMP.mat"); }
   var go=new GameObject("Derelict ship event");
   var sequence=go.AddComponent<DerelictShipEvent>();
   var so=new SerializedObject(sequence);
   hull.SetTexture("_HullMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Models/Derelict/Hull base color.png"));
   hull.SetTexture("_LightMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Models/Derelict/Hull emission.png"));
   hull.SetTexture("_RoughnessMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Models/Derelict/Hull roughness.png"));
   EditorUtility.SetDirty(hull);
   so.FindProperty("hullModel").objectReferenceValue=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Models/Derelict/DerelictShip.fbx");
   so.FindProperty("hullMaterial").objectReferenceValue=hull;
   so.FindProperty("rippleMaterial").objectReferenceValue=ripple;
   so.FindProperty("interferenceMaterial").objectReferenceValue=emp;
   so.FindProperty("hazeMaterial").objectReferenceValue=haze;
   so.FindProperty("hullRumble").objectReferenceValue=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/Derelict/HullRumble.wav");
   so.FindProperty("alienRoar").objectReferenceValue=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/Derelict/AlienRoar.wav");
   so.FindProperty("arrivalSound").objectReferenceValue=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/Derelict/Arrival.wav");
   so.FindProperty("departureSound").objectReferenceValue=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/Derelict/Departure.wav");
   so.FindProperty("powerFailure").objectReferenceValue=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/MasterComputer/DataCorruption/SystemFailure.wav");
   so.FindProperty("presence").objectReferenceValue=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/Derelict/Resonance.wav");
   so.FindProperty("powerReturn").objectReferenceValue=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/Menu/Hardware/CRTPowerOn.wav");
   so.ApplyModifiedPropertiesWithoutUndo();
   var prefab=PrefabUtility.SaveAsPrefabAsset(go,"Assets/Prefabs/Environment/Events/DerelictShip.prefab");
   Object.DestroyImmediate(go);
   var definition=AssetDatabase.LoadAssetAtPath<GameEventDefinition>("Assets/GameData/Hazards/Events/Resources/DerelictShip.asset");
   if(definition==null) { definition=ScriptableObject.CreateInstance<GameEventDefinition>(); AssetDatabase.CreateAsset(definition,"Assets/GameData/Hazards/Events/Resources/DerelictShip.asset"); }
   definition.eventId="Derelict_Ship";
   definition.categories=new[]{GameEventCategory.storyRandom};
   definition.triggerIds=new[]{DerelictShipEvent.TriggerId};
   definition.oncePerRun=true;
   definition.eventPrefab=prefab;
   definition.designerNotes="Once per run when navigation starts in orbit. Cuts ship power, holds a cube outside the forward window, then restores power after it leaves.";
   EditorUtility.SetDirty(definition);
   AssetDatabase.SaveAssets();
  }
 }
}
