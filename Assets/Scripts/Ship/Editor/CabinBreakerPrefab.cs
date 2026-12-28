using System.Linq;
using UnityEditor;
using UnityEngine;

public static class CabinBreakerPrefab
{
    const string Folder = "Assets/Art/CabinBreaker/";
    const string Output = "Assets/Prefabs/Ship/CabinBreaker.prefab";
    [MenuItem("Tools/Silent Suns/Rebuild cabin breaker")]
    public static void Build()
    {
        var root=new GameObject("CabinBreaker") {tag="Interactable"};
        try
        {
            var station=root.AddComponent<BreakerStation>();
            var box=root.AddComponent<BoxCollider>();
            box.center=new Vector3(0,0,-.044f);
            box.size=new Vector3(.8f,.738f,.168f);
            var model=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"CabinBreaker.fbx"),root.transform);
            model.name="Cabinet";
            model.transform.localRotation=Quaternion.Euler(0,180,0);
            var parts=model.GetComponentsInChildren<Transform>();
            Transform Get(string key)=>parts.First(t=>t.name==key);
            var keys=new[]{"LIGHTS","FANS","OUTLETS"};
            station.main=Get("Main isolator - hinge X");
            station.cartridges=keys.Select(k=>Get(k+" cartridge")).ToArray();
            station.spares=new[]{Get("5A reserve"),Get("10A reserve")};
            station.lamps=new[]{"Supply","Trip","LIGHTS","FANS","OUTLETS"}.Select(k=>Get(k+" lamp").GetComponent<Renderer>()).ToArray();
            station.links=station.cartridges.Select(c=>c.GetComponentsInChildren<Renderer>().First(t=>t.name.StartsWith("Fuse link"))).ToArray();
            station.voltage=Get("Print 28 V").gameObject;
            var pane=AssetDatabase.LoadAssetAtPath<Material>(Folder+"Glass.mat");
            if(!pane)
            {
                pane=new Material(Shader.Find("Universal Render Pipeline/Lit"));
                pane.SetFloat("_Surface",1);
                pane.SetFloat("_SrcBlend",5);pane.SetFloat("_DstBlend",10);
                pane.SetFloat("_ZWrite",0);pane.SetFloat("_Smoothness",.77f);
                pane.color=new Color(.45f,.68f,.75f,.18f);
                pane.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                pane.SetOverrideTag("RenderType","Transparent");
                pane.renderQueue=3000;
                AssetDatabase.CreateAsset(pane,Folder+"Glass.mat");
            }
            foreach(var renderer in model.GetComponentsInChildren<MeshRenderer>())
            {
                string id=renderer.sharedMaterial.name;
                if(id=="Raster amber")id="Safety yellow";
                var mat=id=="Cartridge glass"?pane:AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Radiator/"+id+".mat");
                if (!mat)throw new System.Exception("Missing material "+id);
                renderer.sharedMaterial=mat;
            }
            AudioClip Clip(string a)=>AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/"+a);
            station.trip=Clip("Lander/DockingClamp.wav");
            station.click=Clip("ShipControls/PanelPress.wav");
            station.seat=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Resources/Trial/snap.wav");
            station.pass=Clip("Scanners/ContactLock.wav");
            var prefab=PrefabUtility.SaveAsPrefabAsset(root,Output);
            AssetDatabase.SaveAssets();
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(prefab.transform,out string guid,out long tid);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(prefab.GetComponent<BreakerStation>(),out string _,out long sid);
            Debug.Log($"Breaker prefab {guid} {tid} {sid} {station.cartridges[1].position:F4} {station.main.position:F4}");
        }
        finally{Object.DestroyImmediate(root);}
    }
}
